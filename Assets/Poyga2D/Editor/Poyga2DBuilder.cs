using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// "Poyga2D" sahnasini, mashina prefablarini va trassa obyektlarini avtomatik yaratadi.
/// Menyu: Poyga2D → Sahnani yaratish.
/// </summary>
public static class Poyga2DBuilder
{
    const string Root = "Assets/Poyga2D";
    const string ScenePath = Root + "/Scenes/Poyga2D.unity";

    static readonly string[] CarSprites = { "car_red", "car_blue", "car_yellow", "car_green" };
    static readonly string[] CarNames = { "Siz", "Bobur", "Malika", "Jasur" };
    static readonly string[] CarObjects = { "Mashina_Qizil_Oyinchi", "Mashina_Kok_Bobur", "Mashina_Sariq_Malika", "Mashina_Yashil_Jasur" };

#pragma warning disable 0649   // maydonlar JsonUtility orqali to'ldiriladi
    [System.Serializable]
    class TrackJson
    {
        public string name;
        public int stars;
        public float width;
        public float ai;
        public float[] grass;
        public float[] xs;
        public float[] ys;
        public float[] tunnel;   // tunnel tomi rasmining markazi (bo'lsa)
    }
#pragma warning restore 0649

    [InitializeOnLoadMethod]
    static void AutoBuildOnce()
    {
        if (File.Exists(ScenePath) || SessionState.GetBool("Poyga2D_AutoBuild", false)) return;
        SessionState.SetBool("Poyga2D_AutoBuild", true);
        EditorApplication.delayCall += () =>
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode && !File.Exists(ScenePath)) Build();
        };
    }

    [MenuItem("Poyga2D/Sahnani yaratish")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Directory.CreateDirectory(Root + "/Prefabs");
        Directory.CreateDirectory(Root + "/Scenes");
        AssetDatabase.Refresh();

        // 1) Rasmlarni sprayt sifatida import qilish
        foreach (var file in Directory.GetFiles(Root + "/Sprites", "*.png"))
        {
            string p = file.Replace('\\', '/');
            if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) continue;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = Path.GetFileName(p).StartsWith("car") ? 800 : 250;   // yuqori aniqlikdagi rasmlar
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 4096;
            ti.SaveAndReimport();
        }

        var mat = AssetDatabase.LoadAssetAtPath<Material>(
            "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");

        // 2) Mashina prefablari
        var prefabs = new GameObject[CarSprites.Length];
        for (int i = 0; i < CarSprites.Length; i++)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{Root}/Sprites/{CarSprites[i]}.png");
            var go = new GameObject(CarObjects[i]);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 10;
            if (mat != null) sr.sharedMaterial = mat;

            var shadow = new GameObject("Soya");
            shadow.transform.SetParent(go.transform, false);
            shadow.transform.localPosition = new Vector3(-0.03f, -0.04f, 0f);
            var ssr = shadow.AddComponent<SpriteRenderer>();
            ssr.sprite = sprite;
            ssr.color = new Color(0f, 0f, 0f, 0.35f);
            ssr.sortingOrder = 9;
            if (mat != null) ssr.sharedMaterial = mat;

            var car = go.AddComponent<CarController>();
            car.carName = CarNames[i];
            car.isPlayer = i == 0;

            prefabs[i] = PrefabUtility.SaveAsPrefabAsset(go, $"{Root}/Prefabs/{CarObjects[i]}.prefab");
            Object.DestroyImmediate(go);
        }

        // 3) Sahna
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 3.6f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        camGo.AddComponent<AudioListener>();

        var tracksRoot = new GameObject("Trassalar (xaritalar)");
        var tracks = new List<TrackData>();
        for (int i = 0; ; i++)
        {
            var ta = AssetDatabase.LoadAssetAtPath<TextAsset>($"{Root}/Data/track_{i}.json");
            if (ta == null) break;
            var j = JsonUtility.FromJson<TrackJson>(ta.text);
            var go = new GameObject($"Trassa_{i + 1}_{j.name.Replace("'", "")}");
            go.transform.SetParent(tracksRoot.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{Root}/Sprites/track_{i}.png");
            sr.sortingOrder = 0;
            if (mat != null) sr.sharedMaterial = mat;
            var td = go.AddComponent<TrackData>();
            td.trackName = j.name;
            td.stars = j.stars;
            td.width = j.width;
            td.aiSkill = j.ai;
            td.grass = new Color(j.grass[0], j.grass[1], j.grass[2]);
            td.points = j.xs.Select((x, k) => new Vector2(x, j.ys[k])).ToList();
            // tunnel tomi: mashinalar ustida chiziladigan alohida rasm
            var roof = AssetDatabase.LoadAssetAtPath<Sprite>($"{Root}/Sprites/tunnel_{i}.png");
            if (roof != null && j.tunnel != null && j.tunnel.Length >= 2)
            {
                var rg = new GameObject("Tunel");
                rg.transform.SetParent(go.transform, false);
                rg.transform.position = new Vector3(j.tunnel[0], j.tunnel[1], 0f);
                var rsr = rg.AddComponent<SpriteRenderer>();
                rsr.sprite = roof;
                rsr.sortingOrder = 465;
                if (mat != null) rsr.sharedMaterial = mat;
            }
            go.SetActive(i == 0);
            tracks.Add(td);
        }
        cam.backgroundColor = tracks.Count > 0 ? tracks[0].grass : Color.gray;

        var carsRoot = new GameObject("Mashinalar");
        var cars = new CarController[prefabs.Length];
        for (int i = 0; i < prefabs.Length; i++)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[i], scene);
            inst.transform.SetParent(carsRoot.transform, true);
            cars[i] = inst.GetComponent<CarController>();
        }

        var rmGo = new GameObject("PoygaBoshqaruvchisi");
        var rm = rmGo.AddComponent<RaceManager>();
        rm.tracks = tracks.ToArray();
        rm.cars = cars;
        if (tracks.Count > 0) rm.PlaceCars(0);

        EditorSceneManager.SaveScene(scene, ScenePath);

        // 4) Build Settings ro'yxatiga birinchi sahna qilib qo'shish
        var list = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
        list.AddRange(EditorBuildSettings.scenes.Where(s => s.path != ScenePath));
        EditorBuildSettings.scenes = list.ToArray();

        Poyga3DSetup.Setup();   // 3D renderer va material (indeks sahnaga yoziladi)
        Selection.activeGameObject = rmGo;
        EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Object>(ScenePath));
        Debug.Log("Poyga2D: sahna yaratildi → " + ScenePath + ". Play (▶) tugmasini bosing.");
    }
}
