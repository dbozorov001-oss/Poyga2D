using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Scenario;

namespace ScenarioTools
{
    /// <summary>
    /// Scenario → Create Play Scene: ScenarioDatabase assetini to'ldiradi va ichida ScenarioGame bo'lgan
    /// o'ynaladigan sahnani (Assets/Scenario/Play/PitLanePlay.unity) yaratadi.
    /// </summary>
    public static class PlaySceneBuilder
    {
        const string Dir = "Assets/Scenario/Play";
        const string DbPath = Dir + "/ScenarioDatabase.asset";
        const string ScenePath = Dir + "/PitLanePlay.unity";
        const string SaveKey = "pitlane.save.v1";

        [MenuItem("Scenario/Create Play Scene")]
        public static void Create()
        {
            ScenarioDatabase db = RefreshDatabase();
            if (db == null) return;

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var go = new GameObject("PitLaneGame");
            var game = go.AddComponent<ScenarioGame>();
            game.database = db;
            game.showDebug = true;

            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(0x12, 0x15, 0x1C, 0xFF);
            }

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Scenario] O'ynaladigan sahna yaratildi: " + ScenePath);
            EditorUtility.DisplayDialog("Pit-Lane Mavsumi",
                "Sahna tayyor: " + ScenePath + "\n\n" +
                "1) Game oynasida proporsiyani portretga o'zgartiring (masalan 9:16 yoki 1080x1920).\n" +
                "2) Play tugmasini bosing.\n\n" +
                "Ssenariyni o'zgartirsangiz, Scenario → Update Play Database ni bosing.", "OK");
        }

        [MenuItem("Scenario/Update Play Database")]
        public static void UpdateDatabase()
        {
            ScenarioDatabase db = RefreshDatabase();
            if (db != null) Debug.Log("[Scenario] Play database yangilandi: " + db.scenes.Count + " sahna, " + db.choices.Count + " tanlov.");
        }

        [MenuItem("Scenario/Open Play Scene")]
        public static void Open()
        {
            if (!System.IO.File.Exists(ScenePath))
            {
                EditorUtility.DisplayDialog("Pit-Lane Mavsumi", "Sahna hali yaratilmagan. Avval Scenario → Create Play Scene ni bosing.", "OK");
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Scenario/Clear Play Save")]
        public static void ClearSave()
        {
            PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
            Debug.Log("[Scenario] O'yin saqlashi o'chirildi.");
        }

        static ScenarioDatabase RefreshDatabase()
        {
            var vars = ScenarioJsonIO.LoadAll<VariableData>();
            var scenes = ScenarioJsonIO.LoadAll<SceneData>();
            if (scenes.Count == 0 || vars.Count == 0)
            {
                EditorUtility.DisplayDialog("Pit-Lane Mavsumi", "Ssenariy assetlari topilmadi. Avval Scenario → Import from JSON ni bajaring.", "OK");
                return null;
            }
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Scenario", "Play");
            var db = AssetDatabase.LoadAssetAtPath<ScenarioDatabase>(DbPath);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<ScenarioDatabase>();
                AssetDatabase.CreateAsset(db, DbPath);
            }
            db.variables = vars;
            db.characters = ScenarioJsonIO.LoadAll<CharacterData>();
            db.missions = ScenarioJsonIO.LoadAll<MissionData>();
            db.scenes = scenes;
            db.choices = ScenarioJsonIO.LoadAll<ChoiceData>();
            db.endings = ScenarioJsonIO.LoadAll<EndingData>();
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            return db;
        }
    }
}
