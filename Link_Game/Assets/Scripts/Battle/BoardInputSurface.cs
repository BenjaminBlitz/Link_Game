using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LinkGame
{
    /// <summary>Surface invisible posée sur le plateau qui relaie les événements du doigt / de la souris.</summary>
    public class BoardInputSurface : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IPointerUpHandler
    {
        public Action<PointerEventData> PointerDown;
        public Action<PointerEventData> PointerDrag;
        public Action<PointerEventData> PointerUp;

        public void OnPointerDown(PointerEventData e) => PointerDown?.Invoke(e);
        public void OnBeginDrag(PointerEventData e) => PointerDrag?.Invoke(e);
        public void OnDrag(PointerEventData e) => PointerDrag?.Invoke(e);
        public void OnPointerUp(PointerEventData e) => PointerUp?.Invoke(e);
    }
}
