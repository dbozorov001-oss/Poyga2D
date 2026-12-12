using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Garaj va bosh oyna uchun 3D vitrina: tanlangan mashinaning haqiqiy 3D modeli podiumda sekin aylanadi.
/// Alohida kamera uni o'yin dunyosidan uzoqda (alohida qatlamda) RenderTexture'ga chizadi, menyu esa shu rasmni ko'rsatadi.
/// Vitrina kamerasi chizilayotganda yorug'lik har doim kunduzgidek (tun yoki yomg'irdan qat'i nazar).
/// </summary>
public partial class RaceManager
{
    const int ShowLayer = 31;
    static readonly Vector3 ShowPos = new Vector3(300f, 300f, 0f);
    Camera showCam;
    RenderTexture showRT;
    Transform showRoot;
    SortedMesh showMesh, showNeon;
    int showStyle = -1;
    float showAngle = 30f;
    Color showColor;
    int showTintStyle = -1;
    bool showReady, showHooked;
    // vitrina kamerasi uchun vaqtincha almashtiriladigan yorug'lik qiymatlari
    Vector4 savedAmbient;
    bool savedSunOn;
    Color savedSunCol;
    float savedSunInt;
    Quaternion savedSunRot;

    bool InitShowcase()
    {
        if (showReady) return true;
        if (!world3DReady || SortedMesh.LitMaterial == null || meshMat == null) return false;
        showRoot = new GameObject("Vitrina").transform;
        showRoot.position = ShowPos;
        showRoot.gameObject.layer = ShowLayer;

        // podium: ikki qavatli doira va yorug' halqa
        var b = new MeshBuilder();
        b.Cone(0f, 0f, -0.03f, 0.34f, 0f, 0.34f, new Color(0.16f, 0.18f, 0.24f), 48);
        b.Cone(0f, 0f, 0f, 0.3f, 0.004f, 0.3f, new Color(0.24f, 0.27f, 0.35f), 48);
        b.curEmis = 0.7f;
        b.Cone(0f, 0f, -0.026f, 0.345f, -0.018f, 0.345f, new Color(1f, 0.78f, 0.2f), 48);
        b.curEmis = 0f;
        var pod = SortedMesh.Create("Vitrina_podium", showRoot, b, meshMat, spriteLayer);
        pod.gameObject.layer = ShowLayer;
        pod.ApplyLit(true);
        pod.SetVisible(true);

        showRT = new RenderTexture(1024, 576, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "Vitrina_RT" };
        var cg = new GameObject("Vitrina_kamera");
        showCam = cg.AddComponent<Camera>();
        showCam.cullingMask = 1 << ShowLayer;
        showCam.clearFlags = CameraClearFlags.SolidColor;
        showCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        showCam.fieldOfView = 25f;
        showCam.nearClipPlane = 0.05f;
        showCam.farClipPlane = 20f;
        showCam.targetTexture = showRT;
        showCam.depth = -20f;
        var target = ShowPos + new Vector3(0f, 0.02f, -0.012f);
        cg.transform.position = ShowPos + new Vector3(0f, -0.8f, -0.4f);
        cg.transform.rotation = Quaternion.LookRotation(target - cg.transform.position, Vector3.back);
        SetCamRenderer(showCam, true);
        showCam.enabled = false;
        // asosiy kameralar vitrinani ko'rmasin
        var main = Camera.main;
        if (main != null) main.cullingMask &= ~(1 << ShowLayer);
        if (!showHooked)
        {
            RenderPipelineManager.beginCameraRendering += OnShowBegin;
            RenderPipelineManager.endCameraRendering += OnShowEnd;
            showHooked = true;
        }
        showReady = true;
        return true;
    }

    void DestroyShowcase()
    {
        if (showHooked)
        {
            RenderPipelineManager.beginCameraRendering -= OnShowBegin;
            RenderPipelineManager.endCameraRendering -= OnShowEnd;
            showHooked = false;
        }
        if (showRT != null) { showRT.Release(); Destroy(showRT); }
    }

    void OnShowBegin(ScriptableRenderContext ctx, Camera cam)
    {
        if (cam != showCam || sun == null) return;
        savedAmbient = Shader.GetGlobalVector("_PoygaAmbient");
        savedSunOn = sun.enabled;
        savedSunCol = sun.color;
        savedSunInt = sun.intensity;
        savedSunRot = sun.transform.rotation;
        Shader.SetGlobalVector("_PoygaAmbient", new Vector4(0.46f, 0.48f, 0.56f, 1f));
        sun.enabled = true;
        sun.color = new Color(1f, 0.97f, 0.9f);
        sun.intensity = 1.05f;
        sun.transform.rotation = Quaternion.LookRotation(new Vector3(0.35f, 0.55f, 0.75f).normalized, Vector3.back);   // kameraga yaqin tomondan
    }

    void OnShowEnd(ScriptableRenderContext ctx, Camera cam)
    {
        if (cam != showCam || sun == null) return;
        Shader.SetGlobalVector("_PoygaAmbient", savedAmbient);
        sun.enabled = savedSunOn;
        sun.color = savedSunCol;
        sun.intensity = savedSunInt;
        sun.transform.rotation = savedSunRot;
    }

    /// <summary>Har kadr: vitrina kerakmi (garaj yoki bosh oyna) — kamerani yoqadi, modelni yangilaydi va aylantiradi.</summary>
    void UpdateShowcase()
    {
        bool want = state == State.Garage || (state == State.Menu && menuPage == MenuPage.Home);
        if (!want) { if (showCam != null) showCam.enabled = false; return; }
        if (!InitShowcase()) return;
        int m = save.car;
        int style = StyleOf(m);
        if (showMesh == null || style != showStyle)
        {
            if (showMesh != null) Destroy(showMesh.gameObject);
            showMesh = SortedMesh.Create("Vitrina_mashina", showRoot, MeshBuilder.Car(style, true), meshMat, spriteLayer);
            showMesh.gameObject.layer = ShowLayer;
            showMesh.ApplyLit(true);
            showMesh.SetVisible(true);
            showStyle = style;
            showStickerKey = "";
        }
        var pc = PaintColorOf(m);
        if (pc != showColor || showTintStyle != showStyle) { showMesh.Tint(pc); showColor = pc; showTintStyle = showStyle; }
        showMesh.SetGroup(MeshBuilder.AccentGroup, AccentOf(m), 0f);
        var rc = RoofColorOf(m); var hc = HoodColorOf(m);
        if (rc.HasValue) showMesh.SetGroup(MeshBuilder.RoofGroup, rc.Value, 0f); else showMesh.ClearGroup(MeshBuilder.RoofGroup);
        if (hc.HasValue) showMesh.SetGroup(MeshBuilder.HoodGroup, hc.Value, 0f); else showMesh.ClearGroup(MeshBuilder.HoodGroup);
        showMesh.SetGroup(MeshBuilder.TailGroup, new Color(0.9f, 0.1f, 0.08f), 0.3f);
        showAngle += Time.unscaledDeltaTime * 22f;
        showMesh.transform.localRotation = Quaternion.Euler(0f, 0f, showAngle);
        UpdateShowcaseStyle(showMesh, showRoot, style, ShowLayer);
        // garajda tanlangan neon ham vitrinada ko'rinadi
        if (showNeon == null)
        {
            showNeon = SortedMesh.Create("Vitrina_neon", showRoot, MeshBuilder.NeonPlate(), meshMat, spriteLayer);
            showNeon.gameObject.layer = ShowLayer;
            showNeon.ApplyLit(true);
        }
        showNeon.SetVisible(save.neonSel > 0);
        if (save.neonSel > 0) showNeon.SetGroup(MeshBuilder.NeonGroup, NeonColor, 0.95f);
        showNeon.transform.localRotation = showMesh.transform.localRotation;
        showCam.enabled = true;
    }

    /// <summary>Vitrina rasmini chizadi; tayyor bo'lmasa — false (o'rniga 2D rasm chiziladi).</summary>
    bool DrawShowcaseRT(Rect r)
    {
        if (!showReady || showRT == null || showCam == null || !showCam.enabled) return false;
        GUI.DrawTexture(r, showRT, ScaleMode.ScaleToFit, true);
        return true;
    }
}
