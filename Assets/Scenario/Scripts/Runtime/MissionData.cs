using System.Collections.Generic;
using UnityEngine;

namespace Scenario
{
    [CreateAssetMenu(menuName = "Scenario/Mission", fileName = "M00")]
    public class MissionData : ScenarioAssetBase
    {
        public string title;
        [TextArea(2, 4), Tooltip("Dramaturgik vazifasi")] public string plotRole;
        public List<string> sceneIds = new List<string>();
        public string entryScene;
        public List<string> exitScenes = new List<string>();
        [TextArea(1, 3)] public string unlockCondition;
        [TextArea(2, 4)] public string goal;
        [TextArea(2, 4), Tooltip("Missiya yakunigacha vaziyat qanday o'zgaradi")] public string situationChange;
        public List<string> choiceIds = new List<string>();
        [Range(1, 10), Tooltip("Taxminiy davomiylik (daqiqa)")] public int durationMin = 5;
        [TextArea(3, 10), Tooltip("Missiya pasporti (4-bosqichda to'ldiriladi)")] public string passport;

        public override string DisplayTitle => title;
    }
}
