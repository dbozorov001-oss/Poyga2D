using System.Linq;
using UnityEngine;

/// <summary>
/// O'yinchi darajasi (XP): har poyga, g'alaba, vazifa XP beradi; yangi daraja — tanga mukofoti va unvon.
/// Ba'zi stikerlar darajaga bog'liq. Statistika sahifasi: masofa, o'yin vaqti, poyga/g'alabalar,
/// eng ko'p o'ynalgan trassa, rekordlar, tezlik, drift, politsiya, kameralar — ustunli va chiziqli grafiklar bilan.
/// </summary>
public partial class RaceManager
{
    public partial class SaveData
    {
        public int xp;                // jami XP
        public bool xpInit, xpInit2;  // eski saqlanmalar uchun boshlang'ich XP berilganmi
        public float distKm, playSec; // jami bosib o'tilgan masofa (km) va poygadagi vaqt (s)
        public int[] lastPlaces;      // oxirgi 12 poyga o'rni (chiziqli grafik)
        public int[] lastCoins;       // oxirgi 12 poyga tangasi
    }

    static readonly string[] Ranks = { "Havaskor", "Yosh poygachi", "Tajribali", "Usta", "Chempion", "Afsona" };

    static int XpForLevel(int lvl) => 100 + 60 * (lvl - 1);   // lvl → lvl+1 uchun kerak
    /// <summary>Daraja tizimidan oldingi o'yinlar: o'tgan poyga va g'alabalar uchun XP (bir marta, mukofotsiz).</summary>
    void EnsureXp()
    {
        if (save.xpInit && save.xpInit2) return;
        save.xpInit2 = true;
        save.xpInit = true;
        save.xp += Mathf.Max(0, save.races - 2) * 25 + save.wins * 20 + save.tourWins * 40;   // shu sessiyadagi sinov poygalari allaqachon hisoblangan
    }

    int Level { get { EnsureXp(); int l = 1, x = save.xp; while (x >= XpForLevel(l) && l < 99) { x -= XpForLevel(l); l++; } return l; } }
    int XpInLevel { get { int l = 1, x = save.xp; while (x >= XpForLevel(l) && l < 99) { x -= XpForLevel(l); l++; } return x; } }
    string RankName(int lvl) => Til.T(Ranks[Mathf.Clamp(lvl >= 30 ? 5 : lvl / 5, 0, Ranks.Length - 1)]);
    static int StickerLevel(int k) => k == 5 ? 10 : k == 4 ? 5 : 0;   // shaxmat — 10-daraja, chaqmoq — 5-daraja

    void GainXp(int amount)
    {
        if (amount <= 0) return;
        int before = Level;
        save.xp += amount;
        int after = Level;
        for (int l = before + 1; l <= after; l++)
        {
            int reward = 100 + 25 * l;
            AddCoins(reward);
            Toast(Til.F("YANGI DARAJA {0}!  +{1} tanga", l, reward), Gold);
            if (RankName(l) != RankName(l - 1)) Toast(Til.F("Yangi unvon: {0}", RankName(l)), new Color(0.55f, 0.85f, 1f));
            Play(winClip);
        }
    }

    /// <summary>FinishRace'dan: XP va statistika tarixi.</summary>
    void RaceXp(RaceResult r, int place)
    {
        int xp = 20 + (player.finished ? Mathf.Max(0, 4 - place) * 10 : 0) + (r.win ? 20 : 0) + (r.record ? 15 : 0);
        GainXp(xp);
        save.lastPlaces = Push(save.lastPlaces, Mathf.Clamp(place, 1, 9));
        save.lastCoins = Push(save.lastCoins, r.coins);
    }

    static int[] Push(int[] a, int v)
    {
        var l = (a ?? new int[0]).ToList();
        l.Add(v);
        while (l.Count > 12) l.RemoveAt(0);
        return l.ToArray();
    }

    /// <summary>Har kadr poygada: masofa va vaqt.</summary>
    void TrackStats(float dt)
    {
        if (player == null || state != State.Race) return;
        save.playSec += dt;
        save.distKm += Mathf.Abs(player.speed) * 60f * dt / 3600f;   // km/soat = speed*60
    }

    /// <summary>Profil panelidagi daraja nishoni.</summary>
    void DrawLevelBadge(Rect r)
    {
        int lvl = Level;
        PanelBox(r, 25);
        var c = new Rect(r.x + 6, r.y + 5, 40, 40);
        Icon(c, circleTex, Gold);
        Text(c, lvl.ToString(), 18, new Color(0.15f, 0.1f, 0.02f), true, TextAnchor.MiddleCenter, false);
        Text(new Rect(r.x + 54, r.y + 4, r.width - 60, 22), RankName(lvl), 14, Color.white, true, TextAnchor.MiddleLeft, false);
        float k = XpInLevel / (float)XpForLevel(lvl);
        var bar = new Rect(r.x + 54, r.y + 30, r.width - 68, 8);
        Box(bar, new Color(1f, 1f, 1f, 0.12f), 4);
        Box(new Rect(bar.x, bar.y, Mathf.Max(8f, bar.width * k), bar.height), Gold, 4);
    }

    // ------------------------------------------------------------------ statistika sahifasi
    void DrawStatsPage()
    {
        PageHeader("STATISTIKA", MenuPage.Home);
        int lvl = Level;
        // ---- yuqori: daraja
        var top = new Rect(Safe, 96, VW - Safe * 2, 92);
        PanelBox(top, 18, 0.9f);
        var c = new Rect(top.x + 20, top.y + 14, 64, 64);
        Icon(c, circleTex, Gold);
        Text(c, lvl.ToString(), 28, new Color(0.15f, 0.1f, 0.02f), true, TextAnchor.MiddleCenter, false);
        Text(new Rect(top.x + 100, top.y + 12, 400, 32), Til.F("{0}-daraja  •  {1}", lvl, RankName(lvl)), 24, Color.white, true, TextAnchor.MiddleLeft);
        var bar = new Rect(top.x + 100, top.y + 54, 420, 14);
        Box(bar, new Color(1f, 1f, 1f, 0.12f), 7);
        Box(new Rect(bar.x, bar.y, Mathf.Max(14f, bar.width * XpInLevel / (float)XpForLevel(lvl)), bar.height), Gold, 7);
        Text(new Rect(bar.xMax + 12, bar.y - 6, 200, 26), $"{XpInLevel} / {XpForLevel(lvl)} XP", 15, Muted, true, TextAnchor.MiddleLeft, false);
        // unvonlar qatori
        for (int i = 0; i < Ranks.Length; i++)
        {
            int need = i == 5 ? 30 : i * 5;
            bool got = lvl >= Mathf.Max(1, need);
            var b = new Rect(top.xMax - 6 - (Ranks.Length - i) * 92, top.y + 22, 86, 48);
            Box(b, got ? A(Gold, 0.22f) : new Color(1f, 1f, 1f, 0.05f), 12);
            Icon(new Rect(b.center.x - 9, b.y + 4, 18, 18), starTex, got ? Gold : new Color(1f, 1f, 1f, 0.2f));
            Text(new Rect(b.x, b.y + 24, b.width, 22), Ranks[i], 11, got ? Color.white : Muted, got, TextAnchor.MiddleCenter, false);
        }

        // ---- chap: raqamlar
        var L = new Rect(Safe, 200, 430, VH - 200 - Safe);
        PanelBox(L, 18, 0.9f);
        int fav = -1, favN = 0;
        if (save.trackRaced != null) for (int i = 0; i < save.trackRaced.Length && i < tracks.Length; i++) if (save.trackRaced[i] > favN) { favN = save.trackRaced[i]; fav = i; }
        int camN = save.speedCams != null ? save.speedCams.Length : 0;
        float bestLap = 0f; int bestLapT = -1;
        if (save.bestLap != null) for (int i = 0; i < save.bestLap.Length && i < tracks.Length; i++) if (save.bestLap[i] > 0f && (bestLapT < 0 || save.bestLap[i] < bestLap)) { bestLap = save.bestLap[i]; bestLapT = i; }
        var rows = new (string k, string v)[]
        {
            ("Bosib o'tilgan masofa", save.distKm.ToString("0.0") + " km"),
            ("Poygadagi vaqt", FmtHours(save.playSec)),
            ("Poygalar / g'alabalar", $"{save.races} / {save.wins}"),
            ("G'alaba foizi", save.races > 0 ? Mathf.RoundToInt(100f * save.wins / save.races) + "%" : "—"),
            ("Eng ko'p o'ynalgan", fav >= 0 ? Til.T(tracks[fav].trackName) + $" ({favN})" : "—"),
            ("Eng tez aylana", bestLapT >= 0 ? Fmt(bestLap) + "  " + Til.T(tracks[bestLapT].trackName) : "—"),
            ("Eng yuqori tezlik", save.maxKmh + " km/soat"),
            ("Eng yaxshi drift", save.bestDrift.ToString()),
            ("Politsiyadan qochish", $"{save.policeEscapes} / {save.policeEscapes + save.policeBusts}"),
            ("Tezlik kameralari", camN.ToString()),
            ("Turnir g'alabalari", save.tourWins.ToString()),
            ("Yengilgan bosslar", BitCount(save.bossWon) + " / " + Bosses.Length),
            ("Erkin haydash tangalari", save.roamCoins.ToString()),
        };
        float rh = (L.height - 20) / rows.Length;
        for (int i = 0; i < rows.Length; i++)
        {
            var row = new Rect(L.x + 16, L.y + 10 + i * rh, L.width - 32, rh);
            if (i % 2 == 0) Box(row, new Color(1f, 1f, 1f, 0.04f), 8);
            Text(new Rect(row.x + 10, row.y, 220, row.height), rows[i].k, 15, Muted, false, TextAnchor.MiddleLeft, false);
            Text(new Rect(row.x + 200, row.y, row.width - 210, row.height), rows[i].v, 16, Color.white, true, TextAnchor.MiddleRight, false);
        }

        // ---- o'ng yuqori: trassalar bo'yicha poygalar (ustunli grafik)
        var G1 = new Rect(L.xMax + 16, 200, VW - Safe - L.xMax - 16, 230);
        PanelBox(G1, 18, 0.9f);
        Text(new Rect(G1.x + 16, G1.y + 8, 400, 24), "Trassalar bo'yicha poygalar", 16, Gold, true, TextAnchor.MiddleLeft, false);
        int nt = Mathf.Min(tracks.Length, BuiltinTracks);
        int maxR = 1;
        for (int i = 0; i < nt; i++) maxR = Mathf.Max(maxR, TrackRaces(i));
        var plot = new Rect(G1.x + 20, G1.y + 40, G1.width - 40, G1.height - 84);
        Box(new Rect(plot.x, plot.yMax, plot.width, 2), new Color(1f, 1f, 1f, 0.2f), 0);
        float bw = plot.width / Mathf.Max(1, nt);
        for (int i = 0; i < nt; i++)
        {
            int v = TrackRaces(i);
            float h = plot.height * v / maxR;
            var b = new Rect(plot.x + i * bw + bw * 0.18f, plot.yMax - h, bw * 0.64f, h);
            if (v > 0) Box(b, i == fav ? Gold : new Color(0.35f, 0.7f, 1f), 5);
            Text(new Rect(b.x - 10, b.y - 20, b.width + 20, 18), v.ToString(), 13, Color.white, true, TextAnchor.MiddleCenter, false);
            string nm = Til.T(tracks[i].trackName);
            if (nm.Length > 9) nm = nm.Substring(0, 8) + ".";
            Text(new Rect(plot.x + i * bw, plot.yMax + 4, bw, 34), nm, 11, Muted, false, TextAnchor.UpperCenter, false);
        }

        // ---- o'ng pastki: oxirgi 12 poyga — o'rin va tangalar (chiziqli grafik)
        var G2 = new Rect(G1.x, G1.yMax + 14, G1.width, VH - Safe - G1.yMax - 14);
        PanelBox(G2, 18, 0.9f);
        Text(new Rect(G2.x + 16, G2.y + 8, 400, 24), "Oxirgi poygalar: o'rin va tangalar", 16, Gold, true, TextAnchor.MiddleLeft, false);
        Icon(new Rect(G2.xMax - 230, G2.y + 14, 12, 12), circleTex, GreenC);
        Text(new Rect(G2.xMax - 214, G2.y + 8, 80, 24), "O'rin", 13, Color.white, false, TextAnchor.MiddleLeft, false);
        Icon(new Rect(G2.xMax - 130, G2.y + 14, 12, 12), circleTex, Gold);
        Text(new Rect(G2.xMax - 114, G2.y + 8, 100, 24), "Tangalar", 13, Color.white, false, TextAnchor.MiddleLeft, false);
        var pl = new Rect(G2.x + 44, G2.y + 44, G2.width - 70, G2.height - 74);
        for (int g = 0; g <= 3; g++) Box(new Rect(pl.x, pl.y + pl.height * g / 3f, pl.width, 1), new Color(1f, 1f, 1f, 0.08f), 0);
        var places = save.lastPlaces ?? new int[0];
        var coins = save.lastCoins ?? new int[0];
        if (places.Length < 2) Text(pl, "Grafik uchun kamida 2 ta poyga kerak", 16, Muted, false, TextAnchor.MiddleCenter, false);
        else
        {
            int maxC = Mathf.Max(1, coins.Length > 0 ? coins.Max() : 1);
            for (int p = 1; p <= 4; p++)
                Text(new Rect(pl.x - 38, pl.y + pl.height * (p - 1) / 3f - 10, 30, 20), p.ToString(), 12, GreenC, true, TextAnchor.MiddleRight, false);
            Vector2 Pt(int i, float k) => new Vector2(pl.x + pl.width * i / Mathf.Max(1, places.Length - 1), pl.y + pl.height * k);
            for (int i = 0; i < coins.Length; i++)
            {
                var q = Pt(i, 1f - coins[i] / (float)maxC);
                if (i > 0) DrawLine(Pt(i - 1, 1f - coins[i - 1] / (float)maxC), q, A(Gold, 0.9f), 3f);
            }
            for (int i = 0; i < places.Length; i++)
            {
                var q = Pt(i, (Mathf.Min(places[i], 4) - 1) / 3f);
                if (i > 0) DrawLine(Pt(i - 1, (Mathf.Min(places[i - 1], 4) - 1) / 3f), q, GreenC, 3f);
            }
            for (int i = 0; i < places.Length; i++)
            {
                Icon(new Rect(Pt(i, (Mathf.Min(places[i], 4) - 1) / 3f) - new Vector2(6, 6), new Vector2(12, 12)), circleTex, GreenC);
                if (i < coins.Length) Icon(new Rect(Pt(i, 1f - coins[i] / (float)maxC) - new Vector2(5, 5), new Vector2(10, 10)), circleTex, Gold);
            }
        }
    }

    int TrackRaces(int i) => save.trackRaced != null && i < save.trackRaced.Length ? save.trackRaced[i] : 0;
    static int BitCount(int v) { int n = 0; while (v != 0) { n += v & 1; v >>= 1; } return n; }
    static string FmtHours(float s) { int m = (int)(s / 60f); return m >= 60 ? Til.F("{0} soat {1} daq", m / 60, m % 60) : Til.F("{0} daq", m); }

    /// <summary>Ikki nuqta orasida qalin chiziq (IMGUI: aylantirilgan to'rtburchak).</summary>
    void DrawLine(Vector2 a, Vector2 b, Color col, float w)
    {
        Vector2 d = b - a;
        float len = d.magnitude;
        if (len < 0.5f) return;
        var m = GUI.matrix;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
        Box(new Rect(a.x, a.y - w / 2f, len, w), col, w / 2f);
        GUI.matrix = m;
    }
}
