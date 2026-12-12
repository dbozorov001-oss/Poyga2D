using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Garajdagi tayyor 3D mashinalar (Resources/Garaj.bytes) va ularning tyuning qismlari.
/// Manbalar (barchasi bepul): IceMaan "CC96" (CC0) — Lochin, disklar va GT qanot; Cosmo "Low Poly Cars" (CC0);
/// designersoup "Low Poly Car Pack" 1 va 2 (o'yinda bepul ishlatish mumkin).
/// Koordinatalar MeshBuilder'dagidek: x — oldinga, y — chapga, h — yuqoriga.
///
/// Ko'rinish (style) bitta butun songa joylanadi: 1000000 + mashina*10000 + kuzov*1000 + disk*100 + qanot*10 + oyna.
/// disk: 0 — mashinaning o'z g'ildiraklari, 1..4 — umumiy disklar; oyna: 0..3 — tonirovka rangi.
/// </summary>
public static class CarModels3D
{
    public const int Base = 1000000;
    public const int SharedRims = 4;
    public static readonly Color[] GlassTints =
    {
        new Color(0.11f, 0.14f, 0.19f),   // asl (to'q)
        new Color(0.03f, 0.03f, 0.04f),   // qora tonirovka
        new Color(0.12f, 0.32f, 0.62f),   // ko'k
        new Color(0.62f, 0.46f, 0.12f),   // oltin (ko'zgu)
    };

    struct Vtx
    {
        public Vector3 p, n;
        public Color col;
        public float mul, emis;
        public int group;
        public bool tint;
    }

    class Wheel { public KenneyCars.WheelInfo info; public Vtx[] own; }
    class Body { public Vector3 anchor; public float width; public Wheel[] wheels; public Vtx[] v; }
    class Car { public string key; public bool wing; public Body[] bodies; }

    static Car[] cars;
    static Vtx[][] rimL, rimR;
    static Vtx[] spoiler;
    static bool tried;

    public static bool Available { get { Load(); return cars != null && cars.Length > 0; } }
    public static int Count { get { Load(); return cars != null ? cars.Length : 0; } }
    public static bool IsReady(int style) => style >= Base && style < Base + 1000000;

    public static int Style(int car, int body, int rim, bool wing, int glass) =>
        Base + Mathf.Clamp(car, 0, 99) * 10000 + Mathf.Clamp(body, 0, 9) * 1000 + Mathf.Clamp(rim, 0, 9) * 100 + (wing ? 10 : 0) + Mathf.Clamp(glass, 0, 9);

    static void Decode(int style, out int car, out int body, out int rim, out bool wing, out int glass)
    {
        int s = style - Base;
        car = s / 10000;
        body = (s / 1000) % 10;
        rim = (s / 100) % 10;
        wing = (s / 10) % 10 != 0;
        glass = s % 10;
    }

    public static int BodyCount(int car) { Load(); return cars != null && car >= 0 && car < cars.Length ? cars[car].bodies.Length : 1; }
    public static bool WingAllowed(int car) { Load(); return cars != null && car >= 0 && car < cars.Length && cars[car].wing; }

    static Vtx[] ReadTris(byte[] d, ref int o)
    {
        int tc = System.BitConverter.ToInt32(d, o); o += 4;
        var v = new Vtx[tc * 3];
        for (int i = 0; i < v.Length; i++)
        {
            var x = new Vtx();
            x.p = new Vector3(System.BitConverter.ToInt16(d, o), System.BitConverter.ToInt16(d, o + 2), System.BitConverter.ToInt16(d, o + 4)) / 20000f;
            o += 6;
            x.n = new Vector3((sbyte)d[o], (sbyte)d[o + 1], (sbyte)d[o + 2]) / 127f;
            o += 3;
            x.col = new Color(d[o] / 255f, d[o + 1] / 255f, d[o + 2] / 255f, 1f);
            o += 3;
            x.mul = d[o++] / 100f;
            x.group = d[o++];
            x.emis = d[o++] / 255f;
            x.tint = d[o++] != 0;
            v[i] = x;
        }
        return v;
    }

    static void Load()
    {
        if (tried) return;
        tried = true;
        var ta = Resources.Load<TextAsset>("Garaj");
        if (ta == null) { Debug.LogWarning("Poyga2D: Resources/Garaj.bytes topilmadi"); return; }
        try
        {
            var d = ta.bytes;
            int o = 4;   // "PG2C"
            float F() { float f = System.BitConverter.ToSingle(d, o); o += 4; return f; }
            int n = System.BitConverter.ToInt32(d, o); o += 4;
            var list = new Car[n];
            for (int c = 0; c < n; c++)
            {
                var car = new Car();
                int ln = d[o++];
                car.key = System.Text.Encoding.ASCII.GetString(d, o, ln);
                o += ln;
                int nb = System.BitConverter.ToInt32(d, o); o += 4;
                car.wing = d[o++] != 0;
                car.bodies = new Body[nb];
                for (int b = 0; b < nb; b++)
                {
                    var body = new Body();
                    body.anchor = new Vector3(F(), F(), F());
                    body.width = F();
                    body.wheels = new Wheel[4];
                    for (int w = 0; w < 4; w++)
                    {
                        var c3 = new Vector3(F(), F(), F());
                        float r = F();
                        bool left = d[o++] != 0, front = d[o++] != 0;
                        body.wheels[w] = new Wheel
                        {
                            info = new KenneyCars.WheelInfo { center = c3, radius = r, left = left, front = front, part = w },
                            own = ReadTris(d, ref o)
                        };
                    }
                    body.v = ReadTris(d, ref o);
                    car.bodies[b] = body;
                }
                list[c] = car;
            }
            int nr = System.BitConverter.ToInt32(d, o); o += 4;
            rimL = new Vtx[nr][];
            rimR = new Vtx[nr][];
            for (int r = 0; r < nr; r++) { rimL[r] = ReadTris(d, ref o); rimR[r] = ReadTris(d, ref o); }
            spoiler = ReadTris(d, ref o);
            cars = list;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Poyga2D: Garaj.bytes o'qilmadi: " + e.Message);
            cars = null;
        }
    }

    static void Add(MeshBuilder b, Vtx[] v, Vector3 off, float scale, Color? glass)
    {
        for (int i = 0; i + 2 < v.Length; i += 3)
        {
            var a = v[i]; var bb = v[i + 1]; var c = v[i + 2];
            Color ca = a.col, cb = bb.col, cc = c.col;
            if (glass.HasValue && a.group == 5) ca = cb = cc = glass.Value;
            b.curGroup = a.group == 5 ? 0 : a.group;
            b.curEmis = a.emis;
            b.AddTri(a.p * scale + off, bb.p * scale + off, c.p * scale + off, a.n, bb.n, c.n, ca, cb, cc, a.tint, a.mul, bb.mul, c.mul);
        }
        b.curGroup = 0;
        b.curEmis = 0f;
    }

    static Body BodyOf(int style, out int rim, out bool wing, out int glass, out Car car)
    {
        Decode(style, out int ci, out int bi, out rim, out wing, out glass);
        car = cars[Mathf.Clamp(ci, 0, cars.Length - 1)];
        return car.bodies[Mathf.Clamp(bi, 0, car.bodies.Length - 1)];
    }

    public static bool TryBuild(int style, bool withWheels, out MeshBuilder b)
    {
        b = null;
        Load();
        if (cars == null || !IsReady(style)) return false;
        var body = BodyOf(style, out int rim, out bool wing, out int glass, out var car);
        b = new MeshBuilder();
        Color? gl = glass > 0 ? GlassTints[Mathf.Clamp(glass, 0, GlassTints.Length - 1)] : (Color?)null;
        Add(b, body.v, Vector3.zero, 1f, gl);
        if (wing && car.wing && spoiler != null) Add(b, spoiler, body.anchor, body.width * 0.82f, null);
        if (withWheels)
            foreach (var w in body.wheels) AddWheel(b, w, rim, w.info.center);
        return true;
    }

    static void AddWheel(MeshBuilder b, Wheel w, int rim, Vector3 off)
    {
        if (rim > 0 && rimL != null && rim - 1 < rimL.Length)
            Add(b, w.info.left ? rimL[rim - 1] : rimR[rim - 1], off, w.info.radius, null);
        else
            Add(b, w.own, off, 1f, null);
    }

    public static KenneyCars.WheelInfo[] Wheels(int style)
    {
        Load();
        if (cars == null || !IsReady(style)) return null;
        var body = BodyOf(style, out _, out _, out _, out _);
        var r = new KenneyCars.WheelInfo[4];
        for (int i = 0; i < 4; i++) r[i] = body.wheels[i].info;
        return r;
    }

    public static MeshBuilder WheelMesh(int style, KenneyCars.WheelInfo wi)
    {
        var b = new MeshBuilder();
        Load();
        if (cars == null || !IsReady(style)) return b;
        var body = BodyOf(style, out int rim, out _, out _, out _);
        AddWheel(b, body.wheels[Mathf.Clamp(wi.part, 0, 3)], rim, Vector3.zero);
        return b;
    }
}
