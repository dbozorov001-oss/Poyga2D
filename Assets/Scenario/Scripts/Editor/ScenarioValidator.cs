using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Scenario;

namespace ScenarioTools
{
    /// <summary>Scenario → Validate: assetlarni tekshiradi va natijani Console'ga chiqaradi.</summary>
    public static class ScenarioValidator
    {
        [MenuItem("Scenario/Validate")]
        public static void Validate()
        {
            RootDto root = ScenarioJsonIO.BuildDtoFromAssets();
            if (root.scenes.Count == 0)
            {
                Debug.LogError("[Scenario] Assets/Scenario ichida ssenariy assetlari topilmadi. Avval Scenario → Import from JSON ni bajaring.");
                return;
            }

            ValidationResult r = ScenarioValidatorCore.Run(root);

            // Console'da bosilganda asset belgilanishi uchun ID → Object xaritasi
            foreach (Issue i in r.issues.Where(x => x.severity != Severity.Info))
            {
                Object ctx = FindAsset(i.id);
                string text = "[Scenario] " + i.message;
                if (i.severity == Severity.Error) Debug.LogError(text, ctx);
                else Debug.LogWarning(text, ctx);
            }

            var sb = new StringBuilder();
            sb.AppendLine("[Scenario] TEKSHIRUV NATIJASI");
            foreach (Issue i in r.issues.Where(x => x.severity == Severity.Info)) sb.AppendLine("  " + i.message);
            sb.AppendLine("  Tekshirilgan (sahna, holat) juftliklari: " + r.states + ", o'tishlar: " + r.transitions);
            sb.AppendLine("  Erishilgan sahnalar: " + r.visitedScenes.Count + "/" + root.scenes.Count);
            sb.AppendLine("  Erishilgan yakunlar: " + string.Join(", ", r.endingsReached.Select(kv => kv.Key + " (" + kv.Value + " holat)")));
            sb.AppendLine("  Bir nechta yakun sharti bajarilgan holatlar: " + r.priorityOverlaps + " (ustuvorlik bilan hal qilinadi)");
            sb.AppendLine("  Xatolar: " + r.Count(Severity.Error) + ", ogohlantirishlar: " + r.Count(Severity.Warning));
            sb.AppendLine(r.Count(Severity.Error) == 0 ? "  NATIJA: xato topilmadi ✓" : "  NATIJA: xatolar bor, yuqoridagi qizil qatorlarga qarang");
            if (r.Count(Severity.Error) == 0) Debug.Log(sb.ToString());
            else Debug.LogWarning(sb.ToString());
        }

        static Object FindAsset(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (string guid in AssetDatabase.FindAssets(id + " t:ScriptableObject", new[] { ScenarioJsonIO.RootFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(path) == id) return AssetDatabase.LoadAssetAtPath<ScenarioAssetBase>(path);
            }
            return null;
        }
    }
}
