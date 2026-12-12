using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kod bilan quriladigan past poligonli 3D modellar (mashina, daraxt, tosh) va ularni chizish.
/// Koordinatalar: x — oldinga, y — chapga, h — yuqoriga; Unity'da (x, y, -h), chunki kamera z&lt;0 tomonda.
/// Loyiha 2D renderer'da ishlagani uchun chuqurlik buferi o'rniga har kadrda uchburchaklar kameradan
/// uzoqligi bo'yicha saralanadi (painter's algorithm) va orqa tomonlar tashlab yuboriladi.
/// </summary>
public class MeshBuilder
{
    static readonly Vector3 Light = new Vector3(-0.35f, 0.45f, 0.82f).normalized;   // (x, y, h)

    public readonly List<Vector3> verts = new List<Vector3>();
    public readonly List<Color> colors = new List<Color>();
    public readonly List<float> shade = new List<float>();
    public readonly List<bool> tinted = new List<bool>();    // true — mashina rangi bilan bo'yaladi
    public readonly List<Color> rawColors = new List<Color>();   // soyasiz rang (3D yoritishda ishlatiladi)
    public readonly List<int> group = new List<int>();
    public readonly List<Color> srgb = new List<Color>();       // asl (sRGB) rang, alfa = 1 - emis — 2D rasm chizish uchun          // qism guruhi (1 — stop-chiroqlar), har vertex uchun
    public readonly List<Vector3> triNormal = new List<Vector3>();
    public readonly List<Vector3> vnorm = new List<Vector3>();   // ixtiyoriy: har vertex normali (tayyor modellarda silliq yuzalar uchun)
    public readonly List<float> tintMul = new List<float>();     // bo'yoq yorqinligi ko'paytuvchisi (1 — o'zgarmaydi)
    /// <summary>Keyingi yuzalar uchun: guruh va o'z-o'zidan yonish (0..1; 3D shaderda vertex alfa = 1 - emis).</summary>
    public int curGroup;
    public float curEmis;
    public readonly List<Vector3> triCenter = new List<Vector3>();

    static Vector3 U(Vector3 p) => new Vector3(p.x, p.y, -p.z);   // (x, y, h) -> Unity

    /// <summary>Mesh vertex ranglari rang fazosiga o'tkazilmaydi — Linear loyihada qo'lda o'tkazamiz.</summary>
    public static Color ToSpace(Color c) =>
        QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;

    /// <summary>Qavariq ko'pburchak yuzasi. center — qism markazi (normalni tashqariga burish uchun).</summary>
    public void Face(IList<Vector3> pts, Color col, bool tint, Vector3 center)
    {
        if (pts.Count < 3) return;
        Vector3 n = Vector3.Cross(pts[1] - pts[0], pts[2] - pts[0]);
        if (n.sqrMagnitude < 1e-12f) return;
        n.Normalize();
        Vector3 fc = Vector3.zero;
        foreach (var p in pts) fc += p;
        fc /= pts.Count;
        if (Vector3.Dot(n, fc - center) < 0f) n = -n;
        float s = 0.5f + 0.5f * Mathf.Max(0f, Vector3.Dot(n, Light));
        for (int i = 1; i < pts.Count - 1; i++)
        {
            Vector3 a = pts[0], b = pts[i], c = pts[i + 1];
            verts.Add(U(a)); verts.Add(U(b)); verts.Add(U(c));
            for (int k = 0; k < 3; k++)
            {
                shade.Add(s);
                tinted.Add(tint);
                tintMul.Add(1f);
                var rc = tint ? Color.white : ToSpace(new Color(col.r, col.g, col.b, 1f));
                rc.a = 1f - curEmis;
                rawColors.Add(rc);
                srgb.Add(new Color(tint ? 1f : col.r, tint ? 1f : col.g, tint ? 1f : col.b, 1f - curEmis));
                group.Add(curGroup);
                colors.Add(tint ? ToSpace(new Color(s, s, s, 1f)) : ToSpace(new Color(col.r * s, col.g * s, col.b * s, 1f)));
            }
            triNormal.Add(U(n));
            triCenter.Add(U((a + b + c) / 3f));
        }
    }

    /// <summary>Tayyor modeldan bitta uchburchak (x, y, h koordinatalarida), har vertex o'z normali va rangi bilan.</summary>
    public void AddTri(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Color ca, Color cb, Color cc,
                       bool tint, float ma, float mbm, float mc)
    {
        Vector3 n = Vector3.Cross(b - a, c - a);
        if (n.sqrMagnitude < 1e-14f) return;
        n.Normalize();
        if (Vector3.Dot(n, na + nb + nc) < 0f) n = -n;
        float s = 0.5f + 0.5f * Mathf.Max(0f, Vector3.Dot(n, Light));
        var P = new[] { a, b, c };
        var N = new[] { na, nb, nc };
        var C = new[] { ca, cb, cc };
        var M = new[] { ma, mbm, mc };
        for (int k = 0; k < 3; k++)
        {
            var col = C[k];
            float m = tint ? M[k] : 1f;
            verts.Add(U(P[k]));
            vnorm.Add(U(N[k].sqrMagnitude > 0.01f ? N[k].normalized : n));
            shade.Add(s);
            tinted.Add(tint);
            tintMul.Add(m);
            var rc = tint ? ToSpace(new Color(m, m, m, 1f)) : ToSpace(new Color(col.r, col.g, col.b, 1f));
            rc.a = 1f - curEmis;
            rawColors.Add(rc);
            srgb.Add(new Color(tint ? 1f : col.r, tint ? 1f : col.g, tint ? 1f : col.b, 1f - curEmis));
            group.Add(curGroup);
            colors.Add(tint ? ToSpace(new Color(s * m, s * m, s * m, 1f)) : ToSpace(new Color(col.r * s, col.g * s, col.b * s, 1f)));
        }
        triNormal.Add(U(n));
        triCenter.Add(U((a + b + c) / 3f));
    }

    /// <summary>Pastki va ustki konturlar orasidagi devorlar (+ ixtiyoriy ustki qopqoq).</summary>
    public void Prism(IList<Vector2> bot, IList<Vector2> top, float hb, float ht, Color col, bool tint, Vector3 center,
                      bool cap = true, System.Func<int, Color?> sideColor = null)
    {
        int n = bot.Count;
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            Color c = col;
            bool t = tint;
            var sc = sideColor?.Invoke(i);
            if (sc.HasValue) { c = sc.Value; t = false; }
            Face(new[] { V(bot[i], hb), V(bot[j], hb), V(top[j], ht), V(top[i], ht) }, c, t, center);
        }
        if (cap)
        {
            var capPts = new Vector3[n];
            for (int i = 0; i < n; i++) capPts[i] = V(top[i], ht);
            Face(capPts, col, tint, center);
        }
    }

    public void Box(float x0, float x1, float y0, float y1, float h0, float h1, Color col, bool tint = false)
    {
        var r = new[] { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };
        Prism(r, r, h0, h1, col, tint, new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, (h0 + h1) / 2f));
        // pastki yuza kerak emas (hech qachon ko'rinmaydi)
    }

    /// <summary>Y o'qi bo'ylab silindr (g'ildirak) + tashqi tomonda disk.</summary>
    public void WheelY(float cx, float cy, float cz, float r, float w, Color tire, Color hub, int seg = 10, float hubFrac = 0.55f)
    {
        var c = new Vector3(cx, cy, cz);
        float y0 = cy - w / 2f, y1 = cy + w / 2f;
        var ring = new Vector2[seg];
        for (int k = 0; k < seg; k++)
        {
            float a = 2f * Mathf.PI * k / seg;
            ring[k] = new Vector2(cx + r * Mathf.Cos(a), cz + r * Mathf.Sin(a));
        }
        for (int k = 0; k < seg; k++)
        {
            var a = ring[k];
            var b = ring[(k + 1) % seg];
            Face(new[] { new Vector3(a.x, y0, a.y), new Vector3(b.x, y0, b.y), new Vector3(b.x, y1, b.y), new Vector3(a.x, y1, a.y) }, tire, false, c);
        }
        float outY = cy > 0 ? y1 : y0, inY = cy > 0 ? y0 : y1;
        var o = new Vector3[seg];
        var inn = new Vector3[seg];
        var h = new Vector3[seg];
        float hy = outY + (cy > 0 ? 0.002f : -0.002f);
        for (int k = 0; k < seg; k++)
        {
            o[k] = new Vector3(ring[k].x, outY, ring[k].y);
            inn[k] = new Vector3(ring[k].x, inY, ring[k].y);
            float a = 2f * Mathf.PI * k / seg;
            h[k] = new Vector3(cx + r * hubFrac * Mathf.Cos(a), hy, cz + r * hubFrac * Mathf.Sin(a));
        }
        Face(o, tire, false, c);
        Face(inn, tire, false, c);
        Face(h, hub, false, c);
    }

    /// <summary>Konus (yoki kesik konus) — qarag'ay qatlamlari, daraxt tanasi.</summary>
    public void Cone(float cx, float cy, float h0, float r0, float h1, float r1, Color col, int seg = 8, float rot = 0f)
    {
        var c = new Vector3(cx, cy, (h0 + h1) / 2f);
        var bot = new Vector2[seg];
        var top = new Vector2[seg];
        for (int k = 0; k < seg; k++)
        {
            float a = rot + 2f * Mathf.PI * k / seg;
            bot[k] = new Vector2(cx + r0 * Mathf.Cos(a), cy + r0 * Mathf.Sin(a));
            top[k] = new Vector2(cx + r1 * Mathf.Cos(a), cy + r1 * Mathf.Sin(a));
        }
        if (r1 < 1e-4f)
        {
            var apex = new Vector3(cx, cy, h1);
            for (int k = 0; k < seg; k++)
            {
                int j = (k + 1) % seg;
                Face(new[] { V(bot[k], h0), V(bot[j], h0), apex }, col, false, c);
            }
        }
        else Prism(bot, top, h0, h1, col, false, c, true);
    }

    /// <summary>Past poligonli "shar" (halqalar), sx/sy/sz — cho'zish; jitter — notekislik (tosh, butun daraxt).</summary>
    public void Blob(Vector3 center, float sx, float sy, float sz, Color col, int seg, int rings, float jitter, int seed)
    {
        var rnd = new System.Random(seed);
        var pts = new Vector3[rings + 1, seg];
        for (int i = 0; i <= rings; i++)
        {
            float phi = Mathf.PI * i / rings;               // 0 — tepa, PI — past
            for (int k = 0; k < seg; k++)
            {
                float th = 2f * Mathf.PI * (k + (i % 2) * 0.5f) / seg;
                float j = (i == 0 || i == rings) ? 1f : 1f + ((float)rnd.NextDouble() * 2f - 1f) * jitter;
                pts[i, k] = center + new Vector3(Mathf.Sin(phi) * Mathf.Cos(th) * sx * j, Mathf.Sin(phi) * Mathf.Sin(th) * sy * j, Mathf.Cos(phi) * sz * j);
            }
        }
        for (int i = 0; i < rings; i++)
        for (int k = 0; k < seg; k++)
        {
            int k2 = (k + 1) % seg;
            if (i == 0) Face(new[] { pts[0, 0], pts[1, k], pts[1, k2] }, col, false, center);
            else if (i == rings - 1) Face(new[] { pts[i, k], pts[i + 1, 0], pts[i, k2] }, col, false, center);
            else
            {
                Face(new[] { pts[i, k], pts[i + 1, k], pts[i, k2] }, col, false, center);
                Face(new[] { pts[i, k2], pts[i + 1, k], pts[i + 1, k2] }, col, false, center);
            }
        }
    }

    static Vector3 V(Vector2 p, float h) => new Vector3(p.x, p.y, h);

    // ------------------------------------------------------------------ modellar
    static List<Vector2> Mirror(params Vector2[] half)
    {
        var l = new List<Vector2>(half);
        for (int i = half.Length - 1; i >= 0; i--)
            if (Mathf.Abs(half[i].y) > 1e-5f) l.Add(new Vector2(half[i].x, -half[i].y));
        return l;
    }

    // ------------------------------------------------------------------ poyga mashinasi
    // Kuzov ko'ndalang kesimlar bo'yicha "cho'zib" quriladi: har x nuqtada kesim (eni, yon devor, qanot va kapot balandligi),
    // g'ildiraklar ustida kesimga arka o'yiladi. Kabina alohida, egilgan old/orqa oyna va ustunlar bilan.
    // Jadval: x, yarim eni W, yon devor tepasi, qanot (yelka) tepasi, o'rta (kapot/tom osti) tepasi.
    static readonly float[,] KeysGT =
    {
        {  0.208f, 0.055f, 0.024f, 0.030f, 0.030f },
        {  0.198f, 0.082f, 0.030f, 0.040f, 0.038f },
        {  0.180f, 0.097f, 0.036f, 0.052f, 0.044f },
        {  0.150f, 0.105f, 0.044f, 0.068f, 0.049f },
        {  0.115f, 0.107f, 0.048f, 0.073f, 0.052f },
        {  0.080f, 0.104f, 0.048f, 0.066f, 0.055f },
        {  0.050f, 0.100f, 0.048f, 0.062f, 0.059f },
        {  0.000f, 0.099f, 0.049f, 0.062f, 0.061f },
        { -0.050f, 0.102f, 0.050f, 0.066f, 0.063f },
        { -0.090f, 0.107f, 0.052f, 0.074f, 0.065f },
        { -0.115f, 0.108f, 0.052f, 0.077f, 0.066f },
        { -0.150f, 0.106f, 0.051f, 0.073f, 0.066f },
        { -0.180f, 0.100f, 0.048f, 0.066f, 0.064f },
        { -0.200f, 0.090f, 0.044f, 0.060f, 0.060f },
        { -0.208f, 0.080f, 0.040f, 0.054f, 0.055f },
    };

    // Ko'k Bo'ron — past, keng prototip: baland qanotlar, past kapot, tor kabina
    static readonly float[,] KeysProto =
    {
        {  0.210f, 0.060f, 0.022f, 0.028f, 0.028f },
        {  0.195f, 0.090f, 0.028f, 0.042f, 0.033f },
        {  0.170f, 0.103f, 0.036f, 0.064f, 0.037f },
        {  0.115f, 0.108f, 0.043f, 0.077f, 0.041f },
        {  0.070f, 0.104f, 0.043f, 0.070f, 0.045f },
        {  0.030f, 0.098f, 0.043f, 0.062f, 0.049f },
        { -0.020f, 0.098f, 0.044f, 0.064f, 0.051f },
        { -0.070f, 0.104f, 0.046f, 0.074f, 0.053f },
        { -0.115f, 0.109f, 0.047f, 0.079f, 0.055f },
        { -0.160f, 0.108f, 0.046f, 0.075f, 0.055f },
        { -0.190f, 0.104f, 0.044f, 0.069f, 0.054f },
        { -0.210f, 0.096f, 0.040f, 0.061f, 0.050f },
    };
    // Sariq Ari — ixcham xetchbek (ralli): baland tom, to'mtoq orqa
    static readonly float[,] KeysHatch =
    {
        {  0.205f, 0.070f, 0.030f, 0.040f, 0.040f },
        {  0.190f, 0.092f, 0.038f, 0.050f, 0.048f },
        {  0.150f, 0.102f, 0.046f, 0.068f, 0.058f },
        {  0.115f, 0.105f, 0.048f, 0.073f, 0.060f },
        {  0.070f, 0.102f, 0.050f, 0.068f, 0.064f },
        {  0.000f, 0.100f, 0.052f, 0.068f, 0.068f },
        { -0.115f, 0.105f, 0.052f, 0.075f, 0.070f },
        { -0.170f, 0.102f, 0.050f, 0.071f, 0.070f },
        { -0.200f, 0.096f, 0.048f, 0.067f, 0.066f },
        { -0.208f, 0.090f, 0.046f, 0.063f, 0.062f },
    };
    // Yashil Ilon — ochiq tomli rodster: uzun kapot, ingichka kuzov
    static readonly float[,] KeysRoadster =
    {
        {  0.210f, 0.050f, 0.022f, 0.028f, 0.028f },
        {  0.195f, 0.078f, 0.028f, 0.038f, 0.034f },
        {  0.170f, 0.095f, 0.034f, 0.054f, 0.040f },
        {  0.115f, 0.104f, 0.044f, 0.072f, 0.046f },
        {  0.060f, 0.098f, 0.046f, 0.062f, 0.050f },
        {  0.000f, 0.095f, 0.046f, 0.058f, 0.054f },
        { -0.060f, 0.098f, 0.047f, 0.062f, 0.056f },
        { -0.115f, 0.105f, 0.048f, 0.074f, 0.058f },
        { -0.170f, 0.100f, 0.046f, 0.066f, 0.058f },
        { -0.208f, 0.084f, 0.040f, 0.054f, 0.052f },
    };

    // Qora Burgut — muscle car: uzun baland kapot, qisqa orqa, to'mtoq burun
    static readonly float[,] KeysMuscle =
    {
        {  0.210f, 0.088f, 0.034f, 0.050f, 0.050f },
        {  0.200f, 0.098f, 0.040f, 0.058f, 0.056f },
        {  0.160f, 0.104f, 0.046f, 0.068f, 0.060f },
        {  0.115f, 0.107f, 0.050f, 0.074f, 0.062f },
        {  0.060f, 0.104f, 0.052f, 0.070f, 0.064f },
        {  0.000f, 0.102f, 0.052f, 0.068f, 0.066f },
        { -0.060f, 0.104f, 0.053f, 0.070f, 0.067f },
        { -0.115f, 0.108f, 0.054f, 0.076f, 0.068f },
        { -0.170f, 0.106f, 0.053f, 0.073f, 0.068f },
        { -0.208f, 0.100f, 0.050f, 0.068f, 0.066f },
    };
    // Oq Kometa — Formula bolidi: ingichka tana, ochiq g'ildiraklar
    static readonly float[,] KeysFormula =
    {
        {  0.215f, 0.014f, 0.016f, 0.020f, 0.022f },
        {  0.180f, 0.022f, 0.020f, 0.028f, 0.030f },
        {  0.120f, 0.030f, 0.022f, 0.036f, 0.040f },
        {  0.060f, 0.040f, 0.028f, 0.046f, 0.050f },
        {  0.020f, 0.050f, 0.032f, 0.050f, 0.056f },
        { -0.040f, 0.056f, 0.032f, 0.052f, 0.060f },
        { -0.100f, 0.050f, 0.030f, 0.050f, 0.062f },
        { -0.150f, 0.040f, 0.028f, 0.044f, 0.050f },
        { -0.200f, 0.030f, 0.024f, 0.036f, 0.036f },
        { -0.212f, 0.024f, 0.020f, 0.030f, 0.030f },
    };
    // Binafsha Yulduz — pona shaklidagi giperkar: juda past burun, orqaga ko'tariladi
    static readonly float[,] KeysWedge =
    {
        {  0.215f, 0.070f, 0.018f, 0.022f, 0.022f },
        {  0.190f, 0.092f, 0.022f, 0.034f, 0.030f },
        {  0.150f, 0.104f, 0.030f, 0.054f, 0.036f },
        {  0.115f, 0.107f, 0.034f, 0.068f, 0.040f },
        {  0.060f, 0.104f, 0.038f, 0.062f, 0.046f },
        {  0.000f, 0.104f, 0.042f, 0.064f, 0.052f },
        { -0.060f, 0.108f, 0.046f, 0.072f, 0.058f },
        { -0.115f, 0.110f, 0.048f, 0.078f, 0.062f },
        { -0.170f, 0.108f, 0.048f, 0.074f, 0.064f },
        { -0.210f, 0.104f, 0.046f, 0.068f, 0.064f },
    };
    // Feruza Drift — 80-yillar uslubidagi kupe: tekis yonlar, keng qanotlar
    static readonly float[,] KeysRetro =
    {
        {  0.208f, 0.084f, 0.030f, 0.046f, 0.046f },
        {  0.196f, 0.096f, 0.036f, 0.052f, 0.050f },
        {  0.160f, 0.104f, 0.044f, 0.064f, 0.054f },
        {  0.115f, 0.108f, 0.046f, 0.071f, 0.056f },
        {  0.060f, 0.102f, 0.048f, 0.062f, 0.058f },
        {  0.000f, 0.100f, 0.048f, 0.060f, 0.060f },
        { -0.060f, 0.102f, 0.048f, 0.062f, 0.062f },
        { -0.115f, 0.108f, 0.050f, 0.073f, 0.064f },
        { -0.170f, 0.104f, 0.048f, 0.066f, 0.064f },
        { -0.208f, 0.096f, 0.046f, 0.062f, 0.062f },
    };

    public const int StyleCount = 8;
    static float[,] BodyKeys = KeysGT;
    static bool archOn = true;   // bolidda (ochiq g'ildiraklar) arka o'yilmaydi
    static float[,] KeysOf(int style)
    {
        switch (style)
        {
            case 1: return KeysProto;
            case 2: return KeysHatch;
            case 3: return KeysRoadster;
            case 4: return KeysMuscle;
            case 5: return KeysFormula;
            case 6: return KeysWedge;
            case 7: return KeysRetro;
            default: return KeysGT;
        }
    }

    static float KeyAt(float x, int col)
    {
        int n = BodyKeys.GetLength(0);
        if (x >= BodyKeys[0, 0]) return BodyKeys[0, col];
        for (int i = 0; i + 1 < n; i++)
        {
            float x0 = BodyKeys[i, 0], x1 = BodyKeys[i + 1, 0];
            if (x <= x0 && x >= x1)
            {
                float t = (x0 - x) / (x0 - x1);
                t = t * t * (3f - 2f * t);
                return Mathf.Lerp(BodyKeys[i, col], BodyKeys[i + 1, col], t);
            }
        }
        return BodyKeys[n - 1, col];
    }

    const float BodyBottom = 0.014f, ArchTop = 0.07f, ArchR = 0.043f;

    static float ArchAt(float x)
    {
        float a = BodyBottom;
        foreach (float xw in new[] { WheelX, -WheelX })
        {
            float dx = Mathf.Abs(x - xw) / ArchR;
            if (dx < 1f) a = Mathf.Max(a, BodyBottom + (ArchTop - BodyBottom) * Mathf.Sqrt(1f - dx * dx));
        }
        return a;
    }

    /// <summary>Kuzov kesimining o'ng yarmi (y, h): pastki o'rtadan tashqariga, yuqoriga va tepa o'rtagacha (soat strelkasiga teskari).</summary>
    static Vector2[] BodySection(float x)
    {
        float W = KeyAt(x, 1), hsh = KeyAt(x, 2), hf = KeyAt(x, 3), hc = KeyAt(x, 4);
        float hb = BodyBottom + Mathf.Max(0f, x - 0.19f) * 0.3f;
        float a = archOn ? Mathf.Max(hb, ArchAt(x)) : hb;
        float win = Mathf.Min(0.074f, W * 0.75f);
        float h4 = Mathf.Max(a, hb + (hsh - hb) * 0.45f);
        float h5 = Mathf.Max(h4 + 0.002f, hsh);
        float h6 = Mathf.Max(h5 + 0.003f, hf - 0.006f);
        float h7 = Mathf.Max(h6 + 0.001f, hf);
        float h9 = Mathf.Min(h7, hc);
        return new[]
        {
            new Vector2(0f, hb), new Vector2(win, hb), new Vector2(win, a), new Vector2(W * 0.985f, a),
            new Vector2(W, h4), new Vector2(W, h5), new Vector2(W * 0.94f, h6), new Vector2(W * 0.83f, h7),
            new Vector2(W * 0.6f, (h7 + h9) * 0.5f), new Vector2(0.028f, h9), new Vector2(0.012f, h9 + 0.0006f), new Vector2(0f, h9 + 0.001f)
        };
    }

    /// <summary>Kesimlar halqasi: o'ng yarim + chap yarim (teskari tartibda, y manfiy). Natija soat strelkasiga teskari.</summary>
    static List<Vector2> Ring(Vector2[] half, bool closedBottom)
    {
        var r = new List<Vector2>(half);
        for (int i = half.Length - 2; i >= (closedBottom ? 1 : 0); i--) r.Add(new Vector2(-half[i].x, half[i].y));
        return r;
    }

    /// <summary>Ikki kesim orasidagi to'rtburchaklar. colorOf(halqa qirrasi indeksi, segment) — rang, bo'yaladimi, yonish.</summary>
    void Loft(float x0, List<Vector2> r0, float x1, List<Vector2> r1, bool closed, System.Func<int, (Color c, bool tint, float emis, int grp)> colorOf)
    {
        int n = r0.Count, edges = closed ? n : n - 1;
        for (int k = 0; k < edges; k++)
        {
            int k2 = (k + 1) % n;
            var pa = new Vector3(x0, r0[k].x, r0[k].y);
            var pb = new Vector3(x0, r0[k2].x, r0[k2].y);
            var pc = new Vector3(x1, r1[k2].x, r1[k2].y);
            var pd = new Vector3(x1, r1[k].x, r1[k].y);
            Vector2 e = (r0[k2] - r0[k]) + (r1[k2] - r1[k]);
            if (e.sqrMagnitude < 1e-10f) continue;
            Vector2 outward = new Vector2(e.y, -e.x).normalized;   // soat strelkasiga teskari halqa uchun tashqi normal
            var mid = (pa + pb + pc + pd) * 0.25f;
            var inside = mid - new Vector3(0f, outward.x, outward.y) * 0.01f;
            var (c, t, em, g) = colorOf(k);
            curEmis = em;
            curGroup = g;
            // to'rtburchak ikkita uchburchakka (yassi bo'lmasligi mumkin)
            Face(new[] { pa, pb, pc }, c, t, inside);
            Face(new[] { pa, pc, pd }, c, t, inside);
            curEmis = 0f;
            curGroup = 0;
        }
    }

    /// <summary>Kesim tepasidagi balandlik (y bo'yicha) — faralar kabi detallarni sirtga yopishtirish uchun.</summary>
    static float SurfaceH(float x, float y)
    {
        var s = BodySection(x);
        y = Mathf.Abs(y);
        for (int i = 11; i > 5; i--)
            if (y >= s[i].x && y <= s[i - 1].x)
            {
                float t = (y - s[i].x) / Mathf.Max(1e-5f, s[i - 1].x - s[i].x);
                return Mathf.Lerp(s[i].y, s[i - 1].y, t);
            }
        return s[5].y;
    }

    /// <summary>Yopiq kabina: kesimlar bo'ylab old oyna, tom, orqa oyna, yon oynalar va ustunlar.</summary>
    static void Cabin(MeshBuilder b, float[] cx, float[] ct, float wb, float wtMin, int roofFrom, int roofTo, Color glass, Color stripe)
    {
        List<Vector2> CabRing(int i)
        {
            float x = cx[i];
            float wt = Mathf.Lerp(wb, wtMin, Mathf.Clamp01(ct[i] / 0.03f));
            float bh = SurfaceH(x, wb) - 0.003f, top = bh + ct[i] + 0.001f;
            float h1 = Mathf.Min(bh + 0.008f, top), h2 = Mathf.Max(h1, top - 0.005f);
            var hr = new[]
            {
                new Vector2(wb, bh), new Vector2(wb - 0.002f, h1), new Vector2(wt + 0.004f, h2), new Vector2(wt - 0.006f, top),
                new Vector2(0.028f, top + 0.002f), new Vector2(0.012f, top + 0.002f), new Vector2(0f, top + 0.002f)
            };
            return Ring(hr, false);
        }
        int segIdx = 0;
        (Color, bool, float, int) CabCol(int k)
        {
            int e = k < 6 ? k : 11 - k;
            bool roof = segIdx >= roofFrom && segIdx <= roofTo;
            if (e == 0 || e == 2) return (Color.white, true, 0f, 0);
            if (e == 1) return (glass, false, 0f, 0);
            if (!roof) return (glass, false, 0f, 0);
            if (e == 4) return (stripe, false, 0f, AccentGroup);
            return (Color.white, true, 0f, 0);
        }
        var cp = CabRing(0);
        for (int i = 1; i < cx.Length; i++)
        {
            var cc = CabRing(i);
            segIdx = i;
            b.Loft(cx[i - 1], cp, cx[i], cc, false, CabCol);
            cp = cc;
        }
    }

    /// <summary>Ochiq kokpit: past old oyna, o'rindiq, haydovchi dubulg'asi, xavfsizlik yoyi va bosh tayanchi "o'rkachi".</summary>
    static void Cockpit(MeshBuilder b, Color glass, Color dark)
    {
        float h0 = SurfaceH(0.0f, 0.05f);
        b.Box(-0.075f, 0.02f, -0.062f, 0.062f, h0 - 0.004f, h0 + 0.003f, dark);                       // kokpit ichi
        float hw = SurfaceH(0.035f, 0.06f);
        foreach (float side in new[] { 1f, -1f })
            b.Face(new[] { new Vector3(0.035f, 0f, hw), new Vector3(0.035f, side * 0.07f, hw), new Vector3(0.018f, side * 0.064f, hw + 0.03f), new Vector3(0.012f, 0f, hw + 0.034f) },
                   glass, false, new Vector3(-0.05f, 0f, 0f));
        b.Box(0.012f, 0.018f, -0.07f, 0.07f, hw + 0.028f, hw + 0.034f, dark);                          // oyna ramkasi
        // haydovchi (chap tomonda) va dubulg'a
        b.Box(-0.06f, -0.02f, 0.008f, 0.052f, h0, h0 + 0.018f, new Color(0.2f, 0.22f, 0.3f));
        b.Blob(new Vector3(-0.036f, 0.03f, h0 + 0.032f), 0.017f, 0.016f, 0.017f, new Color(0.96f, 0.96f, 0.96f), 8, 5, 0f, 7);
        b.Box(-0.021f, -0.018f, 0.02f, 0.04f, h0 + 0.026f, h0 + 0.036f, new Color(0.08f, 0.1f, 0.14f));   // visor
        // bosh tayanchi o'rkachi va xavfsizlik yoyi
        b.Box(-0.135f, -0.07f, 0.01f, 0.05f, h0 - 0.004f, h0 + 0.016f, Color.white, true);
        b.Box(-0.12f, -0.07f, 0.014f, 0.046f, h0 + 0.016f, h0 + 0.024f, Color.white, true);
        foreach (float sy in new[] { 0.055f, 0.005f })
            b.Box(-0.072f, -0.064f, sy - 0.003f, sy + 0.003f, h0, h0 + 0.048f, dark);
        b.Box(-0.072f, -0.064f, 0.002f, 0.058f, h0 + 0.044f, h0 + 0.05f, dark);
    }

    /// <summary>Bolid kokpiti: dubulg'a, himoya halqasi (halo) va havo olgich.</summary>
    static void FormulaCockpit(MeshBuilder b, Color dark)
    {
        float h0 = SurfaceH(-0.03f, 0f);
        b.Box(-0.07f, 0.01f, -0.03f, 0.03f, h0 - 0.006f, h0 + 0.002f, dark);
        b.Blob(new Vector3(-0.035f, 0f, h0 + 0.016f), 0.017f, 0.016f, 0.017f, new Color(1f, 0.82f, 0.15f), 8, 5, 0f, 9);
        b.Box(-0.02f, -0.017f, -0.011f, 0.011f, h0 + 0.012f, h0 + 0.021f, new Color(0.08f, 0.1f, 0.14f));
        // halo
        b.Box(0.005f, 0.012f, -0.003f, 0.003f, h0, h0 + 0.036f, dark);
        b.Box(-0.06f, 0.012f, -0.028f, -0.022f, h0 + 0.032f, h0 + 0.037f, dark);
        b.Box(-0.06f, 0.012f, 0.022f, 0.028f, h0 + 0.032f, h0 + 0.037f, dark);
        b.Box(0.004f, 0.013f, -0.028f, 0.028f, h0 + 0.032f, h0 + 0.037f, dark);
        // havo olgich (dubulg'a ortida)
        b.Box(-0.1f, -0.058f, -0.016f, 0.016f, h0 - 0.004f, h0 + 0.03f, Color.white, true);
        b.Box(-0.06f, -0.057f, -0.011f, 0.011f, h0 + 0.012f, h0 + 0.026f, dark);
    }

    /// <summary>Bolid qismlari: yon pontonlar, old va orqa qanotlar, osma richaglari, yomg'ir chirog'i.</summary>
    static void FormulaParts(MeshBuilder b, Color carbon, Color accent)
    {
        foreach (float sy in new[] { 1f, -1f })
        {
            float y0 = sy > 0 ? 0.044f : -0.082f, y1 = sy > 0 ? 0.082f : -0.044f;
            b.Box(-0.1f, 0.03f, y0, y1, 0.014f, 0.04f, Color.white, true);                           // ponton
            b.Box(0.028f, 0.034f, sy > 0 ? 0.05f : -0.078f, sy > 0 ? 0.078f : -0.05f, 0.02f, 0.036f, carbon);   // havo kirishi
            // osma richaglari
            b.Box(WheelX - 0.004f, WheelX + 0.004f, sy > 0 ? 0.02f : -0.08f, sy > 0 ? 0.08f : -0.02f, 0.03f, 0.035f, carbon);
            b.Box(-WheelX - 0.004f, -WheelX + 0.004f, sy > 0 ? 0.03f : -0.08f, sy > 0 ? 0.08f : -0.03f, 0.03f, 0.035f, carbon);
            // old qanot uchlari va orqa qanot plastinalari
            b.Box(0.19f, 0.226f, sy > 0 ? 0.112f : -0.118f, sy > 0 ? 0.118f : -0.112f, 0.004f, 0.026f, Color.white, true);
            b.Box(-0.226f, -0.172f, sy > 0 ? 0.078f : -0.084f, sy > 0 ? 0.084f : -0.078f, 0.04f, 0.112f, Color.white, true);
        }
        b.Box(0.192f, 0.226f, -0.112f, 0.112f, 0.005f, 0.011f, carbon);                 // old qanot
        b.curGroup = AccentGroup;
        b.Box(0.196f, 0.214f, -0.112f, 0.112f, 0.012f, 0.017f, accent);                 // old qanot qopqog'i
        b.curGroup = 0;
        b.Box(-0.222f, -0.19f, -0.078f, 0.078f, 0.094f, 0.102f, Color.white, true);     // orqa qanot
        b.curGroup = AccentGroup;
        b.Box(-0.214f, -0.196f, -0.078f, 0.078f, 0.104f, 0.109f, accent);
        b.curGroup = 0;
        b.Box(-0.2f, -0.19f, -0.004f, 0.004f, 0.03f, 0.094f, carbon);                   // qanot ustuni
        b.curGroup = TailGroup;
        b.curEmis = 0.15f;
        b.Box(-0.218f, -0.212f, -0.008f, 0.008f, 0.024f, 0.034f, new Color(0.95f, 0.1f, 0.08f));
        b.curGroup = 0;
        b.curEmis = 0f;
    }

    /// <summary>Poyga mashinasi: uzunligi ~0.42, eni ~0.22 (sprite bilan mos). withWheels=false — g'ildiraklarsiz kuzov.</summary>
    public static MeshBuilder Car(bool withWheels = true) => Car(CarModels3D.Available ? CarModels3D.Style(0, 0, 0, false, 0) : 0, withWheels);

    /// <summary>style: 0 — GT (Qizil Chaqmoq), 1 — prototip (Ko'k Bo'ron), 2 — xetchbek (Sariq Ari), 3 — rodster (Yashil Ilon).</summary>
    public static MeshBuilder Car(int style, bool withWheels)
    {
        if (CarModels3D.IsReady(style) && CarModels3D.TryBuild(style, withWheels, out var garage)) return garage;
        if (KenneyCars.IsMuscle(style) && KenneyCars.TryBuild(style, withWheels, out var muscle)) return muscle;
        style = Mathf.Clamp(style, 0, StyleCount - 1);
        if (UseReadyModels && KenneyCars.TryBuild(style, withWheels, out var ready)) return ready;
        BodyKeys = KeysOf(style);
        archOn = style != 5;
        var b = new MeshBuilder();
        var carbon = new Color(0.12f, 0.12f, 0.14f);
        var white = new Color(0.95f, 0.95f, 0.95f);
        var glass = new Color(0.22f, 0.32f, 0.44f);

        // --- kuzov: kesimlar (g'ildiraklar atrofida zichroq)
        var xs = new List<float>();
        for (float x = 0.208f; x > -0.2085f; x -= 0.016f) xs.Add(x);
        foreach (float xw in new[] { WheelX, -WheelX })
            for (float d = -ArchR - 0.004f; d <= ArchR + 0.004f; d += 0.0062f) xs.Add(xw + d);
        xs.Add(-0.208f);
        xs.Sort((p, q) => q.CompareTo(p));
        for (int i = xs.Count - 1; i > 0; i--) if (xs[i - 1] - xs[i] < 0.003f) xs.RemoveAt(i);
        xs[0] = 0.208f; xs[xs.Count - 1] = -0.208f;

        int half = 12;
        (Color, bool, float, int) BodyCol(int k)
        {
            int e = k < half - 1 ? k : 2 * (half - 1) - 1 - k;   // chap yarim qirralari o'ng yarimdagi juftiga
            if (e == 0 || e == 1 || e == 3) return (carbon, false, 0f, 0);   // tag, arka ichi, yon "yubka"
            if (e == 2) return (new Color(0.08f, 0.08f, 0.09f), false, 0f, 0);   // arka shifti
            if (e == 9 && style != 5) return (white, false, 0f, AccentGroup);   // kapot/tom bo'ylab chiziq (ikkinchi rang)
            if (style == 5 && (e == 4 || e == 5)) return (white, false, 0f, AccentGroup);   // bolid yonidagi chiziq
            return (Color.white, true, 0f, 0);
        }
        var prev = Ring(BodySection(xs[0]), true);
        for (int i = 1; i < xs.Count; i++)
        {
            var cur = Ring(BodySection(xs[i]), true);
            b.Loft(xs[i - 1], prev, xs[i], cur, true, BodyCol);
            prev = cur;
        }
        // old va orqa qopqoqlar
        foreach (float xe in new[] { 0.208f, -0.208f })
        {
            var r = Ring(BodySection(xe), true);
            var pts = new List<Vector3>();
            foreach (var q in r)
            {
                var v = new Vector3(xe, q.x, q.y);
                if (pts.Count > 0 && (pts[pts.Count - 1] - v).sqrMagnitude < 1e-8f) continue;   // takroriy nuqtalar (arka yo'q joyda)
                pts.Add(v);
            }
            if (pts.Count > 2 && (pts[0] - pts[pts.Count - 1]).sqrMagnitude < 1e-8f) pts.RemoveAt(pts.Count - 1);
            b.Face(pts, Color.white, true, new Vector3(xe * 0.9f, 0f, 0.035f));
        }

        // --- kabina (rodsterda — ochiq kokpit)
        if (style == 0)
            Cabin(b, new[] { 0.074f, 0.052f, 0.032f, 0.012f, -0.02f, -0.056f, -0.08f, -0.104f, -0.126f },
                  new[] { 0f, 0.022f, 0.036f, 0.044f, 0.046f, 0.045f, 0.036f, 0.02f, 0f }, 0.084f, 0.06f, 4, 5, glass, white);
        else if (style == 1)
            Cabin(b, new[] { 0.07f, 0.05f, 0.03f, 0.01f, -0.02f, -0.05f, -0.075f, -0.1f },
                  new[] { 0f, 0.02f, 0.033f, 0.04f, 0.041f, 0.038f, 0.026f, 0f }, 0.064f, 0.044f, 4, 5, glass, white);
        else if (style == 2)
            Cabin(b, new[] { 0.072f, 0.054f, 0.034f, 0.014f, -0.04f, -0.1f, -0.15f, -0.178f, -0.196f },
                  new[] { 0f, 0.026f, 0.044f, 0.053f, 0.056f, 0.056f, 0.054f, 0.046f, 0f }, 0.088f, 0.07f, 4, 7, glass, white);
        else if (style == 3)
            Cockpit(b, glass, carbon);
        else if (style == 4)
            Cabin(b, new[] { 0.03f, 0.012f, -0.006f, -0.024f, -0.06f, -0.095f, -0.12f, -0.15f, -0.175f },
                  new[] { 0f, 0.024f, 0.038f, 0.046f, 0.048f, 0.047f, 0.04f, 0.022f, 0f }, 0.086f, 0.064f, 4, 6, glass, white);
        else if (style == 5)
            FormulaCockpit(b, carbon);
        else if (style == 6)
            Cabin(b, new[] { 0.09f, 0.07f, 0.05f, 0.03f, 0f, -0.03f, -0.06f, -0.09f, -0.115f },
                  new[] { 0f, 0.022f, 0.034f, 0.04f, 0.041f, 0.04f, 0.034f, 0.02f, 0f }, 0.078f, 0.05f, 4, 5, glass, white);
        else
            Cabin(b, new[] { 0.07f, 0.05f, 0.03f, 0.01f, -0.03f, -0.07f, -0.1f, -0.13f, -0.15f },
                  new[] { 0f, 0.026f, 0.042f, 0.05f, 0.052f, 0.051f, 0.046f, 0.024f, 0f }, 0.086f, 0.066f, 4, 6, glass, white);

        if (style != 5)
        {
            // --- faralar (kapot ustida, o'zi yonadi) va stop-chiroqlar (orqa qopqoqda)
            var head = new Color(1f, 0.97f, 0.82f);
            foreach (float sy in new[] { 1f, -1f })
            {
                float x0 = 0.192f, x1 = 0.162f, ya = 0.05f, yb = 0.086f;
                var q = new[]
                {
                    new Vector3(x0, sy * ya, SurfaceH(x0, ya) + 0.0015f), new Vector3(x0, sy * (yb - 0.012f), SurfaceH(x0, yb - 0.012f) + 0.0015f),
                    new Vector3(x1, sy * yb, SurfaceH(x1, yb) + 0.0015f), new Vector3(x1, sy * (ya + 0.006f), SurfaceH(x1, ya + 0.006f) + 0.0015f)
                };
                b.curEmis = 0.6f;
                b.Face(new[] { q[0], q[1], q[2] }, head, false, new Vector3(0.17f, 0f, 0f));
                b.Face(new[] { q[0], q[2], q[3] }, head, false, new Vector3(0.17f, 0f, 0f));
                b.curGroup = TailGroup;
                b.curEmis = 0.15f;
                b.Face(new[] { new Vector3(-0.2085f, sy * 0.022f, 0.044f), new Vector3(-0.2085f, sy * 0.07f, 0.044f), new Vector3(-0.2085f, sy * 0.07f, 0.052f), new Vector3(-0.2085f, sy * 0.022f, 0.052f) },
                       new Color(0.95f, 0.1f, 0.08f), false, new Vector3(-0.1f, sy * 0.045f, 0.048f));
                b.curGroup = 0;
                b.curEmis = 0f;
            }
            // old havo olgich (panjara), splitter, orqa diffuzor
            b.Box(0.196f, 0.207f, -0.045f, 0.045f, 0.019f, 0.028f, carbon);
            b.Box(0.175f, 0.216f, -0.092f, 0.092f, 0.007f, 0.013f, carbon);
            b.Box(-0.214f, -0.19f, -0.07f, 0.07f, 0.009f, 0.026f, carbon);
            for (int f = -2; f <= 2; f++) b.Box(-0.214f, -0.196f, f * 0.025f - 0.002f, f * 0.025f + 0.002f, 0.009f, 0.03f, carbon);
            // egzoz, ko'zgular
            foreach (float sy in new[] { 1f, -1f })
            {
                b.Box(-0.216f, -0.2f, sy * 0.045f - 0.008f, sy * 0.045f + 0.008f, 0.03f, 0.04f, new Color(0.62f, 0.63f, 0.68f));
                b.Box(-0.2165f, -0.214f, sy * 0.045f - 0.005f, sy * 0.045f + 0.005f, 0.032f, 0.038f, new Color(0.05f, 0.05f, 0.05f));
                float mh = SurfaceH(0.05f, 0.088f);
                b.Box(0.045f, 0.052f, sy > 0 ? 0.084f : -0.094f, sy > 0 ? 0.094f : -0.084f, mh, mh + 0.012f, carbon);
                b.Box(0.038f, 0.056f, sy > 0 ? 0.092f : -0.112f, sy > 0 ? 0.112f : -0.092f, mh + 0.01f, mh + 0.024f, Color.white, true);
                b.Box(0.0375f, 0.039f, sy > 0 ? 0.094f : -0.11f, sy > 0 ? 0.11f : -0.094f, mh + 0.012f, mh + 0.022f, glass);
            }
        }
        // orqa qanot / spoyler — har bir uslubda o'zicha
        float deck = SurfaceH(-0.185f, 0.05f);
        if (style == 0)
        {
            foreach (float sy in new[] { 1f, -1f })
            {
                b.Box(-0.198f, -0.188f, sy * 0.045f - 0.004f, sy * 0.045f + 0.004f, deck - 0.004f, 0.094f, carbon);
                b.Box(-0.214f, -0.182f, sy > 0 ? 0.086f : -0.09f, sy > 0 ? 0.09f : -0.086f, 0.084f, 0.104f, carbon);
            }
            b.Box(-0.212f, -0.184f, -0.086f, 0.086f, 0.094f, 0.099f, Color.white, true);
            b.Box(-0.21f, -0.196f, -0.086f, 0.086f, 0.101f, 0.104f, carbon);
        }
        else if (style == 1)
        {
            // dvigatel qopqog'idagi "akula suzgichi" va qanotlar orasidagi past keng qanot
            float fh0 = SurfaceH(-0.06f, 0f);
            b.Face(new[] { new Vector3(-0.05f, 0.002f, fh0), new Vector3(-0.2f, 0.002f, SurfaceH(-0.2f, 0f)), new Vector3(-0.205f, 0.002f, 0.1f), new Vector3(-0.15f, 0.002f, 0.1f) },
                   Color.white, true, new Vector3(-0.13f, -1f, 0.07f));
            b.Face(new[] { new Vector3(-0.05f, -0.002f, fh0), new Vector3(-0.2f, -0.002f, SurfaceH(-0.2f, 0f)), new Vector3(-0.205f, -0.002f, 0.1f), new Vector3(-0.15f, -0.002f, 0.1f) },
                   Color.white, true, new Vector3(-0.13f, 1f, 0.07f));
            b.Box(-0.214f, -0.186f, -0.1f, 0.1f, 0.078f, 0.084f, carbon);
            foreach (float sy in new[] { 1f, -1f })
                b.Box(-0.216f, -0.18f, sy > 0 ? 0.098f : -0.104f, sy > 0 ? 0.104f : -0.098f, 0.066f, 0.09f, Color.white, true);
        }
        else if (style == 2)
        {
            // tom spoyleri, tomdagi havo olgich, loy to'sgichlar va old projektorlar (ralli)
            float rt = SurfaceH(-0.15f, 0.07f) + 0.058f;
            b.Box(-0.205f, -0.17f, -0.078f, 0.078f, rt - 0.004f, rt + 0.004f, Color.white, true);
            b.Box(-0.02f, 0.02f, -0.02f, 0.02f, rt - 0.002f, rt + 0.008f, carbon);
            foreach (float sy in new[] { 1f, -1f })
                b.Box(-WheelX - 0.045f, -WheelX - 0.04f, sy > 0 ? 0.074f : -0.104f, sy > 0 ? 0.104f : -0.074f, 0.006f, 0.04f, carbon);
            b.curEmis = 0.6f;
            for (int k = -1; k <= 2; k++)
            {
                float y = (k - 0.5f) * 0.034f;
                b.Box(0.2f, 0.212f, y - 0.011f, y + 0.011f, 0.03f, 0.048f, new Color(1f, 0.96f, 0.8f));
            }
            b.curEmis = 0f;
            b.Box(0.198f, 0.201f, -0.07f, 0.07f, 0.028f, 0.05f, carbon);
        }
        else if (style == 3)
        {
            // kichik "o'rdak dumi" spoyler
            b.Box(-0.212f, -0.186f, -0.08f, 0.08f, deck - 0.002f, deck + 0.012f, Color.white, true);
        }
        else if (style == 4)
        {
            // kapotdagi havo olgich, xrom bamperlar, o'rdak dumi
            float hh = SurfaceH(0.1f, 0f);
            b.Box(0.07f, 0.14f, -0.026f, 0.026f, hh - 0.002f, hh + 0.012f, Color.white, true);
            b.Box(0.132f, 0.142f, -0.022f, 0.022f, hh + 0.002f, hh + 0.011f, carbon);
            var chrome = new Color(0.82f, 0.84f, 0.88f);
            b.Box(0.205f, 0.216f, -0.09f, 0.09f, 0.02f, 0.03f, chrome);
            b.Box(-0.216f, -0.205f, -0.09f, 0.09f, 0.02f, 0.03f, chrome);
            b.Box(-0.212f, -0.19f, -0.09f, 0.09f, deck - 0.002f, deck + 0.008f, Color.white, true);
        }
        else if (style == 5)
            FormulaParts(b, carbon, white);
        else if (style == 6)
        {
            // yon havo olgichlar, orqa bo'ylab LED chiziq, tekis faol spoyler
            foreach (float sy in new[] { 1f, -1f })
                b.Box(-0.07f, -0.02f, sy > 0 ? 0.1f : -0.112f, sy > 0 ? 0.112f : -0.1f, 0.03f, 0.05f, carbon);
            b.curGroup = TailGroup;
            b.curEmis = 0.15f;
            b.Box(-0.2125f, -0.209f, -0.085f, 0.085f, 0.052f, 0.057f, new Color(0.95f, 0.1f, 0.08f));
            b.curGroup = 0;
            b.curEmis = 0f;
            foreach (float sy in new[] { 1f, -1f })
                b.Box(-0.2f, -0.19f, sy * 0.06f - 0.003f, sy * 0.06f + 0.003f, deck - 0.003f, deck + 0.022f, carbon);
            b.Box(-0.214f, -0.18f, -0.094f, 0.094f, deck + 0.02f, deck + 0.026f, Color.white, true);
        }
        else
        {
            // "ko'tariluvchi" faralar, baland qanot va tomdagi havo chiqargich
            foreach (float sy in new[] { 1f, -1f })
            {
                float fh = SurfaceH(0.17f, 0.065f);
                b.Box(0.15f, 0.185f, sy > 0 ? 0.045f : -0.085f, sy > 0 ? 0.085f : -0.045f, fh - 0.002f, fh + 0.014f, Color.white, true);
                b.curEmis = 0.6f;
                b.Box(0.185f, 0.187f, sy > 0 ? 0.05f : -0.08f, sy > 0 ? 0.08f : -0.05f, fh + 0.002f, fh + 0.012f, new Color(1f, 0.97f, 0.82f));
                b.curEmis = 0f;
                b.Box(-0.196f, -0.186f, sy * 0.06f - 0.004f, sy * 0.06f + 0.004f, deck - 0.003f, 0.11f, carbon);
                b.Box(-0.222f, -0.176f, sy > 0 ? 0.096f : -0.1f, sy > 0 ? 0.1f : -0.096f, 0.098f, 0.124f, carbon);
            }
            b.Box(-0.22f, -0.178f, -0.096f, 0.096f, 0.108f, 0.114f, Color.white, true);
            float rt = SurfaceH(-0.06f, 0.086f) + 0.05f;
            b.Box(-0.09f, -0.06f, -0.03f, 0.03f, rt, rt + 0.006f, carbon);
        }

        if (withWheels)
            foreach (float x in new[] { WheelX, -WheelX })
            foreach (float y in new[] { WheelY0, -WheelY0 })
                b.WheelY(x, y, WheelR, WheelR, WheelW, new Color(0.08f, 0.08f, 0.09f), new Color(0.72f, 0.74f, 0.78f), 12, 0.68f);
        return b;
    }

    public const int TailGroup = 1, AccentGroup = 2, NeonGroup = 3, RoofGroup = 6, HoodGroup = 7;
    /// <summary>true — tayyor 3D modellar (Kenney Car Kit), false — kod bilan quriladigan eski mashinalar.</summary>
    public static bool UseReadyModels = true;
    public const float WheelX = 0.115f, WheelY0 = 0.094f, WheelR = 0.032f, WheelW = 0.03f;

    /// <summary>Alohida g'ildirak (markazi koordinata boshida): shina, disk va aylanish ko'rinadigan 5 ta parra.</summary>
    public static MeshBuilder Wheel(bool left)
    {
        var b = new MeshBuilder();
        float cy = left ? 1e-4f : -1e-4f, w = WheelW, r = WheelR;
        b.WheelY(0f, cy, 0f, r, w, new Color(0.08f, 0.08f, 0.09f), new Color(0.74f, 0.76f, 0.8f), 14, 0.68f);
        float sgn = left ? 1f : -1f;
        float oy = cy + sgn * (w / 2f + 0.0035f);
        var spoke = new Color(0.18f, 0.19f, 0.22f);
        var c = new Vector3(0f, cy, 0f);
        // 5 ta qo'sh parra (aylanish yaxshi ko'rinadi) va markaziy gayka
        for (int k = 0; k < 5; k++)
        {
            float a = 2f * Mathf.PI * k / 5f;
            Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), pp = new Vector2(-d.y, d.x);
            Vector2 p0 = d * 0.0045f, p1 = d * 0.0205f;
            b.Face(new[] { new Vector3(p0.x - pp.x * 0.003f, oy, p0.y - pp.y * 0.003f), new Vector3(p1.x - pp.x * 0.0055f, oy, p1.y - pp.y * 0.0055f),
                           new Vector3(p1.x + pp.x * 0.0055f, oy, p1.y + pp.y * 0.0055f), new Vector3(p0.x + pp.x * 0.003f, oy, p0.y + pp.y * 0.003f) }, spoke, false, c);
        }
        var nut = new Vector3[6];
        for (int k = 0; k < 6; k++)
        {
            float a = 2f * Mathf.PI * k / 6f;
            nut[k] = new Vector3(Mathf.Cos(a) * 0.0045f, oy + sgn * 0.0008f, Mathf.Sin(a) * 0.0045f);
        }
        b.Face(nut, new Color(0.85f, 0.2f, 0.15f), false, c);
        return b;
    }

    /// <summary>Neon: mashina tagidagi o'zi yonadigan yupqa plastina (kuzovdan biroz chiqib turadi).</summary>
    public static MeshBuilder NeonPlate()
    {
        var b = new MeshBuilder();
        b.curGroup = NeonGroup;
        b.curEmis = 0.95f;
        b.Box(-0.2f, 0.2f, -0.118f, 0.118f, 0.002f, 0.005f, Color.white);
        b.curGroup = 0;
        b.curEmis = 0f;
        return b;
    }

    /// <summary>Shina to'siqlari: har bir nuqtada 3 qavat shina. pts — lokal (x, y) markazlar.</summary>
    public static MeshBuilder TireStacks(IList<Vector2> pts, int seed)
    {
        var b = new MeshBuilder();
        var rnd = new System.Random(seed);
        const float r = 0.03f, th = 0.023f;
        var black = new Color(0.1f, 0.1f, 0.11f);
        var band = rnd.NextDouble() < 0.5 ? new Color(0.9f, 0.16f, 0.14f) : new Color(0.15f, 0.4f, 0.85f);
        for (int i = 0; i < pts.Count; i++)
            for (int l = 0; l < 3; l++)
            {
                var col = l == 1 && i % 2 == 0 ? band : l == 1 ? new Color(0.94f, 0.94f, 0.94f) : black;
                b.Cone(pts[i].x, pts[i].y, l * th, r, (l + 1) * th - 0.002f, r, col, 10, l * 0.3f);
            }
        return b;
    }

    static readonly Color[,] BoardStyles =
    {
        { new Color(0.12f, 0.36f, 0.8f), new Color(0.97f, 0.97f, 0.97f), new Color(1f, 0.8f, 0.12f) },
        { new Color(1f, 0.8f, 0.12f), new Color(0.12f, 0.12f, 0.14f), new Color(0.9f, 0.18f, 0.15f) },
        { new Color(0.88f, 0.16f, 0.15f), new Color(0.97f, 0.97f, 0.97f), new Color(0.12f, 0.12f, 0.14f) },
        { new Color(0.14f, 0.6f, 0.32f), new Color(0.97f, 0.97f, 0.97f), new Color(1f, 0.8f, 0.12f) },
        { new Color(0.96f, 0.96f, 0.96f), new Color(0.12f, 0.36f, 0.8f), new Color(0.88f, 0.16f, 0.15f) },
    };

    /// <summary>Reklama taxtasi (yozuvsiz, rangli naqsh): x — yo'l bo'ylab, ikki tomoni ham bo'yalgan.</summary>
    public static MeshBuilder AdBoard(float halfLen, int style)
    {
        var b = new MeshBuilder();
        int s = Mathf.Abs(style) % BoardStyles.GetLength(0);
        Color bg = BoardStyles[s, 0], st = BoardStyles[s, 1], lg = BoardStyles[s, 2];
        var leg = new Color(0.25f, 0.26f, 0.3f);
        const float h0 = 0.035f, h1 = 0.13f, t = 0.007f;
        foreach (float x in new[] { -halfLen * 0.75f, halfLen * 0.75f })
            b.Box(x - 0.008f, x + 0.008f, -0.006f, 0.006f, 0f, h0, leg);
        b.Box(-halfLen, halfLen, -t, t, h0, h1, bg);
        b.Box(-halfLen - 0.006f, halfLen + 0.006f, -t - 0.002f, t + 0.002f, h1, h1 + 0.008f, leg);
        // ikkala yuzada: diagonal chiziq va "logotip" bloki
        foreach (float sy in new[] { 1f, -1f })
        {
            float y = sy * (t + 0.0015f);
            var c = new Vector3(0f, 0f, (h0 + h1) / 2f);
            b.Face(new[] { new Vector3(-halfLen * 0.1f, y, h0), new Vector3(halfLen * 0.25f, y, h0), new Vector3(halfLen * 0.05f, y, h1), new Vector3(-halfLen * 0.3f, y, h1) }, st, false, c);
            b.Face(new[] { new Vector3(halfLen * 0.4f, y, h0 + 0.02f), new Vector3(halfLen * 0.85f, y, h0 + 0.02f), new Vector3(halfLen * 0.85f, y, h1 - 0.02f), new Vector3(halfLen * 0.4f, y, h1 - 0.02f) }, lg, false, c);
            b.Face(new[] { new Vector3(-halfLen * 0.85f, y, h0 + 0.03f), new Vector3(-halfLen * 0.45f, y, h0 + 0.03f), new Vector3(-halfLen * 0.45f, y, h1 - 0.03f), new Vector3(-halfLen * 0.85f, y, h1 - 0.03f) }, st, false, c);
        }
        return b;
    }

    /// <summary>Bargli daraxt: tana + 3 ta notekis "bulut". r — rasmdagi toj radiusi.</summary>
    public static MeshBuilder Tree(float r, int seed)
    {
        var b = new MeshBuilder();
        var rnd = new System.Random(seed);
        float hT = r * 1.1f;
        b.Cone(0f, 0f, 0f, r * 0.16f, hT, r * 0.12f, new Color(0.42f, 0.28f, 0.16f), 6);
        var g = new Color(0.2f, 0.5f, 0.2f) * (0.85f + 0.3f * (float)rnd.NextDouble());
        g.a = 1f;
        b.Blob(new Vector3(0f, 0f, hT + r * 0.55f), r, r, r * 0.8f, g, 9, 5, 0.12f, seed);
        b.Blob(new Vector3(-r * 0.35f, r * 0.3f, hT + r * 0.95f), r * 0.6f, r * 0.6f, r * 0.5f, g * 1.12f, 7, 4, 0.1f, seed + 1);
        b.Blob(new Vector3(r * 0.3f, -r * 0.25f, hT + r * 0.25f), r * 0.65f, r * 0.65f, r * 0.5f, g * 0.92f, 7, 4, 0.1f, seed + 2);
        return b;
    }

    /// <summary>Qarag'ay: tana + 3 qavat konus.</summary>
    public static MeshBuilder Pine(float r, int seed)
    {
        var b = new MeshBuilder();
        var rnd = new System.Random(seed);
        var g = new Color(0.12f, 0.36f, 0.2f) * (0.85f + 0.3f * (float)rnd.NextDouble());
        g.a = 1f;
        b.Cone(0f, 0f, 0f, r * 0.14f, r * 0.7f, r * 0.1f, new Color(0.38f, 0.25f, 0.15f), 6);
        float rot = (float)rnd.NextDouble();
        b.Cone(0f, 0f, r * 0.45f, r * 1.0f, r * 1.7f, 0f, g, 9, rot);
        b.Cone(0f, 0f, r * 1.15f, r * 0.78f, r * 2.3f, 0f, g * 1.1f, 9, rot + 0.3f);
        b.Cone(0f, 0f, r * 1.8f, r * 0.55f, r * 2.85f, 0f, g * 1.2f, 9, rot + 0.6f);
        return b;
    }

    /// <summary>Qor bosgan qarag'ay: har qavat ustida oq "qalpoq".</summary>
    public static MeshBuilder SnowPine(float r, int seed)
    {
        var b = new MeshBuilder();
        var rnd = new System.Random(seed);
        var g = new Color(0.12f, 0.33f, 0.22f) * (0.85f + 0.3f * (float)rnd.NextDouble());
        g.a = 1f;
        var snow = new Color(0.93f, 0.96f, 1f);
        b.Cone(0f, 0f, 0f, r * 0.14f, r * 0.7f, r * 0.1f, new Color(0.38f, 0.25f, 0.15f), 6);
        float rot = (float)rnd.NextDouble();
        b.Cone(0f, 0f, r * 0.45f, r * 1.0f, r * 1.25f, r * 0.5f, g, 9, rot);
        b.Cone(0f, 0f, r * 1.25f, r * 0.5f, r * 1.7f, 0f, snow, 9, rot);
        b.Cone(0f, 0f, r * 1.15f, r * 0.78f, r * 1.85f, r * 0.36f, g * 1.1f, 9, rot + 0.3f);
        b.Cone(0f, 0f, r * 1.85f, r * 0.36f, r * 2.3f, 0f, snow, 9, rot + 0.3f);
        b.Cone(0f, 0f, r * 1.8f, r * 0.55f, r * 2.4f, r * 0.2f, g * 1.2f, 9, rot + 0.6f);
        b.Cone(0f, 0f, r * 2.4f, r * 0.2f, r * 2.85f, 0f, snow, 9, rot + 0.6f);
        return b;
    }

    public static MeshBuilder SnowRock(float r, int seed)
    {
        var b = new MeshBuilder();
        var c = new Color(0.5f, 0.5f, 0.54f);
        b.Blob(new Vector3(0f, 0f, r * 0.3f), r, r * 0.85f, r * 0.62f, c, 7, 4, 0.22f, seed);
        b.Blob(new Vector3(-r * 0.1f, r * 0.1f, r * 0.62f), r * 0.62f, r * 0.55f, r * 0.3f, new Color(0.93f, 0.96f, 1f), 7, 3, 0.12f, seed + 1);
        return b;
    }

    static readonly Color[] RoofColors =
    {
        new Color(0.42f, 0.43f, 0.47f), new Color(0.5f, 0.46f, 0.42f), new Color(0.36f, 0.38f, 0.44f),
        new Color(0.55f, 0.53f, 0.5f), new Color(0.44f, 0.36f, 0.34f), new Color(0.33f, 0.4f, 0.42f),
    };

    /// <summary>Bino: devorlar, derazalar qatorlari, tom va tomdagi qurilma. hx, hy — yarim o'lchamlar.</summary>
    public static MeshBuilder Building(float hx, float hy, float height, int colorIdx, int seed)
    {
        var b = new MeshBuilder();
        var rnd = new System.Random(seed);
        var roof = RoofColors[Mathf.Abs(colorIdx) % RoofColors.Length];
        var wall = roof * 0.82f;
        wall.a = 1f;
        b.Box(-hx, hx, -hy, hy, 0f, height, wall);
        // derazalar: devordan biroz tashqarida chiziqlar (kechasi yonib turadi)
        float floorH = 0.14f;
        int floors = Mathf.Max(1, Mathf.FloorToInt((height - 0.06f) / floorH));
        var lit = new Color(1f, 0.86f, 0.52f);
        var dark = new Color(0.16f, 0.2f, 0.28f);
        for (int f = 0; f < floors; f++)
        {
            float h0 = 0.05f + f * floorH, h1 = h0 + floorH * 0.45f;
            var c = rnd.NextDouble() < 0.55 ? lit : dark;
            const float e = 0.006f;
            b.Box(-hx - e, hx + e, -hy - e, hy + e, h0, h1, c);   // devorni o'rab turgan deraza qatori
        }
        // tom: parapet ichida ochroq tekislik
        b.Box(-hx + 0.04f, hx - 0.04f, -hy + 0.04f, hy - 0.04f, height, height + 0.004f, roof);
        float ax = (float)(rnd.NextDouble() - 0.5) * hx, ay = (float)(rnd.NextDouble() - 0.5) * hy;
        b.Box(ax - 0.05f, ax + 0.05f, ay - 0.04f, ay + 0.04f, height, height + 0.06f, new Color(0.7f, 0.71f, 0.74f));
        return b;
    }

    /// <summary>Ko'cha chirog'i: ustun va yonib turgan qalpoq.</summary>
    public static MeshBuilder Lamp()
    {
        var b = new MeshBuilder();
        b.Cone(0f, 0f, 0f, 0.012f, 0.34f, 0.009f, new Color(0.2f, 0.21f, 0.24f), 5);
        b.Box(-0.03f, 0.03f, -0.03f, 0.03f, 0.34f, 0.36f, new Color(0.2f, 0.21f, 0.24f));
        b.curEmis = 0.6f;
        b.Box(-0.024f, 0.024f, -0.024f, 0.024f, 0.32f, 0.34f, new Color(1f, 0.92f, 0.65f));
        b.curEmis = 0f;
        return b;
    }

    /// <summary>Tunnel qovurg'asi: ikki ustun va tepa to'sin (yo'lga ko'ndalang). halfW — yo'l o'qidan ustungacha.</summary>
    public static MeshBuilder TunnelRib(float halfW, float height, float depth)
    {
        var b = new MeshBuilder();
        var c = new Color(0.6f, 0.6f, 0.62f);
        float t = 0.06f;
        b.Box(-depth, depth, -halfW - t, -halfW, 0f, height, c);
        b.Box(-depth, depth, halfW, halfW + t, 0f, height, c);
        b.Box(-depth, depth, -halfW - t, halfW + t, height, height + 0.05f, new Color(0.54f, 0.54f, 0.56f));
        return b;
    }

    /// <summary>Tribuna: zinapoyali o'rindiqlar va rang-barang tomoshabinlar. x — uzunasiga, y — chuqurligi.</summary>
    public static MeshBuilder Grandstand(float halfLen, float depth, int seed)
    {
        var b = new MeshBuilder();
        var rnd = new System.Random(seed);
        const int rows = 4;
        float rowD = depth / rows;
        for (int r = 0; r < rows; r++)
        {
            float y0 = r * rowD, h = 0.05f + r * 0.055f;
            b.Box(-halfLen, halfLen, y0, y0 + rowD, 0f, h, r % 2 == 0 ? new Color(0.72f, 0.74f, 0.78f) : new Color(0.62f, 0.64f, 0.7f));
            // tomoshabinlar
            for (float x = -halfLen + 0.04f; x < halfLen - 0.03f; x += 0.055f)
            {
                if (rnd.NextDouble() < 0.18) continue;
                var col = Color.HSVToRGB((float)rnd.NextDouble(), 0.6f, 0.9f);
                float cy = y0 + rowD * 0.5f;
                b.Box(x - 0.014f, x + 0.014f, cy - 0.012f, cy + 0.012f, h, h + 0.035f, col);
            }
        }
        // orqa devor va soyabon
        b.Box(-halfLen, halfLen, depth, depth + 0.03f, 0f, 0.34f, new Color(0.3f, 0.32f, 0.38f));
        b.Box(-halfLen - 0.02f, halfLen + 0.02f, depth * 0.35f, depth + 0.03f, 0.34f, 0.36f, new Color(0.85f, 0.22f, 0.2f));
        return b;
    }

    /// <summary>Bayroq ustuni (bayroq alohida model).</summary>
    public static MeshBuilder FlagPole()
    {
        var b = new MeshBuilder();
        b.Cone(0f, 0f, 0f, 0.008f, 0.42f, 0.006f, new Color(0.85f, 0.86f, 0.9f), 5);
        return b;
    }

    public static MeshBuilder Flag()
    {
        var b = new MeshBuilder();
        b.Box(0f, 0.12f, -0.003f, 0.003f, 0.3f, 0.4f, Color.white, true);
        return b;
    }

    /// <summary>Kaktus (cho'l): tana va 1–2 ta "qo'l".</summary>
    public static MeshBuilder Cactus(float r, int seed)
    {
        var b = new MeshBuilder();
        var rnd = new System.Random(seed);
        var g = new Color(0.27f, 0.52f, 0.28f) * (0.85f + 0.25f * (float)rnd.NextDouble());
        g.a = 1f;
        float h = r * (2.2f + (float)rnd.NextDouble() * 1.2f), w = r * 0.28f;
        b.Cone(0f, 0f, 0f, w, h, w * 0.9f, g, 7);
        b.Blob(new Vector3(0f, 0f, h), w * 0.9f, w * 0.9f, w * 0.6f, g, 7, 3, 0.02f, seed);
        int arms = 1 + rnd.Next(0, 2);
        for (int k = 0; k < arms; k++)
        {
            float side = k == 0 ? 1f : -1f, ah = h * (0.4f + 0.25f * (float)rnd.NextDouble()), aw = w * 0.7f;
            b.Box(-aw, aw, side * w * 0.6f, side * w * 2.2f, ah - aw, ah + aw, g * 0.95f);
            float x0 = side * w * 2.2f;
            b.Cone(0f, x0 - side * aw, ah, aw, ah + h * 0.35f, aw * 0.9f, g * 0.95f, 6);
        }
        return b;
    }

    /// <summary>Cho'l toshi (qumrang, yassiroq).</summary>
    public static MeshBuilder DesertRock(float r, int seed)
    {
        var b = new MeshBuilder();
        var rnd = new System.Random(seed);
        var c = new Color(0.78f, 0.55f, 0.36f) * (0.85f + 0.2f * (float)rnd.NextDouble());
        c.a = 1f;
        b.Blob(new Vector3(0f, 0f, r * 0.35f), r * 1.2f, r, r * 0.7f, c, 7, 4, 0.25f, seed);
        return b;
    }

    public static MeshBuilder Rock(float r, int seed)
    {
        var b = new MeshBuilder();
        var rnd = new System.Random(seed);
        var c = new Color(0.55f, 0.45f, 0.35f) * (0.85f + 0.25f * (float)rnd.NextDouble());
        c.a = 1f;
        b.Blob(new Vector3(0f, 0f, r * 0.3f), r, r * 0.85f, r * 0.62f, c, 7, 4, 0.22f, seed);
        return b;
    }
}

/// <summary>Bir 3D model: har kadrda kameraga qaragan uchburchaklarni uzoqdan yaqinga saralab chizadi.</summary>
public class SortedMesh : MonoBehaviour
{
    Mesh mesh;
    MeshRenderer mr;
    Vector3[] normals, centers;
    float[] keys;
    int[] order;
    readonly List<int> triList = new List<int>();
    float[] shade;
    bool[] tinted;
    float[] tintMul;
    int[] groups;
    Color[] baseColors, rawColors;
    readonly Dictionary<int, (Color col, float emis)> groupOverride = new Dictionary<int, (Color, float)>();
    Material spriteMaterial;
    bool litNow;
    Color tintCol = Color.white;
    float tintAlpha = 1f;
    bool hasTint;

    /// <summary>3D renderer mavjud bo'lsa: yoritiladigan (chuqurlik buferi bilan) material.</summary>
    public static Material LitMaterial;
    /// <summary>false — doim eski (saralanadigan) usulda chiziladi (masalan shaffof arvoh).</summary>
    public bool allowLit = true;
    /// <summary>true — trassa bo'ylab cho'zilgan katta model (masalan devorlar): masofa bo'yicha yashirilmaydi.</summary>
    public bool noCull;
    public bool IsLit => litNow;

    public MeshRenderer Renderer => mr;

    public static SortedMesh Create(string name, Transform parent, MeshBuilder b, Material mat, int sortingLayer)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var sm = go.AddComponent<SortedMesh>();
        sm.Init(b, mat, sortingLayer);
        return sm;
    }

    void Init(MeshBuilder b, Material mat, int sortingLayer)
    {
        mesh = new Mesh { name = gameObject.name };
        mesh.SetVertices(b.verts);
        mesh.SetColors(b.colors);
        int n = b.triNormal.Count;
        mesh.MarkDynamic();
        for (int i = 0; i < n * 3; i++) triList.Add(i);
        mesh.SetTriangles(triList, 0, false);
        baseColors = b.colors.ToArray();
        rawColors = b.rawColors.Count == b.colors.Count ? b.rawColors.ToArray() : baseColors;
        var nrm = new Vector3[b.verts.Count];
        for (int t = 0; t < b.triNormal.Count; t++) nrm[t * 3] = nrm[t * 3 + 1] = nrm[t * 3 + 2] = b.triNormal[t];
        if (b.vnorm.Count == b.verts.Count) mesh.SetNormals(b.vnorm); else mesh.SetNormals(nrm);
        mesh.RecalculateBounds();
        var bd = mesh.bounds;
        bd.Expand(0.2f);
        mesh.bounds = bd;
        normals = b.triNormal.ToArray();
        centers = b.triCenter.ToArray();
        shade = b.shade.ToArray();
        tinted = b.tinted.ToArray();
        tintMul = b.tintMul.Count == b.tinted.Count ? b.tintMul.ToArray() : null;
        groups = b.group.Count == b.colors.Count ? b.group.ToArray() : new int[b.colors.Count];
        keys = new float[n];
        order = new int[n];
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        mr = gameObject.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        spriteMaterial = mat;
        mr.sortingLayerID = sortingLayer;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    void OnDestroy() { if (mesh != null) Destroy(mesh); }

    /// <summary>Mashina rangida bo'yaladigan qismlarni qayta bo'yash.</summary>
    public void Tint(Color c, float alpha = 1f)
    {
        tintCol = c;
        tintAlpha = alpha;
        hasTint = true;
        RefreshColors();
    }

    /// <summary>Guruh rangini almashtiradi (masalan tormozda stop-chiroqlar yonadi). col.a e'tiborga olinmaydi.</summary>
    public void SetGroup(int g, Color col, float emis)
    {
        if (groupOverride.TryGetValue(g, out var cur) && cur.col == col && Mathf.Approximately(cur.emis, emis)) return;
        groupOverride[g] = (col, emis);
        RefreshColors();
    }

    void RefreshColors()
    {
        if (mesh == null) return;
        var cols = new Color[shade.Length];
        if (litNow)
        {
            var tc = MeshBuilder.ToSpace(new Color(tintCol.r, tintCol.g, tintCol.b, 1f));
            for (int i = 0; i < cols.Length; i++)
            {
                if (tinted[i] && hasTint && tintMul != null && tintMul[i] != 1f)
                {
                    float m = tintMul[i];
                    cols[i] = MeshBuilder.ToSpace(new Color(Mathf.Min(1f, tintCol.r * m), Mathf.Min(1f, tintCol.g * m), Mathf.Min(1f, tintCol.b * m), 1f));
                }
                else cols[i] = tinted[i] ? (hasTint ? tc : rawColors[i]) : rawColors[i];
                if (groups[i] != 0 && groupOverride.TryGetValue(groups[i], out var o))
                {
                    float gm = tinted[i] && tintMul != null ? tintMul[i] : 1f;   // bo'yoq zonasi (kapot/tom) — soyasi saqlanadi
                    cols[i] = MeshBuilder.ToSpace(new Color(Mathf.Min(1f, o.col.r * gm), Mathf.Min(1f, o.col.g * gm), Mathf.Min(1f, o.col.b * gm), 1f));
                    cols[i].a = 1f - o.emis;
                }
            }
            mesh.colors = cols;
            return;
        }
        if (!hasTint && groupOverride.Count == 0) { mesh.colors = baseColors; return; }
        Color c = tintCol;
        float alpha = hasTint ? tintAlpha : 1f;
        for (int i = 0; i < cols.Length; i++)
        {
            if (groups[i] != 0 && groupOverride.TryGetValue(groups[i], out var o))
            {
                float gm = (tinted[i] && tintMul != null ? tintMul[i] : 1f) * shade[i] * (1f + o.emis);
                cols[i] = MeshBuilder.ToSpace(new Color(Mathf.Min(1f, o.col.r * gm), Mathf.Min(1f, o.col.g * gm), Mathf.Min(1f, o.col.b * gm), 1f));
            }
            else
            {
                float m = tintMul != null ? tintMul[i] : 1f;
                cols[i] = tinted[i] && hasTint ? MeshBuilder.ToSpace(new Color(Mathf.Min(1f, c.r * shade[i] * m), Mathf.Min(1f, c.g * shade[i] * m), Mathf.Min(1f, c.b * shade[i] * m), 1f)) : baseColors[i];
            }
            cols[i].a = alpha;
        }
        mesh.colors = cols;
    }

    // ---- ezilish (shikast): uchlar asl holatidan zarba nuqtasiga qarab ichkariga suriladi
    Vector3[] baseVerts, curVerts;

    /// <summary>Lokal nuqta atrofida (radius) uchlarni dir yo'nalishida depth qadar suradi (yumshoq chekka bilan).</summary>
    public void Dent(Vector3 localPoint, float radius, float depth, Vector3 dir)
    {
        if (mesh == null) return;
        if (baseVerts == null) { baseVerts = mesh.vertices; curVerts = (Vector3[])baseVerts.Clone(); }
        float r2 = radius * radius;
        bool any = false;
        for (int i = 0; i < curVerts.Length; i++)
        {
            Vector3 d = baseVerts[i] - localPoint;
            float q = d.sqrMagnitude;
            if (q > r2) continue;
            float f = 1f - Mathf.Sqrt(q) / radius;
            f = f * f * (3f - 2f * f);
            // umumiy ezilish chegarasi: asl joyidan 5 sm dan uzoqqa ketmaydi; biroz notekis — g'ijim metall
            float jag = 0.75f + 0.5f * Mathf.PerlinNoise(baseVerts[i].x * 90f, baseVerts[i].y * 90f + baseVerts[i].z * 60f);
            Vector3 nv = curVerts[i] + dir * depth * f * jag;
            Vector3 off = nv - baseVerts[i];
            if (off.magnitude > 0.05f) nv = baseVerts[i] + off.normalized * 0.05f;
            curVerts[i] = nv;
            any = true;
        }
        if (any) mesh.vertices = curVerts;
    }

    Color[] origBase, origRaw;
    /// <summary>Yorqin (metall) qismlarni — masalan disklarni — berilgan rangga bo'yaydi; null — asl holi. Shina (qora) o'zgarmaydi.</summary>
    public void SetBrightTint(Color? c, System.Func<Vector3, bool> filter = null)
    {
        if (mesh == null) return;
        if (origBase == null) { origBase = (Color[])baseColors.Clone(); origRaw = (Color[])rawColors.Clone(); }
        var pos = filter != null ? mesh.vertices : null;
        for (int i = 0; i < baseColors.Length; i++)
        {
            baseColors[i] = origBase[i];
            rawColors[i] = origRaw[i];
            if (!c.HasValue) continue;
            Color o = origRaw[i];
            float lum = o.r * 0.3f + o.g * 0.59f + o.b * 0.11f;
            if (lum < 0.16f || tinted[i] || groups[i] != 0) continue;   // qora shina, kuzov rangi va chiroqlar o'zgarmaydi
            if (pos != null && !filter(pos[i])) continue;
            float k = Mathf.Clamp01(lum * 1.25f);
            var t = MeshBuilder.ToSpace(new Color(c.Value.r, c.Value.g, c.Value.b, 1f));
            rawColors[i] = new Color(t.r * k + 0.08f, t.g * k + 0.08f, t.b * k + 0.08f, o.a);
            Color ob = origBase[i];
            float lb = ob.r * 0.3f + ob.g * 0.59f + ob.b * 0.11f;
            baseColors[i] = new Color(t.r * lb * 1.25f, t.g * lb * 1.25f, t.b * lb * 1.25f, ob.a);
        }
        RefreshColors();
    }

    // ---- tribunadagi tomoshabinlar: rangli (to'yingan) uchlar sakraydi / qo'l silkitadi
    float[] crowdMask;
    Vector3[] crowdBase;
    public void WaveCrowd(float t, float amp)
    {
        if (mesh == null) return;
        if (crowdMask == null)
        {
            crowdBase = mesh.vertices;
            crowdMask = new float[crowdBase.Length];
            for (int i = 0; i < crowdBase.Length; i++)
            {
                Color.RGBToHSV(baseColors[i], out _, out float sat, out _);
                crowdMask[i] = sat > 0.35f ? 1f : 0f;
            }
        }
        var v = new Vector3[crowdBase.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var b = crowdBase[i];
            if (crowdMask[i] > 0f)
            {
                // har tomoshabin o'z vaqtida: x bo'yicha "to'lqin"
                float ph = Mathf.Sin(t * 9f + b.x * 55f + b.y * 31f);
                b.z -= Mathf.Max(0f, ph) * amp;
            }
            v[i] = b;
        }
        mesh.vertices = v;
    }

    /// <summary>Ezilishlarni tuzatadi (yangi poygada).</summary>
    public void ResetDents()
    {
        if (mesh == null || baseVerts == null) return;
        mesh.vertices = baseVerts;
        curVerts = (Vector3[])baseVerts.Clone();
    }

    /// <summary>Guruh rangini asl holiga qaytaradi (masalan kapot yana kuzov rangida bo'ladi).</summary>
    public void ClearGroup(int g)
    {
        if (groupOverride.Remove(g)) RefreshColors();
    }

    public void SetVisible(bool v) { if (mr != null) mr.enabled = v; }

    /// <summary>3D (chuqurlik buferli) rejim: yoritiladigan material, soyalar, uchburchaklar asl tartibda.</summary>
    public void ApplyLit(bool lit)
    {
        lit = lit && allowLit && LitMaterial != null;
        if (lit == litNow || mr == null) return;
        litNow = lit;
        mr.sharedMaterial = lit ? LitMaterial : spriteMaterial;
        mr.shadowCastingMode = lit ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = lit;
        if (lit)
        {
            triList.Clear();
            for (int i = 0; i < normals.Length * 3; i++) triList.Add(i);
            mesh.SetTriangles(triList, 0, false);
        }
        RefreshColors();
    }
    public void SetOrder(int o) { if (mr != null) mr.sortingOrder = o; }

    /// <summary>Kamera pozitsiyasiga ko'ra uchburchaklarni saralash.</summary>
    public void Sort(Vector3 camWorld)
    {
        Vector3 cl = transform.InverseTransformPoint(camWorld);
        int cnt = 0;
        for (int i = 0; i < normals.Length; i++)
        {
            Vector3 d = cl - centers[i];
            if (Vector3.Dot(normals[i], d) <= 0f) continue;   // orqa tomon
            keys[cnt] = -d.sqrMagnitude;                        // uzoqroq — birinchi
            order[cnt] = i;
            cnt++;
        }
        System.Array.Sort(keys, order, 0, cnt);
        triList.Clear();
        for (int k = 0; k < cnt; k++)
        {
            int t = order[k] * 3;
            triList.Add(t);
            triList.Add(t + 1);
            triList.Add(t + 2);
        }
        mesh.SetTriangles(triList, 0, false);
    }
}
