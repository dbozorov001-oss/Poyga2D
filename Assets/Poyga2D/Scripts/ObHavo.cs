using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kun vaqti va ob-havo: kun, shom, tun, yomg'ir, qor.
/// - butun sahna ustiga kamera oldida rangli shaffof "parda" (kechasi qorong'i, shomda to'q sariq);
/// - kechasi va yomg'irda mashina faralari, orqa chiroqlar va ko'cha chiroqlari yorug'ligi;
/// - yomg'ir/qor tomchilari ekranga IMGUI bilan chiziladi (RaceManager.OnGUI chaqiradi);
/// - yomg'ir va qorda yo'l sirpanchiq bo'ladi (CarController.SurfaceGrip).
/// </summary>
public class ObHavo : MonoBehaviour
{
    public enum Kind { Day, Dusk, Night, Rain, Snow }
    public static readonly string[] Names = { "Kun", "Shom", "Tun", "Yomg'ir", "Qor" };

    public Kind kind = Kind.Day;
    /// <summary>
    /// Kun va tunning almashishi: -1 — o'chiq (kind bo'yicha), 0..1 — kun (0) → shom (0.5) → tun (1).
    /// Poyga davomida RaceManager oshirib boradi: osmon, parda, quyosh va chiroqlar silliq o'zgaradi.
    /// </summary>
    public float cycle = -1f;
    /// <summary>Qum bo'roni kuchi (0..1) — sarg'ish parda, yo'l biroz sirpanchiq.</summary>
    public float sand;

    static Color Blend(Color day, Color dusk, Color night, float t) =>
        t < 0.5f ? Color.Lerp(day, dusk, t * 2f) : Color.Lerp(dusk, night, (t - 0.5f) * 2f);

    /// <summary>Hozirgi osmon rangi (kun-tun almashishini hisobga olib).</summary>
    public Color Sky => cycle >= 0f ? Blend(SkyColor(Kind.Day), SkyColor(Kind.Dusk), SkyColor(Kind.Night), cycle) : SkyColor(kind);
    Color Veil => cycle >= 0f ? Blend(VeilColor(Kind.Day), VeilColor(Kind.Dusk), VeilColor(Kind.Night), cycle) : VeilColor(kind);
    /// <summary>Grafika sifati: tomchilar soni koeffitsienti.</summary>
    public static float Density = 1f;
    /// <summary>3D (yoritiladigan) rejimda parda yengilroq — qorong'ilikni yorug'lik o'zi beradi.</summary>
    public static float VeilScale = 1f;
    public static bool Suppress2D;   // 3D kamerada haqiqiy 3D yog'in chiziladi — ekrandagi 2D tomchilar o'chadi
    SpriteRenderer veil;
    Texture2D softTex, coneTex;
    Sprite softSprite, coneSprite;
    Material mat;
    int layer;
    readonly List<SpriteRenderer> heads = new List<SpriteRenderer>(), tails = new List<SpriteRenderer>();
    readonly List<SpriteRenderer> glows = new List<SpriteRenderer>();
    readonly List<Vector4> drops = new List<Vector4>();   // x, y, tezlik, o'lcham (virtual ekran koordinatasi)
    float flash;   // chaqmoq
    bool lightningFired;
    /// <summary>Chaqmoq yorqinligi (0..1) — 3D yorug'lik ham shunga qarab bir zum kuchayadi.</summary>
    public float Flash => kind == Kind.Rain ? flash : 0f;
    /// <summary>Chaqmoq chaqdimi (bir marta o'qiladi) — momaqaldiroq ovozi uchun.</summary>
    public bool TakeLightning() { bool r = lightningFired; lightningFired = false; return r; }

    public static Color SkyColor(Kind k)
    {
        switch (k)
        {
            case Kind.Dusk: return new Color(0.93f, 0.58f, 0.42f);
            case Kind.Night: return new Color(0.04f, 0.06f, 0.14f);
            case Kind.Rain: return new Color(0.42f, 0.47f, 0.54f);
            case Kind.Snow: return new Color(0.78f, 0.82f, 0.88f);
            default: return new Color(0.55f, 0.77f, 0.97f);
        }
    }

    static Color VeilColor(Kind k)
    {
        switch (k)
        {
            case Kind.Dusk: return new Color(0.75f, 0.35f, 0.25f, 0.26f);
            case Kind.Night: return new Color(0.02f, 0.04f, 0.12f, 0.62f);
            case Kind.Rain: return new Color(0.12f, 0.16f, 0.24f, 0.36f);
            case Kind.Snow: return new Color(0.75f, 0.82f, 0.95f, 0.12f);
            default: return new Color(0f, 0f, 0f, 0f);
        }
    }

    public static float GripOf(Kind k) => k == Kind.Rain ? 0.84f : k == Kind.Snow ? 0.8f : 1f;
    public bool Lights => cycle >= 0f ? cycle > 0.4f : kind == Kind.Night || kind == Kind.Rain || kind == Kind.Dusk;

    public void Init(Material spriteMaterial, int sortingLayer)
    {
        mat = spriteMaterial;
        layer = sortingLayer;
        softTex = MakeTex(64, 64, (u, v) =>
        {
            float d = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
            float a = Mathf.Clamp01(1f - d);
            return a * a;
        });
        // fara nuri: o'ng tomonga (oldinga) kengayib boruvchi konus
        coneTex = MakeTex(128, 64, (u, v) =>
        {
            float half = 0.12f + 0.38f * u;
            float lat = Mathf.Abs(v - 0.5f) / half;
            if (lat > 1f) return 0f;
            float a = (1f - lat * lat) * Mathf.Clamp01(u * 6f) * (1f - u) * (1f - u);
            return a;
        });
        softSprite = Sprite.Create(softTex, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 64f);
        coneSprite = Sprite.Create(coneTex, new Rect(0, 0, 128, 64), new Vector2(0f, 0.5f), 128f);

        veil = MakeSprite("Ob-havo_parda", Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f), 470);
    }

    static Texture2D MakeTex(int w, int h, System.Func<float, float, float> alpha)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha((x + 0.5f) / w, (y + 0.5f) / h)) * 255f));
        t.SetPixels32(px);
        t.Apply(false, true);
        return t;
    }

    SpriteRenderer MakeSprite(string name, Sprite sp, int order)
    {
        var s = new GameObject(name).AddComponent<SpriteRenderer>();
        s.transform.SetParent(transform, false);
        s.sprite = sp;
        s.sharedMaterial = mat;
        s.sortingLayerID = layer;
        s.sortingOrder = order;
        s.enabled = false;
        return s;
    }

    /// <summary>Trassa almashganda: ko'cha chiroqlari joylari.</summary>
    public void SetLamps(IList<Vector2> lamps)
    {
        foreach (var g in glows) if (g != null) Destroy(g.gameObject);
        glows.Clear();
        if (lamps == null) return;
        foreach (var p in lamps)
        {
            var g = MakeSprite("Chiroq_nuri", softSprite, 478);
            g.transform.position = new Vector3(p.x, p.y, 0f);
            g.transform.localScale = Vector3.one * 0.9f;
            g.color = new Color(1f, 0.86f, 0.55f, 0.5f);
            glows.Add(g);
        }
    }

    void EnsureCarLights(int n)
    {
        while (heads.Count < n)
        {
            var h = MakeSprite("Fara", coneSprite, 479);
            h.color = new Color(1f, 0.95f, 0.78f, 0.55f);
            heads.Add(h);
            var t = MakeSprite("Orqa_chiroq", softSprite, 479);
            t.color = new Color(1f, 0.15f, 0.1f, 0.55f);
            tails.Add(t);
        }
    }

    /// <summary>Har kadr: parda kameraning to'liq ko'rinishini qoplaydi, faralar mashinalarga ergashadi.</summary>
    public void Tick(Camera cam, IList<CarController> cars, float dt)
    {
        CarController.SurfaceGrip = GripOf(kind) * (1f - 0.1f * sand);
        if (cycle >= 0f) kind = cycle < 0.3f ? Kind.Day : cycle < 0.75f ? Kind.Dusk : Kind.Night;
        var vc = Veil;
        // tepadan (2D) ko'rinishda parda Linear rang fazosida yengil ko'rinadi — biroz quyuqroq qilamiz
        if (cam != null && cam.orthographic) vc.a = Mathf.Min(0.88f, vc.a * (kind == Kind.Night ? 1.32f : 1.2f));
        vc.a *= VeilScale;
        if (sand > 0.01f) vc = Color.Lerp(vc, new Color(0.86f, 0.62f, 0.34f, 0.55f), sand * 0.85f);   // qum bo'roni: sarg'ish tuman
        if (kind == Kind.Rain && flash > 0f) vc = Color.Lerp(vc, new Color(0.9f, 0.95f, 1f, 0.35f), flash);
        flash = Mathf.Max(0f, flash - dt * 3f);
        if (kind == Kind.Rain && Random.value < dt * 0.06f) { flash = 1f; lightningFired = true; }   // ba'zan chaqmoq
        bool on = vc.a > 0.001f && cam != null;
        veil.enabled = on;
        if (on)
        {
            // kamera oldida, butun ko'rish maydonini qoplaydigan to'rtburchak
            var ct = cam.transform;
            if (cam.orthographic)
            {
                // tepadan: butun dunyoni qoplovchi katta parda (ikki kishilik o'yinda ikkala kamera uchun ham)
                veil.transform.position = new Vector3(0f, 0f, ct.position.z + 1f);
                veil.transform.rotation = Quaternion.identity;
                veil.transform.localScale = new Vector3(80f, 80f, 1f);
            }
            else
            {
                float dist = Mathf.Max(cam.nearClipPlane * 1.5f, 0.05f);
                float hgt = 2f * dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                veil.transform.position = ct.position + ct.forward * dist;
                veil.transform.rotation = ct.rotation;
                veil.transform.localScale = new Vector3(hgt * cam.aspect * 1.3f, hgt * 1.3f, 1f);
            }
            veil.color = vc;
        }

        bool lights = Lights;
        float k = cycle >= 0f ? Mathf.Clamp01((cycle - 0.4f) / 0.5f) : kind == Kind.Night ? 1f : kind == Kind.Rain ? 0.7f : 0.45f;
        EnsureCarLights(cars.Count);
        for (int i = 0; i < heads.Count; i++)
        {
            bool vis = lights && i < cars.Count && cars[i] != null && cars[i].gameObject.activeInHierarchy;
            heads[i].enabled = tails[i].enabled = vis;
            if (!vis) continue;
            var c = cars[i];
            Vector2 nose = c.LocalToWorld(0.17f, 0f), tail = c.LocalToWorld(-0.2f, 0f);
            heads[i].transform.position = new Vector3(nose.x, nose.y, 0f);
            heads[i].transform.rotation = Quaternion.Euler(0f, 0f, c.angle * Mathf.Rad2Deg);
            heads[i].transform.localScale = new Vector3(1.15f, 0.75f, 1f);
            heads[i].color = new Color(1f, 0.95f, 0.78f, 0.5f * k);
            tails[i].transform.position = new Vector3(tail.x, tail.y, 0f);
            tails[i].transform.localScale = Vector3.one * (c.throttling ? 0.22f : 0.32f);   // tormozda yorqinroq
            tails[i].color = new Color(1f, 0.15f, 0.1f, (c.throttling ? 0.35f : 0.7f) * k);
        }
        foreach (var g in glows) if (g != null) g.enabled = lights;
    }

    // ------------------------------------------------------------------ yog'ingarchilik (IMGUI)
    /// <summary>Yomg'ir yoki qor tomchilarini virtual ekranga (vw x vh) chizadi. paused — harakatsiz.</summary>
    public void DrawPrecipitation(float vw, float vh, float dt, bool paused)
    {
        if (kind != Kind.Rain && kind != Kind.Snow) { drops.Clear(); return; }
        bool rain = kind == Kind.Rain;
        int target = Mathf.RoundToInt((rain ? 150 : 120) * Density);
        while (drops.Count < target)
            drops.Add(new Vector4(Random.Range(-100f, vw + 100f), Random.Range(-vh, vh), rain ? Random.Range(900f, 1300f) : Random.Range(60f, 130f), Random.Range(0.6f, 1.2f)));
        if (Event.current.type != EventType.Repaint || Suppress2D) return;
        float t = Time.unscaledTime;
        var old = GUI.matrix;
        if (rain) GUI.matrix = old * Matrix4x4.TRS(new Vector3(vw / 2f, vh / 2f, 0f), Quaternion.Euler(0f, 0f, 12f), Vector3.one) * Matrix4x4.Translate(new Vector3(-vw / 2f, -vh / 2f, 0f));
        for (int i = 0; i < drops.Count; i++)
        {
            var d = drops[i];
            if (!paused)
            {
                d.y += d.z * dt;
                if (!rain) d.x += Mathf.Sin(t * 1.3f + i) * 20f * dt;
                if (d.y > vh + 30f) { d.y = Random.Range(-60f, -10f); d.x = Random.Range(-100f, vw + 100f); }
                drops[i] = d;
            }
            if (rain)
                GUI.DrawTexture(new Rect(d.x, d.y, 1.6f * d.w, 26f * d.w), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0,
                                new Color(0.8f, 0.86f, 0.95f, 0.35f), 0, 1f);
            else
            {
                float s = 5f * d.w;
                GUI.DrawTexture(new Rect(d.x - s / 2f, d.y - s / 2f, s, s), softTex, ScaleMode.StretchToFill, true, 0,
                                new Color(1f, 1f, 1f, 0.9f), 0, 0);
            }
        }
        GUI.matrix = old;
    }

    void OnDestroy()
    {
        if (softTex != null) Destroy(softTex);
        if (coneTex != null) Destroy(coneTex);
    }
}
