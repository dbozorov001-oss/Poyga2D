using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tepadan ko'rinadigan mashina rasmini (sprite) 3D modelning o'zidan chizadi — 2D va 3D ko'rinish bir xil bo'ladi.
/// Kichik dasturiy rasterizator: uchburchaklar tepadan (ortografik) chuqurlik buferi bilan bo'yaladi,
/// yorug'lik yo'nalishiga qarab soyalanadi, 2x2 namuna bilan silliqlanadi, atrofiga ingichka kontur chiziladi
/// va kapotga raqamli doira qo'yiladi.
/// </summary>
public static class CarSprite
{
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
    static readonly Vector3 Light = new Vector3(-0.35f, 0.45f, 0.82f).normalized;   // (x, y, h)
    const float HalfLen = 0.236f, HalfWid = 0.128f;   // rasmga sig'adigan maydon (model birligida)
    const int SS = 2;                                  // silliqlash: har piksel uchun SS x SS namuna

    /// <summary>style — kuzov uslubi, body — asosiy rang, accent — chiziqlar rangi, number — kapotdagi raqam (0 — raqamsiz).</summary>
    /// <summary>number: 1..99 — raqam, +100·shrift (0 klassik, 1 sport, 2 retro). sticker — Stikerlar turi, stickerCol — rangi.</summary>
    public static Sprite Get(int style, Color body, Color accent, int number, float ppu, Color? roof = null, Color? hood = null, int sticker = 0, Color stickerCol = default)
    {
        string key = style + "_" + ColorUtility.ToHtmlStringRGB(body) + "_" + ColorUtility.ToHtmlStringRGB(accent) + "_" + number + "_" + ppu.ToString("0")
                     + "_" + (roof.HasValue ? ColorUtility.ToHtmlStringRGB(roof.Value) : "-") + "_" + (hood.HasValue ? ColorUtility.ToHtmlStringRGB(hood.Value) : "-")
                     + "_" + sticker + (sticker > 0 ? ColorUtility.ToHtmlStringRGB(stickerCol) : "");
        if (cache.TryGetValue(key, out var sp) && sp != null) return sp;
        sp = Build(style, body, accent, number, ppu, roof, hood, sticker, stickerCol);
        cache[key] = sp;
        return sp;
    }

    static Sprite Build(int style, Color body, Color accent, int number, float ppu, Color? roof, Color? hood, int sticker = 0, Color stickerCol = default)
    {
        var mb = MeshBuilder.Car(style, true);
        int font = Mathf.Clamp(number / 100, 0, 2);
        number %= 100;
        int w = Mathf.CeilToInt(2f * HalfLen * ppu), h = Mathf.CeilToInt(2f * HalfWid * ppu);
        int W = w * SS, H = h * SS;
        float scale = ppu * SS;
        var col = new Color[W * H];
        var depth = new float[W * H];
        for (int i = 0; i < depth.Length; i++) depth[i] = float.NegativeInfinity;
        var tail = new Color(0.95f, 0.1f, 0.08f);

        int tris = mb.triNormal.Count;
        for (int t = 0; t < tris; t++)
        {
            Vector3 n = mb.triNormal[t];
            float nh = -n.z;                       // Unity'da yuqori — -z
            if (nh < -0.05f) continue;             // pastga qaragan yuzalar tepadan ko'rinmaydi
            int v0 = t * 3;
            // rang
            Color c;
            int g = mb.group[v0];
            if (g == MeshBuilder.AccentGroup) c = accent;
            else if (g == MeshBuilder.TailGroup) c = tail;
            else if (mb.tinted[v0] && g == MeshBuilder.RoofGroup && roof.HasValue) { float m = mb.tintMul.Count > v0 ? mb.tintMul[v0] : 1f; c = roof.Value * m; c.a = 1f; }
            else if (mb.tinted[v0] && g == MeshBuilder.HoodGroup && hood.HasValue) { float m = mb.tintMul.Count > v0 ? mb.tintMul[v0] : 1f; c = hood.Value * m; c.a = 1f; }
            else if (mb.tinted[v0]) { float m = mb.tintMul.Count > v0 ? mb.tintMul[v0] : 1f; c = new Color(Mathf.Min(1f, body.r * m), Mathf.Min(1f, body.g * m), Mathf.Min(1f, body.b * m)); }
            else c = mb.srgb[v0];
            float emis = 1f - mb.srgb[v0].a;
            Vector3 nn = new Vector3(n.x, n.y, nh);
            float lam = Mathf.Max(0f, Vector3.Dot(nn, Light));
            float shade = 0.5f + 0.55f * lam;
            // yaltiroq: tepaga qaragan yuzalarda biroz oq dog'
            float spec = Mathf.Pow(Mathf.Max(0f, Vector3.Dot(nn, (Light + Vector3.forward).normalized)), 24f) * 0.25f;
            c = new Color(Mathf.Clamp01(c.r * shade + spec + emis * 0.4f), Mathf.Clamp01(c.g * shade + spec + emis * 0.4f), Mathf.Clamp01(c.b * shade + spec + emis * 0.4f), 1f);

            Vector3 a = mb.verts[v0], b = mb.verts[v0 + 1], d = mb.verts[v0 + 2];
            Raster(col, depth, W, H, scale, a, b, d, c);
        }

        // stiker qatlami (kuzov yuzasidan biroz yuqorida — chuqurlik bo'yicha ustun keladi)
        if (sticker > 0)
        {
            var dc = Stikerlar.Build(MeshBuilder.Car(style, false), sticker, stickerCol);
            for (int t = 0; t + 2 < dc.verts.Count; t += 3)
            {
                Color c = dc.srgb[t];
                c = new Color(c.r * 0.95f, c.g * 0.95f, c.b * 0.95f, 1f);
                Raster(col, depth, W, H, scale, dc.verts[t], dc.verts[t + 1], dc.verts[t + 2], c);
            }
        }

        // namunalarni kamaytirish (silliqlash) va alfa
        var px = new Color32[w * h];
        var alpha = new float[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            Color acc = Color.clear;
            int cov = 0;
            for (int sy = 0; sy < SS; sy++)
            for (int sx = 0; sx < SS; sx++)
            {
                int i = (y * SS + sy) * W + x * SS + sx;
                if (float.IsNegativeInfinity(depth[i])) continue;
                acc += col[i];
                cov++;
            }
            float al = cov / (float)(SS * SS);
            alpha[y * w + x] = al;
            if (cov > 0) acc /= cov;
            px[y * w + x] = new Color(acc.r, acc.g, acc.b, al);
        }
        // ingichka to'q kontur — tepadan ko'rinishda mashina aniqroq ajralib turadi
        var outPx = (Color32[])px.Clone();
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int i = y * w + x;
            if (alpha[i] >= 0.99f) continue;
            float m = 0f;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int xx = x + dx, yy = y + dy;
                if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue;
                m = Mathf.Max(m, alpha[yy * w + xx]);
            }
            float oa = m * 0.75f;
            if (oa <= alpha[i]) continue;
            Color cur = px[i];
            var ink = new Color(0.05f, 0.05f, 0.07f);
            float k = alpha[i] / Mathf.Max(oa, 1e-4f);
            outPx[i] = new Color(Mathf.Lerp(ink.r, cur.r, k), Mathf.Lerp(ink.g, cur.g, k), Mathf.Lerp(ink.b, cur.b, k), oa);
        }

        // raqamli doira: kapotda (bolidda — burun ustida)
        if (number > 0)
        {
            float nx = style == 5 ? 0.11f : style == 4 ? 0.16f : 0.14f;
            float rad = (style == 5 ? 0.017f : 0.022f) * ppu;
            float cx = (nx + HalfLen) * ppu, cyTop = h * 0.5f;
            CarPaint.DrawNumberAt(outPx, w, h, cx, cyTop, rad, Mathf.Clamp(number, 1, 99), font);
        }

        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            name = "mashina_" + style,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        tex.SetPixels32(outPx);
        tex.Apply(false, true);
        var sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
        sp.name = "mashina_" + style;
        return sp;
    }

    /// <summary>Bitta uchburchakni tepadan chizadi (balandlik buferi bilan: balandrog'i ustida).</summary>
    static void Raster(Color[] col, float[] depth, int W, int H, float scale, Vector3 a, Vector3 b, Vector3 c, Color color)
    {
        // Unity koordinatasi (x, y, -h) -> piksel (u, v) va balandlik
        float ax = (a.x + HalfLen) * scale, ay = (a.y + HalfWid) * scale, ah = -a.z;
        float bx = (b.x + HalfLen) * scale, by = (b.y + HalfWid) * scale, bh = -b.z;
        float cx = (c.x + HalfLen) * scale, cy = (c.y + HalfWid) * scale, chh = -c.z;
        float area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
        if (Mathf.Abs(area) < 1e-6f) return;
        int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ax, Mathf.Min(bx, cx))));
        int x1 = Mathf.Min(W - 1, Mathf.CeilToInt(Mathf.Max(ax, Mathf.Max(bx, cx))));
        int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ay, Mathf.Min(by, cy))));
        int y1 = Mathf.Min(H - 1, Mathf.CeilToInt(Mathf.Max(ay, Mathf.Max(by, cy))));
        float inv = 1f / area;
        for (int y = y0; y <= y1; y++)
        {
            float py = y + 0.5f;
            for (int x = x0; x <= x1; x++)
            {
                float pxf = x + 0.5f;
                float w0 = ((bx - pxf) * (cy - py) - (by - py) * (cx - pxf)) * inv;
                float w1 = ((cx - pxf) * (ay - py) - (cy - py) * (ax - pxf)) * inv;
                float w2 = 1f - w0 - w1;
                if (w0 < -1e-4f || w1 < -1e-4f || w2 < -1e-4f) continue;
                float hh = w0 * ah + w1 * bh + w2 * chh;
                int i = y * W + x;
                if (hh <= depth[i]) continue;
                depth[i] = hh;
                col[i] = color;
            }
        }
    }
}
