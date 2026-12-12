using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Kod bilan quriladigan yangi trassalar ("Shahar ko'chalari", "Tog' yo'li"). Rasm fayli o'rniga
/// tayanch nuqtalardan silliq yo'l (mesh), to'siqlar, binolar/daraxtlar va chiroqlar yaratiladi.
/// Ular o'rnatilgan trassalar qatorida (muharrirdagi "Mening trassam"dan oldin) turadi, odatdagidek ochiladi.
/// </summary>
public partial class RaceManager
{
    public partial class SaveData
    {
        public int trackLayout;   // 0 — eski (6 trassa + muharrir), 1 — yangi trassalar qo'shilgan
    }

    struct ProcTrackDef
    {
        public string name;
        public int stars;
        public float width, ai;
        public Color grass;
        public TrackDecor.Kind decor;
        public ObHavo.Kind weather;
        public Vector2[] ctrl;
        public int relief;   // 0 — tekis, 1 — tepaliklar va tramplinlar, 2 — cho'l (qum tepalari)
    }

    // Tayanch nuqtalar oldindan tekshirilgan: burilish radiusi >= 0.3, yo'llar orasida yetarli masofa, maydon ichida.
    static readonly ProcTrackDef[] ProcTracks =
    {
        new ProcTrackDef
        {
            name = "Shahar ko'chalari", stars = 2, width = 1.05f, ai = 0.85f, grass = new Color(0.36f, 0.37f, 0.4f),
            decor = TrackDecor.Kind.City, weather = ObHavo.Kind.Dusk,
            ctrl = new[]
            {
                new Vector2(-4.68f, -2.4f), new Vector2(0f, -2.5f), new Vector2(4.68f, -2.4f), new Vector2(4.95f, -0.6f),
                new Vector2(3.24f, 0.2f), new Vector2(3.06f, 2.2f), new Vector2(0.9f, 2.5f), new Vector2(-0.36f, 0.9f),
                new Vector2(-1.98f, 2.5f), new Vector2(-4.5f, 2.3f), new Vector2(-5.04f, 0f),
            }
        },
        new ProcTrackDef
        {
            name = "Tog' yo'li", stars = 3, width = 0.98f, ai = 0.9f, grass = new Color(0.33f, 0.47f, 0.27f),
            decor = TrackDecor.Kind.Pine, weather = ObHavo.Kind.Day,
            ctrl = new[]
            {
                new Vector2(-4.86f, -2.5f), new Vector2(-1.35f, -2.6f), new Vector2(0.54f, -1.6f), new Vector2(2.16f, -2.6f),
                new Vector2(4.77f, -2.4f), new Vector2(5.04f, -0.4f), new Vector2(3.06f, 0f), new Vector2(4.5f, 1.6f),
                new Vector2(4.14f, 2.5f), new Vector2(1.26f, 2.4f), new Vector2(0.18f, 0.6f), new Vector2(-1.08f, 2.3f),
                new Vector2(-3.78f, 2.5f), new Vector2(-5.04f, 1.1f), new Vector2(-2.88f, 0f), new Vector2(-5.04f, -1.4f),
            }
        },
        new ProcTrackDef
        {
            name = "Tepaliklar", stars = 3, width = 1.05f, ai = 0.88f, grass = new Color(0.36f, 0.58f, 0.28f),
            decor = TrackDecor.Kind.Hills, weather = ObHavo.Kind.Day, relief = 1,
            ctrl = new[]
            {
                new Vector2(-4.7f, -2.5f), new Vector2(-1.0f, -2.55f), new Vector2(2.6f, -2.5f), new Vector2(4.8f, -2.0f),
                new Vector2(5.0f, 0.0f), new Vector2(4.2f, 1.4f), new Vector2(2.6f, 0.6f), new Vector2(1.2f, 0.4f),
                new Vector2(0.6f, 1.8f), new Vector2(-1.4f, 2.55f), new Vector2(-4.5f, 2.35f), new Vector2(-5.1f, 0.0f),
            }
        },
        new ProcTrackDef
        {
            name = "Cho'l", stars = 3, width = 1.0f, ai = 0.88f, grass = new Color(0.86f, 0.7f, 0.45f),
            decor = TrackDecor.Kind.Desert, weather = ObHavo.Kind.Day, relief = 2,
            ctrl = new[]
            {
                new Vector2(-4.9f, -2.45f), new Vector2(-2.0f, -2.6f), new Vector2(0.6f, -1.8f), new Vector2(3.0f, -2.55f),
                new Vector2(4.95f, -1.6f), new Vector2(4.85f, 0.7f), new Vector2(3.4f, 1.5f), new Vector2(2.2f, 2.55f),
                new Vector2(0.6f, 2.0f), new Vector2(-0.6f, 1.0f), new Vector2(-2.2f, 2.45f), new Vector2(-4.6f, 2.3f),
                new Vector2(-5.1f, 0.0f),
            }
        },
    };

    /// <summary>
    /// Relyef: yo'l bo'ylab tepaliklar (yo'ldan biroz chetroqda — yo'l ularning yonbag'ridan o'tadi)
    /// va uzun to'g'ri qismlarda tramplinlar. Start atrofi tekis qoladi.
    /// </summary>
    static Relyef MakeRelyef(ProcTrackDef def, TrackData td)
    {
        if (def.relief == 0) return null;
        var r = new Relyef();
        int n = td.Count;
        var rnd = new System.Random(77 + def.relief);
        Vector2 Nrm(int i) => new Vector2(-Mathf.Sin(td.dirs[i]), Mathf.Cos(td.dirs[i]));
        // tepaliklar
        float[] at = def.relief == 1 ? new[] { 0.22f, 0.4f, 0.58f, 0.76f, 0.9f } : new[] { 0.3f, 0.55f, 0.8f };
        for (int k = 0; k < at.Length; k++)
        {
            int i = Mathf.RoundToInt(at[k] * n) % n;
            float side = (k % 2 == 0 ? 1f : -1f) * (0.4f + 0.5f * (float)rnd.NextDouble());
            float hgt = def.relief == 1 ? 0.32f + 0.22f * (float)rnd.NextDouble() : 0.22f + 0.12f * (float)rnd.NextDouble();
            r.AddHill(td.points[i] + Nrm(i) * side, hgt, 1.25f + 0.5f * (float)rnd.NextDouble());
        }
        if (def.relief == 2) r.SetDunes(0.06f, 0.95f, 5);
        // tramplinlar: eng uzun to'g'ri qismlarning oxirida (start va bir-biriga yaqin bo'lmasin)
        int win = Mathf.Max(10, Mathf.RoundToInt(1.3f / Mathf.Max(0.01f, td.step)));
        var score = new float[n];
        for (int i = 0; i < n; i++)
        {
            float m = 0f;
            for (int k = 0; k < win; k++) m = Mathf.Max(m, Mathf.Abs(td.curv[(i - k + n) % n]));
            score[i] = m;
        }
        int want = def.relief == 1 ? 2 : 1;
        var picked = new List<int>();
        for (int a = 0; a < want; a++)
        {
            int best = -1;
            for (int i = 0; i < n; i++)
            {
                if (i < n * 0.15f || i > n * 0.93f) continue;   // start-marra atrofida emas
                bool far = true;
                foreach (int q in picked) { int gap = Mathf.Abs(q - i); gap = Mathf.Min(gap, n - gap); if (gap < n / 4) far = false; }
                if (!far || score[i] > 0.35f) continue;
                if (best < 0 || score[i] < score[best]) best = i;
            }
            if (best < 0) break;
            picked.Add(best);
            int lipI = (best - win / 4 + n) % n;
            var dir = new Vector2(Mathf.Cos(td.dirs[lipI]), Mathf.Sin(td.dirs[lipI]));
            r.AddRamp(td.points[lipI], dir, 0.85f, 0.15f, td.HalfWidth + 0.3f);
        }
        return r;
    }

    int procFirst = -1;
    readonly List<MeshRenderer> roadRenderers = new List<MeshRenderer>();
    List<SortedMesh>[] procDecor2D;
    int proc2DSortedFor = -1;   // tepadan ko'rinish uchun saralangan trassa (ortografik kamerada bir marta yetarli)

    bool IsProc(int t) => procFirst >= 0 && t >= procFirst && t < procFirst + ProcTracks.Length;

    /// <summary>Awake'da (muharrir trassasidan oldin): yangi trassalarni tracks massiviga qo'shadi.</summary>
    void CreateProcTracks()
    {
        if (tracks.Length == 0) return;
        procFirst = tracks.Length;
        var list = tracks.ToList();
        var src = tracks[0].GetComponent<SpriteRenderer>();
        foreach (var def in ProcTracks)
        {
            var go = new GameObject("Trassa_" + (list.Count + 1) + "_" + def.name.Replace("'", ""));
            go.SetActive(false);   // OnEnable (to'siq) nuqtalar tayyor bo'lgandan keyin ishlasin
            go.transform.SetParent(tracks[0].transform.parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            if (src != null)
            {
                sr.sharedMaterial = src.sharedMaterial;
                sr.sortingLayerID = src.sortingLayerID;
                sr.sortingOrder = src.sortingOrder;
            }
            var td = go.AddComponent<TrackData>();
            td.trackName = def.name;
            td.stars = def.stars;
            td.width = def.width;
            td.aiSkill = def.ai;
            td.grass = def.grass;
            td.points = BuildCenterline(new List<Vector2>(def.ctrl));
            td.Prepare();
            td.relyef = MakeRelyef(def, td);
            list.Add(td);
        }
        tracks = list.ToArray();
    }

    /// <summary>Eski saqlanma: muharrir trassasi 6-o'rinda edi — natijalarini yangi joyiga (oxiriga) ko'chiradi.</summary>
    void MigrateTrackLayout()
    {
        if (save.trackLayout >= 2 || procFirst < 0) return;
        // 0 — muharrir trassasi 6-o'rinda (yangi trassalarsiz); 1 — 2 ta yangi trassadan keyin; endi — 4 tasidan keyin
        int oldCustom = save.trackLayout == 0 ? procFirst : procFirst + 2, newCustom = procFirst + ProcTracks.Length;
        float[] MoveF(float[] a)
        {
            if (a == null || a.Length != oldCustom + 1) return a;
            var b = new float[newCustom + 1];
            System.Array.Copy(a, b, oldCustom);
            b[newCustom] = a[oldCustom];
            return b;
        }
        save.best = MoveF(save.best);
        save.bestLap = MoveF(save.bestLap);
        if (save.trackRaced != null && save.trackRaced.Length == oldCustom + 1)
        {
            var b = new int[newCustom + 1];
            System.Array.Copy(save.trackRaced, b, oldCustom);
            b[newCustom] = save.trackRaced[oldCustom];
            save.trackRaced = b;
        }
        // vaqt sinovi "arvoh"i ham muharrir trassasi bilan birga ko'chadi (yangi trassalarga eski arvoh tushmasin)
        try
        {
            string from = GhostPath(oldCustom), to = GhostPath(newCustom);
            if (System.IO.File.Exists(from) && !System.IO.File.Exists(to)) System.IO.File.Move(from, to);
            for (int k = oldCustom; k < newCustom; k++) if (System.IO.File.Exists(GhostPath(k))) System.IO.File.Delete(GhostPath(k));
        }
        catch (System.Exception e) { Debug.LogWarning("Arvoh faylini ko'chirib bo'lmadi: " + e.Message); }
        save.trackLayout = 2;
    }

    /// <summary>Yangi trassalarning yo'l mesh'lari (InitModels'dan keyin — material tayyor bo'lganda).</summary>
    void BuildProcRoads()
    {
        if (procFirst < 0 || meshMat == null) return;
        for (int k = 0; k < ProcTracks.Length; k++)
        {
            var td = tracks[procFirst + k];
            var mf = MakeRoadObject(td, "proc_road_" + k);
            BuildRoadMesh(td, mf.sharedMesh);
            if (td.relyef != null)
            {
                // relyefli yer (tepaliklar, qum) — yo'l ostida, butun maydon bo'ylab
                var gf = MakeRoadObject(td, "proc_ground_" + k);
                gf.gameObject.name = "Yer (relyef)";
                Object.Destroy(gf.sharedMesh);
                var pts = td.points;
                float hw = td.HalfWidth;
                gf.sharedMesh = td.relyef.BuildGround(new Vector2(-7.2f, -4.4f), new Vector2(7.2f, 4.4f), 0.12f, td.grass, 0.006f, (x, y) =>
                {
                    float best = float.MaxValue;
                    for (int q = 0; q < pts.Count; q++) { float dx = pts[q].x - x, dy = pts[q].y - y; float d2 = dx * dx + dy * dy; if (d2 < best) best = d2; }
                    float d = Mathf.Sqrt(best);
                    return 0.06f * (1f - Mathf.SmoothStep(0f, 1f, (d - (hw + 0.04f)) / 0.22f));
                });
                if (td.relyef.HasRamps)
                {
                    var rf = MakeRoadObject(td, "proc_ramps_" + k);
                    rf.gameObject.name = "Tramplinlar";
                    Object.Destroy(rf.sharedMesh);
                    rf.sharedMesh = td.relyef.BuildRamps(new Color(0.62f, 0.45f, 0.28f));
                }
            }
        }
    }

    MeshFilter MakeRoadObject(TrackData td, string meshName)
    {
        var go = new GameObject("Yo'l (mesh)");
        go.transform.SetParent(td.transform, false);
        var mf = go.AddComponent<MeshFilter>();
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = meshMat;
        mr.sortingLayerID = spriteLayer;
        mr.sortingOrder = 0;
        var mesh = new Mesh { name = meshName };
        mesh.MarkDynamic();
        mf.sharedMesh = mesh;
        roadRenderers.Add(mr);
        return mf;
    }

    /// <summary>Yangi trassa atrofi: shaharda binolar va chiroqlar, tog'da qarag'aylar va toshlar.</summary>
    void AddProcDecor(int t, int sortingLayer)
    {
        if (!IsProc(t) || decor == null || props == null) return;
        if (procDecor2D == null) procDecor2D = new List<SortedMesh>[tracks.Length];
        var def = ProcTracks[t - procFirst];
        var tr = tracks[t];
        tr.Prepare();
        var tp = props[t];
        var parent = new GameObject("3D_bezak").transform;
        parent.SetParent(tr.transform, false);
        var list2D = procDecor2D[t] = new List<SortedMesh>();
        var rnd = new System.Random(4242 + t * 17);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        var placed = new List<(Vector2 p, float r)>();

        bool Clear(Vector2 p, float r)
        {
            if (Mathf.Abs(p.x) > 6.15f - r || Mathf.Abs(p.y) > 3.45f - r) return false;
            tr.Nearest(p, -1, out float d);
            if (d < tr.BarrierOuter + r + 0.06f) return false;
            if (tp != null && tp.Blocks(p, r)) return false;
            foreach (var o in placed) if ((o.p - p).sqrMagnitude < (o.r + r + 0.03f) * (o.r + r + 0.03f)) return false;
            return true;
        }
        void Add(SortedMesh sm, Vector2 p, float rot)
        {
            sm.transform.position = new Vector3(p.x, p.y, -tr.H(p));
            sm.transform.rotation = Quaternion.Euler(0f, 0f, rot);
            sm.SetVisible(false);
            decor[t].Add(sm);
            list2D.Add(sm);
        }

        if (def.decor == TrackDecor.Kind.City)
        {
            // binolar: kattaroqlari avval, so'ng kichikroqlari bo'sh joylarga
            for (int a = 0; a < 900 && placed.Count < 34; a++)
            {
                float hx = R(0.16f, 0.36f), hy = R(0.16f, 0.32f);
                var p = new Vector2(R(-6f, 6f), R(-3.3f, 3.3f));
                float r = Mathf.Sqrt(hx * hx + hy * hy);
                if (!Clear(p, r)) continue;
                placed.Add((p, r));
                int seed = t * 1000 + a;
                var b = MeshBuilder.Building(hx, hy, R(0.22f, 0.85f), rnd.Next(0, 8), seed);
                Add(SortedMesh.Create("Bino", parent, b, meshMat, sortingLayer), p, 0f);
            }
            // ko'cha chiroqlari yo'l bo'ylab (kechasi yonadi)
            int n = tr.Count, lamps = 0;
            for (int i = 0; i < n && lamps < 14; i += 26)
            {
                float a = tr.dirs[i];
                var nrm = new Vector2(-Mathf.Sin(a), Mathf.Cos(a)) * ((lamps % 2 == 0) ? 1f : -1f);
                var p = tr.points[i] + nrm * (tr.BarrierOuter + 0.07f);
                tr.Nearest(p, -1, out float d);
                if (d < tr.BarrierOuter + 0.03f || Mathf.Abs(p.x) > 6.2f || Mathf.Abs(p.y) > 3.5f) continue;
                if (tp != null) tp.lampPositions.Add(p);
                Add(SortedMesh.Create("Chiroq_3D", parent, MeshBuilder.Lamp(), meshMat, sortingLayer), p, 0f);
                placed.Add((p, 0.05f));
                lamps++;
            }
            // binolar orasida kichik daraxtlar
            for (int a = 0; a < 400 && placed.Count < 60; a++)
            {
                float r = R(0.08f, 0.13f);
                var p = new Vector2(R(-6f, 6f), R(-3.3f, 3.3f));
                if (!Clear(p, r)) continue;
                placed.Add((p, r));
                Add(SortedMesh.Create("Daraxt", parent, MeshBuilder.Tree(r, t * 1000 + 500 + a), meshMat, sortingLayer), p, R(0f, 360f));
            }
        }
        else if (def.decor == TrackDecor.Kind.Desert)
        {
            // cho'l: kaktuslar va qumrang toshlar
            for (int a = 0; a < 1200 && placed.Count < 70; a++)
            {
                float r = R(0.07f, 0.15f);
                var p = new Vector2(R(-6f, 6f), R(-3.3f, 3.3f));
                if (!Clear(p, r)) continue;
                placed.Add((p, r));
                bool rock = rnd.NextDouble() < 0.45;
                var b = rock ? MeshBuilder.DesertRock(r, t * 1000 + a) : MeshBuilder.Cactus(r, t * 1000 + a);
                Add(SortedMesh.Create(rock ? "Tosh" : "Kaktus", parent, b, meshMat, sortingLayer), p, R(0f, 360f));
            }
        }
        else if (def.decor == TrackDecor.Kind.Hills)
        {
            // tepaliklar: bargli daraxtlar to'dalari va bir oz qarag'ay
            for (int a = 0; a < 1400 && placed.Count < 85; a++)
            {
                float r = R(0.1f, 0.2f);
                var p = new Vector2(R(-6f, 6f), R(-3.3f, 3.3f));
                if (!Clear(p, r)) continue;
                placed.Add((p, r));
                bool pine = rnd.NextDouble() < 0.3;
                var b = pine ? MeshBuilder.Pine(r, t * 1000 + a) : MeshBuilder.Tree(r, t * 1000 + a);
                Add(SortedMesh.Create(pine ? "Qaragay" : "Daraxt", parent, b, meshMat, sortingLayer), p, R(0f, 360f));
            }
        }
        else
        {
            // tog': qarag'ay o'rmoni va qoyatoshlar
            for (int a = 0; a < 1400 && placed.Count < 95; a++)
            {
                float r = R(0.09f, 0.19f);
                var p = new Vector2(R(-6f, 6f), R(-3.3f, 3.3f));
                if (!Clear(p, r)) continue;
                placed.Add((p, r));
                bool rock = rnd.NextDouble() < 0.16;
                var b = rock ? MeshBuilder.Rock(r * 0.9f, t * 1000 + a) : MeshBuilder.Pine(r, t * 1000 + a);
                Add(SortedMesh.Create(rock ? "Tosh" : "Qaragay", parent, b, meshMat, sortingLayer), p, R(0f, 360f));
            }
        }
    }

    /// <summary>Tepadan ko'rinishda (2D) yangi trassalarning daraxt/binolarini ham ko'rsatadi (ularning rasmi yo'q).</summary>
    void UpdateProcDecor2D(int ti, bool persp, Vector3 camPos)
    {
        if (procDecor2D == null) return;
        if (persp || ti < 0 || ti >= procDecor2D.Length || procDecor2D[ti] == null) { proc2DSortedFor = -1; return; }
        bool sort = proc2DSortedFor != ti;
        foreach (var sm in procDecor2D[ti])
        {
            sm.SetVisible(true);
            sm.ApplyLit(false);
            if (!sort) continue;
            sm.SetOrder(14);
            sm.Sort(camPos);   // tepadan qaraganda tartib kameraga bog'liq emas — bir marta saralash kifoya
        }
        proc2DSortedFor = ti;
    }
}
