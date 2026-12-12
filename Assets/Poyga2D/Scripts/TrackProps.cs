using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Trassa atrofidagi qo'shimcha obyektlar: start chizig'i yonidagi tribuna, hilpirayotgan bayroqlar,
/// ko'cha chiroqlari va tunnel (tepadan — tom rasmi, 3D'da — beton qovurg'alar).
/// Har bir obyektning ikki ko'rinishi bor: tepadan kameralar uchun sprite, 3D kameralar uchun SortedMesh.
/// </summary>
public class TrackProps : MonoBehaviour
{
    public readonly List<SortedMesh> meshes = new List<SortedMesh>();
    public readonly List<Vector2> lampPositions = new List<Vector2>();
    public Vector2 standCenter;
    public bool hasStand;

    TrackData track;
    int tunnelFrom = -1, tunnelTo = -1;
    SpriteRenderer tunnelRoof;
    float tunnelAlpha = 1f;
    readonly List<SpriteRenderer> sprites2D = new List<SpriteRenderer>();
    readonly List<(Transform t, float phase, float baseAngle)> flags2D = new List<(Transform, float, float)>();
    readonly List<(Transform t, float phase, float baseAngle)> flags3D = new List<(Transform, float, float)>();
    // tribuna egallagan joy (bezak daraxtlari u yerga qo'yilmaydi)
    Vector2 standPos, standX, standY;
    // shina to'siqlari va reklama taxtalari egallagan joylar (markaz, radius)
    readonly List<(Vector2 p, float r)> occupied = new List<(Vector2, float)>();
    float standHalfLen, standDepth;

    static Texture2D standTex, flagTex;

    public static TrackProps Build(TrackData td, int trackIdx, Material spriteMat, Material meshMat, int layer)
    {
        var go = new GameObject("Qo'shimcha_obyektlar");
        go.transform.SetParent(td.transform, false);
        var p = go.AddComponent<TrackProps>();
        p.track = td;
        td.Prepare();
        p.BuildStand(trackIdx, spriteMat, meshMat, layer);
        p.BuildLamps(trackIdx, meshMat, layer);
        p.BuildTunnel(trackIdx, meshMat, layer);
        p.BuildWalls(meshMat, layer);
        p.BuildTireStacks(trackIdx, meshMat, layer);
        p.BuildBoards(trackIdx, meshMat, layer);
        return p;
    }

    // ------------------------------------------------------------------ tribuna va bayroqlar
    void BuildStand(int ti, Material spriteMat, Material meshMat, int layer)
    {
        int n = track.Count;
        const float halfLen = 0.8f, depth = 0.34f;
        float off = track.BarrierOuter + 0.12f;
        foreach (int k0 in new[] { 4, -4, 12, -12, 20, -20, 30, -30, 42, -42, 56, -56 })
        foreach (int side in new[] { 1, -1 })
        {
            int k = ((k0 % n) + n) % n;
            float a = track.dirs[k];
            Vector2 fx = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Vector2 left = new Vector2(-fx.y, fx.x);
            Vector2 fy = left * side;                         // trassadan uzoqlashuvchi yo'nalish
            Vector2 front = track.points[k] + fy * off;
            if (!Free(front, fx, fy, halfLen, depth)) continue;

            standPos = front; standX = fx; standY = fy; standHalfLen = halfLen; standDepth = depth;
            hasStand = true;
            standCenter = front + fy * depth * 0.5f;
            float rotDeg = Mathf.Atan2(fy.y, fy.x) * Mathf.Rad2Deg - 90f;   // lokal +y = fy, lokal +x = fx (yoki -fx)

            // 2D
            var s = new GameObject("Tribuna").AddComponent<SpriteRenderer>();
            s.transform.SetParent(transform, false);
            s.transform.position = new Vector3(front.x, front.y, -track.H(front));
            s.transform.rotation = Quaternion.Euler(0f, 0f, rotDeg);
            s.sprite = Sprite.Create(StandTexture(), new Rect(0, 0, 256, 56), new Vector2(0.5f, 0f), 256f / (2f * halfLen));
            s.sharedMaterial = spriteMat;
            s.sortingLayerID = layer;
            s.sortingOrder = 7;
            sprites2D.Add(s);

            // 3D
            var m = SortedMesh.Create("Tribuna_3D", transform, MeshBuilder.Grandstand(halfLen, depth, ti * 77 + 5), meshMat, layer);
            m.transform.position = new Vector3(front.x, front.y, -track.H(front));
            m.transform.rotation = Quaternion.Euler(0f, 0f, rotDeg);
            m.SetVisible(false);
            meshes.Add(m);

            // tribuna oldidagi bayroqlar (to'siq bilan tribuna orasida)
            float wind = Mathf.Atan2(-fx.y, -fx.x) * Mathf.Rad2Deg;   // shamol orqaga esadi
            for (int f = 0; f < 5; f++)
            {
                Vector2 fp = front + fx * (-halfLen + 0.1f + f * (2f * halfLen - 0.2f) / 4f) - fy * 0.05f;
                AddFlag(fp, wind, f, spriteMat, meshMat, layer);
            }
            // tribuna yonidagi ikki projektor (kechasi yorug'lik)
            lampPositions.Add(front + fx * (halfLen + 0.1f));
            lampPositions.Add(front - fx * (halfLen + 0.1f));
            return;
        }
    }

    bool Free(Vector2 front, Vector2 fx, Vector2 fy, float halfLen, float depth)
    {
        for (int i = 0; i <= 6; i++)
        for (int j = 0; j <= 3; j++)
        {
            Vector2 q = front + fx * Mathf.Lerp(-halfLen - 0.1f, halfLen + 0.1f, i / 6f) + fy * Mathf.Lerp(0f, depth + 0.06f, j / 3f);
            if (Mathf.Abs(q.x) > 6.25f || Mathf.Abs(q.y) > 3.45f) return false;
            track.Nearest(q, -1, out float d);
            if (d < track.BarrierOuter + 0.08f) return false;
        }
        return true;
    }

    /// <summary>Bezak (daraxt va h.k.) tribuna ustiga tushadimi.</summary>
    public bool Blocks(Vector2 p, float r)
    {
        foreach (var o in occupied)
            if ((p - o.p).sqrMagnitude < (r + o.r) * (r + o.r)) return true;
        if (!hasStand) return false;
        Vector2 d = p - standPos;
        float x = Vector2.Dot(d, standX), y = Vector2.Dot(d, standY);
        return Mathf.Abs(x) < standHalfLen + r + 0.05f && y > -r - 0.05f && y < standDepth + r + 0.05f;
    }

    static readonly Color[] FlagColors =
    {
        new Color(0.12f, 0.55f, 0.85f), new Color(0.95f, 0.95f, 0.95f), new Color(0.15f, 0.65f, 0.3f),
        new Color(0.9f, 0.2f, 0.2f), new Color(1f, 0.8f, 0.15f)
    };

    void AddFlag(Vector2 pos, float windDeg, int i, Material spriteMat, Material meshMat, int layer)
    {
        var col = FlagColors[i % FlagColors.Length];
        var root = new GameObject("Bayroq_" + i).transform;
        root.SetParent(transform, false);
        root.position = new Vector3(pos.x, pos.y, -track.H(pos));

        var pole = new GameObject("Ustun").AddComponent<SpriteRenderer>();
        pole.transform.SetParent(root, false);
        pole.sprite = Sprite.Create(FlagTexture(), new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f), 8f / 0.05f);
        pole.color = new Color(0.25f, 0.26f, 0.3f);
        pole.sharedMaterial = spriteMat;
        pole.sortingLayerID = layer;
        pole.sortingOrder = 8;
        sprites2D.Add(pole);

        var cloth = new GameObject("Mato").AddComponent<SpriteRenderer>();
        cloth.transform.SetParent(root, false);
        cloth.sprite = Sprite.Create(FlagTexture(), new Rect(8, 0, 24, 16), new Vector2(0f, 0.5f), 24f / 0.13f);
        cloth.color = col;
        cloth.sharedMaterial = spriteMat;
        cloth.sortingLayerID = layer;
        cloth.sortingOrder = 9;
        cloth.transform.localRotation = Quaternion.Euler(0f, 0f, windDeg);
        sprites2D.Add(cloth);
        flags2D.Add((cloth.transform, i * 1.3f, windDeg));

        var pm = SortedMesh.Create("Ustun_3D", root, MeshBuilder.FlagPole(), meshMat, layer);
        pm.SetVisible(false);
        meshes.Add(pm);
        var fm = SortedMesh.Create("Bayroq_3D", root, MeshBuilder.Flag(), meshMat, layer);
        fm.Tint(col);
        fm.transform.localRotation = Quaternion.Euler(0f, 0f, windDeg);
        fm.SetVisible(false);
        meshes.Add(fm);
        flags3D.Add((fm.transform, i * 1.3f, windDeg));
    }

    static Texture2D StandTexture()
    {
        if (standTex != null) return standTex;
        const int w = 256, h = 56;
        standTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "tribuna" };
        var px = new Color32[w * h];
        var rnd = new System.Random(11);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            Color c;
            if (y >= h - 12) c = (x / 16) % 2 == 0 ? new Color(0.86f, 0.24f, 0.2f) : new Color(0.95f, 0.93f, 0.9f);   // soyabon
            else
            {
                int row = y / 11;
                c = row % 2 == 0 ? new Color(0.7f, 0.72f, 0.77f) : new Color(0.6f, 0.62f, 0.68f);
                if (y % 11 == 0) c *= 0.75f;
            }
            if (x < 2 || x >= w - 2 || y < 2) c *= 0.7f;
            c.a = 1f;
            px[y * w + x] = c;
        }
        // tomoshabinlar (rang-barang nuqtalar)
        for (int row = 0; row < 4; row++)
        for (int x = 6; x < w - 6; x += 7)
        {
            if (rnd.NextDouble() < 0.15) continue;
            var col = Color.HSVToRGB((float)rnd.NextDouble(), 0.65f, 0.95f);
            int cy = row * 11 + 6, cx = x + rnd.Next(-1, 2);
            for (int dy = -2; dy <= 2; dy++)
            for (int dx = -2; dx <= 2; dx++)
            {
                if (dx * dx + dy * dy > 5) continue;
                int yy = cy + dy, xx = cx + dx;
                if (yy < 0 || yy >= h - 12 || xx < 0 || xx >= w) continue;
                px[yy * w + xx] = dy < -1 ? new Color32(240, 200, 160, 255) : (Color32)col;   // bosh va kiyim
            }
        }
        standTex.SetPixels32(px);
        standTex.Apply(false, true);
        return standTex;
    }

    static Texture2D FlagTexture()
    {
        if (flagTex != null) return flagTex;
        const int w = 32, h = 16;
        flagTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "bayroq" };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            if (x < 8)
            {
                // ustun: doira (8x8)
                float d = new Vector2(x - 3.5f, Mathf.Min(y, 7) - 3.5f).magnitude;
                px[y * w + x] = y < 8 && d < 3.6f ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            }
            else
            {
                // mato: oq (rang SpriteRenderer.color bilan beriladi), chetida soya
                float k = 1f - 0.25f * ((x - 8) / 24f);
                byte v = (byte)(255 * k);
                px[y * w + x] = new Color32(v, v, v, 255);
            }
        }
        flagTex.SetPixels32(px);
        flagTex.Apply(false, true);
        return flagTex;
    }

    // ------------------------------------------------------------------ chiroqlar
    void BuildLamps(int ti, Material meshMat, int layer)
    {
        if (ti >= TrackDecor.Lamps.Length) return;
        var l = TrackDecor.Lamps[ti];
        for (int i = 0; i + 1 < l.Length; i += 2)
        {
            var pos = new Vector2(l[i], l[i + 1]);
            lampPositions.Add(pos);
            var m = SortedMesh.Create("Chiroq_3D", transform, MeshBuilder.Lamp(), meshMat, layer);
            m.transform.position = new Vector3(pos.x, pos.y, -track.H(pos));
            m.SetVisible(false);
            meshes.Add(m);
        }
    }

    // ------------------------------------------------------------------ tunnel
    void BuildTunnel(int ti, Material meshMat, int layer)
    {
        if (ti >= TrackDecor.Tunnels.Length || TrackDecor.Tunnels[ti].Length < 2) return;
        tunnelFrom = TrackDecor.Tunnels[ti][0];
        tunnelTo = TrackDecor.Tunnels[ti][1];
        var roof = track.transform.Find("Tunel");
        if (roof != null)
        {
            tunnelRoof = roof.GetComponent<SpriteRenderer>();
            if (tunnelRoof != null) tunnelRoof.sortingOrder = 465;   // mashinalar va tutun ustida
        }
        float halfW = track.BarrierOuter + 0.02f;
        for (int k = tunnelFrom; k <= tunnelTo; k += 3)
        {
            var m = SortedMesh.Create("Tunnel_3D", transform, MeshBuilder.TunnelRib(halfW, 0.36f, 0.05f), meshMat, layer);
            var p = track.points[k];
            m.transform.position = new Vector3(p.x, p.y, -track.H(p));
            m.transform.rotation = Quaternion.Euler(0f, 0f, track.dirs[k] * Mathf.Rad2Deg);
            m.SetVisible(false);
            meshes.Add(m);
        }
    }

    // ------------------------------------------------------------------ 3D to'siq devorlari
    /// <summary>
    /// Yo'l chetidagi to'siqlarni past 3D devor (qizil-oq bloklar) qilib quradi. Devor nuqtasi faqat yo'l o'qidan
    /// to'g'ri masofada bo'lsa qo'yiladi — keskin ichki burilishlarda (offset o'z-o'zini kesadigan joyda) devor tushirib qoldiriladi,
    /// u yerda yerdagi to'siq rasmi qoladi.
    /// </summary>
    void BuildWalls(Material meshMat, int layer)
    {
        int n = track.Count;
        if (n < 8) return;
        float off = track.BarrierInner + TrackData.BarrierThickness * 0.5f, half = TrackData.BarrierThickness * 0.5f;
        const float h = 0.07f;
        var b = new MeshBuilder();
        var nrm = new Vector2[n];
        for (int i = 0; i < n; i++) nrm[i] = new Vector2(-Mathf.Sin(track.dirs[i]), Mathf.Cos(track.dirs[i]));
        foreach (int side in new[] { 1, -1 })
        {
            var q = new Vector2[n];
            var ok = new bool[n];
            for (int i = 0; i < n; i++)
            {
                q[i] = track.points[i] + nrm[i] * side * off;
                float d = track.DistanceToCenter(q[i], i, out _);
                ok[i] = Mathf.Abs(d - off) < 0.025f;
            }
            float arc = 0f;
            for (int i = 0; i < n; i += 2)
            {
                int j = (i + 2) % n;
                arc += track.step * 2f;
                if (!ok[i] || !ok[j] || !ok[(i + 1) % n]) continue;
                if ((q[j] - q[i]).sqrMagnitude > 0.3f * 0.3f) continue;
                Vector2 ni = nrm[i] * half, nj = nrm[j] * half;
                var poly = new[] { q[i] - ni, q[j] - nj, q[j] + nj, q[i] + ni };
                Vector2 mid = (q[i] + q[j]) * 0.5f;
                bool red = Mathf.FloorToInt(arc / 0.26f) % 2 == 0;
                b.Prism(poly, poly, 0f, h, red ? new Color(0.85f, 0.15f, 0.14f) : new Color(0.95f, 0.95f, 0.95f), false, new Vector3(mid.x, mid.y, h * 0.5f));
            }
        }
        if (b.verts.Count == 0) return;
        if (track.relyef != null) track.relyef.Apply(b, transform.position);   // tepaliklar: devor yer bilan birga ko'tariladi
        var m = SortedMesh.Create("To'siq_3D", transform, b, meshMat, layer);
        m.noCull = true;   // butun trassa bo'ylab cho'zilgan — kamera masofasi bo'yicha yashirilmaydi
        m.SetVisible(false);
        meshes.Add(m);
    }

    // ------------------------------------------------------------------ shina to'siqlari va reklama taxtalari (3D)
    /// <summary>Joy bo'shmi: maydon ichida, yo'l va to'siqdan uzoqda, tribuna va boshqa obyektlar ustida emas.</summary>
    bool NearTunnel(int idx) => tunnelFrom >= 0 && idx >= tunnelFrom - 4 && idx <= tunnelTo + 4;

    bool SpotFree(Vector2 q, float r)
    {
        if (Mathf.Abs(q.x) > 6.2f || Mathf.Abs(q.y) > 3.4f) return false;
        track.Nearest(q, -1, out float d);
        if (d < track.BarrierOuter + 0.02f + r) return false;
        return !Blocks(q, r);
    }

    /// <summary>Eng keskin burilishlarning tashqi tomoniga shina to'siqlari qo'yadi.</summary>
    void BuildTireStacks(int ti, Material meshMat, int layer)
    {
        int n = track.Count;
        if (n < 24) return;
        float maxC = 0f;
        for (int i = 0; i < n; i++) maxC = Mathf.Max(maxC, track.curv[i]);
        float thr = Mathf.Min(1.2f, maxC * 0.85f);   // yumshoq trassada ham eng keskin burilishlar olinadi
        var peaks = new List<int>();
        for (int i = 0; i < n; i++)
        {
            float c = track.curv[i];
            if (c < thr) continue;
            bool max = true;
            for (int k = -6; k <= 6 && max; k++) if (k != 0 && track.curv[((i + k) % n + n) % n] > c) max = false;
            if (max) peaks.Add(i);
        }
        peaks.Sort((a, b) => track.curv[b].CompareTo(track.curv[a]));
        var used = new List<int>();
        const float r = 0.032f;
        foreach (int k in peaks)
        {
            if (used.Count >= 5) break;
            bool near = false;
            foreach (int u in used) { int dd = Mathf.Abs(u - k); if (Mathf.Min(dd, n - dd) < 14) near = true; }
            if (near) continue;
            // tashqi tomon: burilish markazidan uzoqlashuvchi yo'nalish
            Vector2 mid = (track.points[((k - 5) % n + n) % n] + track.points[(k + 5) % n]) * 0.5f;
            Vector2 outDir = track.points[k] - mid;
            var pts = new List<Vector2>();
            for (int j = k - 7; j <= k + 7; j++)
            {
                int jj = ((j % n) + n) % n;
                if (NearTunnel(jj)) continue;
                Vector2 nm = new Vector2(-Mathf.Sin(track.dirs[jj]), Mathf.Cos(track.dirs[jj]));
                if (Vector2.Dot(nm, outDir) < 0f) nm = -nm;
                Vector2 q = track.points[jj] + nm * (track.BarrierOuter + 0.065f);
                if (pts.Count > 0 && (q - pts[pts.Count - 1]).sqrMagnitude < (2.05f * r) * (2.05f * r)) continue;
                if (!SpotFree(q, r)) continue;
                pts.Add(q);
            }
            if (pts.Count < 4) continue;
            used.Add(k);
            Vector2 c0 = Vector2.zero;
            foreach (var q in pts) c0 += q;
            c0 /= pts.Count;
            var local = new List<Vector2>();
            foreach (var q in pts) { local.Add(q - c0); occupied.Add((q, r + 0.01f)); }
            var m = SortedMesh.Create("Shinalar_3D", transform, MeshBuilder.TireStacks(local, ti * 31 + k), meshMat, layer);
            m.transform.position = new Vector3(c0.x, c0.y, -track.H(c0));
            m.SetVisible(false);
            meshes.Add(m);
        }
    }

    /// <summary>To'g'ri qismlar bo'ylab yo'lga qaragan reklama taxtalari.</summary>
    void BuildBoards(int ti, Material meshMat, int layer)
    {
        int n = track.Count;
        if (n < 24) return;
        const float halfLen = 0.28f;
        int placed = 0, last = -1000;
        int start = (ti * 17) % n;
        for (int s = 0; s < n && placed < 4; s += 3)
        {
            int k = (start + s) % n;
            if (s - last < 22 || NearTunnel(k)) continue;
            bool straight = true;
            for (int j = -8; j <= 8 && straight; j++) if (track.curv[((k + j) % n + n) % n] > 0.6f) straight = false;
            if (!straight) continue;
            float a = track.dirs[k];
            Vector2 fx = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), nm = new Vector2(-fx.y, fx.x);
            foreach (int side in (placed + ti) % 2 == 0 ? new[] { 1, -1 } : new[] { -1, 1 })
            {
                Vector2 c = track.points[k] + nm * side * (track.BarrierOuter + 0.06f);
                bool ok = true;
                for (int i = 0; i <= 4 && ok; i++)
                    if (!SpotFree(c + fx * Mathf.Lerp(-halfLen, halfLen, i / 4f), 0.03f)) ok = false;
                if (!ok) continue;
                for (int i = 0; i <= 4; i++) occupied.Add((c + fx * Mathf.Lerp(-halfLen, halfLen, i / 4f), 0.06f));
                var m = SortedMesh.Create("Reklama_3D", transform, MeshBuilder.AdBoard(halfLen, ti * 3 + placed), meshMat, layer);
                m.transform.position = new Vector3(c.x, c.y, -track.H(c));
                m.transform.rotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
                m.SetVisible(false);
                meshes.Add(m);
                placed++;
                last = s;
                break;
            }
        }
    }

    /// <summary>Mashina tunnel ichidami (yo'l nuqtasi indeksi bo'yicha).</summary>
    public bool InTunnel(int idx)
    {
        if (tunnelFrom < 0) return false;
        if (track.reversed && track.Count > 0) idx = (track.Count - idx) % track.Count;   // teskari poygada indekslar aylangan
        return idx >= tunnelFrom - 1 && idx <= tunnelTo + 1;
    }

    /// <summary>Har kadr: 2D/3D ko'rinishni almashtiradi, bayroqlarni hilpiratadi, tunnel tomini shaffof qiladi.</summary>
    public void Tick(bool persp, bool playerInTunnel, float time, float dt)
    {
        foreach (var s in sprites2D) if (s != null) s.enabled = !persp;
        foreach (var f in flags2D)
        {
            float w = Mathf.Sin(time * 7f + f.phase);
            f.t.localRotation = Quaternion.Euler(0f, 0f, f.baseAngle + w * 9f);
            f.t.localScale = new Vector3(0.88f + 0.12f * Mathf.Abs(Mathf.Sin(time * 5.3f + f.phase)), 1f, 1f);
        }
        foreach (var f in flags3D)
            f.t.localRotation = Quaternion.Euler(0f, 0f, f.baseAngle + Mathf.Sin(time * 6f + f.phase) * 14f);
        if (tunnelRoof != null)
        {
            tunnelRoof.enabled = !persp;
            tunnelAlpha = Mathf.MoveTowards(tunnelAlpha, playerInTunnel ? 0.4f : 0.95f, dt * 3f);
            tunnelRoof.color = new Color(1f, 1f, 1f, tunnelAlpha);
        }
    }
}
