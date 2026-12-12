using UnityEngine;

namespace Scenario
{
    [CreateAssetMenu(menuName = "Scenario/Variable", fileName = "variable")]
    public class VariableData : ScenarioAssetBase
    {
        public string displayName;
        public VariableType type = VariableType.Int;
        [Tooltip("Boshlang'ich qiymat")] public int initial;
        [Tooltip("Eng kichik ruxsat etilgan qiymat")] public int min;
        [Tooltip("Eng katta ruxsat etilgan qiymat")] public int max = 10;
        [TextArea(1, 3)] public string description;
        [TextArea(2, 6), Tooltip("O'zgarish qoidalari: qaysi sahna/tanlov qanday o'zgartiradi")] public string rules;

        public override string DisplayTitle => displayName;
    }
}
