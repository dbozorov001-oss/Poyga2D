using System.Collections.Generic;
using UnityEngine;

namespace Scenario
{
    [CreateAssetMenu(menuName = "Scenario/Choice", fileName = "CH00")]
    public class ChoiceData : ScenarioAssetBase
    {
        [Tooltip("Tanlov joylashgan sahna ID")] public string sceneId;
        [TextArea(1, 3)] public string prompt;
        [Tooltip("Tanlov missiyani bajarishning mavjud usulini o'zgartiradimi")] public bool changesMissionMethod;
        [TextArea(2, 4), Tooltip("Kechiktirilgan oqibat tavsifi")] public string delayedNote;
        public List<ChoiceOption> options = new List<ChoiceOption>();

        public override string DisplayTitle => prompt;
    }
}
