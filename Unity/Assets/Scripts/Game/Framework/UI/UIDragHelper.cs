using UnityEngine;
using UnityEngine.EventSystems;

namespace ET
{
    public static class UIDragHelper
    {
        public static bool GetLocalPoint(RectTransform parent, PointerEventData eventData, out Vector2 localPoint)
        {
            if (parent == null || eventData == null)
            {
                localPoint = Vector2.zero;
                return false;
            }

            Camera cam = ResolveLocalPointCamera(parent, eventData);
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, eventData.position, cam, out localPoint);
        }

        public static bool Contains(RectTransform target, PointerEventData eventData)
        {
            if (target == null || eventData == null)
            {
                return false;
            }

            Camera cam = ResolveCanvasCamera(GetRootCanvas(target));
            return RectTransformUtility.RectangleContainsScreenPoint(target, eventData.position, cam);
        }

        private static Camera ResolveLocalPointCamera(RectTransform parent, PointerEventData eventData)
        {
            Canvas parentRootCanvas = GetRootCanvas(parent);
            if (parentRootCanvas == null)
            {
                return eventData.pressEventCamera;
            }

            if (parentRootCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                return null;
            }

            GameObject sourceGo = eventData.pointerDrag != null
                ? eventData.pointerDrag
                : (eventData.pointerPress != null ? eventData.pointerPress : eventData.pointerEnter);
            Canvas sourceRootCanvas = sourceGo != null ? sourceGo.GetComponentInParent<Canvas>()?.rootCanvas : null;
            if (sourceRootCanvas == parentRootCanvas && eventData.pressEventCamera != null)
            {
                return eventData.pressEventCamera;
            }

            return parentRootCanvas.worldCamera;
        }

        private static Canvas GetRootCanvas(RectTransform rect)
        {
            Canvas canvas = rect.GetComponentInParent<Canvas>();
            return canvas != null ? canvas.rootCanvas : null;
        }

        private static Camera ResolveCanvasCamera(Canvas rootCanvas)
        {
            if (rootCanvas == null || rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                return null;
            }

            return rootCanvas.worldCamera;
        }
    }
}
