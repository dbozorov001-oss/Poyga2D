using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Trassa relyefi (balandlik): tepaliklar, qum tepalari va sakrash tramplinlari.
/// Balandlik — dunyo birligida, yuqoriga musbat (Unity'da z = -balandlik). Faqat 3D ko'rinishga ta'sir qiladi:
/// yo'l, yer, to'siqlar, bezaklar, mashinalar, kamera va effektlar shu yuzaga "o'tiradi"; 2D fizika o'zgarmaydi.
/// Mashina tramplindan tez o'tsa, havoga ko'tarilib, gravitatsiya bilan qaytib tushadi (CarVisual).
/// </summary>
public class Relyef
{
    /// <summary>Hozir poyga ketayotgan trassaning relyefi (null — tekis).</summary>
    public static Relyef Current;
    public static float At(Vector2 p) => Current != null ? Current.H(p.x, p.y) : 0f;
    public static float At(float x, float y) => Current != null ? Current.H(x, y) : 0f;

    struct Bump { public Vector2 c; public float a, r2; }
    struct Ramp { public Vector2 c, d, n; public float len, h, hw; }

    readonly List<Bump> bumps = new List<Bump>();
    readonly List<Ramp> ramps = new List<Ramp>();
    float duneAmp, duneFreq;
    Vector2 duneSeed;

    public void AddHill(Vector2 c, float height, float radius) => bumps.Add(new Bump { c = c, a = height, r2 = radius * radius });

    /// <summary>Trampline: yo'l bo'ylab len uzunlikda ko'tariladi (oxirida eng tik), so'ng keskin tushadi.</summary>
    public void AddRamp(Vector2 lip, Vector2 dir, float len, float height, float halfWidth)
    {
        dir.Normalize();
        ramps.Add(new Ramp { c = lip, d = dir, n = new Vector2(-dir.y, dir.x), len = len, h = height, hw = halfWidth });
    }

    /// <summary>Qum tepalari: yengil to'lqinlar (cho'l).</summary>
    public void SetDunes(float amp, float freq, int seed)
    {
        duneAmp = amp;
        duneFreq = freq;
        var r = new System.Random(seed);
        duneSeed = new Vector2((float)r.NextDouble() * 10f, (float)r.NextDouble() * 10f);
    }

    public float H(float x, float y) => Mathf.Max(0f, Terrain(x, y) + RampH(x, y));

    /// <summary>Faqat yer (tepaliklar + qum), tramplinsiz.</summary>
    public float Terrain(float x, float y)
    {
        float h = 0f;
        for (int i = 0; i < bumps.Count; i++)
        {
            var b = bumps[i];
            float dx = x - b.c.x, dy = y - b.c.y;
            h += b.a * Mathf.Exp(-(dx * dx + dy * dy) / b.r2);
        }
        if (duneAmp > 0f)
        {
            float u = x * duneFreq + duneSeed.x, v = y * duneFreq * 1.3f + duneSeed.y;
            float d = Mathf.Sin(u) * Mathf.Cos(v * 0.8f) + 0.5f * Mathf.Sin(u * 2.1f + v * 1.7f);
            h += duneAmp * (0.75f + 0.5f * d);
        }
        return h;
    }

    float RampH(float x, float y)
    {
        float h = 0f;
        for (int i = 0; i < ramps.Count; i++)
        {
            var r = ramps[i];
            float px = x - r.c.x, py = y - r.c.y;
            float u = px * r.d.x + py * r.d.y, v = Mathf.Abs(px * r.n.x + py * r.n.y);
            if (v > r.hw || u < -r.len || u > 0.05f) continue;
            float prof;
            if (u <= 0f) { float t = (u + r.len) / r.len; prof = t * t; }        // oxirida eng tik — mashina "otiladi"
            else prof = 1f - u / 0.05f;                                           // labdan keyin keskin pastga
            float side = 1f - Mathf.SmoothStep(0f, 1f, (v - (r.hw - 0.12f)) / 0.12f);
            h += r.h * prof * Mathf.Clamp01(side);
        }
        return h;
    }

    public Vector2 Gradient(float x, float y)
    {
        const float e = 0.03f;
        return new Vector2(H(x + e, y) - H(x - e, y), H(x, y + e) - H(x, y - e)) / (2f * e);
    }

    /// <summary>MeshBuilder uchlarini relyefga ko'taradi (uchlar dunyo koordinatasida bo'lishi kerak).</summary>
    public void Apply(MeshBuilder b, Vector3 origin)
    {
        for (int i = 0; i < b.verts.Count; i++)
        {
            var v = b.verts[i];
            v.z -= H(v.x + origin.x, v.y + origin.y);
            b.verts[i] = v;
        }
        for (int i = 0; i < b.triCenter.Count; i++)
        {
            var v = b.triCenter[i];
            v.z -= H(v.x + origin.x, v.y + origin.y);
            b.triCenter[i] = v;
        }
    }

    /// <summary>Tramplin "qutisi": ustki yuza (sariq-qora chiziqli chekkalar), yon devorlar va lab devori.
    /// Yo'l o'rtadan ustidan o'tadi; bu mesh tramplinni yerdan ajratib, uni aniq ko'rsatadi.</summary>
    public Mesh BuildRamps(Color wood)
    {
        var V = new List<Vector3>(); var C = new List<Color>(); var N = new List<Vector3>(); var T = new List<int>();
        Color dark = new Color(wood.r * 0.55f, wood.g * 0.5f, wood.b * 0.45f), yel = new Color(1f, 0.8f, 0.12f), blk = new Color(0.12f, 0.12f, 0.13f);
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col, Vector3 nUp)
        {
            int o = V.Count;
            V.Add(a); V.Add(b); V.Add(c); V.Add(d);
            var cc = MeshBuilder.ToSpace(col); cc.a = 1f;
            var n = new Vector3(nUp.x, nUp.y, -nUp.z);
            for (int k = 0; k < 4; k++) { C.Add(cc); N.Add(n); }
            T.Add(o); T.Add(o + 1); T.Add(o + 2); T.Add(o); T.Add(o + 2); T.Add(o + 3);
        }
        Vector3 P(Vector2 p, float lift) => new Vector3(p.x, p.y, -(H(p.x, p.y) - lift));
        Vector3 G(Vector2 p) => new Vector3(p.x, p.y, -Mathf.Max(0f, Terrain(p.x, p.y)) + 0.004f);
        foreach (var r in ramps)
        {
            const int steps = 12;
            float w = r.hw - 0.04f;
            for (int i = 0; i < steps; i++)
            {
                float u0 = -r.len + r.len * i / steps, u1 = -r.len + r.len * (i + 1) / steps;
                for (int sgn = -1; sgn <= 1; sgn += 2)
                {
                    Vector2 a0 = r.c + r.d * u0 + r.n * (sgn * w), a1 = r.c + r.d * u1 + r.n * (sgn * w);
                    // yon devor (yerdan tramplin ustigacha)
                    Quad(G(a0), G(a1), P(a1, 0.002f), P(a0, 0.002f), (i & 1) == 0 ? dark : dark * 0.9f, new Vector3(r.n.x * sgn, r.n.y * sgn, 0.2f));
                    // ustki chekka: sariq-qora ogohlantirish chiziqlari (yo'l chetidan tashqarida)
                    Vector2 b0 = r.c + r.d * u0 + r.n * (sgn * (w - 0.2f)), b1 = r.c + r.d * u1 + r.n * (sgn * (w - 0.2f));
                    Quad(P(b0, 0.004f), P(b1, 0.004f), P(a1, 0.004f), P(a0, 0.004f), (i & 1) == 0 ? yel : blk, Vector3.forward);
                }
            }
            // yo'l ustida: tramplin yuqori qismida sariq-qora ko'ndalang chiziqlar — sakrash joyi uzoqdan ko'rinsin
            {
                float wi = r.hw - 0.3f;
                const float band = 0.06f;
                int nb = 6;
                for (int b = 0; b < nb; b++)
                {
                    float u0 = -band * (nb - b), u1 = u0 + band;
                    Color bc = (b & 1) == 0 ? yel : blk;
                    for (int q = 0; q < 4; q++)   // eni bo'ylab 4 bo'lak — qiyalikka yaxshi yotadi
                    {
                        float v0 = -wi + 2f * wi * q / 4f, v1 = -wi + 2f * wi * (q + 1) / 4f;
                        Vector2 a0 = r.c + r.d * u0 + r.n * v0, a1 = r.c + r.d * u1 + r.n * v0;
                        Vector2 a2 = r.c + r.d * u1 + r.n * v1, a3 = r.c + r.d * u0 + r.n * v1;
                        Quad(P(a0, 0.0035f), P(a1, 0.0035f), P(a2, 0.0035f), P(a3, 0.0035f), bc, Vector3.forward);
                    }
                }
            }
            // lab devori: tramplin uchidan yerga tik tushadi
            Vector2 l0 = r.c - r.n * w, l1 = r.c + r.n * w;
            float hTop = r.h;
            Vector3 L(Vector2 p, float up) => new Vector3(p.x, p.y, -(Mathf.Max(0f, Terrain(p.x, p.y)) + up));
            Quad(L(l0, 0.004f), L(l1, 0.004f), L(l1, hTop), L(l0, hTop), dark * 0.8f, new Vector3(r.d.x, r.d.y, 0.1f));
            Quad(L(l0, hTop), L(l1, hTop), L(l1 + r.d * 0.002f, hTop - 0.01f), L(l0 + r.d * 0.002f, hTop - 0.01f), yel, Vector3.forward);
        }
        var mesh = new Mesh { name = "Tramplinlar" };
        mesh.SetVertices(V); mesh.SetColors(C); mesh.SetNormals(N); mesh.SetTriangles(T, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    public bool HasRamps => ramps.Count > 0;
    public int RampCount => ramps.Count;

    /// <summary>Relyefli yer: to'r (grid) mesh, rang — yer rangi va qiyalikka qarab biroz soyalangan.</summary>
    public Mesh BuildGround(Vector2 min, Vector2 max, float cell, Color col, float zLift, System.Func<float, float, float> sink = null)
    {
        int nx = Mathf.CeilToInt((max.x - min.x) / cell), ny = Mathf.CeilToInt((max.y - min.y) / cell);
        var verts = new Vector3[(nx + 1) * (ny + 1)];
        var norms = new Vector3[verts.Length];
        var cols = new Color[verts.Length];
        var light = new Vector3(-0.35f, 0.45f, 0.82f).normalized;
        for (int j = 0; j <= ny; j++)
        for (int i = 0; i <= nx; i++)
        {
            float x = min.x + (max.x - min.x) * i / nx, y = min.y + (max.y - min.y) * j / ny;
            int k = j * (nx + 1) + i;
            float hc = Mathf.Max(0f, Terrain(x, y));
            float h = hc;
            for (int q = 0; q < 8; q++)
            {
                float a = q * Mathf.PI * 0.25f;
                h = Mathf.Min(h, Mathf.Max(0f, Terrain(x + Mathf.Cos(a) * cell * 0.7f, y + Mathf.Sin(a) * cell * 0.7f)));
            }
            if (sink != null) h -= sink(x, y);   // yo'l ostida yer pastroq — qum/tepalik yo'l ustiga chiqmasin
            verts[k] = new Vector3(x, y, -h + zLift);
            const float e = 0.03f;
            var g = new Vector2(Terrain(x + e, y) - Terrain(x - e, y), Terrain(x, y + e) - Terrain(x, y - e)) / (2f * e);
            var nUp = new Vector3(-g.x, -g.y, 1f).normalized;          // (x, y, yuqori)
            norms[k] = new Vector3(nUp.x, nUp.y, -nUp.z);               // Unity: yuqori = -z
            float s = 0.86f + 0.2f * Vector3.Dot(nUp, light) + Mathf.Min(0.08f, hc * 0.12f);
            var c = MeshBuilder.ToSpace(new Color(col.r * s, col.g * s, col.b * s, 1f));
            c.a = 1f;
            cols[k] = c;
        }
        var tris = new int[nx * ny * 6];
        int t = 0;
        for (int j = 0; j < ny; j++)
        for (int i = 0; i < nx; i++)
        {
            int a = j * (nx + 1) + i, b = a + 1, c = a + nx + 1, d = c + 1;
            tris[t++] = a; tris[t++] = c; tris[t++] = b;
            tris[t++] = b; tris[t++] = c; tris[t++] = d;
        }
        var mesh = new Mesh { name = "Relyef_yer" };
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.vertices = verts;
        mesh.normals = norms;
        mesh.colors = cols;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        return mesh;
    }
}
