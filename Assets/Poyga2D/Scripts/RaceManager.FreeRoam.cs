using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Erkin haydash: raqiblarsiz, aylanasiz, vaqt cheklovisiz. Trassa bo'ylab 12 ta yashirin tanga (har biri +20)
/// va 4 ta mini-vazifa: tezlik, drift, sakrash, hamma tangalar.
/// Mashina sinovi — shu rejimning o'zi, faqat hali sotib olinmagan mashinada, 60 soniya va tangasiz;
/// vaqt tugagach garajga qaytadi.
/// </summary>
public partial class RaceManager
{
    public partial class SaveData
    {
        public int roamCoins, roamTasks;   // jami terilgan tangalar va bajarilgan vazifalar (statistika)
    }

    bool freeRoam, testDrive;
    int roamPrevMode;
    float roamDriftT, roamMsgT;
    int roamGot;
    bool roamJumped;
    readonly bool[] roamTask = new bool[4];
    const float TestDriveTime = 60f;
    const int RoamCoinCount = 12, RoamCoinValue = 20, RoamKmh = 230;

    class RoamCoin { public Vector2 pos; public GameObject go; public SpriteRenderer sr; public SortedMesh mesh; public bool taken; public float spin; }
    readonly List<RoamCoin> roamCoins = new List<RoamCoin>();
    static Sprite roamCoinSprite;

    static readonly string[] RoamTaskNames = { "{0} km/soat tezlikka chiqing", "10 soniya drift qiling", "Tramplindan sakrang", "Hamma tangalarni tering" };

    /// <summary>Erkin haydash yoki mashina sinovini boshlash.</summary>
    void StartFreeRoam(int ti, bool test)
    {
        if (!freeRoam) roamPrevMode = save.mode;
        freeRoam = true;
        testDrive = test;
        weeklyActive = false;
        bossActive = false;
        tourActive = false;
        save.mode = (int)Mode.Race;
        StartRace(ti);
    }

    void StartTestDrive()
    {
        if (Owned(save.car)) return;
        Play(clickClip);
        // sinov uchun eng mos trassa: tepaliklar bo'lsa — o'sha (sakrash ham bor), aks holda tanlangan trassa
        int ti = Mathf.Clamp(selected, 0, tracks.Length - 1);
        StartFreeRoam(ti, true);
    }

    /// <summary>GoMenu'dan: rejimni tiklash. Sinovdan chiqqan bo'lsa — true (garajga qaytish).</summary>
    bool EndFreeRoam()
    {
        bool wasTest = freeRoam && testDrive;
        if (freeRoam) save.mode = roamPrevMode;
        freeRoam = testDrive = false;
        ClearRoamCoins();
        return wasTest;
    }

    void ClearRoamCoins()
    {
        foreach (var c in roamCoins) if (c.go != null) Destroy(c.go);
        roamCoins.Clear();
    }

    /// <summary>StartRace'dan: tangalarni joylash (erkin haydashda).</summary>
    void BeginRoam()
    {
        ClearRoamCoins();
        roamGot = 0;
        roamDriftT = roamMsgT = 0f;
        roamJumped = false;
        for (int i = 0; i < roamTask.Length; i++) roamTask[i] = false;
        if (!freeRoam || testDrive || track == null || track.Count < 20) return;
        int n = track.Count;
        var rnd = new System.Random(trackIndex * 7919 + System.DateTime.Now.DayOfYear);
        for (int k = 0; k < RoamCoinCount; k++)
        {
            int i = (int)((k + 0.25f + 0.5f * (float)rnd.NextDouble()) / RoamCoinCount * n) % n;
            float a = track.dirs[i];
            Vector2 nrm = new Vector2(-Mathf.Sin(a), Mathf.Cos(a));
            float lat = ((float)rnd.NextDouble() * 2f - 1f) * 0.75f * track.HalfWidth;
            roamCoins.Add(MakeRoamCoin(track.points[i] + nrm * lat));
        }
    }

    RoamCoin MakeRoamCoin(Vector2 p)
    {
        var go = new GameObject("Tanga");
        go.transform.position = new Vector3(p.x, p.y, -track.H(p));
        var c = new RoamCoin { pos = p, go = go };
        c.sr = go.AddComponent<SpriteRenderer>();
        c.sr.sprite = RoamCoinSprite();
        c.sr.sharedMaterial = spriteMat;
        c.sr.sortingLayerID = spriteLayer;
        c.sr.sortingOrder = 6;
        if (meshMat != null)
        {
            // 3D: tik turgan oltin tanga (sakkiz qirrali prizma), o'rtasida bo'rtma
            var b = new MeshBuilder();
            Color gold = new Color(1f, 0.8f, 0.2f), rim = new Color(0.85f, 0.6f, 0.1f);
            b.curEmis = 0.35f;
            const int seg = 10;
            float R = 0.06f, w = 0.012f;
            for (int s = 0; s < seg; s++)
            {
                float a0 = s * Mathf.PI * 2f / seg, a1 = (s + 1) * Mathf.PI * 2f / seg;
                Vector2 q0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * R, q1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * R;
                float h0 = 0.08f + q0.y, h1 = 0.08f + q1.y;
                // old va orqa yuzlar (x — oldinga, y — chapga, h — yuqoriga): tanga y o'qi bo'yicha tik turadi
                var cen = new Vector3(0f, 0f, 0.08f);
                b.Face(new[] { new Vector3(0f, w, 0.08f), new Vector3(q0.x, w, h0), new Vector3(q1.x, w, h1) }, gold, false, cen);
                b.Face(new[] { new Vector3(0f, -w, 0.08f), new Vector3(q1.x, -w, h1), new Vector3(q0.x, -w, h0) }, gold, false, cen);
                b.Face(new[] { new Vector3(q0.x, -w, h0), new Vector3(q1.x, -w, h1), new Vector3(q1.x, w, h1), new Vector3(q0.x, w, h0) }, rim, false, cen);
            }
            b.Box(-0.022f, 0.022f, -w - 0.004f, w + 0.004f, 0.058f, 0.102f, new Color(1f, 0.9f, 0.45f));
            b.curEmis = 0f;
            c.mesh = SortedMesh.Create("Tanga_3D", go.transform, b, meshMat, spriteLayer);
        }
        return c;
    }

    static Sprite RoamCoinSprite()
    {
        if (roamCoinSprite != null) return roamCoinSprite;
        const int S = 64;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
        for (int x = 0; x < S; x++)
        {
            float u = (x + 0.5f) / S - 0.5f, v = (y + 0.5f) / S - 0.5f, d = Mathf.Sqrt(u * u + v * v);
            float a = Mathf.Clamp01((0.48f - d) * S);
            Color c = d > 0.4f ? new Color(0.8f, 0.55f, 0.08f) : new Color(1f, 0.82f, 0.22f);
            if (d < 0.26f && Mathf.Abs(u) < 0.06f) c = new Color(1f, 0.95f, 0.6f);          // markazdagi chiziq
            c = Color.Lerp(c, Color.white, Mathf.Clamp01(0.3f - (u + v + 0.5f) * 0.4f));     // yaltiroq
            c.a = a;
            px[y * S + x] = c;
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        roamCoinSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 300f);
        return roamCoinSprite;
    }

    /// <summary>UpdateRace'dan (erkin haydashda): tangalar, vazifalar, sinov taymeri.</summary>
    void UpdateRoam(float dt)
    {
        if (!freeRoam || player == null) return;
        roamMsgT = Mathf.Max(0f, roamMsgT - dt);
        if (testDrive)
        {
            if (raceTime >= TestDriveTime) { Message(Til.T("Sinov tugadi"), Gold); GoMenu(); }
            return;
        }
        Vector2 pp = player.transform.position;
        foreach (var c in roamCoins)
        {
            if (c.taken) continue;
            if ((c.pos - pp).sqrMagnitude > 0.2f * 0.2f) continue;
            c.taken = true;
            if (c.go != null) c.go.SetActive(false);
            roamGot++;
            save.roamCoins++;
            AddCoins(RoamCoinValue);
            Play(pickupClip);
            if (fx != null) fx.Sparks(c.pos, Vector2.up, 0.6f);
            Toast(Til.F("+{0} tanga  ({1}/{2})", RoamCoinValue, roamGot, roamCoins.Count), Gold);
        }
        int kmh = (int)(Mathf.Abs(player.speed) * 60f);
        if (player.slip > 0.38f && Mathf.Abs(player.speed) > 2f && player.onTrack) roamDriftT += dt;
        var v = VisualOf(player);
        if (v != null && v.Airborne) roamJumped = true;
        if (kmh >= RoamKmh) RoamDone(0);
        if (roamDriftT >= 10f) RoamDone(1);
        if (roamJumped) RoamDone(2);
        if (roamCoins.Count > 0 && roamGot >= roamCoins.Count) RoamDone(3);
    }

    void RoamDone(int t)
    {
        if (roamTask[t]) return;
        roamTask[t] = true;
        save.roamTasks++;
        int reward = t == 3 ? 150 : 50;
        AddCoins(reward);
        GainXp(15);
        Play(winClip);
        Toast(Til.F("Vazifa bajarildi: +{0} tanga", reward), GreenC);
    }

    void SyncRoam3D(bool lit, bool persp)
    {
        float t = Time.time;
        foreach (var c in roamCoins)
        {
            if (c.taken || c.go == null) continue;
            c.sr.enabled = !persp;
            float pulse = 1f + 0.1f * Mathf.Sin(t * 4f + c.pos.x * 3f);
            c.sr.transform.localScale = new Vector3(pulse, pulse, 1f);
            if (c.mesh == null) continue;
            c.mesh.SetVisible(persp);
            c.mesh.transform.localRotation = Quaternion.Euler(0f, 0f, t * 140f + c.pos.y * 50f);
            c.mesh.transform.localPosition = new Vector3(0f, 0f, -0.02f - 0.02f * Mathf.Sin(t * 3f + c.pos.x));
            if (persp) c.mesh.ApplyLit(lit);
        }
    }

    void DrawRoamHud()
    {
        if (testDrive)
        {
            float left = Mathf.Max(0f, TestDriveTime - raceTime);
            var r = new Rect(VW / 2 - 170, Safe, 340, 74);
            PanelBox(r, 16, 0.9f);
            Outline(r, A(Gold, 0.8f), 2f, 16);
            Text(new Rect(r.x, r.y + 6, r.width, 22), Til.F("SINOV: {0}", Models[save.car].name), 15, Gold, true);
            Text(new Rect(r.x, r.y + 28, r.width, 40), Mathf.CeilToInt(left) + " s", 30, left < 10f ? RedC : Color.white, true);
            return;
        }
        var p = new Rect(Safe, Safe, 330, 64 + roamTask.Length * 30);
        PanelBox(p, 16, 0.88f);
        Text(new Rect(p.x + 16, p.y + 8, 200, 24), "ERKIN HAYDASH", 17, Gold, true, TextAnchor.MiddleLeft, false);
        DrawCoin(new Rect(p.xMax - 112, p.y + 10, 22, 22));
        Text(new Rect(p.xMax - 86, p.y + 8, 72, 26), $"{roamGot}/{roamCoins.Count}", 18, Color.white, true, TextAnchor.MiddleRight, false);
        for (int i = 0; i < roamTask.Length; i++)
        {
            var row = new Rect(p.x + 14, p.y + 44 + i * 30, p.width - 28, 26);
            bool d = roamTask[i];
            Box(new Rect(row.x, row.center.y - 9, 18, 18), d ? GreenC : new Color(1f, 1f, 1f, 0.15f), 5);
            if (d) Text(new Rect(row.x, row.center.y - 9, 18, 18), "✓", 14, new Color(0.05f, 0.15f, 0.07f), true, TextAnchor.MiddleCenter, false);
            string txt = i == 0 ? Til.F(RoamTaskNames[0], RoamKmh) : Til.T(RoamTaskNames[i]);
            if (i == 1 && !d) txt += $"  ({roamDriftT:0}/10)";
            Text(new Rect(row.x + 28, row.y, row.width - 28, row.height), txt, 14, d ? GreenC : Color.white, d, TextAnchor.MiddleLeft, false);
        }
        var tRect = new Rect(VW / 2 - 110, Safe, 220, 60);
        StatPanel(tRect, "VAQT", Fmt(raceTime > 0 ? raceTime : 0.0001f), Color.white);
    }
}
