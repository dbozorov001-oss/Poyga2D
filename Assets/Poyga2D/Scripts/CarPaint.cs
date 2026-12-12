using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Garaj: mashina rasmini qayta bo'yash va kapotdagi raqamni o'zgartirish.
/// Asl sprite (car_*.png) nusxalanadi, kuzov piksellari yangi rangga o'tkaziladi (soyalar saqlanadi),
/// kapotdagi oq doiraga tanlangan raqam chiziladi.
/// </summary>
public static class CarPaint
{
    public static readonly Color[] Palette =
    {
        new Color(0.87f, 0.19f, 0.19f),   // qizil
        new Color(0.16f, 0.43f, 0.92f),   // ko'k
        new Color(0.98f, 0.77f, 0.12f),   // sariq
        new Color(0.16f, 0.70f, 0.31f),   // yashil
        new Color(0.94f, 0.94f, 0.96f),   // oq
        new Color(0.17f, 0.17f, 0.19f),   // qora
        new Color(0.62f, 0.65f, 0.70f),   // kumush
        new Color(1.00f, 0.50f, 0.10f),   // to'q sariq
        new Color(0.98f, 0.38f, 0.65f),   // pushti
        new Color(0.55f, 0.30f, 0.90f),   // binafsha
        new Color(0.10f, 0.78f, 0.80f),   // feruza
        new Color(0.80f, 0.62f, 0.24f),   // oltin
        new Color(1.00f, 0.80f, 0.22f),   // kolleksiya oltini (hamma mashinalar yig'ilganda ochiladi)
    };
    public static readonly string[] PaletteNames =
        { "Qizil", "Ko'k", "Sariq", "Yashil", "Oq", "Qora", "Kumush", "To'q sariq", "Pushti", "Binafsha", "Feruza", "Oltin", "Kolleksiya oltini" };

    // car_*.png yaratilgandagi asosiy ranglar (cars.py bilan bir xil)
    static readonly Dictionary<string, Color> BaseColors = new Dictionary<string, Color>
    {
        { "red", new Color(222 / 255f, 48 / 255f, 48 / 255f) },
        { "blue", new Color(40 / 255f, 110 / 255f, 235 / 255f) },
        { "yellow", new Color(250 / 255f, 196 / 255f, 30 / 255f) },
        { "green", new Color(40 / 255f, 180 / 255f, 80 / 255f) },
    };

    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
    static readonly Dictionary<Texture2D, Color32[]> sourcePixels = new Dictionary<Texture2D, Color32[]>();

    /// <summary>paint: -1 — asl rang; number: 0 — asl raqam.</summary>
    public static Sprite Get(Sprite src, string modelKey, int paint, int number)
    {
        if (src == null) return null;
        if (paint < 0 && number <= 0) return src;
        string key = src.name + "_" + modelKey + "_" + paint + "_" + number;
        if (cache.TryGetValue(key, out var sp) && sp != null) return sp;
        if (cache.Count > 32) Clear();
        sp = Build(src, modelKey, paint, number);
        cache[key] = sp != null ? sp : src;
        return cache[key];
    }

    public static void Clear()
    {
        foreach (var s in cache.Values)
        {
            if (s == null || s.texture == null) continue;
            if (s.name.StartsWith("bo'yalgan_"))
            {
                Object.Destroy(s.texture);
                Object.Destroy(s);
            }
        }
        cache.Clear();
    }

    static Color32[] ReadAll(Texture2D tex)
    {
        if (sourcePixels.TryGetValue(tex, out var px) && px != null) return px;
        try
        {
            if (tex.isReadable) px = tex.GetPixels32();
        }
        catch { px = null; }
        if (px == null)
        {
            // o'qib bo'lmaydigan tekstura: GPU orqali nusxalaymiz
            var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            Graphics.Blit(tex, rt);
            RenderTexture.active = rt;
            var tmp = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
            tmp.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0, false);
            tmp.Apply(false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            px = tmp.GetPixels32();
            Object.Destroy(tmp);
        }
        sourcePixels[tex] = px;
        return px;
    }

    static Sprite Build(Sprite src, string modelKey, int paint, int number)
    {
        var tex = src.texture;
        var all = ReadAll(tex);
        var tr = src.textureRect;
        int ox = Mathf.RoundToInt(tr.x), oy = Mathf.RoundToInt(tr.y);
        int w = Mathf.RoundToInt(tr.width), h = Mathf.RoundToInt(tr.height);
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            System.Array.Copy(all, (oy + y) * tex.width + ox, px, y * w, w);

        // rasm o'lchami 320x192 bo'lmasa ham koordinatalar nisbat bilan hisoblanadi
        float sx = w / 320f, sy = h / 192f;

        if (paint >= 0 && paint < Palette.Length && BaseColors.TryGetValue(modelKey ?? "", out var baseCol))
        {
            // har piksel = alfa*asosiy_rang + beta*kulrang (soya va yaltiroq) deb yechiladi,
            // so'ng alfa*yangi_rang + beta*kulrang bilan almashtiriladi
            Vector3 b = new Vector3(baseCol.r, baseCol.g, baseCol.b);
            float bb = Vector3.Dot(b, b), bg = b.x + b.y + b.z, gg = 3f, det = bb * gg - bg * bg;
            Color target = Palette[paint];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                var c = px[i];
                if (c.a == 0) continue;
                float ix = (x + 0.5f) / sx, iy = (h - y - 0.5f) / sy;   // cars.py koordinatasi (y pastga)
                if (Excluded(ix, iy)) continue;
                Vector3 p = new Vector3(c.r / 255f, c.g / 255f, c.b / 255f);
                float bp = Vector3.Dot(b, p), gp = p.x + p.y + p.z;
                float al = (bp * gg - bg * gp) / det, be = (bb * gp - bg * bp) / det;
                float res = (p - b * al - Vector3.one * be).magnitude;
                float lo = ix >= 117f && ix <= 167f && iy >= 61f && iy <= 131f ? 0.25f : 0.04f;   // tom yaltirog'i
                float wgt = Mathf.Clamp01(1f - (res - lo) / 0.1f) * Mathf.Clamp01((al - 0.12f) / 0.1f);
                if (wgt <= 0f) continue;
                Color nc = new Color(Mathf.Clamp01(target.r * al + be), Mathf.Clamp01(target.g * al + be), Mathf.Clamp01(target.b * al + be));
                Color fc = Color.Lerp(new Color(p.x, p.y, p.z), nc, wgt);
                px[i] = new Color32((byte)(fc.r * 255f + 0.5f), (byte)(fc.g * 255f + 0.5f), (byte)(fc.b * 255f + 0.5f), c.a);
            }
        }

        if (number > 0) DrawNumber(px, w, h, sx, sy, Mathf.Clamp(number, 1, 99));

        var nt = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            name = "bo'yalgan_" + src.name,
            filterMode = tex.filterMode,
            wrapMode = TextureWrapMode.Clamp
        };
        nt.SetPixels32(px);
        nt.Apply(false, true);
        var pivot = new Vector2(src.pivot.x / src.rect.width, src.pivot.y / src.rect.height);
        var sp = Sprite.Create(nt, new Rect(0, 0, w, h), pivot, src.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        sp.name = "bo'yalgan_" + src.name;
        return sp;
    }

    // oynalar va chiroqlar bo'yalmaydi (cars.py dagi shakllar)
    static readonly Vector2[] Windshield = { new Vector2(170, 52), new Vector2(222, 62), new Vector2(226, 96), new Vector2(222, 130), new Vector2(170, 140), new Vector2(176, 96) };
    static readonly Vector2[] RearWindow = { new Vector2(84, 62), new Vector2(112, 56), new Vector2(116, 96), new Vector2(112, 136), new Vector2(84, 130) };
    static readonly Rect[] Lights = { Rect.MinMaxRect(282, 52, 297, 71), Rect.MinMaxRect(282, 120, 297, 139), Rect.MinMaxRect(30, 46, 39, 67), Rect.MinMaxRect(30, 124, 39, 145) };

    static bool Excluded(float x, float y)
    {
        var v = new Vector2(x, y);
        foreach (var r in Lights) if (r.Contains(v)) return true;
        return InPoly(Windshield, v) || InPoly(RearWindow, v);
    }

    static bool InPoly(Vector2[] poly, Vector2 p)
    {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                inside = !inside;
        return inside;
    }

    // ---- raqam: kapotdagi doira (markaz 258,96, radius 18 — rasm koordinatasida)
    // 7 segmentli raqamlar: a tepa, b o'ng-tepa, c o'ng-past, d past, e chap-past, f chap-tepa, g o'rta
    static readonly int[] Segs = { 0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F };

    /// <summary>Raqamli oq doira: markaz (cx, cyTop — tepadan o'lchanadi) va radius pikselda.</summary>
    /// <summary>font: 0 — klassik (oq doira, qora raqam), 1 — sport (qiya, doirasiz, oq raqam qora hoshiyada), 2 — retro (qora doira, sariq raqam).</summary>
    public static void DrawNumberAt(Color32[] px, int w, int h, float cx, float cyTop, float rad, int number, int font = 0) =>
        DrawNumber(px, w, h, 1f, 1f, number, cx, cyTop, rad, font);

    static void DrawNumber(Color32[] px, int w, int h, float sx, float sy, int number, float cx = 258f, float cy = 96f, float rad = 18.5f, int font = 0)
    {
        string s = number.ToString();
        if (font == 1) { DrawNumberSport(px, w, h, sx, sy, s, cx, cy, rad); return; }
        float dh = (s.Length == 1 ? 20f : 17f) * rad / 18.5f;       // raqam balandligi
        float dw = dh * 0.56f, gap = dh * 0.22f, th = dh * 0.16f;
        float total = s.Length * dw + (s.Length - 1) * gap;
        var white = new Color(0.97f, 0.97f, 0.97f);
        var ink = new Color(0.08f, 0.08f, 0.1f);
        int x0 = Mathf.FloorToInt((cx - rad - 2) * sx), x1 = Mathf.CeilToInt((cx + rad + 2) * sx);
        int y0 = Mathf.FloorToInt((cy - rad - 2) * sy), y1 = Mathf.CeilToInt((cy + rad + 2) * sy);
        for (int iy = y0; iy <= y1; iy++)
        for (int ix = x0; ix <= x1; ix++)
        {
            if (ix < 0 || ix >= w || iy < 0 || iy >= h) continue;
            int i = (h - 1 - iy) * w + ix;
            // 2x2 namuna bilan silliqlash
            float cov = 0f, ink4 = 0f;
            for (int q = 0; q < 4; q++)
            {
                float u = (ix + 0.25f + 0.5f * (q & 1)) / sx;
                float v = (iy + 0.25f + 0.5f * (q >> 1)) / sy;
                float dx = u - cx, dy = v - cy;
                if (dx * dx + dy * dy > rad * rad) continue;
                cov += 0.25f;
                // raqam ichidami
                float lx = u - (cx - total / 2f);
                float ly = v - (cy - dh / 2f);            // 0 — tepada (rasm koordinatasi pastga)
                for (int d = 0; d < s.Length; d++)
                {
                    float gx = lx - d * (dw + gap);
                    if (gx < -th || gx > dw + th) continue;
                    if (InDigit(Segs[s[d] - '0'], gx, ly, dw, dh, th)) { ink4 += 0.25f; break; }
                }
            }
            if (cov <= 0f) continue;
            var c = px[i];
            Color oc = new Color(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f);
            Color fill = font == 2 ? Color.Lerp(new Color(0.08f, 0.08f, 0.1f), new Color(1f, 0.78f, 0.15f), ink4 / cov)   // retro: qora doira, sariq raqam
                                   : Color.Lerp(white, ink, ink4 / cov);
            Color fc = Color.Lerp(oc, fill, cov);
            fc.a = Mathf.Max(oc.a, cov);
            px[i] = fc;
        }
    }

    /// <summary>Sport shrifti: doirasiz, qiya (kursiv) katta oq raqam, qora hoshiya bilan.</summary>
    static void DrawNumberSport(Color32[] px, int w, int h, float sx, float sy, string s, float cx, float cy, float rad)
    {
        float dh = (s.Length == 1 ? 26f : 22f) * rad / 18.5f;
        float dw = dh * 0.55f, gap = dh * 0.2f, th = dh * 0.17f;
        float total = s.Length * dw + (s.Length - 1) * gap;
        float R = rad * 1.45f;
        int x0 = Mathf.FloorToInt((cx - R) * sx), x1 = Mathf.CeilToInt((cx + R) * sx);
        int y0 = Mathf.FloorToInt((cy - R) * sy), y1 = Mathf.CeilToInt((cy + R) * sy);
        for (int iy = y0; iy <= y1; iy++)
        for (int ix = x0; ix <= x1; ix++)
        {
            if (ix < 0 || ix >= w || iy < 0 || iy >= h) continue;
            int i = (h - 1 - iy) * w + ix;
            var c = px[i];
            if (c.a < 128) continue;                         // faqat kuzov ustida
            float inner = 0f, outer = 0f;
            for (int q = 0; q < 4; q++)
            {
                float u = (ix + 0.25f + 0.5f * (q & 1)) / sx;
                float v = (iy + 0.25f + 0.5f * (q >> 1)) / sy;
                float ly = v - (cy - dh / 2f);
                float lx = u - (cx - total / 2f) + (ly - dh / 2f) * 0.28f;   // kursiv
                for (int d = 0; d < s.Length; d++)
                {
                    float gx = lx - d * (dw + gap);
                    if (gx < -th * 1.6f || gx > dw + th * 1.6f) continue;
                    int m = Segs[s[d] - '0'];
                    if (InDigit(m, gx, ly, dw, dh, th)) { inner += 0.25f; outer += 0.25f; break; }
                    if (InDigit(m, gx, ly, dw, dh, th * 2.1f)) { outer += 0.25f; break; }
                }
            }
            if (outer <= 0f) continue;
            Color oc = new Color(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f);
            Color fc = Color.Lerp(oc, new Color(0.06f, 0.06f, 0.08f), outer);
            fc = Color.Lerp(fc, new Color(0.98f, 0.98f, 0.98f), inner);
            fc.a = oc.a;
            px[i] = fc;
        }
    }

    static bool InDigit(int mask, float x, float y, float w, float h, float t)
    {
        float m = h / 2f;
        bool H(float yy, float xa, float xb) => Mathf.Abs(y - yy) <= t / 2f && x >= xa && x <= xb;
        bool V(float xx, float ya, float yb) => Mathf.Abs(x - xx) <= t / 2f && y >= ya && y <= yb;
        if ((mask & 0x01) != 0 && H(0f, 0f, w)) return true;        // a
        if ((mask & 0x02) != 0 && V(w, 0f, m)) return true;         // b
        if ((mask & 0x04) != 0 && V(w, m, h)) return true;          // c
        if ((mask & 0x08) != 0 && H(h, 0f, w)) return true;         // d
        if ((mask & 0x10) != 0 && V(0f, m, h)) return true;         // e
        if ((mask & 0x20) != 0 && V(0f, 0f, m)) return true;        // f
        if ((mask & 0x40) != 0 && H(m, 0f, w)) return true;         // g
        return false;
    }
}
