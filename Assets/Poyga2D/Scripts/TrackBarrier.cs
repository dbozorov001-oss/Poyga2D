using UnityEngine;

/// <summary>
/// Trassa atrofidagi to'siqlar (barer) ko'rinishini yaratadi.
/// Har bir piksel uchun trassa markaziy chizig'igacha bo'lgan masofa hisoblanadi, shuning uchun
/// to'siq yo'lni aniq kuzatib boradi va o'tkir burilishlarda ham o'zaro kesishmaydi.
/// Fizik chegara (CarController.ResolveWalls) aynan shu masofalardan foydalanadi.
/// </summary>
public class TrackBarrier : MonoBehaviour
{
    public const string ChildName = "Tosiqlar (barer)";
    const int PPU = 150;                                   // to'siq teksturasining aniqligi (piksel/birlik)
    const float Block = 0.22f;                             // bitta blok uzunligi (birlik)
    static readonly Color BlockA = new Color(0.13f, 0.38f, 0.85f);   // ko'k blok
    static readonly Color BlockB = new Color(0.93f, 0.93f, 0.95f);   // oq blok
    static readonly Vector2 ShadowOffset = new Vector2(0.035f, -0.05f);
    const float ShadowAlpha = 0.35f;

    [System.NonSerialized] public Texture2D texture;
    [System.NonSerialized] public Sprite sprite;

    void OnDestroy()
    {
        if (sprite != null) DestroyObj(sprite);
        if (texture != null) DestroyObj(texture);
    }

    static void DestroyObj(Object o)
    {
        if (Application.isPlaying) Destroy(o);
        else DestroyImmediate(o);
    }

    /// <summary>To'siq obyekti bo'lmasa (yoki eskirgan bo'lsa) yaratadi.</summary>
    public static void Ensure(TrackData td, bool force = false)
    {
        if (td == null || td.points == null || td.points.Count < 3) return;
        var old = td.transform.Find(ChildName);
        if (old != null)
        {
            var tb = old.GetComponent<TrackBarrier>();
            var sr = old.GetComponent<SpriteRenderer>();
            if (!force && tb != null && sr != null && sr.sprite != null) return;
            DestroyObj(old.gameObject);
        }
        Build(td);
    }

    static float Band(float d, float d0, float d1, float px) =>
        Mathf.Clamp01((d - d0) / px + 0.5f) * Mathf.Clamp01((d1 - d) / px + 0.5f);

    static void Build(TrackData td)
    {
        td.Prepare();
        var pts = td.points;
        int n = pts.Count;
        float d0 = td.BarrierInner, d1 = td.BarrierOuter;
        float px = 1f / PPU;
        float R = d1 + 2f * px;

        // chegaralar (faqat trassa atrofidagi hudud uchun tekstura)
        Vector2 min = pts[0], max = pts[0];
        foreach (var p in pts) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
        float pad = R + 0.12f;
        min -= new Vector2(pad, pad);
        max += new Vector2(pad, pad);
        int W = Mathf.CeilToInt((max.x - min.x) * PPU);
        int H = Mathf.CeilToInt((max.y - min.y) * PPU);

        var dist = new float[W * H];
        var arc = new float[W * H];
        for (int i = 0; i < dist.Length; i++) dist[i] = float.MaxValue;

        // 1) har bir segment atrofidagi pikselgacha eng qisqa masofa
        float cum = 0f;
        for (int k = 0; k < n; k++)
        {
            Vector2 a = pts[k], b = pts[(k + 1) % n], ab = b - a;
            float len = ab.magnitude;
            if (len < 1e-6f) continue;
            float l2 = len * len;
            int x0 = Mathf.Max(0, (int)((Mathf.Min(a.x, b.x) - R - min.x) * PPU));
            int x1 = Mathf.Min(W - 1, (int)((Mathf.Max(a.x, b.x) + R - min.x) * PPU));
            int y0 = Mathf.Max(0, (int)((Mathf.Min(a.y, b.y) - R - min.y) * PPU));
            int y1 = Mathf.Min(H - 1, (int)((Mathf.Max(a.y, b.y) + R - min.y) * PPU));
            for (int y = y0; y <= y1; y++)
            {
                float wy = min.y + (y + 0.5f) * px;
                int row = y * W;
                for (int x = x0; x <= x1; x++)
                {
                    float wx = min.x + (x + 0.5f) * px;
                    float t = ((wx - a.x) * ab.x + (wy - a.y) * ab.y) / l2;
                    t = t < 0f ? 0f : (t > 1f ? 1f : t);
                    float dx = wx - (a.x + t * ab.x), dy = wy - (a.y + t * ab.y);
                    float d2 = dx * dx + dy * dy;
                    int i = row + x;
                    if (d2 < dist[i]) { dist[i] = d2; arc[i] = cum + t * len; }
                }
            }
            cum += len;
        }
        for (int i = 0; i < dist.Length; i++) dist[i] = Mathf.Sqrt(dist[i]);

        // 2) rang berish: bloklar, silindrsimon soya-yorug'lik, chegara chiziqlari va tushgan soya
        int sx = Mathf.RoundToInt(ShadowOffset.x * PPU), sy = Mathf.RoundToInt(ShadowOffset.y * PPU);
        var cols = new Color32[W * H];
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            int i = y * W + x;
            float d = dist[i];
            float a = Band(d, d0, d1, px);

            float s = 0f;
            int ox = x - sx, oy = y - sy;
            if (ox >= 0 && ox < W && oy >= 0 && oy < H) s = Band(dist[oy * W + ox], d0, d1, px) * ShadowAlpha;

            float outA = a + s * (1f - a);
            if (outA <= 0.001f) { cols[i] = new Color32(0, 0, 0, 0); continue; }

            Color c = Color.black;
            if (a > 0f)
            {
                float v = Mathf.Clamp01((d - d0) / (d1 - d0));
                float u = arc[i] / Block;
                float fu = Mathf.Floor(u), fr = u - fu;
                c = (((int)fu & 1) == 0) ? BlockB : BlockA;
                float shade = 0.72f + 0.33f * Mathf.Sin(Mathf.PI * v);
                if (fr < 0.07f || fr > 0.93f) shade *= 0.6f;   // bloklar orasidagi tirqish
                if (v < 0.1f || v > 0.9f) shade *= 0.55f;      // tashqi kontur
                c *= shade;
            }
            // to'siq soya ustida
            float r = c.r * a / outA, g = c.g * a / outA, bl = c.b * a / outA;
            cols[i] = new Color32((byte)(Mathf.Clamp01(r) * 255f), (byte)(Mathf.Clamp01(g) * 255f),
                                  (byte)(Mathf.Clamp01(bl) * 255f), (byte)(Mathf.Clamp01(outA) * 255f));
        }

        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
        {
            name = "Tosiq_" + td.name,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        tex.SetPixels32(cols);
        tex.Apply(false, true);
        var sprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), PPU);
        sprite.name = tex.name;

        var go = new GameObject(ChildName);
        go.transform.SetParent(td.transform, false);
        go.transform.position = new Vector3((min.x + max.x) * 0.5f, (min.y + max.y) * 0.5f, td.transform.position.z);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        var parentSr = td.GetComponent<SpriteRenderer>();
        if (parentSr != null)
        {
            sr.sharedMaterial = parentSr.sharedMaterial;
            sr.sortingLayerID = parentSr.sortingLayerID;
            sr.sortingOrder = parentSr.sortingOrder + 2;
        }
        else sr.sortingOrder = 2;
        var tb = go.AddComponent<TrackBarrier>();
        tb.texture = tex;
        tb.sprite = sprite;

        if (!Application.isPlaying)
        {
            go.hideFlags = HideFlags.DontSave;
            tex.hideFlags = HideFlags.DontSave;
            sprite.hideFlags = HideFlags.DontSave;
        }
    }
}
