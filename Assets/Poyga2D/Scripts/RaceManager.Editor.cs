using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// 2-bosqich (2E): trassa muharriri. O'yinchi tayanch nuqtalarni qo'yadi, ular orasidan silliq (Catmull-Rom) yo'l o'tadi.
/// Yo'l rasmi o'rniga kod bilan quriladigan mesh (asfalt, chiziqlar, qizil-oq kerb, start chizig'i) chiziladi,
/// to'siqlar TrackBarrier orqali avtomatik quriladi. Trassa saqlanadi va unda botlar bilan poyga qilish mumkin.
/// </summary>
public partial class RaceManager
{
    public partial class SaveData
    {
        public float[] customXs, customYs;   // tayanch nuqtalar
        public float customWidth = 1.1f;
        public int customTheme;
    }

    struct EditorTheme { public string name; public Color ground; }
    static readonly EditorTheme[] Themes =
    {
        new EditorTheme { name = "O'tloq", ground = new Color(0.25f, 0.55f, 0.25f) },
        new EditorTheme { name = "Qum", ground = new Color(0.77f, 0.67f, 0.44f) },
        new EditorTheme { name = "Qor", ground = new Color(0.86f, 0.9f, 0.95f) },
        new EditorTheme { name = "Shahar", ground = new Color(0.36f, 0.37f, 0.4f) },
    };

    int customIndex = -1;
    int BuiltinTracks => customIndex >= 0 ? customIndex : tracks.Length;
    int ViewTrack => state == State.Editor && customIndex >= 0 ? customIndex : InMenu ? selected : trackIndex;
    TrackData Custom => customIndex >= 0 ? tracks[customIndex] : null;
    readonly List<Vector2> editCtrl = new List<Vector2>();
    MeshFilter customRoadMf;
    Mesh customRoadMesh;
    int dragIdx = -1;
    string editStatus = "";
    bool editValid = true;
    readonly HashSet<int> editBad = new HashSet<int>();

    static readonly Vector2[] DefaultCtrl =
    {
        new Vector2(-4.2f, -2.3f), new Vector2(2.5f, -2.4f), new Vector2(4.6f, -1.4f), new Vector2(4.4f, 1.2f),
        new Vector2(2.2f, 2.2f), new Vector2(-1.0f, 1.0f), new Vector2(-3.8f, 2.2f), new Vector2(-5.0f, 0.2f),
    };

    // ------------------------------------------------------------------ yaratish va saqlash
    /// <summary>Awake'da: "Mening trassam" obyektini yaratib, tracks massivining oxiriga qo'shadi.</summary>
    void CreateCustomTrack()
    {
        if (tracks.Length == 0) return;
        var go = new GameObject("Trassa_Mening");
        go.SetActive(false);
        go.transform.SetParent(tracks[0].transform.parent, false);
        var src = tracks[0].GetComponent<SpriteRenderer>();
        var sr = go.AddComponent<SpriteRenderer>();   // rasm yo'q — faqat material va tartib (to'siq shu materialni oladi)
        if (src != null)
        {
            sr.sharedMaterial = src.sharedMaterial;
            sr.sortingLayerID = src.sortingLayerID;
            sr.sortingOrder = src.sortingOrder;
        }
        var td = go.AddComponent<TrackData>();
        td.trackName = "Mening trassam";
        td.stars = 2;
        td.width = 1.1f;
        td.grass = Themes[0].ground;
        editCtrl.Clear();
        editCtrl.AddRange(DefaultCtrl);
        td.points = BuildCenterline(editCtrl);
        var list = tracks.ToList();
        list.Add(td);
        tracks = list.ToArray();
        customIndex = tracks.Length - 1;
    }

    /// <summary>LoadSave'dan keyin: saqlangan trassani tiklaydi.</summary>
    void ApplyCustomFromSave()
    {
        var td = Custom;
        if (td == null) return;
        editCtrl.Clear();
        if (save.customXs != null && save.customYs != null && save.customXs.Length >= 4 && save.customXs.Length == save.customYs.Length)
            for (int i = 0; i < save.customXs.Length; i++) editCtrl.Add(new Vector2(save.customXs[i], save.customYs[i]));
        else editCtrl.AddRange(DefaultCtrl);
        save.customWidth = Mathf.Clamp(save.customWidth, 0.9f, 1.4f);
        save.customTheme = Mathf.Clamp(save.customTheme, 0, Themes.Length - 1);
        td.width = save.customWidth;
        td.grass = Themes[save.customTheme].ground;
        td.points = BuildCenterline(editCtrl);
        td.Prepare();
        ValidateCustom();
    }

    void SaveCustom()
    {
        save.customXs = editCtrl.Select(p => Mathf.Round(p.x * 1000f) / 1000f).ToArray();
        save.customYs = editCtrl.Select(p => Mathf.Round(p.y * 1000f) / 1000f).ToArray();
        WriteSave();
    }

    // ------------------------------------------------------------------ geometriya
    static List<Vector2> BuildCenterline(List<Vector2> ctrl, float step = 0.08f)
    {
        var dense = new List<Vector2>();
        int n = ctrl.Count;
        for (int i = 0; i < n; i++)
        {
            Vector2 p0 = ctrl[(i - 1 + n) % n], p1 = ctrl[i], p2 = ctrl[(i + 1) % n], p3 = ctrl[(i + 2) % n];
            for (int s = 0; s < 40; s++)
            {
                float t = s / 40f, t2 = t * t, t3 = t2 * t;
                dense.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
            }
        }
        // teng qadam bilan qayta tanlash
        var cum = new float[dense.Count + 1];
        for (int i = 0; i < dense.Count; i++) cum[i + 1] = cum[i] + Vector2.Distance(dense[i], dense[(i + 1) % dense.Count]);
        float total = cum[dense.Count];
        int m = Mathf.Max(24, Mathf.RoundToInt(total / step));
        var res = new List<Vector2>(m);
        int j = 0;
        for (int k = 0; k < m; k++)
        {
            float s = total * k / m;
            while (j < dense.Count - 1 && cum[j + 1] < s) j++;
            float segLen = Mathf.Max(1e-5f, cum[j + 1] - cum[j]);
            res.Add(Vector2.Lerp(dense[j], dense[(j + 1) % dense.Count], (s - cum[j]) / segLen));
        }
        return res;
    }

    /// <summary>Trassa yaroqliligi: burilish radiusi, yo'llar orasidagi masofa, maydon chegarasi.</summary>
    void ValidateCustom()
    {
        var td = Custom;
        editBad.Clear();
        if (td == null) return;
        var P = td.points;
        int n = P.Count;
        float hw = td.HalfWidth;
        string err = null;
        var badSamples = new List<Vector2>();
        for (int i = 0; i < n; i++)
        {
            float rad = td.curv[i] > 1e-4f ? 1f / td.curv[i] : 99f;
            if (rad < 0.26f) { badSamples.Add(P[i]); if (err == null) err = "Juda keskin burilish"; }
            if (Mathf.Abs(P[i].x) > 6.4f - hw - 0.25f || Mathf.Abs(P[i].y) > 3.6f - hw - 0.25f) { badSamples.Add(P[i]); if (err == null) err = "Trassa maydondan chiqib ketdi"; }
        }
        float minGap = td.width + 0.2f;
        int skip = Mathf.CeilToInt(2.5f / td.step);
        for (int i = 0; i < n; i += 2)
        for (int k = i + skip; k < n; k += 2)
        {
            if (n - (k - i) < skip) break;
            if ((P[i] - P[k]).sqrMagnitude < minGap * minGap)
            {
                badSamples.Add(P[i]);
                badSamples.Add(P[k]);
                if (err == null) err = "Yo'llar bir-biriga juda yaqin";
            }
        }
        foreach (var b in badSamples)
        {
            int best = 0;
            float bd = float.MaxValue;
            for (int c = 0; c < editCtrl.Count; c++)
            {
                float d = (editCtrl[c] - b).sqrMagnitude;
                if (d < bd) { bd = d; best = c; }
            }
            editBad.Add(best);
        }
        editValid = err == null && editCtrl.Count >= 4;
        editStatus = err ?? Til.F("Trassa yaroqli  •  uzunligi {0:0} m", td.Length * 10f);
    }

    /// <summary>Tayanch nuqtalar o'zgardi: markaziy chiziq, yo'l mesh, (full bo'lsa) to'siq, bonuslar va tribuna.</summary>
    void RegenerateCustom(bool full)
    {
        var td = Custom;
        if (td == null) return;
        td.width = save.customWidth;
        td.grass = Themes[save.customTheme].ground;
        td.points = BuildCenterline(editCtrl);
        td.Prepare();
        RebuildCustomRoad();
        ValidateCustom();
        if (!full) return;
        if (td.gameObject.activeInHierarchy) TrackBarrier.Ensure(td, true);
        RebuildTrackExtras(customIndex);
        save.best[customIndex] = 0f;
        save.bestLap[customIndex] = 0f;
        if (InMenu) PlaceCars(customIndex);
        ShowTrack(customIndex);
    }

    void RebuildTrackExtras(int t)
    {
        if (pickups != null && t < pickups.Length && pickups[t] != null)
        {
            var first = pickups[t].FirstOrDefault(p => p != null);
            if (first != null) Destroy(first.transform.parent != null ? first.transform.parent.gameObject : first.gameObject);
            pickups[t] = null;
        }
        BuildPickupsFor(t);
        lampTrack = -1;
        if (props != null && t < props.Length && props[t] != null) Destroy(props[t].gameObject);
        if (props != null && t < props.Length && meshMat != null)
        {
            props[t] = TrackProps.Build(tracks[t], t, spriteMat, meshMat, spriteLayer);
            decor[t] = new List<SortedMesh>(props[t].meshes);
        }
    }

    // ------------------------------------------------------------------ yo'l mesh
    void RebuildCustomRoad()
    {
        var td = Custom;
        if (td == null || meshMat == null) return;
        if (customRoadMf == null)
        {
            customRoadMf = MakeRoadObject(td, "custom_road");
            customRoadMesh = customRoadMf.sharedMesh;
        }
        BuildRoadMesh(td, customRoadMesh);
    }

    /// <summary>Trassa nuqtalaridan yo'l mesh: chet yer, asfalt, chiziqlar, qizil-oq kerb, start shashkasi.</summary>
    void BuildRoadMesh(TrackData td, Mesh mesh)
    {
        var P = td.points;
        int n = P.Count;
        float hw = td.HalfWidth;
        var verts = new List<Vector3>();
        var cols = new List<Color>();
        var tris = new List<int>();
        var nrm = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            Vector2 d = P[(i + 1) % n] - P[(i - 1 + n) % n];
            d = d.sqrMagnitude > 1e-8f ? d.normalized : Vector2.right;
            nrm[i] = new Vector2(-d.y, d.x);
        }
        var arc = new float[n + 1];
        for (int i = 0; i < n; i++) arc[i + 1] = arc[i] + Vector2.Distance(P[i], P[(i + 1) % n]);

        void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col)
        {
            int v = verts.Count;
            var cc = MeshBuilder.ToSpace(col);
            cc.a = 1f;   // alfa < 1 — 3D shaderda o'zi yonadigan (emissiv) yuza degani
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            cols.Add(cc); cols.Add(cc); cols.Add(cc); cols.Add(cc);
            tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
            tris.Add(v); tris.Add(v + 2); tris.Add(v + 3);
        }
        // yon tomon (biroz to'qroq yer), asfalt, chiziqlar, kerb
        void Band(float r0, float r1, System.Func<int, Color> col)
        {
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Quad(P[i] + nrm[i] * r0, P[j] + nrm[j] * r0, P[j] + nrm[j] * r1, P[i] + nrm[i] * r1, col(i));
                Quad(P[i] - nrm[i] * r1, P[j] - nrm[j] * r1, P[j] - nrm[j] * r0, P[i] - nrm[i] * r0, col(i));
            }
        }
        Color g = td.grass * 0.86f; g.a = 1f;
        Band(hw + 0.05f, hw + 0.42f, i => g);
        var asph = new Color(0.23f, 0.235f, 0.25f);
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            float shade = 0.97f + 0.03f * Mathf.Sin(arc[i] * 3.1f);
            var c = new Color(asph.r * shade, asph.g * shade, asph.b * shade);
            Quad(P[i] - nrm[i] * hw, P[j] - nrm[j] * hw, P[j] + nrm[j] * hw, P[i] + nrm[i] * hw, c);
        }
        Band(hw - 0.062f, hw - 0.038f, i => new Color(0.92f, 0.92f, 0.9f));
        Band(hw, hw + 0.07f, i => (Mathf.FloorToInt(arc[i] / 0.13f) % 2 == 0) ? new Color(0.86f, 0.16f, 0.16f) : new Color(0.96f, 0.96f, 0.96f));
        // markaziy uzuq chiziq
        for (int i = 0; i < n; i++)
        {
            if (Mathf.FloorToInt(arc[i] / 0.32f * 2f) % 2 != 0) continue;
            int j = (i + 1) % n;
            Quad(P[i] - nrm[i] * 0.014f, P[j] - nrm[j] * 0.014f, P[j] + nrm[j] * 0.014f, P[i] + nrm[i] * 0.014f, new Color(0.95f, 0.95f, 0.92f));
        }
        // start/marra chizig'i (shaxmat)
        Vector2 f0 = (P[1] - P[0]).normalized, n0 = new Vector2(-f0.y, f0.x);
        const float sq = 0.06f;
        int cells = Mathf.CeilToInt(2f * hw / sq);
        for (int r = -1; r < 2; r++)
        for (int c = 0; c < cells; c++)
        {
            float a0 = r * sq - sq * 0.5f, l0 = -hw + c * sq, l1 = Mathf.Min(hw, l0 + sq);
            var col = (r + c) % 2 == 0 ? new Color(0.96f, 0.96f, 0.96f) : new Color(0.06f, 0.06f, 0.07f);
            Vector2 o = P[0];
            Quad(o + f0 * a0 + n0 * l0, o + f0 * (a0 + sq) + n0 * l0, o + f0 * (a0 + sq) + n0 * l1, o + f0 * a0 + n0 * l1, col);
        }
        mesh.Clear();
        mesh.indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        if (td.relyef != null)
            for (int i = 0; i < verts.Count; i++) verts[i] = new Vector3(verts[i].x, verts[i].y, verts[i].z - td.relyef.H(verts[i].x, verts[i].y));
        mesh.SetVertices(verts);
        mesh.SetColors(cols);
        var nn = new Vector3[verts.Count];
        for (int i = 0; i < nn.Length; i++) nn[i] = new Vector3(0f, 0f, -1f);
        mesh.SetNormals(nn);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
    }

    // ------------------------------------------------------------------ muharrir oynasi
    void OpenEditor()
    {
        if (Custom == null) return;
        state = State.Editor;
        dragIdx = -1;
        ShowTrack(customIndex);
        PlaceCars(customIndex);
        if (Custom.gameObject.activeInHierarchy) TrackBarrier.Ensure(Custom);
        ValidateCustom();
    }

    void CloseEditor()
    {
        SaveCustom();
        state = State.Menu;
        ShowTrack(selected);
        PlaceCars(selected);
    }

    void RaceOnCustom()
    {
        if (!editValid) { Toast(Til.T("Avval trassadagi xatoni tuzating"), RedC); return; }
        SaveCustom();
        save.mode = (int)Mode.Race;
        tourActive = false;
        StartRace(customIndex);
    }

    Vector2 VirtualToWorld(Vector2 v)
    {
        var cam = Camera.main;
        if (cam == null) return Vector2.zero;
        var sp = new Vector3(Offset.x + v.x * Scale, Screen.height - (Offset.y + v.y * Scale), -cam.transform.position.z);
        return cam.ScreenToWorldPoint(sp);
    }

    Vector2 WorldToVirtual(Vector2 w)
    {
        var cam = Camera.main;
        return cam == null ? Vector2.zero : ScreenToVirtual(cam.WorldToScreenPoint(new Vector3(w.x, w.y, 0f)));
    }

    static readonly Rect EditorBar = new Rect(Safe, VH - Safe - 66, VW - 2 * Safe, 66);

    void DrawEditor()
    {
        var e = Event.current;
        // tayanch nuqtalar orasidagi chiziqlar va nuqtalar
        for (int i = 0; i < editCtrl.Count; i++)
        {
            Vector2 a = WorldToVirtual(editCtrl[i]), b = WorldToVirtual(editCtrl[(i + 1) % editCtrl.Count]);
            float len = (b - a).magnitude, ang = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
            var old = GUI.matrix;
            GUI.matrix = old * Matrix4x4.TRS(new Vector3(a.x, a.y, 0f), Quaternion.Euler(0f, 0f, ang), Vector3.one);
            Box(new Rect(0f, -1.5f, len, 3f), new Color(1f, 1f, 1f, 0.35f), 1f);
            GUI.matrix = old;
        }
        for (int i = 0; i < editCtrl.Count; i++)
        {
            Vector2 v = WorldToVirtual(editCtrl[i]);
            bool bad = editBad.Contains(i), drag = i == dragIdx;
            float r = drag ? 15f : 12f;
            Icon(new Rect(v.x - r - 2, v.y - r - 2, 2 * r + 4, 2 * r + 4), circleTex, new Color(0f, 0f, 0f, 0.5f));
            Icon(new Rect(v.x - r, v.y - r, 2 * r, 2 * r), circleTex, bad ? RedC : i == 0 ? Gold : Color.white);
            Text(new Rect(v.x - r, v.y - r, 2 * r, 2 * r), i == 0 ? "S" : (i + 1).ToString(), 12, new Color(0.1f, 0.1f, 0.12f), true, TextAnchor.MiddleCenter, false);
        }

        // sarlavha va holat
        if (Button(new Rect(Safe, Safe, 150, 50), "Orqaga", true, false, 20)) { CloseEditor(); return; }
        var title = new Rect(VW / 2 - 260, Safe, 520, 44);
        PanelBox(title, 18, 0.9f);
        Text(title, "TRASSA MUHARRIRI", 24, Gold, true);
        var st = new Rect(VW / 2 - 260, Safe + 52, 520, 32);
        Box(st, new Color(0.05f, 0.06f, 0.09f, 0.85f), 16);
        Text(st, editStatus, 16, editValid ? GreenC : new Color(1f, 0.62f, 0.58f), true);
        Text(new Rect(0, Safe + 88, VW, 22), "Bo'sh joyni bosing — nuqta qo'shish  •  Nuqtani suring — o'zgartirish  •  O'ng tugma — o'chirish", 14, Color.white, false, TextAnchor.MiddleCenter, true);

        // pastki asboblar paneli
        PanelBox(EditorBar, 18, 0.95f);
        float x = EditorBar.x + 14, y = EditorBar.y + 9, h = 48;
        Text(new Rect(x, y, 90, h), "Kenglik", 16, Muted, true, TextAnchor.MiddleLeft, false);
        x += 80;
        if (Button(new Rect(x, y, 44, h), "-", true, false, 22, 12f)) { save.customWidth = Mathf.Max(0.9f, save.customWidth - 0.05f); RegenerateCustom(true); }
        x += 50;
        Text(new Rect(x, y, 56, h), save.customWidth.ToString("0.00"), 17, Gold, true);
        x += 60;
        if (Button(new Rect(x, y, 44, h), "+", true, false, 22, 12f)) { save.customWidth = Mathf.Min(1.4f, save.customWidth + 0.05f); RegenerateCustom(true); }
        x += 64;
        if (Button(new Rect(x, y, 170, h), Til.F("Fon: {0}", Til.T(Themes[save.customTheme].name)), true, false, 16, 12f))
        {
            save.customTheme = (save.customTheme + 1) % Themes.Length;
            RegenerateCustom(true);
        }
        x += 180;
        if (Button(new Rect(x, y, 150, h), "Tozalash", true, false, 17, 12f))
        {
            editCtrl.Clear();
            editCtrl.AddRange(DefaultCtrl);
            RegenerateCustom(true);
        }
        x += 160;
        if (Button(new Rect(x, y, 150, h), "Saqlash", true, false, 17, 12f)) { SaveCustom(); Toast(Til.T("Trassa saqlandi"), GreenC); }
        if (Button(new Rect(EditorBar.xMax - 234, y, 220, h), "POYGA!", editValid, true, 22, 12f)) { RaceOnCustom(); return; }

        // sichqoncha / sensor bilan tahrirlash
        Vector2 mp = e.mousePosition;
        bool overUi = EditorBar.Contains(mp) || mp.y < Safe + 112;
        if (e.type == EventType.MouseDown && !overUi)
        {
            int hit = -1;
            float hd = 22f * 22f;
            for (int i = 0; i < editCtrl.Count; i++)
            {
                float d = (WorldToVirtual(editCtrl[i]) - mp).sqrMagnitude;
                if (d < hd) { hd = d; hit = i; }
            }
            if (e.button == 1)
            {
                if (hit >= 0 && editCtrl.Count > 4) { editCtrl.RemoveAt(hit); RegenerateCustom(true); }
            }
            else if (hit >= 0) dragIdx = hit;
            else
            {
                // yangi nuqta: eng yaqin bo'lak orasiga qo'yiladi
                Vector2 w = VirtualToWorld(mp);
                int bestSeg = 0;
                float bd = float.MaxValue;
                for (int i = 0; i < editCtrl.Count; i++)
                {
                    Vector2 a = editCtrl[i], b = editCtrl[(i + 1) % editCtrl.Count];
                    Vector2 ab = b - a;
                    float t = Mathf.Clamp01(Vector2.Dot(w - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
                    float d = (a + ab * t - w).sqrMagnitude;
                    if (d < bd) { bd = d; bestSeg = i; }
                }
                editCtrl.Insert(bestSeg + 1, ClampToField(w));
                dragIdx = bestSeg + 1;
                RegenerateCustom(false);
            }
            e.Use();
        }
        else if (e.type == EventType.MouseDrag && dragIdx >= 0)
        {
            editCtrl[dragIdx] = ClampToField(VirtualToWorld(mp));
            RegenerateCustom(false);
            e.Use();
        }
        else if (e.type == EventType.MouseUp && dragIdx >= 0)
        {
            dragIdx = -1;
            RegenerateCustom(true);
            e.Use();
        }
    }

    static Vector2 ClampToField(Vector2 w) => new Vector2(Mathf.Clamp(w.x, -6.0f, 6.0f), Mathf.Clamp(w.y, -3.2f, 3.2f));
}
