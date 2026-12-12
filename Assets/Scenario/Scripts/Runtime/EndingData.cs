using System.Collections.Generic;
using UnityEngine;

namespace Scenario
{
    [CreateAssetMenu(menuName = "Scenario/Ending", fileName = "END00")]
    public class EndingData : ScenarioAssetBase
    {
        public string title;
        [Tooltip("Kichik raqam = yuqori ustuvorlik (1 birinchi tekshiriladi)")] public int priority = 1;
        [Tooltip("Zaxira yakun: hech bir shart bajarilmasa ham shu yakun beriladi")] public bool isFallback;
        [Tooltip("Yakun shartlari (AND). Zaxira yakunda bo'sh bo'ladi.")] public List<Condition> conditions = new List<Condition>();
        public string finalSceneId;
        [TextArea(2, 4)] public string summary;
        [TextArea(2, 6), Tooltip("Personajlar taqdiri")] public string fates;

        public override string DisplayTitle => title;
    }
}
