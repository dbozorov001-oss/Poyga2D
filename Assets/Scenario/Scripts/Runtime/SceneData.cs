using System.Collections.Generic;
using UnityEngine;

namespace Scenario
{
    [CreateAssetMenu(menuName = "Scenario/Scene", fileName = "SC00")]
    public class SceneData : ScenarioAssetBase
    {
        public string title;
        public SceneType type = SceneType.Dialogue;
        [Tooltip("Bog'liq missiya ID, masalan M01")] public string missionId;

        [Header("Kirish")]
        [Tooltip("Sahna ochilishi uchun shartlar (AND). Bo'sh = shartsiz. Bo'lsa: tarmoqqa xos sahna.")]
        public List<Condition> entry = new List<Condition>();
        public string location;
        [Tooltip("Ishtirokchi personaj ID'lari")] public List<string> participants = new List<string>();

        [Header("Mazmun")]
        [TextArea(2, 4)] public string purpose;
        [TextArea(3, 8)] public string events;
        [Tooltip("Tanlov ID'lari (ChoiceData.id)")] public List<string> choiceIds = new List<string>();
        [Tooltip("Dialog replikalari (5-bosqichda to'ldiriladi)")] public List<DialogueLine> lines = new List<DialogueLine>();

        [Header("Chiqish")]
        [Tooltip("Sahna tugaganda qo'llanadigan o'zgarishlar")] public List<Effect> effects = new List<Effect>();
        [Tooltip("Chiqishlar tartib bo'yicha tekshiriladi: birinchi bajarilgani ishlaydi")] public List<SceneExit> exits = new List<SceneExit>();

        public override string DisplayTitle => title;
    }
}
