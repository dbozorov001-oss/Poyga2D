using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 3D ko'rinish uchun loyiha sozlamalari: Poyga2D → 3D rejimni sozlash.
/// - URP asset(lar)iga Universal (3D) renderer qo'shadi (2D renderer o'z joyida qoladi — tepadan ko'rinishlar uchun);
/// - quyosh soyalari va qo'shimcha chiroqlarni yoqadi;
/// - Resources/Poyga3D_Lit material (Poyga/Lit3D shader) yaratadi;
/// - sahnadagi RaceManager'ga 3D renderer indeksini yozadi.
/// </summary>
public static class Poyga3DSetup
{
    const string Root = "Assets/Poyga2D";
    const string RendererPath = Root + "/Settings/Poyga3D_Renderer.asset";
    const string MatPath = Root + "/Resources/Poyga3D_Lit.mat";

    [MenuItem("Poyga2D/3D rejimni sozlash")]
    public static void SetupMenu()
    {
        int idx = Setup();
        EditorUtility.DisplayDialog("Poyga2D — 3D", idx >= 0
            ? $"3D renderer tayyor (indeks {idx}). Sahna saqlandi."
            : "URP asset topilmadi — 3D sozlab bo'lmadi.", "OK");
    }

    /// <summary>Sozlaydi va 3D renderer indeksini qaytaradi (-1 — xato).</summary>
    public static int Setup()
    {
        Directory.CreateDirectory(Root + "/Settings");
        Directory.CreateDirectory(Root + "/Resources");
        AssetDatabase.Refresh();

        // 1) Universal (3D) renderer ma'lumoti
        var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
        if (rd == null)
        {
            rd = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(rd, RendererPath);
            AssetDatabase.SaveAssets();
        }

        // 2) barcha URP asset'larga qo'shish
        var assets = new List<UniversalRenderPipelineAsset>();
        if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset d) assets.Add(d);
        for (int q = 0; q < QualitySettings.names.Length; q++)
            if (QualitySettings.GetRenderPipelineAssetAt(q) is UniversalRenderPipelineAsset a && !assets.Contains(a)) assets.Add(a);
        int index = -1;
        foreach (var a in assets)
        {
            var so = new SerializedObject(a);
            var list = so.FindProperty("m_RendererDataList");
            if (list == null) continue;
            int found = -1;
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == rd) found = i;
            if (found < 0)
            {
                list.arraySize++;
                found = list.arraySize - 1;
                list.GetArrayElementAtIndex(found).objectReferenceValue = rd;
            }
            if (index < 0) index = found;
            else if (index != found) Debug.LogWarning($"Poyga2D: {a.name} da 3D renderer indeksi boshqacha ({found}).");
            SetIfExists(so, "m_MainLightRenderingMode", 1);          // piksel bo'yicha
            SetIfExists(so, "m_MainLightShadowsSupported", true);
            SetIfExists(so, "m_MainLightShadowmapResolution", 2048);
            SetIfExists(so, "m_AdditionalLightsRenderingMode", 1);   // piksel bo'yicha
            SetIfExists(so, "m_AdditionalLightsPerObjectLimit", 6);
            SetIfExists(so, "m_ShadowDistance", 22f);
            SetIfExists(so, "m_SoftShadowsSupported", true);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(a);
        }
        AssetDatabase.SaveAssets();

        // 3) material
        var shader = Shader.Find("Poyga/Lit3D");
        if (shader == null) Debug.LogError("Poyga2D: 'Poyga/Lit3D' shader topilmadi (Assets/Poyga2D/Shaders/Poyga3D.shader).");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (mat == null && shader != null)
        {
            mat = new Material(shader) { name = "Poyga3D_Lit" };
            AssetDatabase.CreateAsset(mat, MatPath);
        }
        else if (mat != null && shader != null && mat.shader != shader) mat.shader = shader;
        AssetDatabase.SaveAssets();

        // 4) sahnadagi RaceManager
        var rm = Object.FindAnyObjectByType<RaceManager>();
        if (rm != null && index >= 0)
        {
            var so = new SerializedObject(rm);
            so.FindProperty("render3DIndex").intValue = index;
            so.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(rm.gameObject.scene);
            EditorSceneManager.SaveScene(rm.gameObject.scene);
        }
        Debug.Log($"Poyga2D: 3D renderer indeksi = {index}, material = {(mat != null ? MatPath : "yo'q")}");
        return index;
    }

    static void SetIfExists(SerializedObject so, string name, object value)
    {
        var p = so.FindProperty(name);
        if (p == null) return;
        switch (value)
        {
            case bool b: p.boolValue = b; break;
            case int i: p.intValue = i; break;   // enum uchun ham xom qiymat
            case float f: p.floatValue = f; break;
        }
    }
}
