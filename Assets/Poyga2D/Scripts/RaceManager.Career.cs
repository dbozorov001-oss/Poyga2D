using System.Linq;
using UnityEngine;

/// <summary>
/// 2-bosqich (2B): karyera — 12 ta bosqich. Har bosqichda trassa, poyga turi, ob-havo va qiyinlik oldindan belgilangan.
/// 1-o'rin — 3 yulduz, 2-o'rin — 2, 3-o'rin — 1. Keyingi bosqich kamida 1 yulduz olinganda ochiladi.
/// </summary>
public partial class RaceManager
{
    public partial class SaveData
    {
        public int[] careerStars;   // har bosqich uchun eng yaxshi natija (0..3)
    }

    struct CareerEvent
    {
        public string name;
        public int track, diff;
        public RaceVariant variant;
        public ObHavo.Kind weather;
    }

    static readonly CareerEvent[] Career =
    {
        new CareerEvent { name = "Birinchi start", track = 0, diff = 0, variant = RaceVariant.Classic, weather = ObHavo.Kind.Day },
        new CareerEvent { name = "Turbo shahar", track = 0, diff = 1, variant = RaceVariant.Turbo, weather = ObHavo.Kind.Day },
        new CareerEvent { name = "Tog'da shom", track = 1, diff = 1, variant = RaceVariant.Classic, weather = ObHavo.Kind.Dusk },
        new CareerEvent { name = "Omon qol", track = 1, diff = 1, variant = RaceVariant.Eliminator, weather = ObHavo.Kind.Day },
        new CareerEvent { name = "Cho'l issig'i", track = 2, diff = 1, variant = RaceVariant.Classic, weather = ObHavo.Kind.Day },
        new CareerEvent { name = "Teskari qum", track = 2, diff = 2, variant = RaceVariant.Reverse, weather = ObHavo.Kind.Day },
        new CareerEvent { name = "Tungi chiroqlar", track = 3, diff = 1, variant = RaceVariant.Classic, weather = ObHavo.Kind.Night },
        new CareerEvent { name = "Yomg'irli ko'cha", track = 3, diff = 2, variant = RaceVariant.Eliminator, weather = ObHavo.Kind.Rain },
        new CareerEvent { name = "Qorli dovon", track = 4, diff = 1, variant = RaceVariant.Classic, weather = ObHavo.Kind.Snow },
        new CareerEvent { name = "Muzli turbo", track = 4, diff = 2, variant = RaceVariant.Turbo, weather = ObHavo.Kind.Snow },
        new CareerEvent { name = "Ko'prik ustida", track = 5, diff = 2, variant = RaceVariant.Classic, weather = ObHavo.Kind.Rain },
        new CareerEvent { name = "Katta final", track = 5, diff = 2, variant = RaceVariant.Reverse, weather = ObHavo.Kind.Night },
    };

    int careerEvent = -1;      // hozirgi karyera bosqichi
    int careerNewStars;        // shu poygada qo'shilgan yulduzlar

    bool CareerActive => mode == Mode.Career && careerEvent >= 0 && careerEvent < Career.Length;
    int CareerTotalStars => save.careerStars == null ? 0 : save.careerStars.Sum();
    bool CareerUnlocked(int i) => i == 0 || (save.careerStars != null && save.careerStars[i - 1] > 0);
    int EffDifficulty => CareerActive ? Career[careerEvent].diff : weeklyActive ? 2 : save.difficulty;

    void NormalizeCareer()
    {
        if (save.careerStars == null || save.careerStars.Length < Career.Length)
        {
            var a = new int[Career.Length];
            if (save.careerStars != null) System.Array.Copy(save.careerStars, a, Mathf.Min(save.careerStars.Length, a.Length));
            save.careerStars = a;
        }
    }

    void StartCareerEvent(int i)
    {
        if (i < 0 || i >= Career.Length || !CareerUnlocked(i) || Career[i].track >= tracks.Length) return;
        save.mode = (int)Mode.Career;
        careerEvent = i;
        tourActive = false;
        selected = Career[i].track;
        WriteSave();
        StartRace(Career[i].track);
    }

    /// <summary>Karyera poygasi tugadi: yulduzlar va mukofot.</summary>
    void CareerFinished(RaceResult r, int place)
    {
        careerNewStars = 0;
        if (!CareerActive) return;
        int stars = player.finished ? (place == 1 ? 3 : place == 2 ? 2 : place == 3 ? 1 : 0) : 0;
        int old = save.careerStars[careerEvent];
        if (stars > old)
        {
            careerNewStars = stars - old;
            save.careerStars[careerEvent] = stars;
            int bonus = careerNewStars * (60 + 20 * careerEvent);
            r.coins += bonus;
            AddCoins(bonus);
        }
        r.careerStars = stars;
    }

    // ------------------------------------------------------------------ karyera xaritasi
    void DrawCareer()
    {
        Overlay(0.78f);
        ScreenTitle("KARYERA");
        Text(new Rect(0, 80, VW, 26), Til.F("Yulduzlar: {0} / {1}", CareerTotalStars, Career.Length * 3), 18, Muted, true);
        if (Button(new Rect(Safe, Safe, 150, 52), "Orqaga", true, false, 22)) { state = State.Menu; return; }
        DrawCoinPill(new Rect(VW - Safe - 190, Safe, 190, 52), save.coins);
        const int cols = 4;
        float cw = 290f, ch = 160f, gx = 12f, gy = 12f;
        float x0 = VW / 2f - (cols * cw + (cols - 1) * gx) / 2f, y0 = 118f;
        for (int i = 0; i < Career.Length; i++)
        {
            var ev = Career[i];
            var r = new Rect(x0 + (i % cols) * (cw + gx), y0 + (i / cols) * (ch + gy), cw, ch);
            bool open = CareerUnlocked(i) && ev.track < tracks.Length;
            int st = save.careerStars[i];
            if (open && Button(r, "", true, false, 16, 16f)) { StartCareerEvent(i); return; }
            if (!open) PanelBox(r, 16, 0.7f);
            if (st == 3) Outline(r, A(Gold, 0.9f), 2f, 16);
            var badge = new Rect(r.x + 12, r.y + 12, 34, 34);
            Icon(badge, circleTex, open ? Gold : new Color(1f, 1f, 1f, 0.15f));
            Text(badge, (i + 1).ToString(), 16, new Color(0.12f, 0.1f, 0.05f), true, TextAnchor.MiddleCenter, false);
            Text(new Rect(r.x + 54, r.y + 10, r.width - 62, 22), ev.name, 17, open ? Color.white : new Color(0.7f, 0.72f, 0.78f), true, TextAnchor.MiddleLeft);
            Text(new Rect(r.x + 54, r.y + 32, r.width - 62, 18), tracks[Mathf.Min(ev.track, tracks.Length - 1)].trackName, 14, Muted, false, TextAnchor.MiddleLeft, false);
            string info = Til.T(VariantNames[(int)ev.variant]) + "  •  " + Til.T(ObHavo.Names[(int)ev.weather]) + "  •  " + Til.T(DiffNames[ev.diff]);
            Text(new Rect(r.x + 12, r.y + 62, r.width - 24, 20), info, 14, open ? new Color(0.85f, 0.88f, 0.95f) : Muted, false, TextAnchor.MiddleLeft, false);
            if (open) Stars(new Rect(r.x, r.y + 96, r.width, 30), st, 3, 26);
            else Text(new Rect(r.x, r.y + 96, r.width, 30), "QULFLANGAN", 15, new Color(1f, 0.62f, 0.58f), true);
            Text(new Rect(r.x, r.yMax - 30, r.width, 22), st > 0 ? Til.F("Eng yaxshi: {0}-o'rin", 4 - st) : Til.F("Mukofot: {0} tanga/yulduz", 60 + 20 * i), 13, st > 0 ? GreenC : Muted, false, TextAnchor.MiddleCenter, false);
        }
        Box(new Rect(VW / 2 - 330, VH - Safe - 30, 660, 32), new Color(0.03f, 0.04f, 0.07f, 0.75f), 16);
        Text(new Rect(0, VH - Safe - 30, VW, 32), "1-o'rin — 3 yulduz  •  2-o'rin — 2  •  3-o'rin — 1  •  keyingi bosqich 1 yulduz bilan ochiladi", 15, Muted);
    }

    /// <summary>Karyera poygasi natijasi.</summary>
    void DrawResultCareer()
    {
        Overlay(0.66f);
        var r = result;
        var ev = Career[careerEvent];
        var p = new Rect(VW / 2 - 320, 56, 640, 612);
        PanelBox(p, 26);
        Outline(p, A(r.careerStars > 0 ? Gold : RedC, 0.7f), 2.5f, 26);
        DrawCoinGain(p);
        Text(new Rect(p.x, p.y + 18, p.width, 30), Til.F("{0}-BOSQICH: {1}", careerEvent + 1, Til.T(ev.name)), 20, Muted, true);
        Stars(new Rect(p.x, p.y + 56, p.width, 50), r.careerStars, 3, 44);
        Text(new Rect(p.x, p.y + 110, p.width, 60), r.careerStars > 0 ? (r.place == 1 ? "G'ALABA!" : "BOSQICH O'TILDI") : "MAG'LUBIYAT", 46,
             r.careerStars > 0 ? Gold : RedC, true);
        Text(new Rect(p.x, p.y + 168, p.width, 30), Til.F("Siz {0}-o'rinni egalladingiz", r.place), 22, Color.white, true);
        float by = p.y + 208;
        if (careerNewStars > 0)
        {
            var b = new Rect(p.x + 120, by, p.width - 240, 30);
            Box(b, new Color(GreenC.r, GreenC.g, GreenC.b, 0.2f), 15);
            Text(b, Til.F("+{0} yangi yulduz", careerNewStars), 17, new Color(0.6f, 1f, 0.68f), true);
            by += 38;
        }
        var rank = Ranking();
        for (int i = 0; i < rank.Count; i++)
        {
            var c = rank[i];
            var row = new Rect(p.x + 50, by + i * 42, p.width - 100, 38);
            Box(row, c == player ? new Color(Gold.r, Gold.g, Gold.b, 0.2f) : new Color(1f, 1f, 1f, 0.05f), 12);
            var badgeR = new Rect(row.x + 10, row.center.y - 13, 26, 26);
            Icon(badgeR, circleTex, PlaceColor(i + 1));
            Text(badgeR, (i + 1).ToString(), 15, new Color(0.1f, 0.1f, 0.12f), true, TextAnchor.MiddleCenter, false);
            Icon(new Rect(row.x + 50, row.center.y - 7, 14, 14), circleTex, CarColor(c));
            Text(new Rect(row.x + 74, row.y, 200, row.height), c.carName, 19, c == player ? Gold : Color.white, true, TextAnchor.MiddleLeft);
            string time = c.finished ? Fmt(c.finishTime) : eliminated.Contains(c) ? Til.T("Chiqib ketdi") : Til.F("{0}/{1} aylana", c.Lap(Laps), Laps);
            Text(new Rect(row.xMax - 180, row.y, 166, row.height), time, 18, c.finished ? Color.white : Muted, c.finished, TextAnchor.MiddleRight);
        }
        float y1 = p.yMax - 138, y2 = p.yMax - 66;
        bool hasNext = careerEvent + 1 < Career.Length && CareerUnlocked(careerEvent + 1) && Career[careerEvent + 1].track < tracks.Length;
        if (hasNext)
        {
            if (Button(new Rect(p.x + 50, y1, p.width - 100, 62), "Keyingi bosqich", true, true, 28)) { StartCareerEvent(careerEvent + 1); return; }
        }
        else if (Button(new Rect(p.x + 50, y1, p.width - 100, 62), "Qayta poyga", true, true, 28)) { StartRace(trackIndex); return; }
        float hw = (p.width - 112) / 2f;
        if (Button(new Rect(p.x + 50, y2, hw, 52), hasNext ? "Qayta poyga" : "Bosh menyu", true, false, 22))
        {
            if (hasNext) StartRace(trackIndex);
            else GoMenu();
            return;
        }
        if (Button(new Rect(p.center.x + 6, y2, hw, 52), "Karyera", true, false, 22)) { GoMenu(); state = State.Career; }
    }

    /// <summary>Menyuda karyera tanlanganda chap kartadagi ma'lumot.</summary>
    void DrawCareerCard(Rect card)
    {
        PanelBox(card, 20);
        Outline(card, A(Gold, 0.9f), 2.5f, 20);
        Text(new Rect(card.x, card.y + 14, card.width, 22), "KARYERA", 16, Muted, true);
        int next = Enumerable.Range(0, Career.Length).FirstOrDefault(i => CareerUnlocked(i) && save.careerStars[i] == 0);
        Text(new Rect(card.x + 30, card.y + 42, card.width - 60, 40), Til.F("{0}-bosqich: {1}", next + 1, Til.T(Career[next].name)), 26, Color.white, true);
        Stars(new Rect(card.x, card.y + 92, card.width, 30), Mathf.RoundToInt(3f * CareerTotalStars / (Career.Length * 3f)), 3, 26);
        Text(new Rect(card.x, card.y + 130, card.width, 24), Til.F("Yulduzlar: {0} / {1}", CareerTotalStars, Career.Length * 3), 18, Gold, true);
        Text(new Rect(card.x, card.y + 160, card.width, 22), "12 bosqich: har birida o'z trassasi, ob-havosi va qiyinligi", 14, Muted, false);
    }
}
