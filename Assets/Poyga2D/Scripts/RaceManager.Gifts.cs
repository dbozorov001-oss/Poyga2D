using UnityEngine;

/// <summary>
/// Kunlik sovg'a (7 kunlik ketma-ketlik, har kuni kattaroq sovg'a; bir kun o'tkazib yuborilsa — boshidan) va
/// mashina kolleksiyasi: garajdagi mashinalar soniga qarab mukofotlar, hamma mashina yig'ilsa — "Kolleksiya oltini" bo'yog'i.
/// </summary>
public partial class RaceManager
{
    public partial class SaveData
    {
        public string giftDate = "";   // oxirgi sovg'a olingan kun (yyyy-MM-dd)
        public int giftStreak;          // ketma-ket olingan kunlar
        public int collClaimed;         // kolleksiya mukofotlari (bitlar)
    }

    static readonly int[] GiftCoins = { 100, 150, 200, 300, 400, 600, 1000 };
    static readonly int[] CollNeed = { 3, 5, 7, 10 };
    static readonly int[] CollCoins = { 300, 600, 1000, 2000 };
    public const int GoldPaint = 12;   // CarPaint.Palette indeksi: "Kolleksiya oltini"
    Texture2D giftTex, lockTex;
    float giftOpenT = -1f;
    int giftOpenCoins;

    static string Today => System.DateTime.Now.ToString("yyyy-MM-dd");
    static string Yesterday => System.DateTime.Now.AddDays(-1).ToString("yyyy-MM-dd");
    bool GiftReady => save.giftDate != Today;
    /// <summary>Bugungi sovg'a qaysi kun (0..6): kecha olingan bo'lsa davom etadi, aks holda boshidan.</summary>
    int GiftDay => save.giftDate == Yesterday ? save.giftStreak % 7 : save.giftDate == Today ? Mathf.Max(0, save.giftStreak - 1) % 7 : 0;

    void EnsureGiftIcons()
    {
        if (giftTex == null)
            giftTex = MakeTex(96, (u, v) =>
            {
                float x = u - 0.5f;
                bool ribbon = Mathf.Abs(x) < 0.055f;
                if (v > 0.1f && v < 0.54f && Mathf.Abs(x) < 0.34f) return ribbon ? 0f : 1f;          // quti
                if (v > 0.56f && v < 0.68f && Mathf.Abs(x) < 0.41f) return ribbon ? 0f : 1f;         // qopqoq
                float lx = (x + 0.13f) / 0.13f, rx = (x - 0.13f) / 0.13f, by = (v - 0.78f) / 0.09f;   // bant
                if (lx * lx + by * by < 1f && !(lx * lx * 2.6f + by * by * 2.6f < 1f)) return 1f;
                if (rx * rx + by * by < 1f && !(rx * rx * 2.6f + by * by * 2.6f < 1f)) return 1f;
                return 0f;
            });
        if (lockTex == null)
            lockTex = MakeTex(64, (u, v) =>
            {
                float x = u - 0.5f, y = v - 0.62f, d = Mathf.Sqrt(x * x + y * y);
                if (v > 0.62f && d > 0.15f && d < 0.23f) return 1f;                                   // halqa
                if (v > 0.12f && v < 0.6f && Mathf.Abs(x) < 0.3f)
                    return (Mathf.Abs(x) < 0.05f && v > 0.26f && v < 0.44f) ? 0f : 1f;                // tana va kalit teshigi
                return 0f;
            });
    }

    void ClaimGift()
    {
        if (!GiftReady) return;
        int day = GiftDay;
        int coins = GiftCoins[day];
        save.giftStreak = save.giftDate == Yesterday ? save.giftStreak + 1 : 1;
        save.giftDate = Today;
        AddCoins(coins);
        WriteSave();
        Play(winClip);
        giftOpenT = 0f;
        giftOpenCoins = coins;
        Toast(Til.F("Kunlik sovg'a: +{0} tanga!", coins), Gold);
    }

    // ------------------------------------------------------------------ kolleksiya
    /// <summary>Haqiqiy egalik (F10 sinov rejimisiz).</summary>
    bool RealOwned(int m) => m < FreeModels || (m >= 0 && m < Models.Length && Models[m].price == 0) || (save.owned != null && m < save.owned.Length && save.owned[m] != 0);
    int CollCount { get { int n = 0; for (int i = 0; i < Models.Length; i++) if (RealOwned(i)) n++; return n; } }
    int CollNeedAt(int k) => Mathf.Min(CollNeed[k], Models.Length);
    bool CollClaimed(int k) => (save.collClaimed & (1 << k)) != 0;
    bool CollReady(int k) => !CollClaimed(k) && CollCount >= CollNeedAt(k);
    int CollReadyCount { get { int n = 0; for (int k = 0; k < CollNeed.Length; k++) if (CollReady(k)) n++; return n; } }
    public bool GoldUnlocked => CollClaimed(CollNeed.Length - 1) || testAllCars;

    void ClaimColl(int k)
    {
        if (!CollReady(k)) return;
        save.collClaimed |= 1 << k;
        AddCoins(CollCoins[k]);
        WriteSave();
        Play(winClip);
        if (k == CollNeed.Length - 1) Toast(Til.T("Kolleksiya oltini ochildi! Garajda bo'yang."), Gold);
        else Toast(Til.F("Kolleksiya mukofoti: +{0} tanga", CollCoins[k]), Gold);
    }

    // ------------------------------------------------------------------ sahifalar
    void DrawGiftPage()
    {
        Overlay(0.7f);
        PageHeader("KUNLIK SOVG'A", MenuPage.Home);
        ProfileBar(true);
        if (menuPage != MenuPage.Gift) return;
        EnsureGiftIcons();
        Text(new Rect(0, 104, VW, 26), "Har kuni kirib sovg'a oling. Ketma-ket 7 kun — eng katta sovg'a!", 19, Muted, false, TextAnchor.MiddleCenter, false);
        int today = GiftDay;
        bool ready = GiftReady;
        float cw = 140, ch = 200, gap = 14, x0 = VW / 2 - (7 * cw + 6 * gap) / 2f, y0 = 160;
        float t = Time.unscaledTime;
        for (int d = 0; d < 7; d++)
        {
            bool got = d < today || (!ready && d == today);
            bool cur = ready && d == today;
            bool big = d == 6;
            var r = new Rect(x0 + d * (cw + gap), y0 + (cur ? -8f * Mathf.Abs(Mathf.Sin(t * 3f)) : 0f), cw, ch);
            if (cur) Icon(new Rect(r.x - 40, r.y - 40, r.width + 80, r.height + 80), glowTex, A(Gold, 0.4f));
            PanelBox(r, 18, 0.95f);
            Outline(r, cur ? Gold : got ? A(GreenC, 0.7f) : big ? A(new Color(1f, 0.55f, 0.9f), 0.6f) : new Color(1f, 1f, 1f, 0.1f), cur ? 3f : 2f, 18);
            Text(new Rect(r.x, r.y + 10, r.width, 24), Til.F("{0}-kun", d + 1), 18, cur ? Gold : Color.white, true);
            var ib = new Rect(r.center.x - 34, r.y + 44, 68, 68);
            Color ic = got ? A(GreenC, 0.9f) : big ? new Color(1f, 0.55f, 0.9f) : Gold;
            Icon(ib, got ? checkTex : giftTex, ic);
            DrawCoin(new Rect(r.center.x - 40, r.y + 132, 22, 22));
            Text(new Rect(r.center.x - 14, r.y + 128, 70, 30), GiftCoins[d].ToString(), 21, got ? Muted : Gold, true, TextAnchor.MiddleLeft, false);
            Text(new Rect(r.x, r.y + 164, r.width, 24), got ? Til.T("Olindi") : cur ? Til.T("Bugun") : big ? Til.T("Katta sovg'a") : "", 15, got ? GreenC : cur ? Gold : Muted, true);
        }
        var b = new Rect(VW / 2 - 200, y0 + ch + 50, 400, 74);
        if (ready)
        {
            float pulse = 1f + 0.04f * Mathf.Sin(t * 5f);
            var br = new Rect(b.center.x - b.width * pulse / 2f, b.center.y - b.height * pulse / 2f, b.width * pulse, b.height * pulse);
            if (Button(br, Til.F("OLISH  +{0}", GiftCoins[today]), true, true, 30, 24f)) ClaimGift();
        }
        else
        {
            var left = System.DateTime.Today.AddDays(1) - System.DateTime.Now;
            Box(b, new Color(1f, 1f, 1f, 0.06f), 24);
            Text(new Rect(b.x, b.y + 6, b.width, 34), "Bugungi sovg'a olindi", 22, GreenC, true);
            Text(new Rect(b.x, b.y + 38, b.width, 28), Til.F("Keyingisi: {0:00}:{1:00}:{2:00}", (int)left.TotalHours, left.Minutes, left.Seconds), 18, Muted, true);
        }
        Text(new Rect(0, b.yMax + 20, VW, 24), Til.F("Ketma-ket kunlar: {0}", save.giftDate == Today || save.giftDate == Yesterday ? save.giftStreak : 0), 18, Color.white, true);
        // ochilish effekti
        if (giftOpenT >= 0f)
        {
            giftOpenT += Time.unscaledDeltaTime;
            float a = Mathf.Clamp01(1.6f - giftOpenT);
            float s = 1f + giftOpenT * 0.6f;
            Icon(new Rect(VW / 2 - 260 * s, 300 - 160 * s, 520 * s, 320 * s), glowTex, A(Gold, 0.6f * a));
            Text(new Rect(0, 270 - giftOpenT * 40f, VW, 70), "+" + giftOpenCoins, 64, A(Gold, a), true);
            if (giftOpenT > 1.6f) giftOpenT = -1f;
        }
        if (Button(new Rect(VW / 2 - 160, VH - Safe - 70, 320, 56), "O'YNASH", true, false, 24)) GoPage(MenuPage.Play);
    }

    void DrawCollectionPage()
    {
        Overlay(0.7f);
        PageHeader("KOLLEKSIYA", MenuPage.Home);
        ProfileBar(true);
        if (menuPage != MenuPage.Collection) return;
        EnsureGiftIcons();
        int have = CollCount, all = Models.Length;
        Text(new Rect(0, 100, VW, 28), Til.F("Garajingizda {0} / {1} mashina", have, all), 22, Color.white, true);
        var pb = new Rect(VW / 2 - 300, 134, 600, 14);
        Box(pb, new Color(1f, 1f, 1f, 0.1f), 7);
        Box(new Rect(pb.x, pb.y, Mathf.Max(14f, pb.width * have / (float)all), pb.height), Gold, 7);

        // mashinalar: 5 × 2
        float cw = 212, ch = 148, gap = 12, x0 = VW / 2 - (5 * cw + 4 * gap) / 2f, y0 = 166;
        for (int m = 0; m < all; m++)
        {
            bool own = RealOwned(m);
            var r = new Rect(x0 + (m % 5) * (cw + gap), y0 + (m / 5) * (ch + gap), cw, ch);
            PanelBox(r, 16, 0.92f);
            Outline(r, own ? A(Gold, 0.55f) : new Color(1f, 1f, 1f, 0.08f), 2f, 16);
            var sp = modelSprites != null && m < modelSprites.Length ? modelSprites[m] : null;
            var cr = new Rect(r.x + 18, r.y + 12, r.width - 36, 84);
            if (sp != null) DrawCarSprite(cr, sp, own ? 1f : 0.22f);   // yo'qlari — xira
            if (!own) Icon(new Rect(cr.center.x - 16, cr.center.y - 16, 32, 32), lockTex, new Color(1f, 1f, 1f, 0.75f));
            Text(new Rect(r.x, r.y + 98, r.width, 24), Til.T(Models[m].name), 17, own ? Color.white : Muted, true);
            if (own) Text(new Rect(r.x, r.y + 120, r.width, 20), "Garajda", 13, GreenC, true, TextAnchor.MiddleCenter, false);
            else
            {
                DrawCoin(new Rect(r.center.x - 40, r.y + 122, 16, 16));
                Text(new Rect(r.center.x - 20, r.y + 120, 100, 20), Models[m].price.ToString(), 14, new Color(1f, 0.7f, 0.4f), true, TextAnchor.MiddleLeft, false);
            }
        }

        // mukofotlar
        float ry = y0 + 2 * (ch + gap) + 16, rw = 250, rg = 14, rx0 = VW / 2 - (4 * rw + 3 * rg) / 2f;
        Text(new Rect(0, ry, VW, 24), "KOLLEKSIYA MUKOFOTLARI", 17, Gold, true);
        ry += 30;
        for (int k = 0; k < CollNeed.Length; k++)
        {
            bool gold = k == CollNeed.Length - 1;
            bool done = CollClaimed(k), ready = CollReady(k);
            var r = new Rect(rx0 + k * (rw + rg), ry, rw, 120);
            PanelBox(r, 16, 0.92f);
            Outline(r, done ? A(GreenC, 0.7f) : ready ? Gold : new Color(1f, 1f, 1f, 0.1f), ready ? 3f : 2f, 16);
            Text(new Rect(r.x, r.y + 8, r.width, 24), Til.F("{0} ta mashina", CollNeedAt(k)), 18, Color.white, true);
            if (gold)
            {
                float sh = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f);
                var gc = new Rect(r.x + 18, r.y + 40, 34, 34);
                Icon(new Rect(gc.x - 10, gc.y - 10, 54, 54), glowTex, A(CarPaint.Palette[GoldPaint], 0.5f + 0.3f * sh));
                Icon(gc, circleTex, CarPaint.Palette[GoldPaint]);
                Text(new Rect(r.x + 60, r.y + 36, r.width - 66, 22), "Kolleksiya oltini", 15, Gold, true, TextAnchor.MiddleLeft, false);
                Text(new Rect(r.x + 60, r.y + 58, r.width - 66, 20), Til.F("+{0} tanga", CollCoins[k]), 14, Muted, true, TextAnchor.MiddleLeft, false);
            }
            else
            {
                DrawCoin(new Rect(r.center.x - 46, r.y + 44, 24, 24));
                Text(new Rect(r.center.x - 16, r.y + 40, 100, 32), "+" + CollCoins[k], 22, Gold, true, TextAnchor.MiddleLeft, false);
            }
            var bt = new Rect(r.x + 16, r.yMax - 42, r.width - 32, 34);
            if (done) Text(bt, "Olindi", 16, GreenC, true);
            else if (Button(bt, ready ? "OLISH" : Til.F("{0} / {1}", Mathf.Min(CollCount, CollNeedAt(k)), CollNeedAt(k)), ready, ready, 16, 12f)) ClaimColl(k);
        }
    }
}
