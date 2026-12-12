using UnityEngine;

/// <summary>
/// Garajdagi bezaklar: mashina tagidagi neon yorug'lik va nitro olovi rangi (o'yinchining barcha mashinalari uchun).
/// Neon tepadan ko'rinishda — yumshoq rangli dog', 3D da — o'zi yonadigan plastina va yerga tushadigan yorug'lik.
/// </summary>
public partial class RaceManager
{
    public partial class SaveData
    {
        public int neonSel;    // 0 — yo'q, 1.. — NeonColors[sel-1]
        public int nitroSel;   // 0 — odatiy olov, 1.. — NitroColors[sel-1]
        public int[] roofPaint, hoodPaint;   // har mashina uchun tom va kapot rangi (CarPaint.Palette indeksi, -1 — kuzov rangida)
    }

    int paintZone;   // garajda bo'yalayotgan joy: 0 kuzov, 1 kapot, 2 tom

    int ZonePaint(int m, int zone)
    {
        var a = zone == 1 ? save.hoodPaint : save.roofPaint;
        return a != null && m >= 0 && m < a.Length ? a[m] : -1;
    }

    Color? RoofColorOf(int m) { int p = ZonePaint(m, 2); return p >= 0 && p < CarPaint.Palette.Length ? CarPaint.Palette[p] : (Color?)null; }
    Color? HoodColorOf(int m) { int p = ZonePaint(m, 1); return p >= 0 && p < CarPaint.Palette.Length ? CarPaint.Palette[p] : (Color?)null; }

    /// <summary>Ikkinchi rang: Lochin'da kapot alohida (qora) qism — kapot rangi shu qismga beriladi.</summary>
    Color AccentOf(int m)
    {
        var h = HoodColorOf(m);
        return h.HasValue && Models[m].style == 0 ? h.Value : Models[m].accent;
    }

    void SetZonePaint(int zone, int paint)
    {
        int m = save.car;
        if (ZonePaint(m, zone) == paint) return;
        if (!Owned(m)) { Message("Avval mashinani sotib oling", RedC); return; }
        if (paint == GoldPaint && !GoldUnlocked) { Message("Kolleksiyani to'plang: hamma mashinalar kerak", Gold); return; }
        if (paint >= 0 && !testAllCars)
        {
            if (save.coins < PaintCost) { Message("Tanga yetarli emas", RedC); return; }
            save.coins -= PaintCost;
        }
        int n = Models.Length;
        save.roofPaint = Grow(save.roofPaint, n, -1);
        save.hoodPaint = Grow(save.hoodPaint, n, -1);
        (zone == 1 ? save.hoodPaint : save.roofPaint)[m] = paint;
        ApplyModels();
        WriteSave();
        Play(pickupClip);
    }

    static readonly Color[] NeonColors =
    {
        new Color(0.1f, 0.9f, 1f), new Color(1f, 0.2f, 0.85f), new Color(0.25f, 1f, 0.35f), new Color(1f, 0.15f, 0.15f),
        new Color(0.25f, 0.4f, 1f), new Color(1f, 0.85f, 0.15f), new Color(0.95f, 0.95f, 1f),
    };
    static readonly Color[] NitroColors =
    {
        new Color(0.3f, 0.6f, 1f), new Color(0.3f, 1f, 0.4f), new Color(0.7f, 0.3f, 1f),
        new Color(1f, 0.35f, 0.75f), new Color(1f, 0.2f, 0.15f), new Color(0.9f, 0.95f, 1f),
    };
    const int NeonCost = 150, NitroColCost = 100;
    int garageTab;

    Color NeonColor => save.neonSel > 0 ? NeonColors[Mathf.Clamp(save.neonSel - 1, 0, NeonColors.Length - 1)] : Color.clear;
    Color NitroColor => save.nitroSel > 0 ? NitroColors[Mathf.Clamp(save.nitroSel - 1, 0, NitroColors.Length - 1)] : Color.clear;

    /// <summary>Rang tanlash qatori: birinchi doira — "yo'q"/"odatiy", qolganlari ranglar. sel — 0 yoki rang+1.</summary>
    void SwatchRow(Rect R, float y, Color[] colors, int sel, System.Action<int> pick)
    {
        int n = colors.Length + 1;
        float sw = 46f, sg = 12f;
        float x0 = R.center.x - (n * sw + (n - 1) * sg) / 2f;
        for (int i = 0; i < n; i++)
        {
            var sr = new Rect(x0 + i * (sw + sg), y, sw, sw);
            if (Button(sr, "", true, false, 16, sw / 2f)) pick(i);
            var inner = new Rect(sr.x + 6, sr.y + 6, sw - 12, sw - 12);
            if (i == 0)
            {
                Icon(inner, circleTex, new Color(0.3f, 0.32f, 0.38f));
                Text(inner, "—", 18, Color.white, true);
            }
            else
            {
                Icon(new Rect(inner.x - 4, inner.y - 4, inner.width + 8, inner.height + 8), glowTex, A(colors[i - 1], 0.6f));
                Icon(inner, circleTex, colors[i - 1]);
            }
            if (i == sel) Outline(new Rect(sr.x - 4, sr.y - 4, sw + 8, sw + 8), Gold, 3f, (sw + 8) / 2f);
        }
    }

    void SetNeon(int sel)
    {
        if (sel == save.neonSel) return;
        if (sel > 0 && !testAllCars)   // F10 sinov rejimida (faqat muharrirda) bepul
        {
            if (save.coins < NeonCost) { Message("Tanga yetarli emas", RedC); return; }
            save.coins -= NeonCost;
        }
        save.neonSel = sel;
        ApplyCustomVisuals();
        WriteSave();
        Play(pickupClip);
    }

    void SetNitroColor(int sel)
    {
        if (sel == save.nitroSel) return;
        if (sel > 0 && !testAllCars)
        {
            if (save.coins < NitroColCost) { Message("Tanga yetarli emas", RedC); return; }
            save.coins -= NitroColCost;
        }
        save.nitroSel = sel;
        ApplyCustomVisuals();
        WriteSave();
        Play(pickupClip);
    }

    /// <summary>O'yinchi mashinasiga neon va nitro rangini, botlarga — odatiy ko'rinishni beradi.</summary>
    void ApplyCustomVisuals()
    {
        if (cars == null) return;
        save.neonSel = Mathf.Clamp(save.neonSel, 0, NeonColors.Length);
        save.nitroSel = Mathf.Clamp(save.nitroSel, 0, NitroColors.Length);
        CarVisual.NeonLights = save.graphics >= 1;
        for (int i = 0; i < cars.Length; i++)
        {
            bool me = cars[i].isPlayer;
            cars[i].nitroColor = me ? NitroColor : Color.clear;
            if (visuals != null && i < visuals.Length && visuals[i] != null)
                visuals[i].SetNeon(me ? NeonColor : Color.clear, me && save.neonSel > 0);
        }
        ApplyStyleVisuals();
    }
}
