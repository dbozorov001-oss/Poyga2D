using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Missiyalar — oddiy poygadan farqli, o'z maqsadi bor topshiriqlar.
///  1) "Tezkor pochta": shahar ko'chalarida 3 ta posilkani olib, manzilga yetkazish. Vaqt cheklangan,
///     manzilda sekinlash kerak, devorga urilsa posilka shikastlanadi (0% — missiya barbod).
///  2) "Qochoqni ushla": qochoq mashina oldinda ketadi; unga yetib olib, yonida 2.5 soniya yurish kerak.
///     Qochoq 4 aylanani tugatsa — u qochib ketdi.
/// Har missiya 1–3 yulduz bilan baholanadi; birinchi bajarilishda katta mukofot.
/// </summary>
public partial class RaceManager
{
    public partial class SaveData
    {
        public int[] missionStars;   // har missiya bo'yicha eng yaxshi yulduzlar
    }

    struct MissionDef { public string title, desc, trackKey; public string[] goals; public int firstReward; public Color color; public RaceVariant variant; public bool timeTrial; }
    static readonly MissionDef[] Missions =
    {
        new MissionDef {
            title = "Tezkor pochta", trackKey = "Shahar ko'chalari", firstReward = 300, color = new Color(1f, 0.62f, 0.2f),
            desc = "Shahar bo'ylab 3 ta posilkani vaqtida yetkazing",
            goals = new[] { "Sariq belgidan posilkani oling", "Yashil manzilda sekinlab topshiring", "Devorlarga urilmang — posilka sinadi" } },
        new MissionDef {
            title = "Qochoqni ushla", trackKey = "Tog' yo'li", firstReward = 400, color = new Color(0.45f, 0.65f, 1f),
            desc = "Qochoq mashinaga yetib oling va to'xtating",
            goals = new[] { "Qochoq 2.5 soniya oldin jo'naydi", "Unga yaqin yurib ushlash shkalasini to'ldiring", "U 4 aylanani tugatmasin" } },
        // quyidagi ikkitasi avval "Poyga turi"da edi — endi missiya sifatida, o'z rejim mantig'i bilan ishlaydi
        new MissionDef {
            title = "Politsiyadan qoch", trackKey = "Shahar halqasi", firstReward = 350, color = new Color(1f, 0.35f, 0.3f), variant = RaceVariant.Police,
            desc = "Politsiya ortingizdan quvadi — qo'lga tushmang",
            goals = new[] { "3 aylanani qo'lga tushmay tugating", "Ta'qib shkalasi to'lsa — qo'lga tushasiz", "Qalqon va nitro qochishga yordam beradi" } },
        new MissionDef {
            title = "Chiqib ketish", trackKey = "Cho'l", firstReward = 350, color = new Color(0.7f, 0.5f, 1f), variant = RaceVariant.Eliminator,
            desc = "Har aylanada oxirgi mashina poygadan chiqadi",
            goals = new[] { "Aylana oxirida oxirgi bo'lib qolmang", "Raqiblar birin-ketin chiqib ketadi", "Marraga birinchi bo'lib keling" } },
        new MissionDef {
            title = "Vaqt sinovi", trackKey = "Tepaliklar", firstReward = 300, color = new Color(0.35f, 0.75f, 1f), timeTrial = true,
            desc = "Raqiblarsiz — faqat siz, soat va arvohingiz",
            goals = new[] { "3 aylanani iloji boricha tez bosib o'ting", "Arvoh — eng yaxshi poygangiz takrori", "Maqsad vaqtiga yetsangiz — 3 yulduz" } },
    };

    float missionPar;   // vaqt sinovi missiyasi: maqsad vaqti (3 yulduz)

    /// <summary>Missiya oddiy poyga rejimi asosida o'tadimi (politsiya, chiqib ketish).</summary>
    bool missionRace;
    bool IsRaceMission(int id) => Missions[id].variant != RaceVariant.Classic || Missions[id].timeTrial;

    bool missionActive;
    int missionId, missionPrevMode;
    float missionTime, missionEndT;
    bool missionOk;
    string missionReason = "";
    int missionStarsNow, missionCoinsNow;
    bool missionFirst;

    // --- pochta
    const float PostTimeLimit = 100f;
    static readonly float[] PostPick = { 0.14f, 0.62f, 0.22f };
    static readonly float[] PostDrop = { 0.46f, 0.96f, 0.72f };
    int postStage;            // 0..5: juft — olish, toq — topshirish; 6 — tugadi
    float postHealth, postDmgBase, postSlowHint;
    GameObject postMarker;
    SpriteRenderer postRing;
    SortedMesh postMesh;
    static Sprite ringSprite;

    // --- quvish
    CarController runner;
    float catchMeter;
    const float RunnerHeadStart = 2.5f, CatchNeed = 2f;
    const int RunnerLaps = 4;

    int MissionStars(int i) => save.missionStars != null && i < save.missionStars.Length ? save.missionStars[i] : 0;

    int MissionTrack(int id)
    {
        string k = Missions[id].trackKey;
        for (int i = 0; i < tracks.Length; i++) if (tracks[i] != null && tracks[i].trackName == k) return i;
        return 0;
    }

    void StartMission(int id)
    {
        if (!missionActive && !missionRace) missionPrevMode = save.mode;
        missionId = Mathf.Clamp(id, 0, Missions.Length - 1);
        missionRace = IsRaceMission(missionId);
        missionActive = !missionRace;
        freeRoam = testDrive = false;
        bossActive = false;
        weeklyActive = false;
        tourActive = false;
        save.mode = (int)(Missions[missionId].timeTrial ? Mode.TimeTrial : Mode.Race);
        Play(clickClip);
        StartRace(MissionTrack(missionId));
    }

    /// <summary>GoMenu'dan. Missiyadan chiqilgan bo'lsa — true.</summary>
    bool EndMissionMode()
    {
        bool was = missionActive || missionRace;
        if (was) save.mode = missionPrevMode;
        missionActive = missionRace = false;
        ClearMissionWorld();
        return was;
    }

    void ClearMissionWorld()
    {
        if (postMarker != null) Destroy(postMarker);
        postMarker = null; postRing = null; postMesh = null;
        runner = null;
    }

    /// <summary>StartRace'dan (racers aniqlangandan keyin).</summary>
    void BeginMission()
    {
        ClearMissionWorld();
        if (!missionActive) return;
        missionTime = 0f;
        missionEndT = 0f;
        missionOk = false;
        missionReason = "";
        if (missionId == 0)
        {
            foreach (var c in cars) c.gameObject.SetActive(c.isPlayer);
            racers = cars.Where(c => c.gameObject.activeSelf).ToArray();
            postStage = 0;
            postHealth = 100f;
            postSlowHint = 0f;
            BuildPostMarker();
            Message(Til.T("Sariq belgiga boring — posilkani oling"), Gold, 3f);
        }
        else
        {
            int bi = System.Array.FindIndex(cars, c => !c.isPlayer);
            runner = bi >= 0 ? cars[bi] : null;
            foreach (var c in cars) c.gameObject.SetActive(c.isPlayer || c == runner);
            racers = cars.Where(c => c.gameObject.activeSelf).ToArray();
            catchMeter = 0f;
            if (runner != null)
            {
                // qochoq o'yinchi mashinasiga nisbatan sozlanadi: biroz sekinroq, shuning uchun yetib olsa bo'ladi
                runner.carName = "Qochoq";
                runner.skill = 0.96f;
                runner.topMul = player.topMul * 0.9f;
                runner.accelMul = player.accelMul * 0.95f;
                runner.turnMul = player.turnMul;
                runner.cornerMargin = 0.78f;   // burilishlarda ehtiyotkor — o'yinchi shu yerda yetib oladi
                runner.useNitro = false;
                runner.persona = -1;
            }
            Message(Til.T("Qochoq jo'nadi! Uni ushlang"), new Color(0.45f, 0.65f, 1f), 3f);
        }
    }

    int ModelOf(CarController c)
    {
        int i = System.Array.IndexOf(cars, c);
        if (c.isPlayer) return save.car;
        return botLooks != null && i >= 0 && i < botLooks.Length ? Mathf.Clamp(botLooks[i], 0, Models.Length - 1) : 0;
    }

    /// <summary>Mashina boshqaruvini ushlab turish: quvishda o'yinchi biroz kutadi.</summary>
    bool MissionHold(CarController c)
    {
        if (!missionActive || !c.isPlayer || state != State.Race) return false;
        if (missionId == 1) return raceTime < RunnerHeadStart;
        // avtopilot (faqat muharrirdagi sinov uchun) manzil oldida o'zi sekinlaydi
        return autoPilot && postStage % 2 == 1 && postStage < 6 && Mathf.Abs(c.speed) * 60f > 55f
               && (PostTarget - (Vector2)c.transform.position).magnitude < 0.9f && NearOnTrack(PostDrop[postStage / 2]);
    }

    Vector2 TrackPt(float frac)
    {
        int n = track.Count;
        return track.points[Mathf.Clamp((int)(frac * n), 0, n - 1) % n];
    }

    /// <summary>O'yinchi trassa bo'yicha ham shu nuqta yonidami (devor ortidagi qo'shni yo'ldan emas).</summary>
    bool NearOnTrack(float frac)
    {
        int n = track.Count, ti = Mathf.Clamp((int)(frac * n), 0, n - 1);
        int d = Mathf.Abs(player.idx - ti) % n;
        return Mathf.Min(d, n - d) <= Mathf.Max(6, n / 25);
    }

    Vector2 PostTarget { get { int st = Mathf.Clamp(postStage, 0, 5); return st % 2 == 0 ? TrackPt(PostPick[st / 2]) : TrackPt(PostDrop[st / 2]); } }

    void BuildPostMarker()
    {
        postMarker = new GameObject("Missiya_belgi");
        postRing = postMarker.AddComponent<SpriteRenderer>();
        postRing.sprite = RingSprite();
        postRing.sharedMaterial = spriteMat;
        postRing.sortingLayerID = spriteLayer;
        postRing.sortingOrder = 5;
        if (meshMat != null)
        {
            var b = new MeshBuilder();
            b.curEmis = 0.9f;
            // ingichka nur-ustun, tepasida aylanuvchi posilka qutisi
            b.Box(-0.006f, 0.006f, -0.006f, 0.006f, 0f, 0.42f, Color.white, true);
            b.Box(-0.032f, 0.032f, -0.032f, 0.032f, 0.44f, 0.5f, new Color(0.82f, 0.6f, 0.35f));
            b.Box(-0.0335f, 0.0335f, -0.007f, 0.007f, 0.4395f, 0.5005f, new Color(0.95f, 0.85f, 0.55f));
            // yerda yupqa yorug' halqa (24 bo'lak)
            for (int s = 0; s < 32; s++)
            {
                float a = s * Mathf.PI * 2f / 32f;
                float cx = Mathf.Cos(a) * 0.42f, cy = Mathf.Sin(a) * 0.42f;
                b.Box(cx - 0.022f, cx + 0.022f, cy - 0.022f, cy + 0.022f, 0.002f, 0.008f, Color.white, true);
            }
            b.curEmis = 0f;
            postMesh = SortedMesh.Create("Missiya_belgi_3D", postMarker.transform, b, meshMat, spriteLayer);
        }
        PlacePostMarker();
    }

    void PlacePostMarker()
    {
        if (postMarker == null) return;
        if (postStage >= 6) { postMarker.SetActive(false); return; }
        var p = PostTarget;
        postMarker.transform.position = new Vector3(p.x, p.y, -track.H(p));
        Color col = postStage % 2 == 0 ? Gold : GreenC;
        postRing.color = A(col, 0.85f);
        if (postMesh != null) postMesh.Tint(col);
    }

    static Sprite RingSprite()
    {
        if (ringSprite != null) return ringSprite;
        const int S = 128;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
        for (int x = 0; x < S; x++)
        {
            float u = (x + 0.5f) / S - 0.5f, v = (y + 0.5f) / S - 0.5f, d = Mathf.Sqrt(u * u + v * v);
            float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.42f) * S / 5f);
            float fill = d < 0.4f ? 0.18f : 0f;
            float a = Mathf.Max(ring, fill);
            px[y * S + x] = new Color(1f, 1f, 1f, a);
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        ringSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), S / 1f);   // diametri ~1 birlik (yo'l kengligi)
        return ringSprite;
    }

    /// <summary>UpdateRace'dan: missiya mantig'i.</summary>
    void UpdateMission(float dt)
    {
        if (!missionActive || player == null || state != State.Race) return;
        missionTime += dt;
        if (missionId == 0) UpdatePost(dt);
        else UpdateChase(dt);
    }

    void UpdatePost(float dt)
    {
        postSlowHint = Mathf.Max(0f, postSlowHint - dt);
        Vector2 pp = player.transform.position;
        float dist = (PostTarget - pp).magnitude;
        bool carrying = postStage % 2 == 1;
        if (carrying)
        {
            float d = player.damage - postDmgBase;
            if (d > 0f) { postHealth -= d * 260f; postDmgBase = player.damage; if (d > 0.004f) Message(Til.F("Posilka: {0}%", Mathf.Max(0, Mathf.RoundToInt(postHealth))), RedC, 0.8f); }
            if (postHealth <= 0f) { postHealth = 0f; EndMission(false, "Posilka sinib qoldi!"); return; }
        }
        if (missionTime >= PostTimeLimit) { EndMission(false, "Vaqt tugadi!"); return; }
        if (postStage >= 6 || dist > 0.48f || !NearOnTrack(postStage % 2 == 0 ? PostPick[postStage / 2] : PostDrop[postStage / 2])) return;
        float kmh = Mathf.Abs(player.speed) * 60f;
        if (!carrying)
        {
            postStage++;
            postDmgBase = player.damage;
            Play(pickupClip);
            Toast(Til.F("Posilka olindi ({0}/3) — yashil manzilga!", postStage / 2 + 1), Gold);
            PlacePostMarker();
        }
        else if (kmh > 75f)
        {
            if (postSlowHint <= 0f) { Message(Til.T("Sekinlang! Topshirish uchun 75 km/soatdan past"), RedC, 1.2f); postSlowHint = 1.4f; }
        }
        else
        {
            postStage++;
            Play(winClip);
            int left = 3 - postStage / 2;
            Toast(left > 0 ? Til.F("Yetkazildi! Yana {0} ta", left) : Til.T("Hamma posilkalar yetkazildi!"), GreenC);
            if (postStage >= 6) { PlacePostMarker(); EndMission(true, ""); return; }
            postHealth = Mathf.Min(100f, postHealth + 10f);   // yangi posilka — biroz yangi quti
            PlacePostMarker();
        }
    }

    void UpdateChase(float dt)
    {
        if (runner == null) { EndMission(false, "Qochoq topilmadi"); return; }
        float dist = ((Vector2)runner.transform.position - (Vector2)player.transform.position).magnitude;
        // uzoqlashib ketsa — qochoq biroz bo'shashadi, yaqin kelsa — jon-jahdi bilan qochadi
        float want = player.topMul * (dist > 3f ? 0.7f : dist > 1.5f ? 0.8f : dist < 0.8f ? 0.86f : 0.87f);
        runner.topMul = Mathf.MoveTowards(runner.topMul, want, dt * 0.15f);
        if (raceTime >= RunnerHeadStart)
        {
            if (dist < 0.45f) catchMeter += dt / CatchNeed;
            else catchMeter = Mathf.Max(0f, catchMeter - dt * 0.05f);
        }
        if (catchMeter >= 1f) { catchMeter = 1f; EndMission(true, ""); return; }
        if (runner.total >= RunnerLaps * track.Length) EndMission(false, "Qochoq qochib ketdi!");
    }

    void EndMission(bool ok, string reason)
    {
        missionOk = ok;
        missionReason = reason;
        missionEndT = missionTime;
        int stars = 0;
        if (ok)
        {
            if (missionId == 0) { float left = PostTimeLimit - missionTime; stars = left >= 30f ? 3 : left >= 12f ? 2 : 1; }
            else stars = missionTime <= 25f ? 3 : missionTime <= 40f ? 2 : 1;
        }
        int prev = MissionStars(missionId);
        missionFirst = ok && prev == 0;
        int coins = ok ? (missionFirst ? Missions[missionId].firstReward : 40 * stars) + 30 * Mathf.Max(0, stars - prev) : 15;
        if (stars > prev)
        {
            save.missionStars = Grow(save.missionStars, Missions.Length, 0);
            save.missionStars[missionId] = stars;
        }
        missionStarsNow = stars;
        missionCoinsNow = coins;
        save.races++;
        AddCoins(coins);
        GainXp(ok ? 40 + 10 * stars : 10);
        WriteSave();
        var r = new RaceResult { win = ok, place = ok ? 1 : 2, time = missionTime, coins = coins };
        result = r;
        state = State.Result;
        Play(ok ? winClip : loseClip);
        CrowdCelebrate(ok);
        if (ok) StartCelebration(r);
    }

    /// <summary>FinishRace'dan: politsiya / chiqib ketish missiyasi natijasi — yulduzlar va mukofot.</summary>
    int MissionRaceFinished(RaceResult r)
    {
        if (!missionRace) return 0;
        int stars = 0;
        if (Missions[missionId].timeTrial)
        {
            missionPar = TimeTrialPar();
            if (player.finished) stars = r.time <= missionPar ? 3 : r.time <= missionPar * 1.1f ? 2 : 1;
        }
        else if (missionId == 2) { if (!r.busted && player.finished) stars = r.heatMax < 0.4f ? 3 : r.heatMax < 0.75f ? 2 : 1; }
        else if (player.finished) stars = r.place == 1 ? 3 : r.place == 2 ? 2 : 1;
        int prev = MissionStars(missionId);
        missionFirst = stars > 0 && prev == 0;
        int coins = stars > 0 ? (missionFirst ? Missions[missionId].firstReward : 40 * stars) + 30 * Mathf.Max(0, stars - prev) : 0;
        if (stars > prev)
        {
            save.missionStars = Grow(save.missionStars, Missions.Length, 0);
            save.missionStars[missionId] = stars;
        }
        missionStarsNow = stars;
        missionCoinsNow = coins;
        missionOk = stars > 0;
        GainXp(stars > 0 ? 40 + 10 * stars : 10);
        return coins;
    }

    /// <summary>Vaqt sinovi maqsadi: trassa uzunligi va mashinaning eng yuqori tezligidan (nitro va yaxshi chiziq bilan erishiladigan sur'at).</summary>
    float TimeTrialPar() => Laps * track.Length / (CarController.MaxSpeed * Mathf.Max(0.5f, player.topMul) * ParSpeed);
    const float ParSpeed = 1.0f;   // sinovda: avtopilot ~24.3 s, maqsad ~23.2 s (Tepaliklar)

    /// <summary>Politsiya / chiqib ketish missiyasi natija oynasi ustida: missiya nomi va yulduzlar.</summary>
    void DrawMissionRaceBanner()
    {
        if (!missionRace || Celebrating) return;
        var md = Missions[missionId];
        var b = new Rect(VW / 2 - 280, VH - 64, 560, 56);   // pastda — natija oynasini to'smaydi
        PanelBox(b, 16, 0.95f);
        Outline(b, A(md.color, 0.9f), 2f, 16);
        Text(new Rect(b.x + 18, b.y + (missionFirst || md.timeTrial ? 4 : 0), 330, missionFirst || md.timeTrial ? 28 : b.height), Til.F("MISSIYA: {0}", Til.T(md.title)), 16, md.color, true, TextAnchor.MiddleLeft, false);
        if (md.timeTrial) Text(new Rect(b.x + 18, b.y + 30, 330, 22), Til.F("3 yulduz uchun maqsad: {0}", Fmt(missionPar)), 12, missionFirst ? GreenC : Muted, true, TextAnchor.MiddleLeft, false);
        else if (missionFirst) Text(new Rect(b.x + 18, b.y + 30, 330, 22), "Birinchi marta bajarildi — katta mukofot!", 12, GreenC, true, TextAnchor.MiddleLeft, false);
        for (int i = 0; i < 3; i++)
            Icon(new Rect(b.xMax - 140 + i * 40, b.y + 10, 36, 36), starTex, i < missionStarsNow ? Gold : new Color(1f, 1f, 1f, 0.15f));
    }

    // ------------------------------------------------------------------ HUD
    void DrawMissionHud()
    {
        var md = Missions[missionId];
        var p = new Rect(Safe, Safe, 340, 112);
        PanelBox(p, 16, 0.9f);
        Box(new Rect(p.x, p.y, 6, p.height), md.color, 3);
        Text(new Rect(p.x + 18, p.y + 8, 300, 24), Til.T(md.title).ToUpper(), 17, md.color, true, TextAnchor.MiddleLeft, false);
        if (missionId == 0)
        {
            int n = Mathf.Min(postStage / 2 + (postStage % 2 == 1 ? 1 : 0), 3);
            string task = postStage >= 6 ? Til.T("Tayyor!") : postStage % 2 == 0 ? Til.T("Posilkani oling (sariq)") : Til.T("Manzilga yetkazing (yashil)");
            Text(new Rect(p.x + 18, p.y + 34, 300, 22), task, 15, Color.white, true, TextAnchor.MiddleLeft, false);
            Text(new Rect(p.x + 18, p.y + 58, 160, 20), Til.F("Posilkalar: {0}/3", postStage / 2), 14, Muted, false, TextAnchor.MiddleLeft, false);
            // posilka holati
            Text(new Rect(p.x + 18, p.y + 80, 90, 22), "Posilka", 14, Muted, false, TextAnchor.MiddleLeft, false);
            var bar = new Rect(p.x + 100, p.y + 86, 160, 10);
            Box(bar, new Color(1f, 1f, 1f, 0.12f), 5);
            bool carrying = postStage % 2 == 1;
            float k = carrying ? postHealth / 100f : 0f;
            Color hc = k > 0.6f ? GreenC : k > 0.3f ? Gold : RedC;
            if (carrying) Box(new Rect(bar.x, bar.y, Mathf.Max(10f, bar.width * k), bar.height), hc, 5);
            Text(new Rect(bar.xMax + 8, p.y + 78, 60, 26), carrying ? Mathf.RoundToInt(postHealth) + "%" : "—", 14, carrying ? hc : Muted, true, TextAnchor.MiddleLeft, false);
            // vaqt
            float left = Mathf.Max(0f, PostTimeLimit - missionTime);
            var tr = new Rect(VW / 2 - 110, Safe, 220, 66);
            StatPanel(tr, "QOLDI", Fmt(left > 0 ? left : 0.0001f), left < 15f ? RedC : Color.white);
            // manzilgacha masofa
            float d = (PostTarget - (Vector2)player.transform.position).magnitude;
            if (postStage < 6)
                Text(new Rect(VW / 2 - 150, Safe + 70, 300, 24), Til.F("Manzilgacha: {0} m", Mathf.RoundToInt(d * 40f)), 16, postStage % 2 == 0 ? Gold : GreenC, true, TextAnchor.MiddleCenter, true);
            DrawMissionPointer(PostTarget, postStage % 2 == 0 ? Gold : GreenC);
        }
        else
        {
            bool wait = raceTime < RunnerHeadStart;
            string task = wait ? Til.F("Qochoq ketdi... {0}", Mathf.CeilToInt(RunnerHeadStart - raceTime)) : Til.T("Qochoqqa yaqinlashing!");
            Text(new Rect(p.x + 18, p.y + 34, 310, 22), task, 15, Color.white, true, TextAnchor.MiddleLeft, false);
            int lap = runner != null ? Mathf.Clamp(Mathf.FloorToInt(runner.total / track.Length) + 1, 1, RunnerLaps) : 1;
            Text(new Rect(p.x + 18, p.y + 58, 300, 20), Til.F("Qochoq aylanasi: {0}/{1}", lap, RunnerLaps), 14, Muted, false, TextAnchor.MiddleLeft, false);
            Text(new Rect(p.x + 18, p.y + 80, 90, 22), "Ushlash", 14, Muted, false, TextAnchor.MiddleLeft, false);
            var bar = new Rect(p.x + 100, p.y + 86, 160, 10);
            Box(bar, new Color(1f, 1f, 1f, 0.12f), 5);
            if (catchMeter > 0.01f) Box(new Rect(bar.x, bar.y, Mathf.Max(10f, bar.width * catchMeter), bar.height), md.color, 5);
            Text(new Rect(bar.xMax + 8, p.y + 78, 60, 26), Mathf.RoundToInt(catchMeter * 100f) + "%", 14, md.color, true, TextAnchor.MiddleLeft, false);
            StatPanel(new Rect(VW / 2 - 110, Safe, 220, 66), "VAQT", Fmt(raceTime > 0 ? raceTime : 0.0001f), Color.white);
            if (runner != null)
            {
                float d = ((Vector2)runner.transform.position - (Vector2)player.transform.position).magnitude;
                Text(new Rect(VW / 2 - 150, Safe + 70, 300, 24), Til.F("Qochoqgacha: {0} m", Mathf.RoundToInt(d * 40f)), 16, d < 0.45f ? GreenC : md.color, true, TextAnchor.MiddleCenter, true);
                DrawMissionPointer(runner.transform.position, md.color);
            }
        }
    }

    /// <summary>Maqsad ustida yoki ekran chetida yo'nalish ko'rsatkichi (3D kamerada).</summary>
    void DrawMissionPointer(Vector2 world, Color col)
    {
        var cam = Camera.main;
        if (cam == null || cam.orthographic) return;
        Vector3 wp = new Vector3(world.x, world.y, -(track.H(world) + 0.25f));
        Vector3 sp = cam.WorldToScreenPoint(wp);
        Vector2 vp = ScreenToVirtual(sp);
        bool behind = sp.z <= 0f;
        float bob = Mathf.Sin(Time.unscaledTime * 5f) * 4f;
        if (!behind && vp.x > 40 && vp.x < VW - 40 && vp.y > 60 && vp.y < VH - 120)
        {
            // maqsad ko'rinib turibdi: ustida pastga qaragan strelka
            float y = Mathf.Max(vp.y - 34f, 96f) + bob;
            var tr = new Rect(vp.x - 13, y, 26, 22);
            Icon(new Rect(tr.x - 8, tr.y - 8, tr.width + 16, tr.height + 16), glowTex, A(col, 0.5f));
            Icon(tr, triDownTex, col);
            return;
        }
        // ko'rinmayapti: ekran chetida, maqsad tomonga qaragan strelka
        if (behind) vp = new Vector2(VW - vp.x, VH - vp.y);
        var safe = new Rect(80, 120, VW - 160, VH - 300);
        Vector2 c = safe.center;
        Vector2 dir = vp - c;
        if (behind && dir.y < 0f) dir.y = -dir.y;          // orqada bo'lsa — pastga ishora (ortga buriling)
        if (dir.sqrMagnitude < 1f) dir = Vector2.down;
        float sx = Mathf.Abs(dir.x) > 0.01f ? (safe.width / 2f) / Mathf.Abs(dir.x) : float.MaxValue;
        float sy = Mathf.Abs(dir.y) > 0.01f ? (safe.height / 2f) / Mathf.Abs(dir.y) : float.MaxValue;
        Vector2 e = c + dir * Mathf.Min(sx, sy);
        var m = GUI.matrix;
        // triDownTex pastga qaraydi (0, 1); uni dir tomonga burish
        GUIUtility.RotateAroundPivot(Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f, e);
        Icon(new Rect(e.x - 24, e.y - 24, 48, 48), glowTex, A(col, 0.45f));
        Icon(new Rect(e.x - 15, e.y - 11, 30, 24), triDownTex, col);
        GUI.matrix = m;
    }

    /// <summary>Minimapda maqsad nuqtasi.</summary>
    bool MissionMapTarget(out Vector2 p, out Color col)
    {
        p = Vector2.zero; col = Gold;
        if (!missionActive || track == null) return false;
        if (missionId == 0) { if (postStage >= 6) return false; p = PostTarget; col = postStage % 2 == 0 ? Gold : GreenC; return true; }
        return false;   // qochoq — minimapda oddiy raqib nuqtasi bilan ko'rinadi
    }

    void SyncMission3D(bool lit, bool persp)
    {
        if (postMarker == null || !postMarker.activeSelf) return;
        float t = Time.time;
        postRing.enabled = !persp;
        float pulse = 1f + 0.12f * Mathf.Sin(t * 5f);
        postRing.transform.localScale = new Vector3(pulse, pulse, 1f);
        if (postMesh == null) return;
        postMesh.SetVisible(persp);
        postMesh.transform.localRotation = Quaternion.Euler(0f, 0f, t * 60f);
        if (persp) postMesh.ApplyLit(lit);
    }

    // ------------------------------------------------------------------ natija
    void DrawResultMission()
    {
        Overlay(0.7f);
        var md = Missions[missionId];
        var p = new Rect(VW / 2 - 330, 70, 660, 560);
        PanelBox(p, 26);
        Outline(p, A(missionOk ? Gold : RedC, 0.85f), 3f, 26);
        Text(new Rect(p.x, p.y + 22, p.width, 30), Til.F("MISSIYA: {0}", Til.T(md.title)), 20, md.color, true);
        Text(new Rect(p.x, p.y + 56, p.width, 70), missionOk ? "MISSIYA BAJARILDI!" : "MISSIYA BARBOD", 46, missionOk ? Gold : RedC, true);
        if (!missionOk) Text(new Rect(p.x, p.y + 128, p.width, 30), missionReason, 22, Color.white, true);
        // yulduzlar
        for (int i = 0; i < 3; i++)
        {
            var sr = new Rect(p.center.x - 105 + i * 75, p.y + 168 + (i == 1 ? -10 : 0), 60, 60);
            bool on = i < missionStarsNow;
            if (on) Icon(new Rect(sr.x - 14, sr.y - 14, sr.width + 28, sr.height + 28), glowTex, A(Gold, 0.45f));
            Icon(sr, starTex, on ? Gold : new Color(1f, 1f, 1f, 0.15f));
        }
        Text(new Rect(p.x, p.y + 238, p.width, 28), Til.F("Vaqt: {0}", Fmt(missionEndT > 0 ? missionEndT : 0.0001f)), 20, Color.white, true);
        Text(new Rect(p.x, p.y + 266, p.width, 24), missionId == 0 ? Til.T("3 yulduz: 30 soniya va undan ko'p vaqt qolsa") : Til.T("3 yulduz: 25 soniyadan tez ushlash"), 14, Muted, false, TextAnchor.MiddleCenter, false);
        var cr = new Rect(p.center.x - 130, p.y + 300, 260, 50);
        Box(cr, A(Gold, 0.15f), 14);
        DrawCoin(new Rect(cr.x + 40, cr.center.y - 12, 24, 24));
        Text(new Rect(cr.x + 70, cr.y, cr.width - 90, cr.height), "+" + missionCoinsNow, 26, Gold, true);
        if (missionFirst) Text(new Rect(p.x, cr.yMax + 4, p.width, 24), "Birinchi marta bajarildi — katta mukofot!", 15, GreenC, true);
        float by = p.yMax - 186;
        if (Button(new Rect(p.x + 60, by, p.width - 120, 56), missionOk ? "Qayta o'ynash" : "Qayta urinish", true, true, 24)) { StartRace(trackIndex); return; }
        if (Button(new Rect(p.x + 60, by + 66, (p.width - 130) / 2f, 50), "Missiyalar", true, false, 20)) { GoMenu(); menuPage = MenuPage.Missions; return; }
        if (Button(new Rect(p.center.x + 5, by + 66, (p.width - 130) / 2f, 50), "Bosh menyu", true, false, 20)) { GoMenu(); menuPage = MenuPage.Home; }
    }

    // ------------------------------------------------------------------ missiyalar sahifasi
    void DrawMissionsPage()
    {
        PageHeader("MISSIYALAR", MenuPage.Home);
        int n = Missions.Length;
        float gap = 16, cw = (VW - 2 * Safe - (n - 1) * gap) / n, ch = 520;
        float x0 = Safe, y0 = 104;
        for (int i = 0; i < n; i++)
        {
            var md = Missions[i];
            var r = new Rect(x0 + i * (cw + gap), y0, cw, ch);
            PanelBox(r, 20, 0.92f);
            Box(new Rect(r.x, r.y, r.width, 8), md.color, 4);
            // belgi
            var ic = new Rect(r.x + 18, r.y + 26, 56, 56);
            Icon(new Rect(ic.x - 8, ic.y - 8, ic.width + 16, ic.height + 16), glowTex, A(md.color, 0.35f));
            Icon(ic, circleTex, A(md.color, 0.25f));
            Icon(new Rect(ic.x + 12, ic.y + 12, 32, 32), i == 0 ? flagTex : i == 2 ? starTex : md.timeTrial ? clockTex : wheelTex, md.color);
            Text(new Rect(r.x + 86, r.y + 38, r.width - 96, 30), Til.F("{0}-missiya", i + 1), 14, Muted, true, TextAnchor.MiddleLeft, false);
            Text(new Rect(r.x + 14, r.y + 90, r.width - 28, 30), md.title, 19, Color.white, true, TextAnchor.MiddleLeft);
            TextWrap(new Rect(r.x + 14, r.y + 122, r.width - 28, 40), md.desc, 12, new Color(0.85f, 0.88f, 0.95f), false, TextAnchor.UpperLeft);
            Text(new Rect(r.x + 14, r.y + 160, r.width - 28, 20), Til.F("Trassa: {0}", Til.T(tracks[MissionTrack(i)].trackName)), 13, Muted, false, TextAnchor.MiddleLeft, false);
            for (int g = 0; g < md.goals.Length; g++)
            {
                var gr = new Rect(r.x + 10, r.y + 186 + g * 54, r.width - 20, 48);
                Box(gr, new Color(1f, 1f, 1f, 0.04f), 10);
                Icon(new Rect(gr.x + 10, gr.center.y - 6, 12, 12), circleTex, md.color);
                TextWrap(new Rect(gr.x + 28, gr.y, gr.width - 32, gr.height), md.goals[g], 12, Color.white, false, TextAnchor.MiddleLeft);
            }
            int st = MissionStars(i);
            for (int s = 0; s < 3; s++)
                Icon(new Rect(r.x + 18 + s * 34, r.y + 360, 30, 30), starTex, s < st ? Gold : new Color(1f, 1f, 1f, 0.15f));
            string rew = st == 0 ? Til.F("Mukofot: {0}", md.firstReward) : Til.T("Bajarilgan");
            if (st == 0) DrawCoin(new Rect(r.x + 18, r.y + 404, 20, 20));
            Text(new Rect(r.x + (st == 0 ? 44 : 18), r.y + 398, r.width - 60, 32), rew, 16, st == 0 ? Gold : GreenC, true, TextAnchor.MiddleLeft, false);
            if (Button(new Rect(r.x + 14, r.yMax - 72, r.width - 28, 56), st == 0 ? "BOSHLASH" : "QAYTA O'YNASH", true, true, 20)) { StartMission(i); return; }
        }
    }

    /// <summary>Ko'p qatorli matn (so'z bo'yicha ko'chiriladi).</summary>
    void TextWrap(Rect r, string s, int size, Color col, bool bold = false, TextAnchor anchor = TextAnchor.UpperLeft)
    {
        s = Til.T(s);
        var st = Style(size, bold, anchor);
        bool w = st.wordWrap;
        st.wordWrap = true;
        st.normal.textColor = st.hover.textColor = new Color(0, 0, 0, 0.6f * col.a);
        GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), s, st);
        st.normal.textColor = st.hover.textColor = col;
        GUI.Label(r, s, st);
        st.wordWrap = w;
    }
}
