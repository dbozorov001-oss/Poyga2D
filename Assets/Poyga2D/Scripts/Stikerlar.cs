using UnityEngine;

/// <summary>
/// Mashina stikerlari: kuzov ustki yuzasiga "yopishtirilgan" yupqa qatlam (olov, poyga chiziqlari, yulduz, chaqmoq, shaxmat).
/// Qatlam mashina modelining o'z yuzasi bo'yicha quriladi (har nuqtada balandlik — vertikal nur bilan), shuning uchun
/// istalgan kuzov shakliga mos tushadi. Ham 3D modelga, ham tepadan ko'rinadigan 2D rasmga qo'shiladi.
/// </summary>
public static class Stikerlar
{
    public static readonly string[] Names = { "Yo'q", "Olov", "Chiziqlar", "Yulduz", "Chaqmoq", "Shaxmat" };
    public const int Count = 6;

    /// <summary>Model yuzasining (x, y) nuqtadagi eng yuqori balandligi (h, yuqoriga musbat); topilmasa -1.</summary>
    public static float Top(MeshBuilder mb, float x, float y)
    {
        float best = -1f;
        var vs = mb.verts;
        for (int i = 0; i + 2 < vs.Count; i += 3)
        {
            Vector3 a = vs[i], b = vs[i + 1], c = vs[i + 2];
            if (x < Mathf.Min(a.x, Mathf.Min(b.x, c.x)) || x > Mathf.Max(a.x, Mathf.Max(b.x, c.x))) continue;
            if (y < Mathf.Min(a.y, Mathf.Min(b.y, c.y)) || y > Mathf.Max(a.y, Mathf.Max(b.y, c.y))) continue;
            float d = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
            if (Mathf.Abs(d) < 1e-10f) continue;
            float w0 = ((b.y - c.y) * (x - c.x) + (c.x - b.x) * (y - c.y)) / d;
            float w1 = ((c.y - a.y) * (x - c.x) + (a.x - c.x) * (y - c.y)) / d;
            float w2 = 1f - w0 - w1;
            if (w0 < -1e-4f || w1 < -1e-4f || w2 < -1e-4f) continue;
            float h = -(w0 * a.z + w1 * b.z + w2 * c.z);
            if (h > best) best = h;
        }
        return best;
    }

    /// <summary>Stiker qatlami. car — mashina modeli (MeshBuilder.Car(style, false)), col — stiker rangi.</summary>
    public static MeshBuilder Build(MeshBuilder car, int kind, Color col)
    {
        var b = new MeshBuilder();
        if (kind <= 0 || car == null || car.verts.Count < 3) return b;
        float minX = float.MaxValue, maxX = float.MinValue, maxY = 0f;
        foreach (var v in car.verts) { minX = Mathf.Min(minX, v.x); maxX = Mathf.Max(maxX, v.x); maxY = Mathf.Max(maxY, Mathf.Abs(v.y)); }
        float L = maxX - minX;
        float hw = maxY * 0.86f;

        // hudud: (x0..x1, -yw..yw) va naqsh funksiyasi: (s — oldidan orqaga 0..1, v — chapdan o'ngga -1..1) → rang yoki null
        float x0, x1, yw;
        System.Func<float, float, Color?> pat;
        switch (kind)
        {
            case 1:   // olov: kapot old tomonidan orqaga yonib boruvchi tillar
                x1 = maxX - 0.015f; x0 = maxX - 0.42f * L; yw = hw;
                pat = (s, v) =>
                {
                    float tongue = 0.42f + 0.5f * Mathf.Pow(Mathf.Abs(Mathf.Sin(v * 7.3f + 0.6f)), 0.7f) * (1f - 0.35f * Mathf.Abs(v));
                    if (s > tongue) return null;
                    float k = s / tongue;
                    return k < 0.45f ? Color.Lerp(new Color(1f, 0.92f, 0.3f), new Color(1f, 0.55f, 0.1f), k / 0.45f)
                                     : Color.Lerp(new Color(1f, 0.55f, 0.1f), new Color(0.85f, 0.12f, 0.06f), (k - 0.45f) / 0.55f);
                };
                break;
            case 2:   // poyga chiziqlari: butun uzunlik bo'ylab ikkita keng chiziq
                x1 = maxX - 0.01f; x0 = minX + 0.01f; yw = hw;
                pat = (s, v) => { float a = Mathf.Abs(v); return a > 0.07f && a < 0.3f ? col : (Color?)null; };
                break;
            case 3:   // yulduz: tom o'rtasida
            {
                float cx = minX + 0.47f * L, r = 0.042f;
                x0 = cx - r; x1 = cx + r; yw = r;
                pat = (s, v) =>
                {
                    float px = (0.5f - s) * 2f * r, py = v * r;      // markazdan
                    float ang = Mathf.Atan2(py, px), d = Mathf.Sqrt(px * px + py * py) / r;
                    float sector = Mathf.Repeat(ang + Mathf.PI / 2f, 2f * Mathf.PI / 5f) / (2f * Mathf.PI / 5f);
                    float lim = Mathf.Lerp(1f, 0.42f, Mathf.Abs(sector - 0.5f) * 2f);   // 5 uchli yulduz
                    return d < Mathf.Lerp(0.42f, 1f, 1f - Mathf.Abs(sector - 0.5f) * 2f) ? col : (Color?)null;
                };
                break;
            }
            case 4:   // chaqmoq: kapot bo'ylab siniq chiziq
                x1 = maxX - 0.03f; x0 = maxX - 0.48f * L; yw = hw * 0.7f;
                pat = (s, v) =>
                {
                    // uch bo'g'inli zigzag
                    float zig = s < 0.4f ? Mathf.Lerp(-0.5f, 0.35f, s / 0.4f) : s < 0.6f ? Mathf.Lerp(0.35f, -0.25f, (s - 0.4f) / 0.2f) : Mathf.Lerp(-0.25f, 0.5f, (s - 0.6f) / 0.4f);
                    float th = 0.13f * (1f - s * 0.55f);
                    return Mathf.Abs(v - zig) < th ? col : (Color?)null;
                };
                break;
            default:  // shaxmat: o'rtadan bo'ylama shaxmat yo'lak
                x1 = maxX - 0.01f; x0 = minX + 0.01f; yw = hw * 0.36f;
                pat = (s, v) =>
                {
                    int cx = Mathf.FloorToInt(s * L / 0.026f), cy = Mathf.FloorToInt((v + 1f) * 2f);
                    return ((cx + cy) & 1) == 0 ? col : new Color(0.06f, 0.06f, 0.07f);
                };
                break;
        }

        // to'r: tugunlarda yuza balandligi
        const float cell = 0.006f;
        int nx = Mathf.Max(2, Mathf.CeilToInt((x1 - x0) / cell)), ny = Mathf.Max(2, Mathf.CeilToInt(2f * yw / cell));
        var hgt = new float[(nx + 1) * (ny + 1)];
        for (int j = 0; j <= ny; j++)
        for (int i = 0; i <= nx; i++)
            hgt[j * (nx + 1) + i] = Top(car, Mathf.Lerp(x1, x0, i / (float)nx), Mathf.Lerp(-yw, yw, j / (float)ny));
        const float lift = 0.0014f;
        for (int j = 0; j < ny; j++)
        for (int i = 0; i < nx; i++)
        {
            float s = (i + 0.5f) / nx, v = ((j + 0.5f) / ny) * 2f - 1f;
            var c = pat(s, v);
            if (!c.HasValue) continue;
            float h00 = hgt[j * (nx + 1) + i], h10 = hgt[j * (nx + 1) + i + 1], h01 = hgt[(j + 1) * (nx + 1) + i], h11 = hgt[(j + 1) * (nx + 1) + i + 1];
            if (h00 <= 0f || h10 <= 0f || h01 <= 0f || h11 <= 0f) continue;
            if (Mathf.Max(Mathf.Max(h00, h10), Mathf.Max(h01, h11)) - Mathf.Min(Mathf.Min(h00, h10), Mathf.Min(h01, h11)) > 0.02f) continue;   // keskin pog'ona (yon devor) — o'tkazib yuboriladi
            float xa = Mathf.Lerp(x1, x0, i / (float)nx), xb = Mathf.Lerp(x1, x0, (i + 1) / (float)nx);
            float ya = Mathf.Lerp(-yw, yw, j / (float)ny), yb = Mathf.Lerp(-yw, yw, (j + 1) / (float)ny);
            var p00 = new Vector3(xa, ya, h00 + lift); var p10 = new Vector3(xb, ya, h10 + lift);
            var p11 = new Vector3(xb, yb, h11 + lift); var p01 = new Vector3(xa, yb, h01 + lift);
            var ctr = (p00 + p10 + p11 + p01) / 4f - new Vector3(0f, 0f, 1f);   // markaz pastda — normal yuqoriga
            b.Face(new[] { p00, p10, p11, p01 }, c.Value, false, ctr);
        }
        return b;
    }
}
