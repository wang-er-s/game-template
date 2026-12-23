using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UIEventSystem = UnityEngine.EventSystems.EventSystem;

namespace ET.Tests.PlayMode
{
    public static class UIInputTestHelper
    {
        public static bool Click(GameObject target)
        {
            if (target == null || !target.activeInHierarchy)
            {
                return false;
            }

            Vector2 screenPos = GetTargetScreenCenter(target);
            return ClickInternal(screenPos, target);
        }

        public static bool ClickAt(Vector2 screenPosition)
        {
            return ClickInternal(screenPosition, expectedTarget: null);
        }

        public static bool Drag(GameObject target, Vector2 startScreenPos, Vector2 endScreenPos, int steps = 4)
        {
            UIEventSystem eventSystem = RequireEventSystem();
            if (target == null || !target.activeInHierarchy)
            {
                return false;
            }

            int clampedSteps = Mathf.Max(1, steps);
            PointerEventData pointerData = CreatePointerData(eventSystem, startScreenPos);
            List<RaycastResult> results = new List<RaycastResult>(8);
            eventSystem.RaycastAll(pointerData, results);

            RaycastResult firstHit = FindFirstValidHit(results);
            if (firstHit.gameObject == null || !IsSameOrChild(firstHit.gameObject, target))
            {
                return false;
            }

            GameObject downHandler = ExecuteEvents.GetEventHandler<IPointerDownHandler>(firstHit.gameObject);
            GameObject beginDragHandler = ExecuteEvents.GetEventHandler<IBeginDragHandler>(firstHit.gameObject);
            GameObject dragHandler = ExecuteEvents.GetEventHandler<IDragHandler>(firstHit.gameObject);
            GameObject endDragHandler = ExecuteEvents.GetEventHandler<IEndDragHandler>(firstHit.gameObject);
            GameObject upHandler = ExecuteEvents.GetEventHandler<IPointerUpHandler>(firstHit.gameObject);
            GameObject dragTarget = dragHandler ?? beginDragHandler ?? endDragHandler;

            if (downHandler == null && dragTarget == null)
            {
                return false;
            }

            if (!IsInteractableTarget(dragTarget ?? downHandler))
            {
                return false;
            }

            pointerData.pointerCurrentRaycast = firstHit;
            pointerData.pointerPressRaycast = firstHit;
            pointerData.pointerEnter = firstHit.gameObject;
            pointerData.pointerPress = downHandler;
            pointerData.rawPointerPress = firstHit.gameObject;
            pointerData.pointerDrag = dragTarget;
            pointerData.eligibleForClick = false;

            if (downHandler != null)
            {
                ExecuteEvents.Execute(downHandler, pointerData, ExecuteEvents.pointerDownHandler);
            }

            pointerData.dragging = true;
            if (beginDragHandler != null)
            {
                ExecuteEvents.Execute(beginDragHandler, pointerData, ExecuteEvents.beginDragHandler);
            }

            for (int i = 1; i <= clampedSteps; i++)
            {
                Vector2 nextPos = Vector2.Lerp(startScreenPos, endScreenPos, (float)i / clampedSteps);
                pointerData.delta = nextPos - pointerData.position;
                pointerData.position = nextPos;

                results.Clear();
                eventSystem.RaycastAll(pointerData, results);
                RaycastResult currentHit = FindFirstValidHit(results);
                pointerData.pointerCurrentRaycast = currentHit;
                pointerData.pointerEnter = currentHit.gameObject;

                if (dragHandler != null)
                {
                    ExecuteEvents.Execute(dragHandler, pointerData, ExecuteEvents.dragHandler);
                }
            }

            pointerData.delta = Vector2.zero;
            if (endDragHandler != null)
            {
                ExecuteEvents.Execute(endDragHandler, pointerData, ExecuteEvents.endDragHandler);
            }

            pointerData.dragging = false;
            GameObject resolvedUpTarget = upHandler ?? downHandler;
            if (resolvedUpTarget != null)
            {
                ExecuteEvents.Execute(resolvedUpTarget, pointerData, ExecuteEvents.pointerUpHandler);
            }

            return true;
        }

        private static bool ClickInternal(Vector2 screenPosition, GameObject expectedTarget)
        {
            UIEventSystem eventSystem = RequireEventSystem();
            PointerEventData pointerData = CreatePointerData(eventSystem, screenPosition);
            List<RaycastResult> results = new List<RaycastResult>(8);
            eventSystem.RaycastAll(pointerData, results);

            RaycastResult firstHit = FindFirstValidHit(results);
            if (firstHit.gameObject == null)
            {
                return false;
            }

            if (expectedTarget != null && !IsSameOrChild(firstHit.gameObject, expectedTarget))
            {
                return false;
            }

            GameObject downHandler = ExecuteEvents.GetEventHandler<IPointerDownHandler>(firstHit.gameObject);
            GameObject upHandler = ExecuteEvents.GetEventHandler<IPointerUpHandler>(firstHit.gameObject);
            GameObject clickHandler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(firstHit.gameObject);
            GameObject primaryHandler = clickHandler ?? downHandler;

            if (primaryHandler == null)
            {
                return false;
            }

            if (expectedTarget != null && !IsSameOrChild(primaryHandler, expectedTarget) && !IsSameOrChild(expectedTarget, primaryHandler))
            {
                return false;
            }

            if (!IsInteractableTarget(primaryHandler))
            {
                return false;
            }

            pointerData.pointerCurrentRaycast = firstHit;
            pointerData.pointerPressRaycast = firstHit;
            pointerData.pointerEnter = firstHit.gameObject;
            pointerData.pointerPress = downHandler ?? clickHandler;
            pointerData.rawPointerPress = firstHit.gameObject;
            pointerData.eligibleForClick = true;

            if (downHandler != null)
            {
                ExecuteEvents.Execute(downHandler, pointerData, ExecuteEvents.pointerDownHandler);
            }

            GameObject resolvedUpTarget = upHandler ?? downHandler ?? clickHandler;
            if (resolvedUpTarget != null)
            {
                ExecuteEvents.Execute(resolvedUpTarget, pointerData, ExecuteEvents.pointerUpHandler);
            }

            if (clickHandler != null)
            {
                ExecuteEvents.Execute(clickHandler, pointerData, ExecuteEvents.pointerClickHandler);
            }

            return true;
        }

        private static UIEventSystem RequireEventSystem()
        {
            UIEventSystem current = UIEventSystem.current;
            if (current == null)
            {
                throw new InvalidOperationException(
                    "UIInputTestHelper requires an active EventSystem.current."
                    + "\nWhy: 没有活跃 EventSystem 时无法走 GraphicRaycaster/RaycastAll 真实输入链路。"
                    + "\nFix: 先通过 GameRuntimeTestHost.BootToGameReady() 启动游戏或在测试场景中创建 EventSystem。");
            }

            return current;
        }

        private static PointerEventData CreatePointerData(UIEventSystem eventSystem, Vector2 screenPos)
        {
            return new PointerEventData(eventSystem)
            {
                position = screenPos,
                pressPosition = screenPos,
                delta = Vector2.zero,
                button = PointerEventData.InputButton.Left,
                clickCount = 1,
            };
        }

        private static Vector2 GetTargetScreenCenter(GameObject target)
        {
            Canvas canvas = target.GetComponentInParent<Canvas>();
            Canvas rootCanvas = canvas != null ? canvas.rootCanvas : null;
            Camera cam = rootCanvas == null || rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null
                : rootCanvas.worldCamera;

            Vector3 worldCenter;
            if (target.transform is RectTransform rect)
            {
                Vector3[] corners = new Vector3[4];
                rect.GetWorldCorners(corners);
                worldCenter = (corners[0] + corners[2]) * 0.5f;
            }
            else
            {
                worldCenter = target.transform.position;
            }

            return RectTransformUtility.WorldToScreenPoint(cam, worldCenter);
        }

        private static RaycastResult FindFirstValidHit(List<RaycastResult> results)
        {
            for (int i = 0; i < results.Count; i++)
            {
                if (results[i].gameObject != null)
                {
                    return results[i];
                }
            }

            return default;
        }

        private static bool IsSameOrChild(GameObject candidate, GameObject root)
        {
            if (candidate == null || root == null)
            {
                return false;
            }

            return candidate == root || candidate.transform.IsChildOf(root.transform);
        }

        private static bool IsInteractableTarget(GameObject handler)
        {
            if (handler == null || !handler.activeInHierarchy)
            {
                return false;
            }

            Selectable selectable = handler.GetComponent<Selectable>();
            if (selectable != null && !selectable.IsInteractable())
            {
                return false;
            }

            return true;
        }
    }
}
