using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using UnityEngine;
using UnityEngine.EventSystems;

namespace AIBridge.Runtime
{
    public interface IAIBridgeInputTargetResolver
    {
        bool TryResolve(
            AIBridgeInputTarget target,
            out GameObject gameObject,
            out string errorCode,
            out string errorMessage);
    }

    public static class AIBridgeInputCommands
    {
        [AIBridge(
            "通过完整层级路径、坐标或实例 ID 模拟点击；dryRun 只返回 Raycast 与 Handler 证据，不派发事件。Runtime 重名路径需同时提供 path + instanceId",
            "AIBridgeCLI InputSimulationCommand_Click --path \"Canvas/Button\" --dryRun true --raw",
            "InputSimulationCommand_Click")]
        public static IEnumerator Click(
            [Description("GameObject 的完整层级路径")] string path = null,
            [Description("屏幕坐标对象：{\"x\":number,\"y\":number}")] object point = null,
            [Description("GameObject 的实例 ID；Editor 可单独使用，Runtime 必须与 path 一起使用")]
            object instanceId = null,
            [Description("手机 Runtime URL；为空时在 Editor 执行")] string url = null,
            [Description("手机 Runtime 执行超时，单位毫秒")]
            int runtimeTimeout = AIBridgeProtocol.DefaultExecutionTimeoutMs,
            [Description("仅执行命中预检，不派发 Pointer 事件")] bool dryRun = false)
        {
            yield return RunClick(path, point, instanceId, dryRun, AIBridgeCommandHost.Current.InputResolver);
        }

        // Preserve compiled callers of the pre-dryRun API without exposing this overload to the CLI.
        public static IEnumerator Click(string path, object point, object instanceId, string url, int runtimeTimeout)
        {
            yield return Click(path, point, instanceId, url, runtimeTimeout, false);
        }

        [AIBridge(
            "通过完整层级路径、坐标或实例 ID 点数组模拟拖拽；dryRun 只返回 Raycast 与 Handler 证据，不派发事件。Runtime 重名路径点需同时提供 path + instanceId",
            "AIBridgeCLI InputSimulationCommand_Drag --points '[{\"path\":\"Canvas/Item\",\"instanceId\":-123},{\"x\":480,\"y\":720}]' --dryRun true --raw",
            "InputSimulationCommand_Drag")]
        public static IEnumerator Drag(
            [Description("拖拽点数组，每项为 {\"path\":\"...\"}、{\"path\":\"...\",\"instanceId\":integer}、{\"instanceId\":integer} 或 {\"x\":number,\"y\":number}")]
            object points,
            [Description("手机 Runtime URL；为空时在 Editor 执行")] string url = null,
            [Description("手机 Runtime 执行超时，单位毫秒")]
            int runtimeTimeout = AIBridgeProtocol.DefaultExecutionTimeoutMs,
            [Description("仅执行命中预检，不派发 Pointer 或 Drag 事件")] bool dryRun = false)
        {
            yield return RunDrag(points, dryRun, AIBridgeCommandHost.Current.InputResolver);
        }

        // Preserve compiled callers of the pre-dryRun API without exposing this overload to the CLI.
        public static IEnumerator Drag(object points, string url, int runtimeTimeout)
        {
            yield return Drag(points, url, runtimeTimeout, false);
        }

        [AIBridge(
            "通过完整层级路径、坐标或实例 ID 模拟长按；dryRun 只返回 Raycast 与 Handler 证据，不派发事件。Runtime 重名路径需同时提供 path + instanceId",
            "AIBridgeCLI InputSimulationCommand_LongPress --path \"Canvas/Button\" --instanceId -123 --duration 1000 --dryRun true --raw",
            "InputSimulationCommand_LongPress")]
        public static IEnumerator LongPress(
            [Description("GameObject 的完整层级路径")] string path = null,
            [Description("屏幕坐标对象：{\"x\":number,\"y\":number}")] object point = null,
            [Description("GameObject 的实例 ID；Editor 可单独使用，Runtime 必须与 path 一起使用")]
            object instanceId = null,
            [Description("按压持续时间（毫秒）")] int duration = 1000,
            [Description("手机 Runtime URL；为空时在 Editor 执行")] string url = null,
            [Description("手机 Runtime 执行超时，单位毫秒")]
            int runtimeTimeout = AIBridgeProtocol.DefaultExecutionTimeoutMs,
            [Description("仅执行命中预检，不派发 Pointer 事件")] bool dryRun = false)
        {
            yield return RunLongPress(path, point, instanceId, duration, dryRun, AIBridgeCommandHost.Current.InputResolver);
        }

        // Preserve compiled callers of the pre-dryRun API without exposing this overload to the CLI.
        public static IEnumerator LongPress(string path, object point, object instanceId, int duration, string url, int runtimeTimeout)
        {
            yield return LongPress(path, point, instanceId, duration, url, runtimeTimeout, false);
        }

        public static IEnumerator ExecuteClick(AIBridgeCommandContext context)
        {
            yield return RunClick(
                context.Parameters.GetObject("path"),
                context.Parameters.GetObject("point"),
                context.Parameters.GetObject("instanceId"),
                context.Parameters.GetBoolean("dryRun", false),
                context.Host.InputResolver);
        }

        public static IEnumerator ExecuteDrag(AIBridgeCommandContext context)
        {
            yield return RunDrag(
                context.Parameters.GetRequiredObject("points"),
                context.Parameters.GetBoolean("dryRun", false),
                context.Host.InputResolver);
        }

        public static IEnumerator ExecuteLongPress(AIBridgeCommandContext context)
        {
            yield return RunLongPress(
                context.Parameters.GetObject("path"),
                context.Parameters.GetObject("point"),
                context.Parameters.GetObject("instanceId"),
                context.Parameters.GetInt32("duration", 1000),
                context.Parameters.GetBoolean("dryRun", false),
                context.Host.InputResolver);
        }

        public static IEnumerator RunClick(object path, object point, object instanceId, IAIBridgeInputTargetResolver resolver)
        {
            yield return RunClick(path, point, instanceId, false, resolver);
        }

        public static IEnumerator RunClick(object path, object point, object instanceId, bool dryRun, IAIBridgeInputTargetResolver resolver)
        {
            AIBridgeCommandOutcome failure;
            if (!CanUse(out failure))
            {
                yield return failure;
                yield break;
            }

            AIBridgeInputTarget target;
            string error;
            if (!AIBridgeInputTargetParser.TryParse(path, point, instanceId, out target, out error))
            {
                yield return AIBridgeCommandOutcome.Failed("binding_failed", error);
                yield break;
            }

            GameObject gameObject;
            Vector2 screenPosition;
            string errorCode;
            if (!TryResolveTarget(target, resolver, out gameObject, out screenPosition, out errorCode, out error) && target.Position.HasValue)
            {
                yield return null;
                TryResolveTarget(target, resolver, out gameObject, out screenPosition, out errorCode, out error);
            }

            if (gameObject == null)
            {
                yield return AIBridgeCommandOutcome.Failed(errorCode, error);
                yield break;
            }

            var observation = Observe(gameObject, screenPosition, "click", dryRun);
            if (dryRun)
            {
                yield return AIBridgeCommandOutcome.Succeeded(observation);
                yield break;
            }

            yield return PerformClick(gameObject, screenPosition, observation);
        }

        public static IEnumerator RunDrag(object rawPoints, IAIBridgeInputTargetResolver resolver)
        {
            yield return RunDrag(rawPoints, false, resolver);
        }

        public static IEnumerator RunDrag(object rawPoints, bool dryRun, IAIBridgeInputTargetResolver resolver)
        {
            AIBridgeCommandOutcome failure;
            if (!CanUse(out failure))
            {
                yield return failure;
                yield break;
            }

            List<Vector2> positions;
            GameObject source;
            string errorCode;
            string error;
            if (!TryResolveDragPoints(rawPoints, resolver, out positions, out source, out errorCode, out error))
            {
                yield return AIBridgeCommandOutcome.Failed(errorCode, error);
                yield break;
            }

            if (!source.activeInHierarchy)
            {
                yield return AIBridgeCommandOutcome.Failed("target_inactive", "The first GameObject is inactive.");
                yield break;
            }

            var observation = Observe(source, positions[0], "drag", dryRun);
            observation.Add("from", Position(positions[0]));
            observation.Add("to", Position(positions[positions.Count - 1]));
            observation.Add("pointCount", positions.Count);
            if (dryRun)
            {
                yield return AIBridgeCommandOutcome.Succeeded(observation);
                yield break;
            }

            yield return PerformDrag(source, positions, observation);
        }

        public static IEnumerator RunLongPress(object path, object point, object instanceId, int duration, IAIBridgeInputTargetResolver resolver)
        {
            yield return RunLongPress(path, point, instanceId, duration, false, resolver);
        }

        public static IEnumerator RunLongPress(object path, object point, object instanceId, int duration, bool dryRun, IAIBridgeInputTargetResolver resolver)
        {
            AIBridgeCommandOutcome failure;
            if (!CanUse(out failure))
            {
                yield return failure;
                yield break;
            }

            AIBridgeInputTarget target;
            string error;
            if (!AIBridgeInputTargetParser.TryParse(path, point, instanceId, out target, out error))
            {
                yield return AIBridgeCommandOutcome.Failed("binding_failed", error);
                yield break;
            }

            GameObject gameObject;
            Vector2 screenPosition;
            string errorCode;
            if (!TryResolveTarget(target, resolver, out gameObject, out screenPosition, out errorCode, out error) && target.Position.HasValue)
            {
                yield return null;
                TryResolveTarget(target, resolver, out gameObject, out screenPosition, out errorCode, out error);
            }

            if (gameObject == null)
            {
                yield return AIBridgeCommandOutcome.Failed(errorCode, error);
                yield break;
            }

            var observation = Observe(gameObject, screenPosition, "long_press", dryRun);
            observation.Add("durationMs", Mathf.Max(0, duration));
            if (dryRun)
            {
                yield return AIBridgeCommandOutcome.Succeeded(observation);
                yield break;
            }

            yield return PerformLongPress(gameObject, screenPosition, duration, observation);
        }

        private static IEnumerator PerformClick(GameObject gameObject, Vector2 screenPosition, Dictionary<string, object> result)
        {
            if (!gameObject.activeInHierarchy)
            {
                yield return AIBridgeCommandOutcome.Failed("target_inactive", "GameObject is inactive.");
                yield break;
            }

            result["eventEvidence"] = SimulateClick(gameObject, screenPosition);
            result["eventSent"] = "PointerClick";
            yield return AIBridgeCommandOutcome.Succeeded(result);
        }

        private static IEnumerator PerformDrag(GameObject gameObject, List<Vector2> positions, Dictionary<string, object> result)
        {
            var eventSystem = EventSystem.current;
            var pointerData = new PointerEventData(eventSystem)
            {
                position = positions[0],
                button = PointerEventData.InputButton.Left,
                pointerDrag = gameObject,
                pointerPress = gameObject,
                rawPointerPress = gameObject,
                pressPosition = positions[0],
                dragging = false,
                eligibleForClick = true
            };

            var events = new Dictionary<string, object>();
            GameObject dropTarget = null;
            var released = false;
            try
            {
                events["pointerDown"] = ExecuteEvents.Execute(gameObject, pointerData, ExecuteEvents.pointerDownHandler);
                events["initializePotentialDrag"] = ExecuteEvents.Execute(gameObject, pointerData, ExecuteEvents.initializePotentialDrag);
                events["beginDrag"] = ExecuteEvents.Execute(gameObject, pointerData, ExecuteEvents.beginDragHandler);
                pointerData.dragging = true;
                pointerData.eligibleForClick = false;

                for (var index = 1; index < positions.Count; index++)
                {
                    var position = positions[index];
                    pointerData.delta = position - pointerData.position;
                    pointerData.position = position;
                    events["drag"] = ExecuteEvents.Execute(gameObject, pointerData, ExecuteEvents.dragHandler);
                    yield return null;
                }

                dropTarget = RaycastUi(pointerData.position);
                ReleaseDrag(pointerData, gameObject, dropTarget, events);
                released = true;
            }
            finally
            {
                if (!released)
                {
                    dropTarget = RaycastUi(pointerData.position);
                    ReleaseDrag(pointerData, gameObject, dropTarget, events);
                }
            }

            events["eventUsed"] = pointerData.used;
            events["dropTarget"] = TargetIdentity(dropTarget);
            result["eventEvidence"] = events;
            result["dropTarget"] = dropTarget == null ? "none" : AIBridgeGameObjectResolver.GetHierarchyPath(dropTarget);
            yield return AIBridgeCommandOutcome.Succeeded(result);
        }

        private static void ReleaseDrag(PointerEventData pointerData, GameObject pressTarget, GameObject dropTarget, Dictionary<string, object> events)
        {
            try
            {
                events["pointerUp"] = pressTarget != null && ExecuteEvents.Execute(pressTarget, pointerData, ExecuteEvents.pointerUpHandler);
            }
            finally
            {
                try
                {
                    events["drop"] = dropTarget != null && ExecuteEvents.Execute(dropTarget, pointerData, ExecuteEvents.dropHandler);
                }
                finally
                {
                    events["endDrag"] = pointerData.pointerDrag != null && ExecuteEvents.Execute(pointerData.pointerDrag, pointerData, ExecuteEvents.endDragHandler);
                    pointerData.dragging = false;
                    pointerData.eligibleForClick = false;
                    pointerData.pointerDrag = null;
                    pointerData.pointerPress = null;
                    pointerData.rawPointerPress = null;
                }
            }
        }

        private static IEnumerator PerformLongPress(GameObject gameObject, Vector2 screenPosition, int duration, Dictionary<string, object> result)
        {
            if (!gameObject.activeInHierarchy)
            {
                yield return AIBridgeCommandOutcome.Failed("target_inactive", "GameObject is inactive.");
                yield break;
            }

            duration = Mathf.Max(0, duration);
            var pointerData = new PointerEventData(EventSystem.current)
            {
                position = screenPosition,
                button = PointerEventData.InputButton.Left
            };
            var events = new Dictionary<string, object>();
            events["pointerDown"] = ExecuteEvents.Execute(gameObject, pointerData, ExecuteEvents.pointerDownHandler);
            try
            {
                yield return new WaitForSecondsRealtime(duration / 1000f);
            }
            finally
            {
                if (gameObject != null)
                {
                    events["pointerUp"] = ExecuteEvents.Execute(gameObject, pointerData, ExecuteEvents.pointerUpHandler);
                }
            }

            events["eventUsed"] = pointerData.used;
            result["durationMs"] = duration;
            result["eventEvidence"] = events;
            yield return AIBridgeCommandOutcome.Succeeded(result);
        }

        private static Dictionary<string, object> SimulateClick(GameObject target, Vector2 screenPosition)
        {
            var eventSystem = EventSystem.current;
            var pointerData = new PointerEventData(eventSystem)
            {
                position = screenPosition,
                button = PointerEventData.InputButton.Left,
                clickCount = 1
            };
            var raycastResults = new List<RaycastResult>();
            eventSystem.RaycastAll(pointerData, raycastResults);
            if (raycastResults.Count > 0)
            {
                pointerData.pointerCurrentRaycast = raycastResults[0];
            }

            var events = new Dictionary<string, object>();
            events["pointerEnter"] = ExecuteEvents.Execute(target, pointerData, ExecuteEvents.pointerEnterHandler);
            events["pointerDown"] = ExecuteEvents.Execute(target, pointerData, ExecuteEvents.pointerDownHandler);
            events["pointerUp"] = ExecuteEvents.Execute(target, pointerData, ExecuteEvents.pointerUpHandler);
            events["pointerClick"] = ExecuteEvents.Execute(target, pointerData, ExecuteEvents.pointerClickHandler);
            events["eventUsed"] = pointerData.used;
            return events;
        }

        private static Dictionary<string, object> Observe(GameObject gameObject, Vector2 screenPosition, string action, bool dryRun)
        {
            return new Dictionary<string, object>
            {
                { "dryRun", dryRun },
                { "action", action },
                { "resolvedTarget", TargetIdentity(gameObject, screenPosition) },
                { "raycastHits", RaycastHits(screenPosition) },
                { "handlers", Handlers(gameObject) },
                { "path", AIBridgeGameObjectResolver.GetHierarchyPath(gameObject) },
                { "instanceId", gameObject.GetInstanceID() },
                { "screenPosition", Position(screenPosition) }
            };
        }

        private static Dictionary<string, object> Handlers(GameObject target)
        {
            return new Dictionary<string, object>
            {
                { "pointerDown", ExecuteEvents.CanHandleEvent<IPointerDownHandler>(target) },
                { "pointerUp", ExecuteEvents.CanHandleEvent<IPointerUpHandler>(target) },
                { "pointerClick", ExecuteEvents.CanHandleEvent<IPointerClickHandler>(target) },
                { "initializePotentialDrag", ExecuteEvents.CanHandleEvent<IInitializePotentialDragHandler>(target) },
                { "beginDrag", ExecuteEvents.CanHandleEvent<IBeginDragHandler>(target) },
                { "drag", ExecuteEvents.CanHandleEvent<IDragHandler>(target) },
                { "endDrag", ExecuteEvents.CanHandleEvent<IEndDragHandler>(target) },
                { "drop", ExecuteEvents.CanHandleEvent<IDropHandler>(target) }
            };
        }

        private static List<object> RaycastHits(Vector2 screenPosition)
        {
            var pointerData = new PointerEventData(EventSystem.current) { position = screenPosition };
            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointerData, results);
            var hits = new List<object>();
            for (var index = 0; index < results.Count; index++)
            {
                var hit = results[index];
                hits.Add(new Dictionary<string, object>
                {
                    { "path", hit.gameObject == null ? null : AIBridgeGameObjectResolver.GetHierarchyPath(hit.gameObject) },
                    { "instanceId", hit.gameObject == null ? (object)null : hit.gameObject.GetInstanceID() },
                    { "module", hit.module == null ? null : hit.module.GetType().Name }
                });
            }

            return hits;
        }

        private static bool TryResolveTarget(AIBridgeInputTarget target, IAIBridgeInputTargetResolver resolver, out GameObject gameObject, out Vector2 screenPosition, out string errorCode, out string error)
        {
            gameObject = null;
            screenPosition = default(Vector2);
            errorCode = null;
            error = null;
            if (target.Position.HasValue)
            {
                screenPosition = target.Position.Value;
                gameObject = RaycastUi(screenPosition);
                if (gameObject == null)
                {
                    errorCode = "target_not_found";
                    error = "The point does not hit a GameObject.";
                    return false;
                }

                return true;
            }

            if (resolver == null)
            {
                errorCode = "resolver_missing";
                error = "Input target resolver is required.";
                return false;
            }

            if (!resolver.TryResolve(target, out gameObject, out errorCode, out error))
            {
                return false;
            }

            var resolvedPosition = GetScreenPosition(gameObject);
            if (!resolvedPosition.HasValue)
            {
                errorCode = "screen_position_unavailable";
                error = "Unable to get screen position.";
                gameObject = null;
                return false;
            }

            screenPosition = resolvedPosition.Value;
            return true;
        }

        private static bool TryResolveDragPoints(object rawPoints, IAIBridgeInputTargetResolver resolver, out List<Vector2> positions, out GameObject source, out string errorCode, out string error)
        {
            positions = new List<Vector2>();
            source = null;
            errorCode = null;
            List<AIBridgeDragPoint> dragPoints;
            if (!AIBridgeDragPointParser.TryParse(rawPoints, out dragPoints, out error))
            {
                errorCode = "binding_failed";
                return false;
            }

            for (var index = 0; index < dragPoints.Count; index++)
            {
                var point = dragPoints[index];
                if (point.Position.HasValue)
                {
                    positions.Add(point.Position.Value);
                    continue;
                }

                var target = point.IsPath
                    ? point.InstanceId.HasValue ? AIBridgeInputTarget.FromPath(point.Path, point.InstanceId.Value) : AIBridgeInputTarget.FromPath(point.Path)
                    : AIBridgeInputTarget.FromInstanceId(point.InstanceId.Value);
                GameObject gameObject;
                if (resolver == null)
                {
                    errorCode = "resolver_missing";
                    error = "Input target resolver is required.";
                    return false;
                }

                if (!resolver.TryResolve(target, out gameObject, out errorCode, out error))
                {
                    return false;
                }

                var screenPosition = GetScreenPosition(gameObject);
                if (!screenPosition.HasValue)
                {
                    errorCode = "screen_position_unavailable";
                    error = "Unable to get screen position: " + point.Path;
                    return false;
                }

                if (index == 0)
                {
                    source = gameObject;
                }

                positions.Add(screenPosition.Value);
            }

            if (source == null)
            {
                source = RaycastUi(positions[0]);
                if (source == null)
                {
                    errorCode = "target_not_found";
                    error = "The first coordinate does not hit a draggable GameObject.";
                    return false;
                }
            }

            errorCode = null;
            error = null;
            return true;
        }

        private static Vector2? GetScreenPosition(GameObject gameObject)
        {
            var rectTransform = gameObject.GetComponent<RectTransform>();
            if (rectTransform != null)
            {
                var canvas = gameObject.GetComponentInParent<Canvas>();
                if (canvas != null)
                {
                    var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                    return RectTransformUtility.WorldToScreenPoint(camera, rectTransform.position);
                }
            }

            var renderer = gameObject.GetComponent<Renderer>();
            var mainCamera = Camera.main;
            if (renderer != null && mainCamera != null)
            {
                var point = mainCamera.WorldToScreenPoint(renderer.bounds.center);
                return new Vector2(point.x, point.y);
            }

            if (mainCamera != null)
            {
                var point = mainCamera.WorldToScreenPoint(gameObject.transform.position);
                return new Vector2(point.x, point.y);
            }

            return null;
        }

        private static GameObject RaycastUi(Vector2 screenPosition)
        {
            var eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                return null;
            }

            var pointerData = new PointerEventData(eventSystem) { position = screenPosition };
            var results = new List<RaycastResult>();
            eventSystem.RaycastAll(pointerData, results);
            return results.Count == 0 ? null : results[0].gameObject;
        }

        private static bool CanUse(out AIBridgeCommandOutcome failure)
        {
            if (!Application.isPlaying)
            {
                failure = AIBridgeCommandOutcome.Failed("not_playing", "InputSimulation is only available while playing.");
                return false;
            }

            if (EventSystem.current == null)
            {
                failure = AIBridgeCommandOutcome.Failed("event_system_missing", "Scene has no EventSystem.");
                return false;
            }

            failure = null;
            return true;
        }

        private static Dictionary<string, object> TargetIdentity(GameObject gameObject)
        {
            return gameObject == null ? null : new Dictionary<string, object>
            {
                { "path", AIBridgeGameObjectResolver.GetHierarchyPath(gameObject) },
                { "instanceId", gameObject.GetInstanceID() }
            };
        }

        private static Dictionary<string, object> TargetIdentity(GameObject gameObject, Vector2 screenPosition)
        {
            var target = TargetIdentity(gameObject);
            target.Add("screenPosition", Position(screenPosition));
            return target;
        }

        private static Dictionary<string, object> Position(Vector2 value)
        {
            return new Dictionary<string, object>
            {
                { "x", value.x },
                { "y", value.y }
            };
        }
    }

    public sealed class AIBridgePathInputTargetResolver : IAIBridgeInputTargetResolver
    {
        private Dictionary<string, List<GameObject>> _matchesByPath;

        public bool TryResolve(AIBridgeInputTarget target, out GameObject gameObject, out string errorCode, out string errorMessage)
        {
            gameObject = null;
            errorCode = null;
            errorMessage = null;
            if (target == null)
            {
                errorCode = "binding_failed";
                errorMessage = "Input target is required.";
                return false;
            }

            if (target.Path == null)
            {
                errorCode = "path_required";
                errorMessage = "Runtime target selection requires 'path'; instanceId alone is not supported.";
                return false;
            }

            var normalizedPath = target.Path.Trim('/');
            RebuildPathLookup();
            List<GameObject> pathMatches;
            if (!_matchesByPath.TryGetValue(normalizedPath, out pathMatches))
            {
                errorCode = "target_not_found";
                errorMessage = "GameObject not found: " + normalizedPath;
                return false;
            }

            if (target.InstanceId.HasValue)
            {
                for (var index = 0; index < pathMatches.Count; index++)
                {
                    var candidate = pathMatches[index];
                    if (candidate.GetInstanceID() == target.InstanceId.Value)
                    {
                        gameObject = candidate;
                        return true;
                    }
                }

                errorCode = "target_not_found";
                errorMessage = "GameObject not found for path '" + normalizedPath + "' with instanceId " + target.InstanceId.Value + ".";
                return false;
            }

            if (pathMatches.Count > 1)
            {
                errorCode = "ambiguous_path";
                errorMessage = "Multiple loaded GameObjects match full hierarchy path '" + normalizedPath + "'. Provide path + instanceId.";
                return false;
            }

            gameObject = pathMatches[0];
            return true;
        }

        private void RebuildPathLookup()
        {
            _matchesByPath = new Dictionary<string, List<GameObject>>(StringComparer.Ordinal);
            var gameObjects = Resources.FindObjectsOfTypeAll<GameObject>();
            for (var index = 0; index < gameObjects.Length; index++)
            {
                var gameObject = gameObjects[index];
                if (gameObject == null || !gameObject.scene.IsValid() || !gameObject.scene.isLoaded)
                {
                    continue;
                }

                var path = AIBridgeGameObjectResolver.GetHierarchyPath(gameObject);
                List<GameObject> matches;
                if (!_matchesByPath.TryGetValue(path, out matches))
                {
                    matches = new List<GameObject>();
                    _matchesByPath.Add(path, matches);
                }

                matches.Add(gameObject);
            }
        }
    }

    public static class AIBridgeGameObjectResolver
    {
        public static bool IsLoadedPathMatch(GameObject gameObject, string normalizedPath)
        {
            if (gameObject == null)
            {
                return false;
            }

            var scene = gameObject.scene;
            return scene.IsValid() && scene.isLoaded && string.Equals(GetHierarchyPath(gameObject), normalizedPath, StringComparison.Ordinal);
        }

        public static string GetHierarchyPath(GameObject gameObject)
        {
            if (gameObject == null)
            {
                return string.Empty;
            }

            var path = gameObject.name;
            var parent = gameObject.transform.parent;
            while (parent != null)
            {
                path = parent.name + "/" + path;
                parent = parent.parent;
            }

            return path;
        }
    }
}
