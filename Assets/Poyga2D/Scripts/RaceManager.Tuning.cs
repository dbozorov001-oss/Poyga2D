using UnityEngine;

/// <summary>
/// Garajning TYUNING bo'limi — har bir mashina uchun alohida: kuzov (Lochin'da 3 xil), disklar (asl + 4 xil),
/// GT qanot (o'z qanoti bo'lmagan mashinalarda) va oyna tonirovkasi. Har bir qism bir marta tanga bilan sotib olinadi,
/// keyin bepul almashtiriladi; ba'zilari ozgina kuch ham beradi.
/// </summary>
public partial class RaceManager
{
    public partial class SaveData
    {
        public int garageVer;      // 2 — 6 ta yangi mashinali garaj
        public int[] tBody, tRim, tGlass, tOwned;
        public bool[] tWing, tExhaust;
        // eski (bitta muskul-kar uchun) — faqat ko'chirish uchun o'qiladi
        public int kitBody, kitRim, kitOwned;
        public bool kitSpoiler;
    }

    static readonly string[] KitBodyNames = { "Klassik", "Sport", "Street" };
    static readonly int[] KitBodyCost = { 0, 700, 1100 };
    static readonly string[] RimNames = { "Asl", "Klassik", "Yulduz", "Turbo", "Krom" };
    static readonly int[] RimCost = { 0, 250, 350, 450, 550 };
    static readonly string[] GlassNames = { "Asl", "Qora", "Ko'k", "Oltin" };
    static readonly int[] GlassCost = { 0, 150, 200, 250 };
    const int WingCost = 500, ExhaustCost = 600;
    const int ExhaustBit = 11;
    bool TExh(int m) => save.tExhaust != null && m >= 0 && m < save.tExhaust.Length && save.tExhaust[m];

    static int BodyBit(int i) => i == 0 ? -1 : i;          // 1, 2
    static int RimBit(int i) => i == 0 ? -1 : 2 + i;       // 3..6
    const int WingBit = 7;
    static int GlassBit(int i) => i == 0 ? -1 : 7 + i;     // 8..10

    int TV(int[] a, int m) => a != null && m >= 0 && m < a.Length ? a[m] : 0;
    bool TW(int m) => save.tWing != null && m >= 0 && m < save.tWing.Length && save.tWing[m];
    int CarIdOf(int model) => Models[Mathf.Clamp(model, 0, Models.Length - 1)].style;

    /// <summary>Disklar ro'yxati: Lochin'ning asl diski "Klassik" bilan bir xil — u yerda Klassik ko'rsatilmaydi.</summary>
    int[] RimOptions(int model) => CarIdOf(model) == 0 ? new[] { 0, 2, 3, 4 } : new[] { 0, 1, 2, 3, 4 };

    /// <summary>O'yinchi tanlagan tyuning bilan ko'rinish.</summary>
    int StyleOf(int model)
    {
        if (!CarModels3D.Available) return 0;
        int car = CarIdOf(model);
        return CarModels3D.Style(car, TV(save.tBody, model), TV(save.tRim, model), TW(model) && CarModels3D.WingAllowed(car), TV(save.tGlass, model));
    }

    /// <summary>Raqiblar uchun: tyuningsiz.</summary>
    int DefaultStyleOf(int model) => CarModels3D.Available ? CarModels3D.Style(CarIdOf(model), 0, 0, false, 0) : 0;

    bool KitOwned(int model, int bit) => bit < 0 || testAllCars || (TV(save.tOwned, model) & (1 << bit)) != 0;

    /// <summary>Tyuningdan qo'shimcha kuch: stat — 0 tezlik, 1 tezlanish, 2 boshqaruv.</summary>
    float KitBonus(int model, int stat)
    {
        float b = 0f;
        int body = TV(save.tBody, model), rim = TV(save.tRim, model);
        if (stat == 0) b += body == 1 ? 0.02f : body == 2 ? 0.03f : 0f;
        if (stat == 1) b += (body == 2 ? 0.02f : 0f) + rim * 0.005f;
        if (stat == 2) b += rim * 0.005f + (TW(model) && CarModels3D.WingAllowed(CarIdOf(model)) ? 0.03f : 0f);
        return 1f + b;
    }

    static int[] Grow(int[] a, int n, int def = 0)
    {
        var r = new int[n];
        for (int i = 0; i < n; i++) r[i] = a != null && i < a.Length ? a[i] : def;
        return r;
    }

    /// <summary>
    /// Eski garajdan (8 ta oddiy mashina + Lochin) yangisiga o'tish: Lochin va uning yaxshilashlari saqlanadi,
    /// olib tashlangan mashinalarga sarflangan tangalar (mashina narxi va yaxshilashlar) qaytariladi.
    /// </summary>
    void MigrateGarage()
    {
        if (save.garageVer == 2) RemoveOldCars();
        if (save.garageVer >= 2) return;
        int[] oldPrice = { 0, 0, 0, 0, 900, 1200, 1800, 2500, 0 };
        int refund = 0;
        bool had = save.owned != null && save.owned.Length >= 5;   // eski garaj bo'lganmi
        if (had)
        {
            for (int i = 0; i < 8; i++)
            {
                if (save.owned != null && i < save.owned.Length && save.owned[i] != 0 && i < oldPrice.Length) refund += oldPrice[i];
                for (int s = 0; s < 3; s++)
                {
                    int lvl = save.upg != null && i * 3 + s < save.upg.Length ? save.upg[i * 3 + s] : 0;
                    for (int l = 0; l < lvl; l++) refund += UpgCost(l);
                }
            }
        }
        var upg = new int[Models.Length * 3];
        var paint = new int[Models.Length];
        for (int i = 0; i < paint.Length; i++) paint[i] = -1;
        if (save.upg != null && save.upg.Length >= 27) System.Array.Copy(save.upg, 24, upg, 0, 3);   // Lochin (eski 8-o'rin)
        if (save.paint != null && save.paint.Length >= 9) paint[0] = save.paint[8];
        save.upg = upg;
        save.paint = paint;
        save.owned = new int[Models.Length];
        save.owned[0] = 1;
        save.car = 0;
        // Lochin tyuningi
        save.tBody = new int[Models.Length];
        save.tRim = new int[Models.Length];
        save.tGlass = new int[Models.Length];
        save.tOwned = new int[Models.Length];
        save.tWing = new bool[Models.Length];
        save.tBody[0] = Mathf.Clamp(save.kitBody, 0, 2);
        save.tRim[0] = save.kitRim > 0 ? Mathf.Clamp(save.kitRim + 1, 2, 4) : 0;
        save.tWing[0] = save.kitSpoiler;
        int bits = 0;
        if ((save.kitOwned & 2) != 0) bits |= 1 << 1;
        if ((save.kitOwned & 4) != 0) bits |= 1 << 2;
        for (int k = 1; k <= 3; k++) if ((save.kitOwned & (1 << (3 + k))) != 0) bits |= 1 << RimBit(k + 1);
        if ((save.kitOwned & (1 << 7)) != 0) bits |= 1 << WingBit;
        save.tOwned[0] = bits;
        save.coins += refund;
        save.garageVer = 3;   // yangi garaj darrov hozirgi ro'yxat bo'yicha
        if (refund > 0) Debug.Log("Poyga2D: garaj yangilandi, qaytarilgan tangalar: " + refund);
    }

    /// <summary>
    /// 3-versiya: "Pushti Shamol" (eski 6-o'rin) va "Kelajak" (eski 8-o'rin) garajdan olib tashlandi —
    /// mashinalarga bog'liq ma'lumotlar (yaxshilash, rang, sotib olinganlar, tyuning) siljitiladi.
    /// Ular sotib olingan bo'lsa, narxi (va yaxshilashlari) qaytariladi.
    /// </summary>
    void RemoveOldCars()
    {
        int[] removed = { 6, 8 };
        int[] price = { 700, 1000 };
        int refund = 0;
        for (int k = 0; k < removed.Length; k++)
        {
            int m = removed[k];
            if (save.owned != null && m < save.owned.Length && save.owned[m] != 0) refund += price[k];
            for (int st = 0; st < 3; st++)
            {
                int lvl = save.upg != null && m * 3 + st < save.upg.Length ? save.upg[m * 3 + st] : 0;
                for (int l = 0; l < lvl; l++) refund += UpgCost(l);
            }
        }
        int[] Drop(int[] a, int stride)
        {
            if (a == null) return null;
            var list = new System.Collections.Generic.List<int>();
            for (int i = 0; i < a.Length; i++)
            {
                int m = i / stride;
                if (System.Array.IndexOf(removed, m) >= 0) continue;
                list.Add(a[i]);
            }
            return list.ToArray();
        }
        save.upg = Drop(save.upg, 3);
        save.paint = Drop(save.paint, 1);
        save.owned = Drop(save.owned, 1);
        save.tBody = Drop(save.tBody, 1);
        save.tRim = Drop(save.tRim, 1);
        save.tGlass = Drop(save.tGlass, 1);
        save.tOwned = Drop(save.tOwned, 1);
        if (save.tWing != null)
        {
            var w = new System.Collections.Generic.List<bool>();
            for (int i = 0; i < save.tWing.Length; i++) if (System.Array.IndexOf(removed, i) < 0) w.Add(save.tWing[i]);
            save.tWing = w.ToArray();
        }
        if (System.Array.IndexOf(removed, save.car) >= 0) save.car = 0;
        else save.car -= save.car > 8 ? 2 : save.car > 6 ? 1 : 0;
        save.coins += refund;
        save.garageVer = 3;
    }

    void ValidateKit()
    {
        int n = Models.Length;
        if (save.car < 0 || save.car >= n || (!testAllCars && !Owned(save.car))) save.car = 0;   // sotib olinmagan mashina tanlanib qolmasin
        save.tBody = Grow(save.tBody, n);
        save.tRim = Grow(save.tRim, n);
        save.tGlass = Grow(save.tGlass, n);
        save.tOwned = Grow(save.tOwned, n);
        save.roofPaint = Grow(save.roofPaint, n, -1);
        save.hoodPaint = Grow(save.hoodPaint, n, -1);
        if (save.tExhaust == null || save.tExhaust.Length < n)
        {
            var e = new bool[n];
            if (save.tExhaust != null) System.Array.Copy(save.tExhaust, e, save.tExhaust.Length);
            save.tExhaust = e;
        }
        if (save.tWing == null || save.tWing.Length < n)
        {
            var w = new bool[n];
            if (save.tWing != null) System.Array.Copy(save.tWing, w, save.tWing.Length);
            save.tWing = w;
        }
        for (int m = 0; m < n; m++)
        {
            int car = CarIdOf(m);
            save.tBody[m] = Mathf.Clamp(save.tBody[m], 0, CarModels3D.BodyCount(car) - 1);
            save.tRim[m] = Mathf.Clamp(save.tRim[m], 0, 4);
            save.tGlass[m] = Mathf.Clamp(save.tGlass[m], 0, GlassNames.Length - 1);
            if (!KitOwned(m, BodyBit(save.tBody[m]))) save.tBody[m] = 0;
            if (!KitOwned(m, RimBit(save.tRim[m])) || System.Array.IndexOf(RimOptions(m), save.tRim[m]) < 0) save.tRim[m] = 0;
            if (!KitOwned(m, GlassBit(save.tGlass[m]))) save.tGlass[m] = 0;
            if (save.tExhaust[m] && !KitOwned(m, ExhaustBit)) save.tExhaust[m] = false;
            if (save.tWing[m] && (!KitOwned(m, WingBit) || !CarModels3D.WingAllowed(car))) save.tWing[m] = false;
        }
    }

    bool TryKit(int m, int bit, int cost)
    {
        if (KitOwned(m, bit)) return true;
        if (save.coins < cost) { Message("Tanga yetarli emas", RedC); return false; }
        save.coins -= cost;
        save.tOwned[m] |= 1 << bit;
        Message("Yangi qism o'rnatildi!", GreenC);
        return true;
    }

    void KitChanged()
    {
        ApplyModels();
        WriteSave();
        Play(pickupClip);
    }

    bool KitCard(Rect r, string name, string sub, bool owned, bool selected, int cost)
    {
        bool click = Button(r, "", true, false, 16, 14f);
        Text(new Rect(r.x, r.y + 2, r.width, 22), name, 16, Color.white, true);
        if (selected)
            Text(new Rect(r.x, r.y + 23, r.width, 18), "O'rnatilgan", 12, GreenC, true);
        else if (owned)
            Text(new Rect(r.x, r.y + 23, r.width, 18), "Bor — tanlash", 12, Muted, true);
        else
        {
            bool can = save.coins >= cost;
            float tw = 24f + cost.ToString().Length * 10f;
            float x0 = r.center.x - tw / 2f;
            DrawCoin(new Rect(x0, r.y + 25, 15, 15));
            Text(new Rect(x0 + 19, r.y + 23, tw, 18), cost.ToString(), 14, can ? Gold : new Color(1f, 0.62f, 0.58f), true, TextAnchor.MiddleLeft, false);
        }
        if (!string.IsNullOrEmpty(sub))
            Text(new Rect(r.x + 4, r.y + 41, r.width - 8, 13), sub, 10, A(Muted, 0.9f), false, TextAnchor.MiddleCenter);
        if (selected) Outline(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), Gold, 3f, 16f);
        return click;
    }

    /// <summary>Garajning TYUNING bo'limi.</summary>
    void DrawTuning(Rect R)
    {
        int m = save.car;
        if (!Owned(m)) { Text(new Rect(R.x, R.y + 200, R.width, 40), "Avval mashinani sotib oling", 20, RedC, true); return; }
        int car = CarIdOf(m);
        float y = R.y + 72;
        float x0 = R.x + 24, w = R.width - 48;
        const float CH = 56f, SEC = 84f;

        int nb = CarModels3D.BodyCount(car);
        if (nb > 1)
        {
            Text(new Rect(R.x, y, R.width, 20), "KUZOV", 14, Muted, true);
            float cw = (w - (nb - 1) * 10f) / nb;
            for (int i = 0; i < nb; i++)
            {
                string sub = i == 1 ? "+2% tezlik" : i == 2 ? "+3% tezlik, +2% tezlanish" : "asl";
                if (KitCard(new Rect(x0 + i * (cw + 10f), y + 22, cw, CH), KitBodyNames[Mathf.Min(i, KitBodyNames.Length - 1)], sub, KitOwned(m, BodyBit(i)), TV(save.tBody, m) == i, KitBodyCost[Mathf.Min(i, KitBodyCost.Length - 1)])
                    && TV(save.tBody, m) != i && TryKit(m, BodyBit(i), KitBodyCost[i]))
                { save.tBody[m] = i; KitChanged(); }
            }
            y += SEC;
        }

        var rims = RimOptions(m);
        Text(new Rect(R.x, y, R.width, 20), "DISKLAR", 14, Muted, true);
        {
            float cw = (w - (rims.Length - 1) * 8f) / rims.Length;
            for (int k = 0; k < rims.Length; k++)
            {
                int i = rims[k];
                string sub = i == 0 ? "asl" : Til.F("+{0}%", (i * 0.5f).ToString("0.#"));
                if (KitCard(new Rect(x0 + k * (cw + 8f), y + 22, cw, CH), RimNames[i], sub, KitOwned(m, RimBit(i)), TV(save.tRim, m) == i, RimCost[i])
                    && TV(save.tRim, m) != i && TryKit(m, RimBit(i), RimCost[i]))
                { save.tRim[m] = i; KitChanged(); }
            }
        }
        y += SEC;

        if (CarModels3D.WingAllowed(car))
        {
            Text(new Rect(R.x, y, R.width, 20), "QANOT", 14, Muted, true);
            float cw = (w - 10f) / 2f;
            if (KitCard(new Rect(x0, y + 22, cw, CH), "Qanotsiz", "asl", true, !TW(m), 0) && TW(m)) { save.tWing[m] = false; KitChanged(); }
            if (KitCard(new Rect(x0 + cw + 10f, y + 22, cw, CH), "GT qanot", "+3% boshqaruv", KitOwned(m, WingBit), TW(m), WingCost)
                && !TW(m) && TryKit(m, WingBit, WingCost))
            { save.tWing[m] = true; KitChanged(); }
            y += SEC;
        }

        Text(new Rect(R.x, y, R.width, 20), "CHIQINDI QUVURI", 14, Muted, true);
        {
            float cw = (w - 10f) / 2f;
            if (KitCard(new Rect(x0, y + 22, cw, CH), "Oddiy", "asl", true, !TExh(m), 0) && TExh(m)) { save.tExhaust[m] = false; KitChanged(); }
            if (KitCard(new Rect(x0 + cw + 10f, y + 22, cw, CH), "Sport quvur", "kuchli ovoz, quvurdan olov", KitOwned(m, ExhaustBit), TExh(m), ExhaustCost)
                && !TExh(m) && TryKit(m, ExhaustBit, ExhaustCost))
            { save.tExhaust[m] = true; KitChanged(); }
        }
        y += SEC;

        Text(new Rect(R.x, y, R.width, 20), "OYNALAR (TONIROVKA)", 14, Muted, true);
        {
            int n = GlassNames.Length;
            float cw = (w - (n - 1) * 8f) / n;
            for (int i = 0; i < n; i++)
            {
                var r = new Rect(x0 + i * (cw + 8f), y + 22, cw, CH);
                if (KitCard(r, GlassNames[i], "", KitOwned(m, GlassBit(i)), TV(save.tGlass, m) == i, GlassCost[i])
                    && TV(save.tGlass, m) != i && TryKit(m, GlassBit(i), GlassCost[i]))
                { save.tGlass[m] = i; KitChanged(); }
                Box(new Rect(r.x + 8, r.yMax - 9, r.width - 16, 4), CarModels3D.GlassTints[i] * 1.6f, 2);
            }
        }
    }
}
