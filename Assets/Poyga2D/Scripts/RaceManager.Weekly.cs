using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Haftalik turnir: har hafta (dushanbadan) yangi trassa va shart — tungi poyga, faqat drift, yomg'ir, teskari yo'nalish,
/// turbo, politsiyadan qochish, qorli yo'l yoki qum bo'roni. Qiyinlik doim "Qiyin". Hafta davomida istalgancha urinish mumkin,
/// eng yaxshi natija mahalliy reytingda (10 kishi) saqlanadi. 1-o'rin — oltin kubok va 1500 tanga, top-3 — 600, top-5 — 250
/// (har daraja haftada bir marta).
/// </summary>
public partial class RaceManager
{
    public partial class SaveData
    {
        public int weekKey = -1;        // qaysi hafta uchun natija saqlangan
        public float weekBest;          // eng yaxshi natija (vaqt yoki drift ochkosi), 0 — hali yo'q
        public int weekPaid;            // shu hafta berilgan mukofot darajasi (0 yo'q, 1 top-5, 2 top-3, 3 oltin)
        public int weeklyCups;          // jami oltin kuboklar
        public float weekRef;           // botlar natijasi uchun asos (hafta boshida bir marta hisoblanadi)
    }

    struct WeeklyRule { public string title, desc; public RaceVariant variant; public ObHavo.Kind weather; public bool sand; }
    static readonly WeeklyRule[] WeeklyRules =
    {
        new WeeklyRule { title = "Tungi poyga", desc = "Qorong'ida faqat faralar yoritadi", variant = RaceVariant.Classic, weather = ObHavo.Kind.Night },
        new WeeklyRule { title = "Faqat drift", desc = "G'olib — eng ko'p drift ochkosi", variant = RaceVariant.Drift, weather = ObHavo.Kind.Day },
        new WeeklyRule { title = "Yomg'irli poyga", desc = "Ho'l yo'l va ko'lmaklar", variant = RaceVariant.Classic, weather = ObHavo.Kind.Rain },
        new WeeklyRule { title = "Teskari yo'nalish", desc = "Trassa teskari tomonga", variant = RaceVariant.Reverse, weather = ObHavo.Kind.Dusk },
        new WeeklyRule { title = "Turbo poyga", desc = "Nitro tez to'ladi", variant = RaceVariant.Turbo, weather = ObHavo.Kind.Day },
        new WeeklyRule { title = "Politsiyadan qochish", desc = "Tunda politsiyadan qochib 3 aylana", variant = RaceVariant.Police, weather = ObHavo.Kind.Night },
        new WeeklyRule { title = "Qorli yo'l", desc = "Sirpanchiq qor ustida poyga", variant = RaceVariant.Classic, weather = ObHavo.Kind.Snow },
        new WeeklyRule { title = "Qum bo'roni", desc = "Cho'lda ko'rish qisqa, shamol kuchli", variant = RaceVariant.Classic, weather = ObHavo.Kind.Day, sand = true },
    };
    static readonly string[] WeeklyBots = { "Malika", "Bobur", "Jasur", "Dilnoza", "Sardor", "Aziz", "Nodira", "Temur", "Kamola" };

    bool weeklyActive;
    RaceResult weeklyResult;
    int weeklyRankNow, weeklyRewardNow;
    bool weeklyNewBest;

    static int WeekIndex => (int)((System.DateTime.Now.Date - new System.DateTime(2024, 1, 1)).TotalDays / 7.0);   // 2024-01-01 — dushanba

    int WeeklyTrack(out int ruleIdx)
    {
        var rnd = new System.Random(WeekIndex * 7919 + 13);
        ruleIdx = rnd.Next(WeeklyRules.Length);
        int n = Mathf.Max(1, BuiltinTracks);
        if (WeeklyRules[ruleIdx].sand)
        {
            for (int t = 0; t < n; t++) if (ThemeOf(t) == 4) return t;   // cho'l trassasi
            ruleIdx = 0;
        }
        return rnd.Next(n);
    }

    WeeklyRule WeeklyNow { get { WeeklyTrack(out int r); return WeeklyRules[r]; } }
    bool WeeklyDrift => WeeklyNow.variant == RaceVariant.Drift;

    void EnsureWeek()
    {
        if (save.weekKey == WeekIndex) return;
        save.weekKey = WeekIndex;
        save.weekBest = 0f;
        save.weekPaid = 0;
        int ti = WeeklyTrack(out _);
        float len = ti < tracks.Length && tracks[ti] != null ? tracks[ti].Length : 25f;
        save.weekRef = WeeklyDrift ? Laps * len * 11f : Laps * len / 2.75f;
        WriteSave();
    }

    /// <summary>Reyting: botlar (hafta bo'yicha bir xil) + o'yinchining eng yaxshi natijasi.</summary>
    List<(string name, float score, bool me)> WeeklyBoard()
    {
        EnsureWeek();
        bool drift = WeeklyDrift;
        var rnd = new System.Random(WeekIndex * 31 + 7);
        var l = new List<(string, float, bool)>();
        var w = WeeklyNow;
        float wmul = w.weather == ObHavo.Kind.Rain || w.weather == ObHavo.Kind.Snow ? 1.08f : w.variant == RaceVariant.Turbo ? 0.88f : w.sand ? 1.05f : 1f;
        for (int i = 0; i < WeeklyBots.Length; i++)
        {
            float k = 0.97f + (float)rnd.NextDouble() * 0.3f;
            float sc = drift ? save.weekRef * (0.45f + (float)rnd.NextDouble() * 1.1f) : save.weekRef * k * wmul;
            l.Add((WeeklyBots[i], drift ? Mathf.Round(sc) : Mathf.Round(sc * 100f) / 100f, false));
        }
        if (save.weekBest > 0f) l.Add((Til.T("Siz"), save.weekBest, true));
        return drift ? l.OrderByDescending(x => x.Item2).ToList() : l.OrderBy(x => x.Item2).ToList();
    }

    void StartWeekly()
    {
        if (!Owned(save.car)) { camFlash = 2f; camFlashText = Til.T("Avval mashinani sotib oling"); return; }
        EnsureWeek();
        int ti = WeeklyTrack(out _);
        weeklyActive = true;
        tourActive = false;
        forceSand = WeeklyNow.sand;
        save.mode = (int)Mode.Race;
        selected = ti;
        StartRace(ti);
        forceSand = false;
    }

    void EndWeekly() { weeklyActive = false; forceSand = false; }

    /// <summary>FinishRace'dan: haftalik natijani yozish va mukofot.</summary>
    int WeeklyFinished(RaceResult r)
    {
        if (!weeklyActive) return 0;
        EnsureWeek();
        weeklyResult = r;
        bool drift = WeeklyDrift;
        float score = drift ? DriftScore(player) : player.finished && !r.busted ? player.finishTime : 0f;
        weeklyNewBest = false;
        if (score > 0f && (save.weekBest <= 0f || (drift ? score > save.weekBest : score < save.weekBest)))
        {
            save.weekBest = drift ? score : Mathf.Round(score * 100f) / 100f;
            weeklyNewBest = true;
        }
        var board = WeeklyBoard();
        weeklyRankNow = board.FindIndex(x => x.me) + 1;
        int tier = weeklyRankNow == 1 ? 3 : weeklyRankNow >= 1 && weeklyRankNow <= 3 ? 2 : weeklyRankNow >= 1 && weeklyRankNow <= 5 ? 1 : 0;
        int[] pay = { 0, 250, 600, 1500 };
        weeklyRewardNow = 0;
        if (tier > save.weekPaid)
        {
            weeklyRewardNow = pay[tier] - pay[save.weekPaid];
            if (tier == 3) save.weeklyCups++;
            save.weekPaid = tier;
        }
        return weeklyRewardNow;
    }

    static string WeekTimeLeft()
    {
        var now = System.DateTime.Now;
        int toMon = ((int)System.DayOfWeek.Monday - (int)now.DayOfWeek + 7) % 7;
        if (toMon == 0) toMon = 7;
        var left = now.Date.AddDays(toMon) - now;
        return Til.F("{0} kun {1} soat", left.Days, left.Hours);
    }

    string WeeklyScoreText(float v) => WeeklyDrift ? Til.F("{0} ochko", Mathf.RoundToInt(v)) : Fmt(v);

    // ------------------------------------------------------------------ sahifa
    void DrawWeeklyPage()
    {
        Overlay(0.7f);
        PageHeader("HAFTALIK TURNIR", MenuPage.Home);
        ProfileBar(true);
        if (menuPage != MenuPage.Weekly) return;
        EnsureWeek();
        int ti = WeeklyTrack(out int ri);
        var w = WeeklyRules[ri];
        Text(new Rect(0, 98, VW, 24), Til.F("{0}-hafta  •  tugashiga: {1}  •  Oltin kuboklar: {2}", WeekIndex % 52 + 1, WeekTimeLeft(), save.weeklyCups), 17, Muted, true, TextAnchor.MiddleCenter, false);

        // chapda: trassa va shart
        var L = new Rect(70, 132, 520, 480);
        PanelBox(L, 22);
        Outline(L, A(Gold, 0.7f), 2.5f, 22);
        var tex = TrackPreview(ti);
        if (tex != null) GUI.DrawTexture(new Rect(L.x + 30, L.y + 24, L.width - 60, 200), tex, ScaleMode.ScaleToFit, true);
        Text(new Rect(L.x, L.y + 232, L.width, 34), Til.T(tracks[ti].trackName), 28, Color.white, true);
        var cond = new Rect(L.x + 40, L.y + 274, L.width - 80, 70);
        Box(cond, A(Gold, 0.14f), 16);
        Text(new Rect(cond.x, cond.y + 6, cond.width, 30), w.title, 24, Gold, true);
        Text(new Rect(cond.x, cond.y + 38, cond.width, 24), w.desc, 16, Color.white, false, TextAnchor.MiddleCenter, false);
        Text(new Rect(L.x, L.y + 352, L.width, 22), Til.F("Qiyinlik: {0}  •  Ob-havo: {1}", Til.T(DiffNames[2]), Til.T(ObHavo.Names[(int)w.weather])), 15, Muted, true, TextAnchor.MiddleCenter, false);
        Text(new Rect(L.x, L.y + 378, L.width, 22), "1-o'rin: oltin kubok + 1500   •   top-3: 600   •   top-5: 250", 14, A(Gold, 0.9f), true, TextAnchor.MiddleCenter, false);
        float pulse = 1f + 0.03f * Mathf.Sin(Time.unscaledTime * 4f);
        var sb = new Rect(L.center.x - 150 * pulse, L.yMax - 82, 300 * pulse, 64);
        if (Button(sb, "BOSHLASH", Owned(save.car), true, 28, 22f)) { StartWeekly(); return; }

        // o'ngda: reyting
        var R = new Rect(610, 132, 600, 480);
        PanelBox(R, 22);
        Text(new Rect(R.x, R.y + 14, R.width, 28), "REYTING", 22, Gold, true);
        var board = WeeklyBoard();
        for (int i = 0; i < board.Count; i++)
        {
            var e = board[i];
            var row = new Rect(R.x + 30, R.y + 54 + i * 41, R.width - 60, 36);
            Box(row, e.me ? A(Gold, 0.22f) : new Color(1f, 1f, 1f, i % 2 == 0 ? 0.05f : 0.02f), 10);
            var bdg = new Rect(row.x + 8, row.center.y - 13, 26, 26);
            Icon(bdg, circleTex, i < 3 ? PlaceColor(i + 1) : new Color(0.3f, 0.32f, 0.38f));
            Text(bdg, (i + 1).ToString(), 14, i < 3 ? new Color(0.1f, 0.1f, 0.12f) : Color.white, true, TextAnchor.MiddleCenter, false);
            if (i == 0) Icon(new Rect(row.x + 40, row.center.y - 10, 20, 20), trophyTex, Gold);
            Text(new Rect(row.x + 66, row.y, 300, row.height), e.name, 18, e.me ? Gold : Color.white, e.me, TextAnchor.MiddleLeft);
            Text(new Rect(row.xMax - 210, row.y, 196, row.height), WeeklyScoreText(e.score), 18, e.me ? Gold : Color.white, true, TextAnchor.MiddleRight);
        }
        if (save.weekBest <= 0f)
            Text(new Rect(R.x, R.yMax - 36, R.width, 24), "Siz hali qatnashmadingiz — reytingga kiring!", 16, Muted, false, TextAnchor.MiddleCenter, false);
    }

    void DrawResultWeekly()
    {
        Overlay(0.68f);
        var r = result;
        var p = new Rect(VW / 2 - 340, 50, 680, 630);
        PanelBox(p, 26);
        bool gold = weeklyRankNow == 1;
        Outline(p, gold ? A(Gold, 0.85f) : A(new Color(0.5f, 0.7f, 1f), 0.6f), 2.5f, 26);
        DrawCoinGain(p);
        DrawReplayBadge(p);
        var w = WeeklyNow;
        Text(new Rect(p.x, p.y + 22, p.width, 30), Til.F("HAFTALIK TURNIR  •  {0}", Til.T(w.title)), 20, Gold, true);
        if (gold) Icon(new Rect(p.center.x - 34, p.y + 58, 68, 68), trophyTex, Gold);
        Text(new Rect(p.x, p.y + (gold ? 126 : 66), p.width, 56), weeklyRankNow > 0 ? Til.F("Reytingda {0}-o'rin", weeklyRankNow) : Til.T("Natija hisoblanmadi"), 40, gold ? Gold : Color.white, true);
        float y = p.y + (gold ? 186 : 128);
        string mine = WeeklyDrift ? Til.F("{0} ochko", DriftScore(player)) : player.finished && !r.busted ? Fmt(player.finishTime) : Til.T("marraga yetmadi");
        Text(new Rect(p.x, y, p.width, 28), Til.F("Bu urinish: {0}", mine) + (weeklyNewBest ? "   •   " + Til.T("Yangi shaxsiy rekord!") : ""), 19, weeklyNewBest ? GreenC : Color.white, true);
        y += 32;
        if (weeklyRewardNow > 0)
        {
            var b = new Rect(p.x + 120, y, p.width - 240, 32);
            Box(b, A(Gold, 0.2f), 16);
            Text(b, Til.F("Haftalik mukofot: +{0} tanga", weeklyRewardNow) + (gold ? "  •  " + Til.T("OLTIN KUBOK!") : ""), 18, Gold, true);
            y += 40;
        }
        var board = WeeklyBoard();
        int show = Mathf.Min(board.Count, 7);
        int me = board.FindIndex(x => x.me);
        int start = me >= show ? me - show + 2 : 0;
        for (int k = 0; k < show; k++)
        {
            int i = k == 0 && start > 0 ? 0 : start + k;
            if (i >= board.Count) break;
            var e = board[i];
            var row = new Rect(p.x + 70, y + k * 36, p.width - 140, 32);
            Box(row, e.me ? A(Gold, 0.22f) : new Color(1f, 1f, 1f, 0.05f), 9);
            Text(new Rect(row.x + 12, row.y, 40, row.height), (i + 1) + ".", 16, i < 3 ? PlaceColor(i + 1) : Muted, true, TextAnchor.MiddleLeft, false);
            Text(new Rect(row.x + 56, row.y, 260, row.height), e.name, 17, e.me ? Gold : Color.white, e.me, TextAnchor.MiddleLeft, false);
            Text(new Rect(row.xMax - 200, row.y, 188, row.height), WeeklyScoreText(e.score), 17, e.me ? Gold : Color.white, true, TextAnchor.MiddleRight, false);
        }
        float y1 = p.yMax - 76, bw = (p.width - 112) / 2f;
        if (Button(new Rect(p.x + 50, y1, bw, 58), "Qayta urinish", true, true, 24)) { StartWeekly(); return; }
        if (Button(new Rect(p.center.x + 6, y1, bw, 58), "Bosh menyu", true, false, 22)) { EndWeekly(); GoMenu(); menuPage = MenuPage.Weekly; }
    }
}
