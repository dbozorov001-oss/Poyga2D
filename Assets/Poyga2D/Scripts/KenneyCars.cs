using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tayyor 3D mashina modellari (Kenney "Car Kit", CC0 litsenziya — www.kenney.nl).
/// Modellar Resources/Mashinalar.bytes faylida ixcham ko'rinishda saqlanadi (bo'yoq qismlari, stop-chiroqlar,
/// faralar va oynalar oldindan belgilangan). Har bir kuzov uslubiga (style 0..7) bitta model to'g'ri keladi.
/// Koordinatalar MeshBuilder'dagidek: x — oldinga, y — chapga, h — yuqoriga.
/// Fayl topilmasa — eski (kod bilan quriladigan) mashinalar ishlatiladi.
/// </summary>
public static class KenneyCars
{
    public struct WheelInfo
    {
        public Vector3 center;   // (x, y, h)
        public bool left, front;
        public float radius;
        public int part;
    }

    struct Vtx
    {
        public Vector3 p, n;
        public Color col;
        public float mul, emis;
        public int group;
        public bool tint;
    }

    class Part
    {
        public bool wheel;
        public WheelInfo info;
        public Vtx[] v;
    }

    class Model
    {
        public string name;
        public List<Part> parts = new List<Part>();
        public WheelInfo[] wheels;
    }

    static Model[] models;
    static bool tried;

    // ---- Muskul-kar (IceMaan "CC96", CC0): 3 xil kuzov, 4 xil disk, qanot — garajda tanga bilan olinadi
    public const int MuscleStyle = 8;
    public const int MuscleBodies = 3, MuscleRims = 4;
    class MBody { public Vector3 spoiler; public WheelInfo[] wheels; public Vtx[] v; }
    static MBody[] mBodies;
    static Vtx[][] mRimL, mRimR;
    static Vtx[] mSpoiler;
    static bool mTried;

    /// <summary>Muskul-kar uslubi: 1000 + kuzov*100 + disk*10 + qanot (0/1).</summary>
    public static int MuscleStyleOf(int body, int rim, bool spoiler) =>
        1000 + Mathf.Clamp(body, 0, MuscleBodies - 1) * 100 + Mathf.Clamp(rim, 0, MuscleRims - 1) * 10 + (spoiler ? 1 : 0);
    public static bool IsMuscle(int style) => style == MuscleStyle || (style >= 1000 && style < CarModels3D.Base);
    static void DecodeMuscle(int style, out int body, out int rim, out bool spoiler)
    {
        if (style < 1000) { body = 0; rim = 0; spoiler = false; return; }
        body = Mathf.Clamp((style / 100) % 10, 0, MuscleBodies - 1);
        rim = Mathf.Clamp((style / 10) % 10, 0, MuscleRims - 1);
        spoiler = style % 10 != 0;
    }

    static Vtx[] ReadTris(byte[] d, ref int o)
    {
        int tc = System.BitConverter.ToInt32(d, o); o += 4;
        var v = new Vtx[tc * 3];
        for (int i = 0; i < tc * 3; i++)
        {
            var vx = new Vtx();
            vx.p = new Vector3(System.BitConverter.ToInt16(d, o), System.BitConverter.ToInt16(d, o + 2), System.BitConverter.ToInt16(d, o + 4)) / 20000f;
            o += 6;
            vx.n = new Vector3((sbyte)d[o], (sbyte)d[o + 1], (sbyte)d[o + 2]) / 127f;
            o += 3;
            vx.col = new Color(d[o] / 255f, d[o + 1] / 255f, d[o + 2] / 255f, 1f);
            o += 3;
            vx.mul = d[o++] / 100f;
            vx.group = d[o++];
            vx.emis = d[o++] / 255f;
            vx.tint = d[o++] != 0;
            v[i] = vx;
        }
        return v;
    }

    static bool LoadMuscle()
    {
        if (mTried) return mBodies != null;
        mTried = true;
        var ta = Resources.Load<TextAsset>("Muskul");
        if (ta == null) { Debug.LogWarning("Poyga2D: Resources/Muskul.bytes topilmadi"); return false; }
        try
        {
            var d = ta.bytes;
            int o = 0;
            float F() { float f = System.BitConverter.ToSingle(d, o); o += 4; return f; }
            int nb = System.BitConverter.ToInt32(d, o); o += 4;
            var bodies = new MBody[nb];
            for (int b = 0; b < nb; b++)
            {
                var mb = new MBody();
                mb.spoiler = new Vector3(F(), F(), F());
                mb.wheels = new WheelInfo[4];
                for (int i = 0; i < 4; i++)
                {
                    var c = new Vector3(F(), F(), F());
                    bool left = d[o++] != 0, front = d[o++] != 0;
                    mb.wheels[i] = new WheelInfo { center = c, left = left, front = front, part = -1 };
                }
                float r = F();
                for (int i = 0; i < 4; i++) mb.wheels[i].radius = r;
                mb.v = ReadTris(d, ref o);
                bodies[b] = mb;
            }
            int nr = System.BitConverter.ToInt32(d, o); o += 4;
            mRimL = new Vtx[nr][];
            mRimR = new Vtx[nr][];
            for (int r = 0; r < nr; r++) { mRimL[r] = ReadTris(d, ref o); mRimR[r] = ReadTris(d, ref o); }
            mSpoiler = ReadTris(d, ref o);
            mBodies = bodies;
            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Poyga2D: muskul-kar modelini o'qib bo'lmadi: " + e.Message);
            mBodies = null;
            return false;
        }
    }

    static bool TryBuildMuscle(int style, bool withWheels, out MeshBuilder b)
    {
        b = null;
        if (!LoadMuscle()) return false;
        DecodeMuscle(style, out int body, out int rim, out bool spoiler);
        var mb = mBodies[Mathf.Min(body, mBodies.Length - 1)];
        b = new MeshBuilder();
        AddVerts(b, mb.v, Vector3.zero);
        if (spoiler && mSpoiler != null) AddVerts(b, mSpoiler, mb.spoiler);
        if (withWheels)
            foreach (var w in mb.wheels) AddVerts(b, w.left ? mRimL[rim] : mRimR[rim], w.center);
        return true;
    }

    public static bool Available { get { Load(); return models != null && models.Length > 0; } }

    static void Load()
    {
        if (tried) return;
        tried = true;
        var ta = Resources.Load<TextAsset>("Mashinalar");
        if (ta == null) { Debug.LogWarning("Poyga2D: Resources/Mashinalar.bytes topilmadi — eski mashinalar ishlatiladi"); return; }
        try
        {
            var d = ta.bytes;
            int o = 0;
            int I32() { int v = System.BitConverter.ToInt32(d, o); o += 4; return v; }
            float F32() { float v = System.BitConverter.ToSingle(d, o); o += 4; return v; }
            short I16() { short v = System.BitConverter.ToInt16(d, o); o += 2; return v; }
            int n = I32();
            var list = new Model[n];
            for (int m = 0; m < n; m++)
            {
                var md = new Model();
                int ln = d[o++];
                md.name = System.Text.Encoding.ASCII.GetString(d, o, ln);
                o += ln;
                int np = I32();
                var wl = new List<WheelInfo>();
                for (int p = 0; p < np; p++)
                {
                    var part = new Part();
                    int kind = d[o++], fl = d[o++];
                    var c = new Vector3(F32(), F32(), F32());
                    float r = F32();
                    part.wheel = kind == 1;
                    part.info = new WheelInfo { center = c, left = (fl & 1) != 0, front = (fl & 2) != 0, radius = r, part = p };
                    int tc = I32();
                    part.v = new Vtx[tc * 3];
                    for (int i = 0; i < tc * 3; i++)
                    {
                        var vx = new Vtx();
                        vx.p = new Vector3(I16(), I16(), I16()) / 20000f;
                        vx.n = new Vector3((sbyte)d[o], (sbyte)d[o + 1], (sbyte)d[o + 2]) / 127f;
                        o += 3;
                        vx.col = new Color(d[o] / 255f, d[o + 1] / 255f, d[o + 2] / 255f, 1f);
                        o += 3;
                        vx.mul = d[o++] / 100f;
                        vx.group = d[o++];
                        vx.emis = d[o++] / 255f;
                        vx.tint = d[o++] != 0;
                        part.v[i] = vx;
                    }
                    md.parts.Add(part);
                    if (part.wheel) wl.Add(part.info);
                }
                md.wheels = wl.ToArray();
                list[m] = md;
            }
            models = list;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Poyga2D: mashina modellarini o'qib bo'lmadi: " + e.Message);
            models = null;
        }
    }

    static Model Get(int style)
    {
        Load();
        if (models == null || models.Length == 0) return null;
        return models[Mathf.Clamp(style, 0, models.Length - 1)];
    }

    static void AddPart(MeshBuilder b, Part part, Vector3 offset) => AddVerts(b, part.v, offset);

    static void AddVerts(MeshBuilder b, Vtx[] v, Vector3 offset)
    {
        for (int i = 0; i + 2 < v.Length; i += 3)
        {
            var a = v[i]; var bb = v[i + 1]; var c = v[i + 2];
            b.curGroup = a.group;
            b.curEmis = a.emis;
            b.AddTri(a.p + offset, bb.p + offset, c.p + offset, a.n, bb.n, c.n, a.col, bb.col, c.col, a.tint, a.mul, bb.mul, c.mul);
        }
        b.curGroup = 0;
        b.curEmis = 0f;
    }

    /// <summary>Kuzov (withWheels — g'ildiraklar bilan birga). Model yo'q bo'lsa false.</summary>
    public static bool TryBuild(int style, bool withWheels, out MeshBuilder b)
    {
        b = null;
        if (IsMuscle(style)) return TryBuildMuscle(style, withWheels, out b);
        var md = Get(style);
        if (md == null) return false;
        b = new MeshBuilder();
        foreach (var part in md.parts)
        {
            if (part.wheel && !withWheels) continue;
            AddPart(b, part, part.wheel ? part.info.center : Vector3.zero);
        }
        return true;
    }

    public static WheelInfo[] Wheels(int style)
    {
        if (IsMuscle(style))
        {
            if (!LoadMuscle()) return null;
            DecodeMuscle(style, out int body, out _, out _);
            return mBodies[Mathf.Min(body, mBodies.Length - 1)].wheels;
        }
        var md = Get(style);
        return md != null ? md.wheels : null;
    }

    /// <summary>Bitta g'ildirak (markazi koordinata boshida).</summary>
    public static MeshBuilder WheelMesh(int style, WheelInfo w)
    {
        var b = new MeshBuilder();
        if (IsMuscle(style))
        {
            if (LoadMuscle())
            {
                DecodeMuscle(style, out _, out int rim, out _);
                AddVerts(b, w.left ? mRimL[rim] : mRimR[rim], Vector3.zero);
            }
            return b;
        }
        var md = Get(style);
        if (md != null) AddPart(b, md.parts[w.part], Vector3.zero);
        return b;
    }
}
