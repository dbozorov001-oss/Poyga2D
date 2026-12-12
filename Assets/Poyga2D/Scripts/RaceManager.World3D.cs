using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Haqiqiy 3D ko'rinish (1-daraja): 3D kameralarda Universal renderer (chuqurlik buferi) ishlatiladi.
/// - yer: trassa rasmi yoritiladigan tekislik bo'lib chiziladi (soyalar tushadi);
/// - quyosh (yo'naltirilgan yorug'lik) va atrof yorug'ligi ob-havoga qarab o'zgaradi;
/// - kechasi ko'cha chiroqlari va mashina faralari haqiqiy yorug'lik beradi;
/// - modellar (mashina, daraxt, bino, devor) yoritiladi va soya tashlaydi.
/// Tepadan ko'rinishlar o'zgarmaydi (2D renderer).
/// </summary>
public partial class RaceManager
{
    [Header("3D ko'rinish (Poyga2D → 3D rejimni sozlash)")]
    [SerializeField] int render3DIndex = -1;

    bool world3DReady;
    Material litMat, fonMat;
    Light sun;
    MeshRenderer[] groundQuads = new MeshRenderer[0];
    MeshRenderer fonQuad;
    readonly List<Light> lampLights = new List<Light>();
    readonly List<Light> headLights = new List<Light>();
    int lampTrack = -1;
    bool lit3DNow;
    readonly Dictionary<Camera, int> camRenderer = new Dictionary<Camera, int>();

    void InitWorld3D()
    {
        if (render3DIndex < 0) return;
        litMat = Resources.Load<Material>("Poyga3D_Lit");
        if (litMat == null || !litMat.shader.isSupported) { Debug.LogWarning("Poyga2D: 3D material topilmadi — eski usul ishlatiladi."); return; }
        SortedMesh.LitMaterial = litMat;
        if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
        {
            urp.shadowDistance = 18f;
            if (QualitySettings.shadows == UnityEngine.ShadowQuality.Disable) QualitySettings.shadows = UnityEngine.ShadowQuality.All;
        }
        if (ghostMesh != null) ghostMesh.allowLit = false;   // arvoh shaffof bo'lib qoladi

        var sg = new GameObject("Quyosh");
        sun = sg.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.7f;
        sun.shadowBias = 0.02f;
        sun.shadowNormalBias = 0.2f;
        sun.transform.rotation = Quaternion.LookRotation(new Vector3(0.55f, -0.45f, 0.8f).normalized, Vector3.back);   // pastroq quyosh — soyalar uzunroq
        sun.enabled = false;
        RenderSettings.sun = sun;

        groundQuads = new MeshRenderer[tracks.Length];
        for (int t = 0; t < tracks.Length; t++)
        {
            var sr = tracks[t].GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null) continue;
            var sp = sr.sprite;
            var b = sp.bounds;
            var tex = sp.texture;
            var tr = sp.textureRect;
            var uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
            var m = new Material(litMat) { name = "Yer_" + t };
            m.SetTexture("_BaseMap", tex);
            groundQuads[t] = MakeQuad("Yer_3D", tracks[t].transform, b.min, b.max, uv, Color.white, 0.004f, m);
        }
        fonMat = new Material(litMat) { name = "Fon_3D" };
        fonQuad = MakeQuad("Fon_3D", null, new Vector2(-80f, -80f), new Vector2(80f, 80f), new Rect(0, 0, 1, 1), Color.white, 0.008f, fonMat);
        world3DReady = true;
    }

    static MeshRenderer MakeQuad(string name, Transform parent, Vector2 min, Vector2 max, Rect uv, Color col, float z, Material mat)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        var mesh = new Mesh { name = name };
        mesh.vertices = new[] { new Vector3(min.x, min.y, z), new Vector3(max.x, min.y, z), new Vector3(max.x, max.y, z), new Vector3(min.x, max.y, z) };
        mesh.uv = new[] { new Vector2(uv.xMin, uv.yMin), new Vector2(uv.xMax, uv.yMin), new Vector2(uv.xMax, uv.yMax), new Vector2(uv.xMin, uv.yMax) };
        var up = new Vector3(0f, 0f, -1f);
        mesh.normals = new[] { up, up, up, up };
        var c = MeshBuilder.ToSpace(col);
        c.a = 1f;
        mesh.colors = new[] { c, c, c, c };
        mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        mesh.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        // yer ham soya xaritasiga yoziladi — aks holda u yorug'lik "chuqurlik" doirasidan tashqarida qolib, soyalarni qabul qilmaydi
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        mr.receiveShadows = true;
        mr.enabled = false;
        return mr;
    }

    /// <summary>Kameraning renderer'ini almashtiradi: 3D — Universal, tepadan — 2D.</summary>
    void SetCamRenderer(Camera cam, bool lit)
    {
        if (!world3DReady || cam == null) return;
        int want = lit ? render3DIndex : 0;
        if (camRenderer.TryGetValue(cam, out int cur) && cur == want) return;
        var data = cam.GetUniversalAdditionalCameraData();
        if (data == null) return;
        data.SetRenderer(want);
        data.renderShadows = lit;
        camRenderer[cam] = want;
    }

    struct SkyLight { public Color sun, amb; public float intensity; }

    static SkyLight LightFor(ObHavo.Kind k)
    {
        switch (k)
        {
            case ObHavo.Kind.Dusk: return new SkyLight { sun = new Color(1f, 0.62f, 0.4f), intensity = 0.85f, amb = new Color(0.36f, 0.3f, 0.34f) };
            case ObHavo.Kind.Night: return new SkyLight { sun = new Color(0.5f, 0.6f, 0.95f), intensity = 0.16f, amb = new Color(0.14f, 0.16f, 0.25f) };
            case ObHavo.Kind.Rain: return new SkyLight { sun = new Color(0.8f, 0.85f, 0.95f), intensity = 0.5f, amb = new Color(0.42f, 0.45f, 0.52f) };
            case ObHavo.Kind.Snow: return new SkyLight { sun = new Color(1f, 1f, 1f), intensity = 0.75f, amb = new Color(0.5f, 0.53f, 0.6f) };
            default: return new SkyLight { sun = new Color(1f, 0.96f, 0.88f), intensity = 1.0f, amb = new Color(0.4f, 0.43f, 0.5f) };
        }
    }

    /// <summary>Har kadr (Update3D'dan): 3D yer, yorug'lik, chiroqlar va soya spraytlarini yoqadi/o'chiradi.</summary>
    void UpdateWorld3D(bool persp, int ti)
    {
        bool lit = persp && world3DReady;
        lit3DNow = lit;
        if (!world3DReady) return;
        ObHavo.VeilScale = lit ? 0.45f : 1f;
        for (int t = 0; t < tracks.Length; t++)
        {
            var sr = tracks[t].GetComponent<SpriteRenderer>();
            if (sr != null && sr.sprite != null) sr.enabled = !lit;
            if (t < groundQuads.Length && groundQuads[t] != null) groundQuads[t].enabled = lit && t == ti;
        }
        if (groundBg != null) groundBg.enabled = !lit;
        if (fonQuad != null)
        {
            fonQuad.enabled = lit;
            if (lit) fonMat.SetColor("_BaseColor", groundColor);
        }
        foreach (var cr in roadRenderers)   // muharrir va yangi trassalarning yo'l mesh'lari
        {
            if (cr == null) continue;
            cr.sharedMaterial = lit ? litMat : meshMat;
            cr.receiveShadows = lit;
        }
        foreach (var c in cars)
        {
            var soya = c.transform.Find("Soya");
            if (soya != null) { var ssr = soya.GetComponent<SpriteRenderer>(); if (ssr != null) ssr.enabled = !lit || save.graphics == 0; }
        }

        var kind = weather != null ? weather.kind : ObHavo.Kind.Day;
        var sl = LightFor(kind);
        if (weather != null && weather.cycle >= 0f)
        {
            // kun → shom → tun: quyosh yorug'ligi va atrof silliq o'zgaradi
            float t = weather.cycle;
            SkyLight a = LightFor(t < 0.5f ? ObHavo.Kind.Day : ObHavo.Kind.Dusk), b = LightFor(t < 0.5f ? ObHavo.Kind.Dusk : ObHavo.Kind.Night);
            float u = t < 0.5f ? t * 2f : (t - 0.5f) * 2f;
            sl = new SkyLight { sun = Color.Lerp(a.sun, b.sun, u), amb = Color.Lerp(a.amb, b.amb, u), intensity = Mathf.Lerp(a.intensity, b.intensity, u) };
        }
        sun.enabled = lit;
        float fl = weather != null ? weather.Flash : 0f;   // chaqmoq: bir zum oq yorug'lik
        sun.color = Color.Lerp(sl.sun, new Color(0.85f, 0.9f, 1f), fl);
        sun.intensity = sl.intensity + fl * 1.6f;
        sun.shadows = save.graphics == 0 ? LightShadows.None : LightShadows.Soft;
        var amb = sl.amb;
        Shader.SetGlobalVector("_PoygaAmbient", new Vector4(amb.r, amb.g, amb.b, 1f));

        // kechki chiroqlar (grafika: o'rta va yuqori)
        bool lights = lit && weather != null && weather.Lights && save.graphics >= 1;
        if (lampTrack != ti) RebuildLampLights(ti);
        foreach (var l in lampLights) if (l != null) l.enabled = lights && save.graphics == 2;
        while (headLights.Count < cars.Length)
        {
            var hg = new GameObject("Fara_3D");
            var hl = hg.AddComponent<Light>();
            hl.type = LightType.Spot;
            hl.range = 2.6f;
            hl.spotAngle = 70f;
            hl.intensity = 2.2f;
            hl.color = new Color(1f, 0.95f, 0.8f);
            hl.shadows = LightShadows.None;
            hl.enabled = false;
            headLights.Add(hl);
        }
        for (int i = 0; i < cars.Length; i++)
        {
            var c = cars[i];
            bool on = lights && c.gameObject.activeInHierarchy;
            headLights[i].enabled = on;
            if (!on) continue;
            Vector2 nose = c.LocalToWorld(0.16f, 0f);
            var fwd = new Vector3(Mathf.Cos(c.angle), Mathf.Sin(c.angle), 0.25f).normalized;   // oldinga va biroz pastga (+z — pastga)
            headLights[i].transform.position = new Vector3(nose.x, nose.y, -0.06f - Relyef.At(nose));
            headLights[i].transform.rotation = Quaternion.LookRotation(fwd, Vector3.back);
            // singan faralar: bittasi singan bo'lsa yorug'lik kamayadi va lipillaydi, ikkalasi singan bo'lsa juda xira
            var hv = VisualOf(c);
            int hb = hv != null ? hv.HeadBroken : 0;
            float flick = hb == 1 && Mathf.PerlinNoise(Time.time * 9f, i) < 0.35f ? 0.25f : 1f;
            headLights[i].intensity = 2.2f * (hb == 0 ? 1f : hb == 1 ? 0.55f * flick : 0.12f);
        }
    }

    void RebuildLampLights(int ti)
    {
        foreach (var l in lampLights) if (l != null) Destroy(l.gameObject);
        lampLights.Clear();
        lampTrack = ti;
        if (ti < 0 || ti >= props.Length || props[ti] == null) return;
        foreach (var p in props[ti].lampPositions)
        {
            var go = new GameObject("Chiroq_yorug'i");
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 1.3f;
            l.intensity = 1.0f;
            l.color = new Color(1f, 0.86f, 0.58f);
            l.shadows = LightShadows.None;
            l.enabled = false;
            go.transform.position = new Vector3(p.x, p.y, -0.32f - tracks[ti].H(p));
            lampLights.Add(l);
        }
    }
}
