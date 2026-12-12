using System.Collections.Generic;
using UnityEngine;

namespace Scenario
{
    /// <summary>
    /// Barcha ssenariy assetlariga havolalar to'plami (o'yin ish vaqtida ham ishlashi uchun).
    /// Scenario → Create Play Scene menyusi uni avtomatik to'ldiradi; ssenariy o'zgarsa yana shu menyuni bosing.
    /// </summary>
    [CreateAssetMenu(menuName = "Scenario/Database", fileName = "ScenarioDatabase")]
    public class ScenarioDatabase : ScriptableObject
    {
        public List<VariableData> variables = new List<VariableData>();
        public List<CharacterData> characters = new List<CharacterData>();
        public List<MissionData> missions = new List<MissionData>();
        public List<SceneData> scenes = new List<SceneData>();
        public List<ChoiceData> choices = new List<ChoiceData>();
        public List<EndingData> endings = new List<EndingData>();

        public ScenarioEngine CreateEngine()
        {
            return new ScenarioEngine(variables, scenes, choices, endings, missions);
        }

        public CharacterData FindCharacter(string id)
        {
            return characters.Find(c => c != null && c.id == id);
        }
    }
}
