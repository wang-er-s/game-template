using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ET
{
    public sealed class UIPointerRelay : MonoBehaviour,
        IPointerDownHandler,
        IPointerUpHandler,
        IPointerClickHandler,
        IBeginDragHandler,
        IDragHandler,
        IEndDragHandler
    {
        public event Action<PointerEventData> PointerDown;
        public event Action<PointerEventData> PointerUp;
        public event Action<PointerEventData> PointerClick;
        public event Action<PointerEventData> BeginDrag;
        public event Action<PointerEventData> Drag;
        public event Action<PointerEventData> EndDrag;

        public void OnPointerDown(PointerEventData eventData) => this.PointerDown?.Invoke(eventData);

        public void OnPointerUp(PointerEventData eventData) => this.PointerUp?.Invoke(eventData);

        public void OnPointerClick(PointerEventData eventData) => this.PointerClick?.Invoke(eventData);

        public void OnBeginDrag(PointerEventData eventData) => this.BeginDrag?.Invoke(eventData);

        public void OnDrag(PointerEventData eventData) => this.Drag?.Invoke(eventData);

        public void OnEndDrag(PointerEventData eventData) => this.EndDrag?.Invoke(eventData);

        private void OnDestroy()
        {
            this.PointerDown = null;
            this.PointerUp = null;
            this.PointerClick = null;
            this.BeginDrag = null;
            this.Drag = null;
            this.EndDrag = null;
        }
    }
}
