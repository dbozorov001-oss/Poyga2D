using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Scenario
{
    /// <summary>Bosib turish (hold) tugmasi: bosilganda Pressed, qo'yib yuborilganda Released hodisasi.</summary>
    public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public event Action Pressed;
        public event Action Released;
        public bool Held { get; private set; }

        public void OnPointerDown(PointerEventData e)
        {
            if (Held) return;
            Held = true;
            if (Pressed != null) Pressed();
        }

        public void OnPointerUp(PointerEventData e) { Release(); }
        public void OnPointerExit(PointerEventData e) { Release(); }

        void Release()
        {
            if (!Held) return;
            Held = false;
            if (Released != null) Released();
        }
    }
}
