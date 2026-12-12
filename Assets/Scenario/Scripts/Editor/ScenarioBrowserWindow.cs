using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Scenario;

namespace ScenarioTools
{
    /// <summary>
    /// Scenario → Browser: chapda barcha personaj/sahna/missiya/tanlov/yakun/o'zgaruvchilar ro'yxati (qidiruv bilan),
    /// o'ngda tanlangan asset maydonlarini tahrirlash. O'zgarishlar avtomatik saqlanadi.
    /// </summary>
    public class ScenarioBrowserWindow : EditorWindow
    {
        static readonly string[] Categories = { "Hammasi", "Personaj", "Sahna", "Missiya", "Tanlov", "Yakun", "O'zgaruvchi" };

        string search = "";
        int category;
        Vector2 listScroll;
        Vector2 detailScroll;
        ScenarioAssetBase selected;
        UnityEditor.Editor selectedEditor;
        readonly List<ScenarioAssetBase> all = new List<ScenarioAssetBase>();

        [MenuItem("Scenario/Browser")]
        public static void Open()
        {
            ScenarioBrowserWindow w = GetWindow<ScenarioBrowserWindow>("Scenario Browser");
            w.minSize = new Vector2(760, 420);
            w.Show();
        }

        void OnEnable() { Reload(); }

        void OnDisable() { DestroyEditor(); }

        void OnProjectChange() { Reload(); Repaint(); }

        void Reload()
        {
            all.Clear();
            all.AddRange(ScenarioJsonIO.LoadAll<CharacterData>());
            all.AddRange(ScenarioJsonIO.LoadAll<SceneData>());
            all.AddRange(ScenarioJsonIO.LoadAll<MissionData>());
            all.AddRange(ScenarioJsonIO.LoadAll<ChoiceData>());
            all.AddRange(ScenarioJsonIO.LoadAll<EndingData>());
            all.AddRange(ScenarioJsonIO.LoadAll<VariableData>());
            if (selected == null) DestroyEditor();
        }

        void DestroyEditor()
        {
            if (selectedEditor != null) DestroyImmediate(selectedEditor);
            selectedEditor = null;
        }

        void Select(ScenarioAssetBase asset)
        {
            if (asset == selected) return;
            DestroyEditor();
            selected = asset;
            if (asset != null) selectedEditor = UnityEditor.Editor.CreateEditor(asset);
            detailScroll = Vector2.zero;
            GUI.FocusControl(null);
        }

        static int CategoryOf(ScenarioAssetBase a)
        {
            if (a is CharacterData) return 1;
            if (a is SceneData) return 2;
            if (a is MissionData) return 3;
            if (a is ChoiceData) return 4;
            if (a is EndingData) return 5;
            return 6;
        }

        bool Matches(ScenarioAssetBase a)
        {
            if (category != 0 && CategoryOf(a) != category) return false;
            if (string.IsNullOrEmpty(search)) return true;
            string s = search.ToLowerInvariant();
            string title = a.DisplayTitle ?? "";
            return (a.id ?? "").ToLowerInvariant().Contains(s) || title.ToLowerInvariant().Contains(s);
        }

        void OnGUI()
        {
            DrawToolbar();
            EditorGUILayout.BeginHorizontal();
            DrawList();
            DrawDetail();
            EditorGUILayout.EndHorizontal();
        }

        void DrawToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            if (GUILayout.Button("Yangilash", EditorStyles.toolbarButton, GUILayout.Width(70))) Reload();
            if (GUILayout.Button("Import JSON", EditorStyles.toolbarButton, GUILayout.Width(90)))
            {
                ScenarioJsonIO.ImportMenu();
                Reload();
            }
            if (GUILayout.Button("Export JSON", EditorStyles.toolbarButton, GUILayout.Width(90))) ScenarioJsonIO.ExportMenu();
            if (GUILayout.Button("Hammasini saqlash", EditorStyles.toolbarButton, GUILayout.Width(120))) AssetDatabase.SaveAssets();
            GUILayout.FlexibleSpace();
            EditorGUILayout.LabelField("Jami: " + all.Count, EditorStyles.miniLabel, GUILayout.Width(70));
            EditorGUILayout.EndHorizontal();
        }

        void DrawList()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(280));
            search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
            category = GUILayout.SelectionGrid(category, Categories, 3, EditorStyles.miniButton);

            listScroll = EditorGUILayout.BeginScrollView(listScroll, GUI.skin.box);
            foreach (ScenarioAssetBase a in all)
            {
                if (a == null || !Matches(a)) continue;
                bool isSel = a == selected;
                GUIStyle style = new GUIStyle(EditorStyles.label);
                if (isSel) style.normal.textColor = Color.white;
                Rect r = EditorGUILayout.GetControlRect(false, 20);
                if (isSel) EditorGUI.DrawRect(r, new Color(0.17f, 0.36f, 0.53f, 1f));
                string title = a.DisplayTitle ?? "";
                if (title.Length > 34) title = title.Substring(0, 34) + "...";
                GUI.Label(r, a.id + "   " + title, style);
                if (Event.current.type == EventType.MouseDown && r.Contains(Event.current.mousePosition))
                {
                    Select(a);
                    Event.current.Use();
                }
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        void DrawDetail()
        {
            EditorGUILayout.BeginVertical();
            if (selected == null || selectedEditor == null)
            {
                EditorGUILayout.HelpBox("Chap tomondan personaj, sahna, missiya, tanlov, yakun yoki o'zgaruvchini tanlang.", MessageType.Info);
                EditorGUILayout.EndVertical();
                return;
            }

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(Categories[CategoryOf(selected)] + ": " + selected.id, EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Projectda ko'rsatish", GUILayout.Width(140))) EditorGUIUtility.PingObject(selected);
            if (GUILayout.Button("Saqlash", GUILayout.Width(70)))
            {
                EditorUtility.SetDirty(selected);
                AssetDatabase.SaveAssetIfDirty(selected);
            }
            EditorGUILayout.EndHorizontal();

            detailScroll = EditorGUILayout.BeginScrollView(detailScroll);
            EditorGUI.BeginChangeCheck();
            selectedEditor.OnInspectorGUI();
            if (EditorGUI.EndChangeCheck())
            {
                EditorUtility.SetDirty(selected);
                AssetDatabase.SaveAssetIfDirty(selected);
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }
    }
}
