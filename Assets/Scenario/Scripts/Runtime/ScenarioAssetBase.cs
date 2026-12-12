using UnityEngine;

namespace Scenario
{
    /// <summary>Barcha ssenariy assetlarining umumiy bazasi (Browser oynasi ro'yxati uchun).</summary>
    public abstract class ScenarioAssetBase : ScriptableObject
    {
        [Tooltip("Noyob ID (fayl nomi bilan bir xil bo'lishi kerak), masalan SC01")]
        public string id;

        /// <summary>Ro'yxatda ko'rsatiladigan nom.</summary>
        public abstract string DisplayTitle { get; }
    }
}
