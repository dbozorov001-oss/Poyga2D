using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Qo'shimchalar:
///  • tezlik kameralari — har trassada 3 ta: yonidan o'tgandagi tezlik yoziladi, 1–3 yulduz, eng yaxshisi saqlanadi;
///  • fasllar (haqiqiy oy bo'yicha): qishda trassa chetida qor uyumlari va yengil qor, kuzda barglar, bahorda gulbarglar;
///  • tomoshabinlar: tribunadagilar mashina o'tganda sakraydi/qo'l silkitadi, shovqin qiladi; g'alabada — fanfara va konfetti;
///  • dron kamerasi (baland, sekin ergashuvchi) va "sekin harakat" (T): 3.5 s davomida vaqt sekinlashadi, orqa chiroqlardan shleyf.
/// </summary>
public partial class RaceManager
{
    public partial class SaveData
    {
        public string[] speedCams;   // "trassa|kamera|km/soat" — eng yaxshi natijalar
    }

    // ------------------------------------------------------------------ tezlik kameralari
    readonly List<(int idx, Vector2 pos, GameObject go)> speedCams = new List<(int, Vector2, GameObject)>();
    int lastCamIdx = -1;
    float camPopT, camFlashT;
    string camPopText = "";
    int camPopStars;
    bool camPopRecord;

    void BuildSpeedCams()
    {
        foreach (var c in speedCams) if (c.go != null) Destroy(c.go);
        speedCams.Clear();
        lastCamIdx = player != null ? player.idx : -1;
        if (track == null || track.curv == null || track.Count < 30 || mode == Mode.TimeTrial && false) return;
        int n = track.Count;
        foreach (float f in new[] { 0.24f, 0.52f, 0.8f })
        {
            // ±7% oyna ichida eng to'g'ri joy
            int best = (int)(f * n), w = (int)(0.07f * n);
            float bs = 9f;
            for (int k = -w; k <= w; k++)
            {
                int i = ((int)(f * n) + k + n) % n;
                float sc = Mathf.Abs(track.curv[i]) + Mathf.Abs(track.curv[(i + 6) % n]) + Mathf.Abs(track.curv[(i - 6 + n) % n]);
                if (sc < bs) { bs = sc; best = i; }
            }
            float a = track.dirs[best];
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), nrm = new Vector2(-dir.y, dir.x);
            Vector2 p = track.points[best] + nrm * (track.BarrierInner + 0.16f);
            GameObject go = null;
            if (meshMat != null)
            {
                var b = new MeshBuilder();
                b.Box(-0.008f, 0.008f, -0.008f, 0.008f, 0f, 0.3f, new Color(0.35f, 0.36f, 0.4f));                 // ustun
                b.Box(-0.03f, 0.03f, -0.022f, 0.022f, 0.3f, 0.34f, new Color(0.15f, 0.15f, 0.17f));               // kamera korpusi
                b.Box(-0.024f, 0.024f, -0.018f, 0.018f, 0.27f, 0.3f, new Color(1f, 0.8f, 0.1f));                  // sariq belgi
                b.curEmis = 0.95f;
                b.Box(0.03f, 0.034f, -0.007f, 0.007f, 0.313f, 0.327f, new Color(1f, 0.15f, 0.1f));                // qizil chiroq (ob'ektiv)
                b.curEmis = 0f;
                var sm = SortedMesh.Create("Tezlik_kamerasi", null, b, meshMat, spriteLayer);
                go = sm.gameObject;
                go.transform.position = new Vector3(p.x, p.y, -track.H(p));
                go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-nrm.y, -nrm.x) * Mathf.Rad2Deg);   // yo'lga qaraydi
            }
            speedCams.Add((best, p, go));
        }
    }

    float BestCam(int cam)
    {
        if (save.speedCams == null) return 0f;
        foreach (var e in save.speedCams)
        {
            var ps = e.Split('|');
            if (ps.Length == 3 && ps[0] == trackIndex.ToString() && ps[1] == cam.ToString() && float.TryParse(ps[2], out float v)) return v;
        }
        return 0f;
    }

    void SetBestCam(int cam, float kmh)
    {
        var l = new List<string>(save.speedCams ?? new string[0]);
        l.RemoveAll(e => e.StartsWith(trackIndex + "|" + cam + "|"));
        l.Add(trackIndex + "|" + cam + "|" + Mathf.RoundToInt(kmh));
        save.speedCams = l.ToArray();
    }

    /// <summary>Barcha trassalardagi tezlik kameralari yulduzlari (statistika uchun).</summary>
    int SpeedCamStarsTotal(out int count)
    {
        count = save.speedCams != null ? save.speedCams.Length : 0;
        return count;
    }

    void UpdateSpeedCams(float dt)
    {
        camPopT = Mathf.Max(0f, camPopT - dt);
        camFlashT = Mathf.Max(0f, camFlashT - dt * 3f);
        if (player == null || track == null || speedCams.Count == 0) return;
        int cur = player.idx, n = track.Count;
        if (lastCamIdx >= 0)
        {
            for (int c = 0; c < speedCams.Count; c++)
            {
                int ci = speedCams[c].idx;
                int d0 = (ci - lastCamIdx + n) % n, d1 = (cur - lastCamIdx + n) % n;
                if (d1 > 0 && d1 < n / 4 && d0 > 0 && d0 <= d1)   // shu kadrda kamera nuqtasidan o'tdi (oldinga)
                {
                    float kmh = Mathf.Abs(player.speed) * 60f;
                    float k = Mathf.Abs(player.speed) / (CarController.MaxSpeed * player.topMul);
                    camPopStars = k >= 0.92f ? 3 : k >= 0.8f ? 2 : k >= 0.65f ? 1 : 0;
                    float old = BestCam(c);
                    camPopRecord = kmh > old + 0.5f;
                    if (camPopRecord) SetBestCam(c, kmh);
                    int shown = (int)(kmh * (save.mph ? 0.621f : 1f));
                    camPopText = Til.F("TEZLIK KAMERASI {0}:  {1} {2}", c + 1, shown, save.mph ? "mph" : "km/soat");
                    camPopT = 2.4f;
                    camFlashT = 1f;
                    Play(clickClip);
                    if (camPopStars == 3) DailyEvent("speedcam");
                }
            }
        }
        lastCamIdx = cur;
    }

    void DrawSpeedCamPopup()
    {
        if (camFlashT > 0f) Box(new Rect(-10, -10, VW + 20, VH + 20), new Color(1f, 1f, 1f, 0.35f * camFlashT), 0f);   // fotoapparat chaqnashi
        if (camPopT <= 0f) return;
        float a = Mathf.Clamp01(camPopT / 0.4f);
        var r = new Rect(VW / 2 - 230, 150, 460, 70);
        Box(r, new Color(0.05f, 0.06f, 0.09f, 0.88f * a), 18);
        Outline(r, A(Gold, 0.8f * a), 2f, 18);
        Text(new Rect(r.x, r.y + 4, r.width, 32), camPopText, 21, A(Color.white, a), true);
        for (int i = 0; i < 3; i++)
            Icon(new Rect(r.center.x - 48 + i * 34, r.y + 38, 26, 26), starTex, i < camPopStars ? A(Gold, a) : new Color(1f, 1f, 1f, 0.2f * a));
        if (camPopRecord) Text(new Rect(r.xMax - 110, r.y + 38, 100, 26), "Rekord!", 15, A(GreenC, a), true, TextAnchor.MiddleRight, false);
    }

    // ------------------------------------------------------------------ fasllar
    /// <summary>0 bahor, 1 yoz, 2 kuz, 3 qish (kompyuter sanasi bo'yicha).</summary>
    static int Season { get { int m = System.DateTime.Now.Month; return m == 12 || m <= 2 ? 3 : m <= 5 ? 0 : m <= 8 ? 1 : 2; } }
    GameObject snowPiles;
    readonly List<Vector4> seasonBits = new List<Vector4>();

    void BuildSeason()
    {
        if (snowPiles != null) { Destroy(snowPiles); snowPiles = null; }
        seasonBits.Clear();
        if (Season != 3 || track == null || meshMat == null || ThemeOf(trackIndex) == 4) return;
        var b = new MeshBuilder();
        var rnd = new System.Random(trackIndex * 13 + 1);
        int n = track.Count;
        for (int i = 0; i < n; i += 5)
        {
            float a = track.dirs[i];
            Vector2 nrm = new Vector2(-Mathf.Sin(a), Mathf.Cos(a));
            for (int side = -1; side <= 1; side += 2)
            {
                if (rnd.NextDouble() < 0.3) continue;
                Vector2 c = track.points[i] + nrm * side * (track.BarrierInner + 0.07f + (float)rnd.NextDouble() * 0.06f);
                float r = 0.045f + (float)rnd.NextDouble() * 0.05f, hgt = 0.015f + (float)rnd.NextDouble() * 0.025f;
                float h0 = track.H(c);
                var bot = new Vector2[8]; var top = new Vector2[8];
                for (int k = 0; k < 8; k++)
                {
                    float ang = k * Mathf.PI / 4f + (float)rnd.NextDouble() * 0.3f;
                    float rr = r * (0.8f + (float)rnd.NextDouble() * 0.35f);
                    bot[k] = c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rr;
                    top[k] = c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rr * 0.45f;
                }
                b.Prism(bot, top, h0 - 0.005f, h0 + hgt, new Color(0.95f, 0.97f, 1f), false, new Vector3(c.x, c.y, h0));
            }
        }
        var sm = SortedMesh.Create("Qor_uyumlari", null, b, meshMat, spriteLayer);
        snowPiles = sm.gameObject;
    }

    void DrawSeasonFx()
    {
        int s = Season;
        if (s == 1 || state != State.Race && state != State.Countdown && state != State.Paused) return;
        if (weather != null && (weather.kind == ObHavo.Kind.Rain || weather.kind == ObHavo.Kind.Snow)) return;   // haqiqiy yog'in bor
        if (s == 3 && ThemeOf(trackIndex) == 4) return;
        if (Event.current.type != EventType.Repaint) return;
        float dt = state == State.Paused ? 0f : Time.unscaledDeltaTime;
        int target = s == 3 ? 45 : 28;
        while (seasonBits.Count < target) seasonBits.Add(new Vector4(Random.Range(0f, VW), Random.Range(-VH, 0f), Random.Range(0f, 6.28f), Random.Range(0.6f, 1.3f)));
        float t = Time.unscaledTime;
        var old = GUI.matrix;
        for (int i = 0; i < seasonBits.Count; i++)
        {
            var p = seasonBits[i];
            p.y += dt * (s == 3 ? 45f : 70f) * p.w;
            p.x += dt * (Mathf.Sin(t * 1.2f + p.z) * 40f + (s == 2 ? 30f : 10f));
            if (p.y > VH + 20f) { p.y = Random.Range(-60f, -10f); p.x = Random.Range(-100f, VW); }
            seasonBits[i] = p;
            if (s == 3) { Icon(new Rect(p.x, p.y, 5f * p.w, 5f * p.w), circleTex, new Color(1f, 1f, 1f, 0.75f)); continue; }
            Color c = s == 2 ? Color.Lerp(new Color(0.95f, 0.45f, 0.1f), new Color(0.8f, 0.2f, 0.1f), (i % 5) / 4f)      // kuz barglari
                             : Color.Lerp(new Color(1f, 0.75f, 0.85f), new Color(1f, 0.95f, 0.97f), (i % 4) / 3f);   // bahor gulbarglari
            GUI.matrix = old;
            GUIUtility.RotateAroundPivot(Mathf.Sin(t * 2f + p.z) * 160f, new Vector2(p.x, p.y));
            Box(new Rect(p.x - 6f * p.w, p.y - 3f * p.w, 12f * p.w, 6f * p.w), c, 3f * p.w);
        }
        GUI.matrix = old;
    }

    // ------------------------------------------------------------------ tomoshabinlar
    readonly List<SortedMesh> stands = new List<SortedMesh>();
    int standsTrack = -1;
    AudioSource crowdSrc;
    AudioClip crowdClip, fanfareClip;
    float cheerBoost;

    static float[] CrowdLoop()
    {
        int n = SR * 2;
        var d = new float[n];
        var rnd = new System.Random(41);
        float y = 0f, y2 = 0f;
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < n; i++)
            {
                y += 0.12f * ((float)(rnd.NextDouble() * 2 - 1) - y);
                y2 += 0.5f * ((float)(rnd.NextDouble() * 2 - 1) - y2);
                if (pass == 1) d[i] = (y * 1.6f + y2 * 0.25f) * (0.8f + 0.2f * Mathf.Sin(i / (float)SR * 7f)) * 0.3f;
            }
        return d;
    }

    void FindStands()
    {
        stands.Clear();
        standsTrack = trackIndex;
        if (trackIndex < 0 || trackIndex >= props.Length || props[trackIndex] == null) return;
        foreach (var sm in props[trackIndex].GetComponentsInChildren<SortedMesh>(true))
            if (sm.name == "Tribuna_3D") stands.Add(sm);
    }

    void UpdateCrowd(float dt)
    {
        bool racing = state == State.Race || state == State.Countdown || state == State.Result || state == State.Replay;
        if (!racing || player == null) { if (crowdSrc != null && crowdSrc.isPlaying) crowdSrc.Stop(); return; }
        if (standsTrack != trackIndex) FindStands();
        cheerBoost = Mathf.MoveTowards(cheerBoost, Celebrating ? 1f : 0f, dt);
        float near = 99f;
        Vector2 pp = player.transform.position;
        foreach (var s in stands)
        {
            if (s == null) continue;
            float d = Vector2.Distance(pp, s.transform.position);
            near = Mathf.Min(near, d);
            float amp = 0.004f + 0.012f * Mathf.Clamp01(1.4f - d) + 0.014f * cheerBoost;
            if (s.Renderer != null && s.Renderer.enabled) s.WaveCrowd(Time.time, amp);
        }
        if (crowdSrc == null)
        {
            crowdSrc = gameObject.AddComponent<AudioSource>();
            crowdClip = MakeClip("olomon", CrowdLoop());
            fanfareClip = Melody("fanfara", new[] { 523f, 523f, 659f, 784f, 659f, 784f, 1046f }, 150);
            crowdSrc.clip = crowdClip; crowdSrc.loop = true; crowdSrc.playOnAwake = false;
        }
        float vol = save.sound && stands.Count > 0 ? (0.05f + 0.35f * Mathf.Clamp01(1.6f - near) + 0.4f * cheerBoost) : 0f;
        if (vol > 0.01f && !crowdSrc.isPlaying) crowdSrc.Play();
        crowdSrc.volume = Mathf.MoveTowards(crowdSrc.volume, vol, dt * 1.5f);
    }

    /// <summary>FinishRace'dan: g'alabada fanfara va tribunalarda konfetti.</summary>
    void CrowdCelebrate(bool win)
    {
        if (!win) return;
        if (fanfareClip != null && save.sound) sfxSrc.PlayOneShot(fanfareClip, 0.7f);
        if (fx != null) foreach (var s in stands) if (s != null) fx.Confetti((Vector2)s.transform.position, 0.5f, 50);
    }

    // ------------------------------------------------------------------ sekin harakat (T)
    float slowT, slowCd;
    TrailRenderer[] trails;

    float SlowMoScale => slowT > 0f ? 0.35f : 1f;

    void TrySlowMo()
    {
        if (state != State.Race || slowCd > 0f || twoPlayerRace) return;
        slowT = 3.5f;
        slowCd = 15f;
        Play(nitroStartClip);
        EnsureTrails();
    }

    void EnsureTrails()
    {
        var v = VisualOf(player);
        if (v == null) return;
        if (trails == null || trails[0] == null || trails[0].transform.parent != v.Root3D)
        {
            if (trails != null) foreach (var t in trails) if (t != null) Destroy(t.gameObject);
            trails = new TrailRenderer[2];
            var mat = new Material(Shader.Find("Sprites/Default"));
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject("Shleyf");
                go.transform.SetParent(v.Root3D, false);
                go.transform.localPosition = new Vector3(-0.2f, i == 0 ? 0.07f : -0.07f, -0.05f);
                var tr = go.AddComponent<TrailRenderer>();
                tr.sharedMaterial = mat;
                tr.time = 0.7f;
                tr.widthMultiplier = 0.035f;
                tr.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
                tr.minVertexDistance = 0.02f;
                tr.alignment = LineAlignment.View;
                trails[i] = tr;
            }
        }
        foreach (var t in trails) { t.Clear(); t.emitting = true; }
    }

    void UpdateSlowMo(float dt)
    {
        slowCd = Mathf.Max(0f, slowCd - dt);
        if (slowT > 0f)
        {
            slowT -= dt;
            if (trails != null)
            {
                var c = player.nitroOn ? (player.nitroColor.a > 0f ? player.nitroColor : new Color(0.4f, 0.7f, 1f)) : new Color(1f, 0.2f, 0.15f);
                foreach (var t in trails) if (t != null) { t.startColor = new Color(c.r, c.g, c.b, 0.9f); t.endColor = new Color(c.r, c.g, c.b, 0f); }
            }
            if (slowT <= 0f && trails != null) foreach (var t in trails) if (t != null) t.emitting = false;
        }
        if (state != State.Race && slowT > 0f) { slowT = 0f; if (trails != null) foreach (var t in trails) if (t != null) t.emitting = false; }
    }

    void DrawSlowMoHud()
    {
        if (state != State.Race || twoPlayerRace) return;
        if (slowT > 0f)
        {
            Icon(new Rect(-300, -200, VW + 600, VH + 400), glowTex, new Color(0.2f, 0.4f, 1f, 0.12f));
            Text(new Rect(0, 236, VW, 30), "SEKIN HARAKAT", 22, new Color(0.6f, 0.8f, 1f, 0.9f), true);
        }
        // tugma (sensorli ekran va sichqoncha uchun): nitro tugmasi tepasida
        var r = new Rect(VW - Safe - 92, VH - Safe - 330, 76, 44);
        bool ready = slowCd <= 0f;
        if (Button(r, ready ? "T" : Mathf.CeilToInt(slowCd).ToString(), ready, slowT > 0f, 18, 14f)) TrySlowMo();
        Text(new Rect(r.x - 20, r.yMax, r.width + 40, 16), "sekin", 11, Muted, false, TextAnchor.MiddleCenter, false);
    }

    void HandleExtraKeys(Keyboard k)
    {
        if (k.tKey.wasPressedThisFrame) TrySlowMo();
    }

    /// <summary>StartRace'dan.</summary>
    void BeginExtras()
    {
        slowT = 0f; slowCd = 0f;
        if (trails != null) foreach (var t in trails) if (t != null) { t.Clear(); t.emitting = false; }
        BuildSpeedCams();
        BuildSeason();
        standsTrack = -1;
    }

    /// <summary>GoMenu'dan: poyga ob'ektlarini tozalash.</summary>
    void EndExtras()
    {
        foreach (var c in speedCams) if (c.go != null) Destroy(c.go);
        speedCams.Clear();
        if (snowPiles != null) { Destroy(snowPiles); snowPiles = null; }
        slowT = 0f;
    }

    /// <summary>Update3D'dan keyin: kamera va qor uyumlari 3D ko'rinishda yoritiladi.</summary>
    void SyncExtras3D(bool lit, bool persp)
    {
        foreach (var c in speedCams)
        {
            if (c.go == null) continue;
            var sm = c.go.GetComponent<SortedMesh>();
            sm.SetVisible(persp);
            if (persp) sm.ApplyLit(lit);
        }
        if (snowPiles != null)
        {
            var sm = snowPiles.GetComponent<SortedMesh>();
            sm.SetVisible(persp);
            if (persp) sm.ApplyLit(lit);
        }
    }
}
