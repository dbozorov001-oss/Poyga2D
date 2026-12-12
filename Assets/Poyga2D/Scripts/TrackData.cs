using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Darajalar bloki: trassa geometriyasi (yo'l nuqtalari), kengligi va AI qiyinligi.
/// Nuqtalar dunyo koordinatalarida saqlanadi (trassa obyekti (0,0) nuqtada turadi).
/// Trassa chetida to'siqlar bor: mashinalar yo'ldan chiqib keta olmaydi (TrackBarrier, CarController.ResolveWalls).
/// </summary>
[ExecuteAlways]
public class TrackData : MonoBehaviour
{
    [Header("Trassa")]
    public string trackName = "Trassa";
    [Range(1, 3)] public int stars = 1;
    [Tooltip("Yo'l kengligi (birlik)")] public float width = 1.2f;
    [Range(0.5f, 1f)] public float aiSkill = 0.8f;
    public Color grass = new Color(0.25f, 0.55f, 0.25f);

    [Header("Yo'l nuqtalari (waypoints)")]
    public List<Vector2> points = new List<Vector2>();

    [System.NonSerialized] public float[] dirs;
    [System.NonSerialized] public float step;
    /// <summary>Har bir nuqtadagi egrilik (1/radius), AI tezlik rejasi uchun.</summary>
    [System.NonSerialized] public float[] curv;

    /// <summary>Yo'l chetidagi qizil-oq kerb va to'siq orasidagi masofa.</summary>
    public const float BarrierGap = 0.07f;
    public const float BarrierThickness = 0.1f;

    /// <summary>Relyef (tepaliklar, trampline) — null bo'lsa trassa tekis.</summary>
    [System.NonSerialized] public Relyef relyef;
    public float H(Vector2 p) => relyef != null ? relyef.H(p.x, p.y) : 0f;

    public float HalfWidth => width * 0.5f;
    /// <summary>To'siqning ichki (yo'lga qaragan) cheti — markaziy chiziqdan masofa.</summary>
    public float BarrierInner => HalfWidth + BarrierGap;
    public float BarrierOuter => BarrierInner + BarrierThickness;
    public int Count => points.Count;
    public float Length => points.Count * step;

    /// <summary>Teskari yo'nalish: start nuqtasi joyida qoladi, qolgan nuqtalar tartibi aylantiriladi.</summary>
    [System.NonSerialized] public bool reversed;

    public void SetReversed(bool r)
    {
        if (r == reversed || points.Count < 3) return;
        reversed = r;
        var p0 = points[0];
        points.RemoveAt(0);
        points.Reverse();
        points.Insert(0, p0);
        Prepare();
    }

    public void Prepare()
    {
        int n = points.Count;
        dirs = new float[n];
        float total = 0f;
        for (int i = 0; i < n; i++)
        {
            Vector2 a = points[i], b = points[(i + 1) % n];
            dirs[i] = Mathf.Atan2(b.y - a.y, b.x - a.x);
            total += Vector2.Distance(a, b);
        }
        step = n > 0 ? total / n : 1f;
        curv = new float[n];
        for (int i = 0; i < n; i++)
        {
            float a0 = dirs[((i - 4) % n + n) % n], a1 = dirs[(i + 4) % n];
            curv[i] = Mathf.Abs(CarController.WrapAngle(a1 - a0)) / (8f * step);
        }
    }

    /// <summary>Eng yaqin yo'l nuqtasining indeksi. hint &gt;= 0 bo'lsa faqat atrofidan qidiradi.</summary>
    public int Nearest(Vector2 p, int hint, out float dist)
    {
        if (dirs == null || dirs.Length != points.Count) Prepare();
        int n = points.Count;
        float best = float.MaxValue;
        int bi = 0;
        if (hint < 0)
        {
            for (int i = 0; i < n; i++)
            {
                float d = (points[i] - p).sqrMagnitude;
                if (d < best) { best = d; bi = i; }
            }
        }
        else
        {
            for (int k = -30; k <= 30; k++)
            {
                int i = ((hint + k) % n + n) % n;
                float d = (points[i] - p).sqrMagnitude;
                if (d < best) { best = d; bi = i; }
            }
            float lim = HalfWidth * 1.6f;
            if (best > lim * lim) return Nearest(p, -1, out dist);
        }
        dist = Mathf.Sqrt(best);
        return bi;
    }

    void OnEnable() => TrackBarrier.Ensure(this);

    [ContextMenu("To'siqlarni qayta chizish")]
    void RebuildBarrier() => TrackBarrier.Ensure(this, true);

    /// <summary>
    /// Markaziy chiziqqacha (segmentlargacha) aniq masofa va eng yaqin nuqta.
    /// hint &gt;= 0 bo'lsa faqat shu indeks atrofidagi segmentlar tekshiriladi.
    /// </summary>
    public float DistanceToCenter(Vector2 p, int hint, out Vector2 closest)
    {
        if (dirs == null || dirs.Length != points.Count) Prepare();
        int n = points.Count;
        int start = 0, count = n;
        if (hint >= 0 && n > 64) { start = hint - 32; count = 64; }
        float best = float.MaxValue;
        closest = p;
        for (int k = 0; k < count; k++)
        {
            int i = ((start + k) % n + n) % n;
            Vector2 a = points[i], ab = points[(i + 1) % n] - a;
            float l2 = ab.sqrMagnitude;
            float t = l2 > 1e-8f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2) : 0f;
            Vector2 q = a + ab * t;
            float d = (p - q).sqrMagnitude;
            if (d < best) { best = d; closest = q; }
        }
        return Mathf.Sqrt(best);
    }

    void OnDrawGizmos()
    {
        if (points.Count < 2) return;
        Gizmos.color = new Color(1f, 0.85f, 0.1f);
        for (int i = 0; i < points.Count; i++)
            Gizmos.DrawLine(points[i], points[(i + 1) % points.Count]);
        Gizmos.color = Color.white;
        Gizmos.DrawWireSphere(points[0], 0.12f);
    }
}
