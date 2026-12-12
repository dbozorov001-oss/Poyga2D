using UnityEngine;

/// <summary>
/// Garaj — "USLUB" bo'limi: stikerlar (har mashinaga alohida), stiker rangi, raqam shrifti, disk (g'ildirak) rangi
/// va shina tutuni rangi. Stiker 3D modelga ham, tepadan ko'rinadigan rasmga ham chiziladi.
/// </summary>
public partial class RaceManager
{
    public partial class SaveData
    {
        public int[] stickerOf;      // har mashina uchun stiker turi (0 — yo'q)
        public int stickerColSel;    // 0 — avto (kuzovga qarab oq yoki qora)
        public int numFont;          // 0 klassik, 1 sport, 2 retro
        public int wheelColSel;      // 0 — asl
        public int smokeSel;         // 0 — odatiy kulrang
    }

    const int StickerCost = 200, FontCost = 100, WheelColCost = 120, SmokeCost = 120;
    static readonly string[] FontNames = { "Klassik", "Sport", "Retro" };
    static readonly Color[] StickerColors =
    {
        new Color(0.96f, 0.96f, 0.97f), new Color(0.07f, 0.07f, 0.08f), new Color(0.9f, 0.15f, 0.12f), new Color(1f, 0.8f, 0.12f),
        new Color(0.15f, 0.45f, 1f), new Color(0.2f, 0.85f, 0.35f), new Color(1f, 0.4f, 0.75f),
    };
    static readonly Color[] WheelColors =
    {
        new Color(0.12f, 0.12f, 0.13f), new Color(1f, 0.78f, 0.25f), new Color(0.9f, 0.15f, 0.12f), new Color(0.2f, 0.5f, 1f),
        new Color(0.8f, 0.5f, 0.3f), new Color(0.97f, 0.97f, 1f), new Color(0.3f, 0.95f, 0.45f),
    };
    static readonly Color[] SmokeColors =
    {
        new Color(1f, 0.25f, 0.2f), new Color(0.25f, 0.55f, 1f), new Color(0.3f, 1f, 0.45f), new Color(0.7f, 0.35f, 1f),
        new Color(1f, 0.45f, 0.8f), new Color(1f, 0.85f, 0.2f), new Color(0.12f, 0.12f, 0.14f),
    };

    int StickerOf(int m) => save.stickerOf != null && m >= 0 && m < save.stickerOf.Length ? Mathf.Clamp(save.stickerOf[m], 0, Stikerlar.Count - 1) : 0;

    Color StickerColorOf(int m)
    {
        if (save.stickerColSel > 0 && save.stickerColSel <= StickerColors.Length) return StickerColors[save.stickerColSel - 1];
        var b = PaintColorOf(m);
        return b.r * 0.3f + b.g * 0.59f + b.b * 0.11f < 0.45f ? StickerColors[0] : StickerColors[1];   // avto: qorong'i kuzovga oq, och kuzovga qora
    }

    Color? WheelColorNow => save.wheelColSel > 0 && save.wheelColSel <= WheelColors.Length ? WheelColors[save.wheelColSel - 1] : (Color?)null;
    Color SmokeColorNow => save.smokeSel > 0 && save.smokeSel <= SmokeColors.Length ? SmokeColors[save.smokeSel - 1] : Color.clear;

    /// <summary>ApplyCustomVisuals'dan: o'yinchi mashinasiga stiker, disk va tutun rangi; botlarga — odatiy.</summary>
    void ApplyStyleVisuals()
    {
        if (cars == null) return;
        for (int i = 0; i < cars.Length; i++)
        {
            bool me = cars[i].isPlayer;
            int m = me ? save.car : -1;
            cars[i].smokeColor = me ? SmokeColorNow : Color.clear;
            if (visuals == null || i >= visuals.Length || visuals[i] == null) continue;
            visuals[i].SetSticker(me ? StickerOf(m) : 0, me ? StickerColorOf(m) : Color.white);
            visuals[i].SetWheelColor(me ? WheelColorNow : null);
        }
    }

    bool PayStyle(int cost)
    {
        if (testAllCars) return true;
        if (!Owned(save.car)) { Message("Avval mashinani sotib oling", RedC); return false; }
        if (save.coins < cost) { Message("Tanga yetarli emas", RedC); return false; }
        save.coins -= cost;
        return true;
    }

    void SetSticker(int k)
    {
        int m = save.car;
        if (StickerOf(m) == k) return;
        if (Level < StickerLevel(k)) { Message(Til.F("{0}-darajada ochiladi", StickerLevel(k)), RedC); return; }
        if (k > 0 && !PayStyle(StickerCost)) return;
        save.stickerOf = Grow(save.stickerOf, Models.Length, 0);
        save.stickerOf[m] = k;
        AfterStyleChange();
    }

    void SetStickerCol(int sel) { if (sel == save.stickerColSel) return; if (sel > 0 && !PayStyle(50)) return; save.stickerColSel = sel; AfterStyleChange(); }
    void SetFont(int f) { if (f == save.numFont) return; if (!PayStyle(FontCost)) return; save.numFont = f; AfterStyleChange(); }
    void SetWheelCol(int sel) { if (sel == save.wheelColSel) return; if (sel > 0 && !PayStyle(WheelColCost)) return; save.wheelColSel = sel; AfterStyleChange(); }
    void SetSmoke(int sel) { if (sel == save.smokeSel) return; if (sel > 0 && !PayStyle(SmokeCost)) return; save.smokeSel = sel; AfterStyleChange(); }

    void AfterStyleChange()
    {
        ApplyModels();   // 2D rasm (stiker, raqam shrifti) qayta chiziladi
        showStickerKey = "";
        WriteSave();
        Play(pickupClip);
    }

    // ---- garaj vitrinasi: stiker va disk rangi
    SortedMesh showSticker;
    string showStickerKey = "";

    void UpdateShowcaseStyle(SortedMesh car, Transform root, int style, int layer)
    {
        int m = save.car;
        string key = style + "_" + StickerOf(m) + "_" + ColorUtility.ToHtmlStringRGB(StickerColorOf(m)) + "_" + save.wheelColSel;
        if (key != showStickerKey)
        {
            showStickerKey = key;
            if (showSticker != null) { Destroy(showSticker.gameObject); showSticker = null; }
            int k = StickerOf(m);
            if (k > 0)
            {
                var b = Stikerlar.Build(MeshBuilder.Car(style, false), k, StickerColorOf(m));
                if (b.verts.Count > 0)
                {
                    showSticker = SortedMesh.Create("Vitrina_stiker", root, b, meshMat, spriteLayer);
                    showSticker.gameObject.layer = layer;
                    showSticker.ApplyLit(true);
                    showSticker.SetVisible(true);
                }
            }
            // disk rangi: faqat pastdagi va chetdagi (g'ildirak) uchlar
            car.SetBrightTint(WheelColorNow, p => -p.z < 0.085f && Mathf.Abs(p.y) > 0.07f);
        }
        if (showSticker != null) showSticker.transform.localRotation = car.transform.localRotation;
    }

    // ------------------------------------------------------------------ USLUB bo'limi
    void DrawStyleTab(Rect R)
    {
        int m = save.car;
        float y = R.y + 74;
        Text(new Rect(R.x, y, R.width, 22), Til.F("STIKER   •   {0} tanga", StickerCost), 15, Muted, true);
        y += 26;
        float bw = (R.width - 60f - 5 * 8f) / 6f;
        int cur = StickerOf(m);
        for (int k = 0; k < Stikerlar.Count; k++)
        {
            var r = new Rect(R.x + 30 + k * (bw + 8), y, bw, 54);
            if (Button(r, "", true, k == cur, 14, 12f)) SetSticker(k);
            DrawStickerIcon(new Rect(r.center.x - 15, r.y + 6, 30, 24), k, k == cur);
            Text(new Rect(r.x, r.y + 30, r.width, 22), Stikerlar.Names[k], 12, k == cur ? new Color(0.16f, 0.11f, 0.02f) : Color.white, true, TextAnchor.MiddleCenter, false);
            if (Level < StickerLevel(k))
            {
                Box(r, new Color(0.03f, 0.04f, 0.07f, 0.7f), 12);
                Text(r, Til.F("{0}-daraja", StickerLevel(k)), 12, new Color(1f, 0.7f, 0.4f), true, TextAnchor.MiddleCenter, false);
            }
        }
        y += 62;
        Text(new Rect(R.x, y, R.width, 22), "STIKER RANGI   •   50 tanga", 15, Muted, true);
        SwatchRow(R, y + 24, StickerColors, save.stickerColSel, SetStickerCol);
        y += 82;
        Text(new Rect(R.x, y, R.width, 22), Til.F("RAQAM SHRIFTI   •   {0} tanga", FontCost), 15, Muted, true);
        int f = Segmented(new Rect(R.x + 60, y + 24, R.width - 120, 38), FontNames, save.numFont, true, 16);
        if (f != save.numFont) SetFont(f);
        y += 74;
        Text(new Rect(R.x, y, R.width, 22), Til.F("DISK RANGI   •   {0} tanga", WheelColCost), 15, Muted, true);
        SwatchRow(R, y + 24, WheelColors, save.wheelColSel, SetWheelCol);
        y += 82;
        Text(new Rect(R.x, y, R.width, 22), Til.F("SHINA TUTUNI   •   {0} tanga", SmokeCost), 15, Muted, true);
        SwatchRow(R, y + 24, SmokeColors, save.smokeSel, SetSmoke);
    }

    /// <summary>Stiker tugmasidagi kichik belgi.</summary>
    void DrawStickerIcon(Rect r, int k, bool on)
    {
        Color ink = on ? new Color(0.16f, 0.11f, 0.02f) : Color.white;
        switch (k)
        {
            case 0: Text(r, "—", 18, ink, true); break;
            case 1:
                for (int i = 0; i < 4; i++) Box(new Rect(r.x + 3 + i * 6, r.y + 4 + (i % 2) * 5, 5, r.height - 8 - (i % 2) * 5), i % 2 == 0 ? new Color(1f, 0.5f, 0.1f) : new Color(1f, 0.85f, 0.2f), 2f);
                break;
            case 2: Box(new Rect(r.x + 8, r.y + 2, 5, r.height - 4), ink, 2f); Box(new Rect(r.xMax - 13, r.y + 2, 5, r.height - 4), ink, 2f); break;
            case 3: Icon(new Rect(r.center.x - 11, r.center.y - 11, 22, 22), starTex, on ? ink : Gold); break;
            case 4:
                Box(new Rect(r.center.x - 2, r.y + 2, 5, 10), ink, 1f);
                Box(new Rect(r.center.x - 6, r.y + 10, 12, 4), ink, 1f);
                Box(new Rect(r.center.x + 1, r.y + 12, 5, 10), ink, 1f);
                break;
            default:
                for (int i = 0; i < 4; i++) for (int j = 0; j < 3; j++)
                    if (((i + j) & 1) == 0) Box(new Rect(r.x + 3 + i * 6, r.y + 3 + j * 6, 6, 6), ink, 0f);
                break;
        }
    }
}
