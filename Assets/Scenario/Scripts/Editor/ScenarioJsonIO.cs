using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Scenario;

namespace ScenarioTools
{
    /// <summary>scenario.json  &lt;-&gt;  ScriptableObject assetlar (Assets/Scenario/...) almashinuvi.</summary>
    public static class ScenarioJsonIO
    {
        public const string RootFolder = "Assets/Scenario";

        public static string JsonPath
        {
            get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Scenario", "scenario.json")); }
        }

        // ------------------------------- Menyu -------------------------------
        [MenuItem("Scenario/Import from JSON")]
        public static void ImportMenu()
        {
            if (!File.Exists(JsonPath))
            {
                EditorUtility.DisplayDialog("Scenario", "scenario.json topilmadi:\n" + JsonPath, "OK");
                return;
            }
            if (!EditorUtility.DisplayDialog("Scenario: Import",
                    "scenario.json dagi ma'lumotlar Assets/Scenario ichidagi assetlarga yoziladi.\n" +
                    "Shu ID li mavjud assetlarda Unity ichida qilgan o'zgarishlaringiz ustiga yoziladi.\n\n" +
                    "Avval \"Export to JSON\" qilib zaxira olishni tavsiya qilaman. Davom etamizmi?",
                    "Import", "Bekor qilish"))
                return;
            Import();
        }

        [MenuItem("Scenario/Export to JSON")]
        public static void ExportMenu()
        {
            if (File.Exists(JsonPath) &&
                !EditorUtility.DisplayDialog("Scenario: Export",
                    "Assetlar scenario.json ga yoziladi (mavjud fayl ustiga). Davom etamizmi?", "Export", "Bekor qilish"))
                return;
            Export();
        }

        // ------------------------------- Import -------------------------------
        public static void Import()
        {
            RootDto root = JsonUtility.FromJson<RootDto>(File.ReadAllText(JsonPath, Encoding.UTF8));
            if (root == null)
            {
                Debug.LogError("[Scenario] scenario.json o'qilmadi.");
                return;
            }

            foreach (VarDto d in root.variables)
            {
                VariableData a = Upsert<VariableData>("Variables", d.id);
                a.id = d.id; a.displayName = d.displayName;
                a.type = d.type == "Bool" ? VariableType.Bool : VariableType.Int;
                a.initial = d.initial; a.min = d.min; a.max = d.max; a.description = d.description; a.rules = d.rules;
                EditorUtility.SetDirty(a);
            }
            foreach (CharDto d in root.characters)
            {
                CharacterData a = Upsert<CharacterData>("Characters", d.id);
                a.id = d.id; a.displayName = d.displayName; a.age = d.age; a.role = d.role; a.externalGoal = d.externalGoal;
                a.innerNeed = d.innerNeed; a.motivation = d.motivation; a.fear = d.fear; a.conflict = d.conflict;
                a.speechStyle = d.speechStyle; a.finalChange = d.finalChange;
                a.relations = d.relations.Select(r => new Relation { targetId = r.targetId, kind = r.kind, note = r.note }).ToList();
                EditorUtility.SetDirty(a);
            }
            foreach (MissionDto d in root.missions)
            {
                MissionData a = Upsert<MissionData>("Missions", d.id);
                a.id = d.id; a.title = d.title; a.plotRole = d.plotRole; a.sceneIds = new List<string>(d.sceneIds);
                a.entryScene = d.entryScene; a.exitScenes = new List<string>(d.exitScenes); a.unlockCondition = d.unlockCondition;
                a.goal = d.goal; a.situationChange = d.situationChange; a.choiceIds = new List<string>(d.choiceIds);
                a.durationMin = Mathf.Clamp(d.durationMin, 1, 10); a.passport = d.passport;
                EditorUtility.SetDirty(a);
            }
            foreach (ChoiceDto d in root.choices)
            {
                ChoiceData a = Upsert<ChoiceData>("Choices", d.id);
                a.id = d.id; a.sceneId = d.sceneId; a.prompt = d.prompt; a.changesMissionMethod = d.changesMissionMethod;
                a.delayedNote = d.delayedNote;
                a.options = d.options.Select(o => new ChoiceOption
                {
                    label = o.label, playerLine = o.playerLine, conditions = FromCond(o.conditions),
                    effects = FromEff(o.effects), nextSceneId = o.nextSceneId
                }).ToList();
                EditorUtility.SetDirty(a);
            }
            foreach (SceneDto d in root.scenes)
            {
                SceneData a = Upsert<SceneData>("Scenes", d.id);
                a.id = d.id; a.title = d.title; a.missionId = d.missionId;
                SceneType st;
                a.type = Enum.TryParse(d.type, out st) ? st : SceneType.Dialogue;
                a.entry = FromCond(d.entry); a.location = d.location; a.participants = new List<string>(d.participants);
                a.purpose = d.purpose; a.events = d.events; a.choiceIds = new List<string>(d.choiceIds);
                a.effects = FromEff(d.effects);
                a.exits = d.exits.Select(e => new SceneExit { conditions = FromCond(e.conditions), nextSceneId = e.next, note = e.note }).ToList();
                a.lines = d.lines.Select(l => new DialogueLine
                {
                    id = l.id, speaker = l.speaker, choice = l.choice, text = l.text, showIf = FromCond(l.showIf), effects = FromEff(l.effects), next = l.next
                }).ToList();
                EditorUtility.SetDirty(a);
            }
            foreach (EndingDto d in root.endings)
            {
                EndingData a = Upsert<EndingData>("Endings", d.id);
                a.id = d.id; a.title = d.title; a.priority = d.priority; a.isFallback = d.isFallback;
                a.conditions = FromCond(d.conditions); a.finalSceneId = d.finalSceneId; a.summary = d.summary; a.fates = d.fates;
                EditorUtility.SetDirty(a);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Scenario] Import tugadi: " + root.variables.Count + " o'zgaruvchi, " + root.characters.Count + " personaj, " +
                      root.missions.Count + " missiya, " + root.choices.Count + " tanlov, " + root.scenes.Count + " sahna, " +
                      root.endings.Count + " yakun.");
        }

        // ------------------------------- Export -------------------------------
        /// <summary>Assets/Scenario dagi barcha assetlardan RootDto quradi (Export va Validate uchun).</summary>
        public static RootDto BuildDtoFromAssets()
        {
            RootDto root = new RootDto();
            if (File.Exists(JsonPath))
            {
                RootDto old = JsonUtility.FromJson<RootDto>(File.ReadAllText(JsonPath, Encoding.UTF8));
                if (old != null && old.meta != null) root.meta = old.meta; // meta (F.I.Sh., guruh, sana) saqlanadi
            }

            foreach (VariableData a in LoadAll<VariableData>())
                root.variables.Add(new VarDto
                {
                    id = a.id, displayName = a.displayName, type = a.type.ToString(), initial = a.initial,
                    min = a.min, max = a.max, description = a.description, rules = a.rules
                });
            foreach (CharacterData a in LoadAll<CharacterData>())
                root.characters.Add(new CharDto
                {
                    id = a.id, displayName = a.displayName, age = a.age, role = a.role, externalGoal = a.externalGoal,
                    innerNeed = a.innerNeed, motivation = a.motivation, fear = a.fear, conflict = a.conflict,
                    speechStyle = a.speechStyle, finalChange = a.finalChange,
                    relations = a.relations.Select(r => new RelDto { targetId = r.targetId, kind = r.kind, note = r.note }).ToList()
                });
            foreach (MissionData a in LoadAll<MissionData>())
                root.missions.Add(new MissionDto
                {
                    id = a.id, title = a.title, plotRole = a.plotRole, sceneIds = new List<string>(a.sceneIds), entryScene = a.entryScene,
                    exitScenes = new List<string>(a.exitScenes), unlockCondition = a.unlockCondition, goal = a.goal,
                    situationChange = a.situationChange, choiceIds = new List<string>(a.choiceIds), durationMin = a.durationMin,
                    passport = a.passport
                });
            foreach (ChoiceData a in LoadAll<ChoiceData>())
                root.choices.Add(new ChoiceDto
                {
                    id = a.id, sceneId = a.sceneId, prompt = a.prompt, changesMissionMethod = a.changesMissionMethod, delayedNote = a.delayedNote,
                    options = a.options.Select(o => new OptDto
                    {
                        label = o.label, playerLine = o.playerLine, conditions = ToCond(o.conditions), effects = ToEff(o.effects),
                        nextSceneId = o.nextSceneId
                    }).ToList()
                });
            foreach (SceneData a in LoadAll<SceneData>())
                root.scenes.Add(new SceneDto
                {
                    id = a.id, title = a.title, missionId = a.missionId, type = a.type.ToString(), entry = ToCond(a.entry),
                    location = a.location, participants = new List<string>(a.participants), purpose = a.purpose, events = a.events,
                    choiceIds = new List<string>(a.choiceIds), effects = ToEff(a.effects),
                    exits = a.exits.Select(e => new ExitDto { conditions = ToCond(e.conditions), next = e.nextSceneId, note = e.note }).ToList(),
                    lines = a.lines.Select(l => new LineDto
                    {
                        id = l.id, speaker = l.speaker, choice = l.choice, text = l.text, showIf = ToCond(l.showIf), effects = ToEff(l.effects), next = l.next
                    }).ToList()
                });
            foreach (EndingData a in LoadAll<EndingData>())
                root.endings.Add(new EndingDto
                {
                    id = a.id, title = a.title, priority = a.priority, isFallback = a.isFallback, conditions = ToCond(a.conditions),
                    finalSceneId = a.finalSceneId, summary = a.summary, fates = a.fates
                });

            return root;
        }

        public static void Export()
        {
            RootDto root = BuildDtoFromAssets();
            Directory.CreateDirectory(Path.GetDirectoryName(JsonPath));
            File.WriteAllText(JsonPath, JsonUtility.ToJson(root, true), new UTF8Encoding(false));
            Debug.Log("[Scenario] Export tugadi: " + JsonPath);
        }

        // ------------------------------- Yordamchilar -------------------------------
        static T Upsert<T>(string folder, string id) where T : ScenarioAssetBase
        {
            EnsureFolder(RootFolder, folder);
            string path = RootFolder + "/" + folder + "/" + id + ".asset";
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(RootFolder)) AssetDatabase.CreateFolder("Assets", "Scenario");
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }

        /// <summary>Assets/Scenario ichidagi T turidagi barcha assetlar, ID bo'yicha tartiblangan.</summary>
        public static List<T> LoadAll<T>() where T : ScenarioAssetBase
        {
            List<T> list = new List<T>();
            foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { RootFolder }))
            {
                T a = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (a != null) list.Add(a);
            }
            list.Sort((x, y) => string.CompareOrdinal(x.id, y.id));
            return list;
        }

        static List<Condition> FromCond(List<CondDto> src)
        {
            List<Condition> res = new List<Condition>();
            if (src == null) return res;
            foreach (CondDto c in src)
            {
                CompareOp op;
                if (!ScenarioOps.TryParse(c.op, out op)) Debug.LogWarning("[Scenario] Noma'lum operator: " + c.op);
                res.Add(new Condition { variable = c.variable, op = op, value = c.value });
            }
            return res;
        }

        static List<CondDto> ToCond(List<Condition> src)
        {
            List<CondDto> res = new List<CondDto>();
            if (src == null) return res;
            foreach (Condition c in src) res.Add(new CondDto { variable = c.variable, op = ScenarioOps.Symbol(c.op), value = c.value });
            return res;
        }

        static List<Effect> FromEff(List<EffDto> src)
        {
            List<Effect> res = new List<Effect>();
            if (src == null) return res;
            foreach (EffDto e in src)
                res.Add(new Effect
                {
                    variable = e.variable, op = e.op == "set" ? EffectOp.Set : EffectOp.Add, value = e.value, onlyIf = FromCond(e.onlyIf)
                });
            return res;
        }

        static List<EffDto> ToEff(List<Effect> src)
        {
            List<EffDto> res = new List<EffDto>();
            if (src == null) return res;
            foreach (Effect e in src)
                res.Add(new EffDto { variable = e.variable, op = e.op == EffectOp.Set ? "set" : "add", value = e.value, onlyIf = ToCond(e.onlyIf) });
            return res;
        }
    }
}
