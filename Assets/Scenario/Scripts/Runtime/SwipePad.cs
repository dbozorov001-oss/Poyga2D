using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Scenario
{
    /// <summary>
    /// Ekranda surishni (swipe) aniqlaydi: sichqoncha va sensorli ekranda ishlaydi (UI hodisalari orqali,
    /// shuning uchun eski Input klassi talab qilinmaydi). Surish tugaganda yo'nalish (Up/Down/Left/Right) beriladi.
    /// </summary>
    public class SwipePad : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public enum Dir { None, Left, Right, Up, Down }

        public event Action<Dir> Swiped;
        /// <summary>Surish uzunligining minimal chegarasi (ekran pikselida).</summary>
        public float minDistance = 70f;

        public void OnBeginDrag(PointerEventData e) { }
        public void OnDrag(PointerEventData e) { }

        public void OnEndDrag(PointerEventData e)
        {
            Vector2 d = e.position - e.pressPosition;
            if (d.magnitude < minDistance) return;
            Dir dir = Mathf.Abs(d.x) > Mathf.Abs(d.y) ? (d.x > 0 ? Dir.Right : Dir.Left) : (d.y > 0 ? Dir.Up : Dir.Down);
            if (Swiped != null) Swiped(dir);
        }
    }
}
