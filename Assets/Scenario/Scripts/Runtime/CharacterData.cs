using System.Collections.Generic;
using UnityEngine;

namespace Scenario
{
    [CreateAssetMenu(menuName = "Scenario/Character", fileName = "P00")]
    public class CharacterData : ScenarioAssetBase
    {
        public string displayName;
        public int age;

        [Header("Rol va maqsadlar")]
        [TextArea(2, 5), Tooltip("Hikoyadagi roli")] public string role;
        [TextArea(2, 5), Tooltip("Tashqi maqsad: personaj nimaga erishmoqchi")] public string externalGoal;
        [TextArea(2, 5), Tooltip("Ichki ehtiyoj: unga haqiqatan nima kerak")] public string innerNeed;
        [TextArea(2, 5), Tooltip("Motivatsiya: nima uchun harakat qiladi")] public string motivation;
        [TextArea(2, 5), Tooltip("Qo'rquv yoki zaif tomon")] public string fear;

        [Header("Munosabatlar va nutq")]
        [TextArea(2, 5), Tooltip("Boshqalar bilan ziddiyat")] public string conflict;
        [TextArea(2, 5), Tooltip("Nutq xususiyati: leksika, gap uzunligi, ohang, yashirin ma'no")] public string speechStyle;
        [TextArea(2, 5), Tooltip("Finalga kelib o'zgarishi")] public string finalChange;
        public List<Relation> relations = new List<Relation>();

        public override string DisplayTitle => displayName;
    }
}
