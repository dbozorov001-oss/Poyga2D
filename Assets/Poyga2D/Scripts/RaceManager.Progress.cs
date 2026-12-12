using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// 2-bosqich (2A): poyga turlari (oddiy, chiqib ketish, teskari, turbo), yutuqlar, kunlik vazifalar,
/// sozlamalar oynasi va qisqa bildirishnomalar (toast).
/// </summary>
public partial class RaceManager
{
    public partial class SaveData
    {
        public int variant;                       // poyga turi (RaceVariant)
        public float volMaster = 1f, volMusic = 1f;
        public int graphics = 2;                  // 0 — past, 1 — o'rta, 2 — yuqori
        public bool shakeOn = true, minimapOn = true, mph;
        public bool[] ach;                        // ochilgan yutuqlar
        public int pickupsTotal, coinsEarned, cleanWins, hardWins, nightWins, wetWins, elimWins, reverseWins, ttRecords, maxKmh;
        public int[] trackRaced;                  // har trassada tugatilgan poygalar
        public bool painted;
        public bool[] cupWon;
        // kunlik vazifalar
        public string dailyDate = "";
        public int[] dailyIds, dailyProg;
        public bool[] dailyDone;
    }

    // ------------------------------------------------------------------ poyga turlari
    public enum RaceVariant { Classic, Eliminator, Reverse, Turbo, Police, Drift, Endurance }
    const int VariantCount = 7;
    /// <summary>"Poyga turi" ro'yxatidagi turlar. Politsiya va Chiqib ketish endi Missiyalar bo'limida.</summary>
    static readonly int[] MenuVariants = { 0, 2, 3, 5, 6 };
    static bool VariantInMenu(int v) => System.Array.IndexOf(MenuVariants, v) >= 0;
    static readonly string[] VariantNames = { "Oddiy", "Chiqib ketish", "Teskari", "Turbo", "Politsiya", "Drift", "Chidamlilik" };
    static readonly string[] VariantDesc =
    {
        "Klassik poyga: 3 aylana",
        "Har aylanada oxirgi mashina chiqib ketadi",
        "Trassa teskari yo'nalishda",
        "Nitro tez to'ladi, bonuslar faqat nitro",
        "Politsiyadan qochib, 3 aylanani tugating",
        "O'rin drift ochkolari bilan belgilanadi",
        "6 aylana: benzin, shinalar va pit-stop"
    };
    RaceVariant raceVariant = RaceVariant.Classic;
    readonly List<CarController> eliminated = new List<CarController>();
    int elimDone, playerWallHits;
    bool lapWallHit;

    bool InMenu => state == State.Menu || state == State.Garage || state == State.Settings || state == State.Achievements || state == State.Career || state == State.Editor;

    void BeginVariant(int ti)
    {
        EndModes();
        raceVariant = missionRace ? Missions[missionId].variant : freeRoam || bossActive || missionActive ? RaceVariant.Classic : weeklyActive ? WeeklyNow.variant : mode == Mode.Race ? (save.twoPlayer && save.variant >= 4 || !VariantInMenu(save.variant) ? RaceVariant.Classic : (RaceVariant)Mathf.Clamp(save.variant, 0, VariantCount - 1)) : CareerActive ? Career[careerEvent].variant : RaceVariant.Classic;
        for (int t = 0; t < tracks.Length; t++) tracks[t].SetReversed(t == ti && raceVariant == RaceVariant.Reverse);
        bool turbo = raceVariant == RaceVariant.Turbo;
        CarController.NitroRefillMul = turbo ? 6f : 1f;
        RacePickup.ForceType = turbo ? (int)RacePickup.Type.Nitro : -1;
        eliminated.Clear();
        elimDone = 0;
        playerWallHits = 0;
        lapWallHit = false;
    }

    void EndVariant()
    {
        EndModes();
        foreach (var t in tracks) t.SetReversed(false);
        CarController.NitroRefillMul = 1f;
        RacePickup.ForceType = -1;
        eliminated.Clear();
        raceVariant = RaceVariant.Classic;
    }

    /// <summary>Yetakchi har aylanani tugatganda oxirgi o'rindagi mashina poygadan chiqadi (oxirgi aylanadan tashqari).</summary>
    void UpdateEliminator()
    {
        if (racers.Length <= 1 || track == null) return;
        float lead = racers.Max(c => c.total);
        int due = Mathf.Min(Mathf.FloorToInt(lead / track.Length), Laps - 1);
        while (elimDone < due && racers.Length > 1)
        {
            var last = racers.Where(c => !c.finished).OrderBy(c => c.total).FirstOrDefault();
            if (last == null) break;
            elimDone++;
            eliminated.Add(last);
            racers = racers.Where(c => c != last).ToArray();
            last.gameObject.SetActive(false);
            if (last.isPlayer)
            {
                Message("Siz chiqib ketdingiz!", RedC, 2.5f);
                FinishRace();
                return;
            }
            Message(Til.F("{0} chiqib ketdi!", Til.T(last.carName)), RedC);
        }
    }

    // ------------------------------------------------------------------ tangalar va statistika
    void AddCoins(int n)
    {
        if (n <= 0) return;
        save.coins += n;
        save.coinsEarned += n;
    }

    void NormalizeProgress()
    {
        save.variant = Mathf.Clamp(save.variant, 0, VariantCount - 1);
        save.graphics = Mathf.Clamp(save.graphics, 0, 2);
        save.volMaster = Mathf.Clamp01(save.volMaster);
        save.volMusic = Mathf.Clamp01(save.volMusic);
        if (save.ach == null || save.ach.Length < Ach.Length)
        {
            var a = new bool[Ach.Length];
            if (save.ach != null) System.Array.Copy(save.ach, a, Mathf.Min(save.ach.Length, a.Length));
            save.ach = a;
        }
        if (save.trackRaced == null || save.trackRaced.Length < tracks.Length)
        {
            var a = new int[tracks.Length];
            if (save.trackRaced != null) System.Array.Copy(save.trackRaced, a, save.trackRaced.Length);
            save.trackRaced = a;
        }
        if (save.cupWon == null || save.cupWon.Length < 2) save.cupWon = new bool[2];
        if (save.coinsEarned < save.coins) save.coinsEarned = save.coins;
        EnsureDaily();
        NormalizeCareer();
    }

    /// <summary>Poyga tugadi: statistika, kunlik vazifalar va yutuqlar.</summary>
    void OnRaceFinished(RaceResult r, int place)
    {
        bool finished = player.finished;
        if (finished && trackIndex < save.trackRaced.Length) save.trackRaced[trackIndex]++;
        bool won = r.win && mode == Mode.Race;
        bool racedWithRivals = mode != Mode.TimeTrial;
        if (finished && (mode == Mode.Race || mode == Mode.Career) && place == 1)
        {
            if (playerWallHits == 0) save.cleanWins++;
            if (EffDifficulty == 2) save.hardWins++;
            if (weather != null && weather.kind == ObHavo.Kind.Night) save.nightWins++;
            if (weather != null && (weather.kind == ObHavo.Kind.Rain || weather.kind == ObHavo.Kind.Snow)) save.wetWins++;
            if (raceVariant == RaceVariant.Eliminator) save.elimWins++;
            if (raceVariant == RaceVariant.Reverse) save.reverseWins++;
        }
        if (mode == Mode.TimeTrial && r.record) save.ttRecords++;
        if (mode == Mode.Tournament && tourActive && tourFinal && r.win && save.cup < save.cupWon.Length) save.cupWon[save.cup] = true;

        if (finished) DailyEvent("race");
        if (finished && racedWithRivals && place == 1) DailyEvent("win");
        if (finished && racedWithRivals && EffDifficulty == 2) DailyEvent("hard");
        if (finished && weather != null && weather.kind == ObHavo.Kind.Night) DailyEvent("night");
        if (finished && mode == Mode.Tournament) DailyEvent("tourrace");
        if (won) { }   // g'alabalar soni FinishRace'da yangilanadi
        CheckAchievements();
    }

    // ------------------------------------------------------------------ yutuqlar
    struct AchDef
    {
        public string name, desc;
        public int reward;
        public System.Func<SaveData, RaceManager, bool> done;
    }

    static readonly AchDef[] Ach =
    {
        new AchDef { name = "Birinchi qadam", desc = "Birinchi poygani tugating", reward = 50, done = (s, m) => s.races >= 1 },
        new AchDef { name = "Birinchi g'alaba", desc = "Poygada g'olib bo'ling", reward = 100, done = (s, m) => s.wins >= 1 },
        new AchDef { name = "G'olib", desc = "10 marta g'olib bo'ling", reward = 250, done = (s, m) => s.wins >= 10 },
        new AchDef { name = "Chempion", desc = "50 marta g'olib bo'ling", reward = 1000, done = (s, m) => s.wins >= 50 },
        new AchDef { name = "Turnir g'olibi", desc = "Turnirni yuting", reward = 300, done = (s, m) => s.tourWins >= 1 },
        new AchDef { name = "Ikki kubok", desc = "Ikkala kubokni yuting", reward = 600, done = (s, m) => s.cupWon != null && s.cupWon.All(c => c) },
        new AchDef { name = "Toza haydovchi", desc = "To'siqqa tegmasdan yuting", reward = 200, done = (s, m) => s.cleanWins >= 1 },
        new AchDef { name = "Qiyin yo'l", desc = "Qiyin darajada yuting", reward = 200, done = (s, m) => s.hardWins >= 1 },
        new AchDef { name = "Hammasi ochiq", desc = "Barcha trassalarni oching", reward = 300, done = (s, m) => s.unlocked >= m.BuiltinTracks },
        new AchDef { name = "Sayohatchi", desc = "Har bir trassada poyga tugating", reward = 250, done = (s, m) => s.trackRaced != null && s.trackRaced.Take(m.BuiltinTracks).All(n => n > 0) },
        new AchDef { name = "Kollektsioner", desc = "100 ta bonus oling", reward = 200, done = (s, m) => s.pickupsTotal >= 100 },
        new AchDef { name = "Boy", desc = "Jami 5000 tanga ishlab toping", reward = 300, done = (s, m) => s.coinsEarned >= 5000 },
        new AchDef { name = "Ustaxona", desc = "Biror xususiyatni maks. darajaga chiqaring", reward = 150, done = (s, m) => s.upg != null && s.upg.Any(u => u >= UpgMax) },
        new AchDef { name = "Rassom", desc = "Mashinani bo'yang", reward = 50, done = (s, m) => s.painted },
        new AchDef { name = "Tungi qush", desc = "Tunda g'olib bo'ling", reward = 150, done = (s, m) => s.nightWins >= 1 },
        new AchDef { name = "Ho'l yo'l", desc = "Yomg'ir yoki qorda g'olib bo'ling", reward = 150, done = (s, m) => s.wetWins >= 1 },
        new AchDef { name = "Omon qolgan", desc = "\"Chiqib ketish\" poygasida yuting", reward = 150, done = (s, m) => s.elimWins >= 1 },
        new AchDef { name = "Teskari dunyo", desc = "Teskari poygada yuting", reward = 150, done = (s, m) => s.reverseWins >= 1 },
        new AchDef { name = "Vaqt ustasi", desc = "Vaqt sinovida rekord qo'ying", reward = 100, done = (s, m) => s.ttRecords >= 1 },
        new AchDef { name = "Tovushdan tez", desc = "300 km/soatdan oshing", reward = 100, done = (s, m) => s.maxKmh >= 300 },
    };

    int AchCount => save.ach == null ? 0 : save.ach.Count(a => a);

    void CheckAchievements()
    {
        if (save.ach == null) return;
        for (int i = 0; i < Ach.Length; i++)
        {
            if (save.ach[i]) continue;
            bool ok;
            try { ok = Ach[i].done(save, this); }
            catch { ok = false; }
            if (!ok) continue;
            save.ach[i] = true;
            AddCoins(Ach[i].reward);
            Toast(Til.F("YUTUQ: {0}   +{1}", Til.T(Ach[i].name), Ach[i].reward), Gold);
            Play(winClip);
        }
    }

    void DrawAchievements()
    {
        Overlay(0.78f);
        ScreenTitle("YUTUQLAR");
        Text(new Rect(0, 80, VW, 26), Til.F("Ochilgan: {0} / {1}", AchCount, Ach.Length), 18, Muted, true);
        if (Button(new Rect(Safe, Safe, 150, 52), "Orqaga", true, false, 22)) { state = State.Menu; return; }
        DrawCoinPill(new Rect(VW - Safe - 190, Safe, 190, 52), save.coins);
        const int cols = 4;
        float cw = 290f, ch = 104f, gx = 12f, gy = 10f;
        float x0 = VW / 2f - (cols * cw + (cols - 1) * gx) / 2f, y0 = 116f;
        for (int i = 0; i < Ach.Length; i++)
        {
            var r = new Rect(x0 + (i % cols) * (cw + gx), y0 + (i / cols) * (ch + gy), cw, ch);
            bool on = save.ach[i];
            PanelBox(r, 14, on ? 1f : 0.75f);
            if (on) Outline(r, A(Gold, 0.85f), 2f, 14);
            var ic = new Rect(r.x + 12, r.y + 14, 44, 44);
            Icon(ic, circleTex, on ? new Color(Gold.r, Gold.g, Gold.b, 0.25f) : new Color(1f, 1f, 1f, 0.06f));
            Icon(new Rect(ic.x + 8, ic.y + 8, 28, 28), starTex, on ? Gold : new Color(1f, 1f, 1f, 0.2f));
            Text(new Rect(r.x + 66, r.y + 10, r.width - 74, 26), Ach[i].name, 17, on ? Color.white : new Color(0.75f, 0.77f, 0.82f), true, TextAnchor.MiddleLeft);
            var dst = Style(13, false, TextAnchor.UpperLeft);
            dst.wordWrap = true;
            dst.normal.textColor = dst.hover.textColor = Muted;
            GUI.Label(new Rect(r.x + 66, r.y + 38, r.width - 74, 40), Til.T(Ach[i].desc), dst);
            dst.wordWrap = false;
            DrawCoin(new Rect(r.x + 14, r.yMax - 32, 18, 18));
            Text(new Rect(r.x + 36, r.yMax - 34, 80, 22), "+" + Ach[i].reward, 14, on ? GreenC : Gold, true, TextAnchor.MiddleLeft, false);
            if (on) Text(new Rect(r.xMax - 110, r.yMax - 34, 100, 22), "Ochildi", 14, GreenC, true, TextAnchor.MiddleRight, false);
        }
    }

    // ------------------------------------------------------------------ kunlik vazifalar
    struct DailyDef
    {
        public string text, key;
        public int target, reward;
        public bool max;   // eng katta qiymat (masalan tezlik), yig'indi emas
    }

    static readonly DailyDef[] DailyPool =
    {
        new DailyDef { text = "{0} ta poyga tugating", key = "race", target = 3, reward = 100 },
        new DailyDef { text = "{0} marta g'olib bo'ling", key = "win", target = 1, reward = 120 },
        new DailyDef { text = "{0} ta bonus oling", key = "pickup", target = 6, reward = 80 },
        new DailyDef { text = "Nitroni {0} marta yoqing", key = "nitro", target = 8, reward = 80 },
        new DailyDef { text = "Qiyin darajada {0} ta poyga", key = "hard", target = 1, reward = 150 },
        new DailyDef { text = "Tunda {0} ta poyga", key = "night", target = 1, reward = 100 },
        new DailyDef { text = "Vaqt sinovida {0} aylana", key = "ttlap", target = 3, reward = 90 },
        new DailyDef { text = "To'siqqa tegmay {0} aylana", key = "cleanlap", target = 2, reward = 110 },
        new DailyDef { text = "Turnirda {0} ta poyga", key = "tourrace", target = 2, reward = 110 },
        new DailyDef { text = "{0} km/soatdan oshing", key = "speed", target = 280, reward = 70, max = true },
    };

    void EnsureDaily()
    {
        string today = System.DateTime.Now.ToString("yyyy-MM-dd");
        if (save.dailyDate == today && save.dailyIds != null && save.dailyIds.Length == 3 &&
            save.dailyProg != null && save.dailyProg.Length == 3 && save.dailyDone != null && save.dailyDone.Length == 3) return;
        save.dailyDate = today;
        var rnd = new System.Random(today.GetHashCode() ^ 0x5f3759df);
        var ids = Enumerable.Range(0, DailyPool.Length).OrderBy(_ => rnd.Next()).Take(3).ToArray();
        save.dailyIds = ids;
        save.dailyProg = new int[3];
        save.dailyDone = new bool[3];
    }

    string DailyText(int slot)
    {
        var d = DailyPool[Mathf.Clamp(save.dailyIds[slot], 0, DailyPool.Length - 1)];
        return Til.F(d.text, d.target);
    }

    void DailyEvent(string key, int amount = 1) => DailyAdvance(key, amount, false);
    void DailyMax(string key, int value) => DailyAdvance(key, value, true);

    void DailyAdvance(string key, int v, bool isMax)
    {
        EnsureDaily();
        for (int i = 0; i < 3; i++)
        {
            var d = DailyPool[Mathf.Clamp(save.dailyIds[i], 0, DailyPool.Length - 1)];
            if (d.key != key || save.dailyDone[i]) continue;
            save.dailyProg[i] = isMax || d.max ? Mathf.Max(save.dailyProg[i], v) : save.dailyProg[i] + v;
            if (save.dailyProg[i] < d.target) continue;
            save.dailyProg[i] = d.target;
            save.dailyDone[i] = true;
            AddCoins(d.reward);
            Toast(Til.F("VAZIFA BAJARILDI   +{0}", d.reward), GreenC);
            Play(pickupClip);
        }
    }

    void DrawDailyCard(Rect r)
    {
        EnsureDaily();
        PanelBox(r, 18, 0.95f);
        Text(new Rect(r.x, r.y + 10, r.width, 20), "KUNLIK VAZIFALAR", 14, Muted, true, TextAnchor.MiddleCenter, false);
        for (int i = 0; i < 3; i++)
        {
            var d = DailyPool[Mathf.Clamp(save.dailyIds[i], 0, DailyPool.Length - 1)];
            var row = new Rect(r.x + 12, r.y + 36 + i * 46, r.width - 24, 40);
            bool done = save.dailyDone[i];
            Box(row, done ? new Color(GreenC.r, GreenC.g, GreenC.b, 0.15f) : new Color(1f, 1f, 1f, 0.05f), 10);
            Text(new Rect(row.x + 10, row.y + 2, row.width - 80, 20), DailyText(i), 14, done ? GreenC : Color.white, true, TextAnchor.MiddleLeft, false);
            var bar = new Rect(row.x + 10, row.y + 26, row.width - 90, 6);
            Box(bar, new Color(1f, 1f, 1f, 0.1f), 3);
            float k = Mathf.Clamp01(save.dailyProg[i] / (float)d.target);
            Box(new Rect(bar.x, bar.y, Mathf.Max(6f, bar.width * k), bar.height), done ? GreenC : Gold, 3);
            DrawCoin(new Rect(row.xMax - 66, row.center.y - 8, 16, 16));
            Text(new Rect(row.xMax - 46, row.y, 40, row.height), done ? "✓" : d.reward.ToString(), 14, done ? GreenC : Gold, true, TextAnchor.MiddleLeft, false);
        }
    }

    // ------------------------------------------------------------------ bildirishnomalar
    readonly List<(string text, Color col, float t)> toasts = new List<(string, Color, float)>();

    void Toast(string text, Color col) => toasts.Add((text, col, 3.6f));

    void TickToasts(float dt)
    {
        for (int i = toasts.Count - 1; i >= 0; i--)
        {
            var t = toasts[i];
            t.t -= dt;
            if (t.t <= 0f) toasts.RemoveAt(i);
            else toasts[i] = t;
        }
    }

    void DrawToasts()
    {
        float y = InMenu ? 122f : 134f;
        for (int i = 0; i < Mathf.Min(toasts.Count, 3); i++)
        {
            var t = toasts[i];
            float a = Mathf.Clamp01(t.t / 0.4f) * Mathf.Clamp01((3.6f - t.t) / 0.2f + 0.2f);
            var r = new Rect(VW / 2 - 250, y + i * 48, 500, 42);
            Box(new Rect(r.x, r.y + 4, r.width, r.height), new Color(0, 0, 0, 0.35f * a), 21);
            Box(r, new Color(0.08f, 0.09f, 0.13f, 0.95f * a), 21);
            Outline(r, A(t.col, 0.9f * a), 2f, 21);
            Icon(new Rect(r.x + 12, r.y + 9, 24, 24), starTex, A(t.col, a));
            Text(new Rect(r.x + 44, r.y, r.width - 56, r.height), t.text, 18, A(t.col, a), true, TextAnchor.MiddleLeft);
        }
    }

    // ------------------------------------------------------------------ sozlamalar
    static readonly string[] GraphicsNames = { "Past", "O'rta", "Yuqori" };
    float DrawDist => save.graphics == 0 ? 7f : save.graphics == 1 ? 12f : 100f;

    void ApplySettings()
    {
        Application.targetFrameRate = save.graphics == 0 ? 30 : 60;
        RaceEffects.Density = save.graphics == 0 ? 0.4f : save.graphics == 1 ? 0.75f : 1f;
        ObHavo.Density = save.graphics == 0 ? 0.45f : save.graphics == 1 ? 0.75f : 1f;
        AudioListener.volume = save.volMaster;
    }

    void OpenSettings() => state = State.Settings;

    void DrawSettings()
    {
        Overlay(0.78f);
        ScreenTitle("SOZLAMALAR");
        if (Button(new Rect(Safe, Safe, 150, 52), "Orqaga", true, false, 22)) { WriteSave(); state = State.Menu; return; }
        var p = new Rect(VW / 2 - 380, 100, 760, 560);
        PanelBox(p, 22);
        float y = p.y + 16, lx = p.x + 36, cx = p.x + 330, cw = p.width - 366, rh = 50;
        bool changed = false;

        void Label(string s) => Text(new Rect(lx, y, 290, 44), s, 19, Color.white, true, TextAnchor.MiddleLeft);

        Label("Umumiy ovoz");
        float nv = VolumeRow(new Rect(cx, y, cw, 44), save.volMaster);
        if (!Mathf.Approximately(nv, save.volMaster)) { save.volMaster = nv; changed = true; }
        y += rh;
        Label("Musiqa balandligi");
        nv = VolumeRow(new Rect(cx, y, cw, 44), save.volMusic);
        if (!Mathf.Approximately(nv, save.volMusic)) { save.volMusic = nv; changed = true; }
        y += rh;
        Label("Grafika sifati");
        int g = Segmented(new Rect(cx, y, cw, 44), GraphicsNames, save.graphics, true, 17);
        if (g != save.graphics) { save.graphics = g; changed = true; }
        y += rh;
        Label("Til");
        int lg = Segmented(new Rect(cx, y, cw, 44), Til.LangNames, save.lang, true, 17);
        if (lg != save.lang) { save.lang = lg; Til.Lang = lg; changed = true; }
        y += rh;
        Label("Boshqaruv");
        int cs = Segmented(new Rect(cx, y, cw, 44), ControlNames, ControlScheme, true, 17);
        if (cs != ControlScheme) { while (ControlScheme != cs) CycleControls(); }
        y += rh;
        Label("Tezlik birligi");
        int u = Segmented(new Rect(cx, y, cw, 44), new[] { "km/soat", "mph" }, save.mph ? 1 : 0, true, 17);
        if ((u == 1) != save.mph) { save.mph = u == 1; changed = true; }
        y += rh;
        float tw = (cw - 12f) / 2f;
        Label("Ko'rinish");
        if (Toggle(new Rect(cx, y, tw, 44), "Silkinish", save.shakeOn)) { save.shakeOn = !save.shakeOn; changed = true; }
        if (Toggle(new Rect(cx + tw + 12, y, tw, 44), "Mini-xarita", save.minimapOn)) { save.minimapOn = !save.minimapOn; changed = true; }
        y += rh;
        Label("O'yin");
        if (Toggle(new Rect(cx, y, tw, 44), "Shikastlanish", save.damageOn)) { save.damageOn = !save.damageOn; changed = true; }
        if (Toggle(new Rect(cx + tw + 12, y, tw, 44), "Ovoz", save.sound)) { save.sound = !save.sound; changed = true; }
        y += rh;
        Label("Musiqa va takror");
        if (Toggle(new Rect(cx, y, tw, 44), "Musiqa", save.music)) { save.music = !save.music; changed = true; }
        if (Toggle(new Rect(cx + tw + 12, y, tw, 44), "Kino takror", !save.cinemaOff)) { save.cinemaOff = !save.cinemaOff; changed = true; }
        y += rh;
        if (Button(new Rect(p.x + 36, p.yMax - 62, p.width - 72, 48), "Qo'llanmani qayta ko'rsatish", true, false, 18, 14f))
        {
            save.tutorialDone = false;
            Toast(Til.T("Qo'llanma qayta ko'rsatiladi"), GreenC);
            changed = true;
        }
        if (changed)
        {
            ApplySettings();
            WriteSave();
        }
        // mualliflar (3D mashina modellari; CC BY litsenziyasi muallifni ko'rsatishni talab qiladi)
        Text(new Rect(p.x, p.yMax + 4, p.width, 40),
             "3D mashinalar: IceMaan (CC0), Cosmo (CC0), designersoup, Quaternius (CC0 / CC BY), Kenney (CC0),\nDavid Sirera — Nissan GTR (CC BY), PuKkBuMXDD — Chevrolet Camaro (CC BY) • poly.pizza",
             12, A(Muted, 0.85f), false, TextAnchor.UpperCenter, false);
    }

    /// <summary>Ovoz balandligi: − / foiz / + (10% qadam).</summary>
    float VolumeRow(Rect r, float v)
    {
        if (Button(new Rect(r.x, r.y, 56, r.height), "-", true, false, 24, 14f)) v = Mathf.Max(0f, Mathf.Round(v * 10f - 1f) / 10f);
        var bar = new Rect(r.x + 66, r.center.y - 7, r.width - 198, 14);
        Box(bar, new Color(1f, 1f, 1f, 0.1f), 7);
        Box(new Rect(bar.x, bar.y, Mathf.Max(10f, bar.width * v), bar.height), Gold, 7);
        Text(new Rect(bar.xMax + 6, r.y, 60, r.height), Mathf.RoundToInt(v * 100f) + "%", 17, Color.white, true);
        if (Button(new Rect(r.xMax - 56, r.y, 56, r.height), "+", true, false, 24, 14f)) v = Mathf.Min(1f, Mathf.Round(v * 10f + 1f) / 10f);
        return v;
    }
}
