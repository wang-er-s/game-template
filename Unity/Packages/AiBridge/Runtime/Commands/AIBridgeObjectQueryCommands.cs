using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace AIBridge.Runtime
{
    public static class AIBridgeObjectQueryCommands
    {
        private const int DefaultMaxResults = 100;
        private const int AbsoluteMaxResults = 500;

        [AIBridge(
            "按路径、名称、组件、文本、激活状态或 Selectable 可交互状态查找已加载场景对象；至少提供一个筛选条件",
            "AIBridgeCLI ObjectQueryCommand_Find --name Easy --state active --maxResults 10 --raw",
            "ObjectQueryCommand_Find")]
        public static IEnumerator Find(
            [Description("完整层级路径前缀")] string pathPrefix = null,
            [Description("GameObject 名称包含文本（不区分大小写）")] string name = null,
            [Description("组件简单名或完整类型名")] string component = null,
            [Description("TMP_Text 或 Unity UI Text 包含文本（不区分大小写）")] string text = null,
            [Description("状态：any、active、inactive")] string state = "any",
            [Description("Selectable 状态：any、true、false")] string interactable = "any",
            [Description("最大结果数，1-500")] int maxResults = DefaultMaxResults,
            [Description("手机 Runtime URL；为空时在 Editor 执行")] string url = null,
            [Description("手机 Runtime 执行超时，单位毫秒")] int runtimeTimeout = AIBridgeProtocol.DefaultExecutionTimeoutMs)
        {
            yield return RunFind(pathPrefix, name, component, text, state, interactable, maxResults);
        }

        public static IEnumerator ExecuteFind(AIBridgeCommandContext context)
        {
            yield return RunFind(
                context.Parameters.GetString("pathPrefix", null),
                context.Parameters.GetString("name", null),
                context.Parameters.GetString("component", null),
                context.Parameters.GetString("text", null),
                context.Parameters.GetString("state", "any"),
                context.Parameters.GetString("interactable", "any"),
                context.Parameters.GetInt32("maxResults", DefaultMaxResults));
        }

        public static IEnumerator RunFind(string pathPrefix, string name, string component, string text, string state, string interactable, int maxResults)
        {
            string error;
            if (!TryValidate(pathPrefix, name, component, text, state, interactable, maxResults, out error))
            {
                yield return AIBridgeCommandOutcome.Failed("binding_failed", error);
                yield break;
            }

            var allMatches = new List<GameObject>();
            var normalizedPrefix = string.IsNullOrWhiteSpace(pathPrefix) ? null : pathPrefix.Trim('/');
            var gameObjects = Resources.FindObjectsOfTypeAll<GameObject>();
            for (var index = 0; index < gameObjects.Length; index++)
            {
                var gameObject = gameObjects[index];
                if (gameObject == null || !gameObject.scene.IsValid() || !gameObject.scene.isLoaded)
                {
                    continue;
                }

                var path = AIBridgeGameObjectResolver.GetHierarchyPath(gameObject);
                if (!Matches(gameObject, path, normalizedPrefix, name, component, text, state, interactable))
                {
                    continue;
                }

                allMatches.Add(gameObject);
            }

            allMatches.Sort(CompareByPathAndInstanceId);
            var truncated = allMatches.Count > maxResults;
            var items = new List<object>();
            var resultCount = Math.Min(maxResults, allMatches.Count);
            for (var index = 0; index < resultCount; index++)
            {
                items.Add(Snapshot(allMatches[index]));
            }

            yield return AIBridgeCommandOutcome.Succeeded(new Dictionary<string, object>
            {
                { "count", resultCount },
                { "truncated", truncated },
                { "items", items }
            });
        }

        private static bool TryValidate(string pathPrefix, string name, string component, string text, string state, string interactable, int maxResults, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(pathPrefix)
                && string.IsNullOrWhiteSpace(name)
                && string.IsNullOrWhiteSpace(component)
                && string.IsNullOrWhiteSpace(text)
                && string.Equals(state, "any", StringComparison.OrdinalIgnoreCase)
                && string.Equals(interactable, "any", StringComparison.OrdinalIgnoreCase))
            {
                error = "Object query requires at least one filter.";
                return false;
            }

            if (!IsOneOf(state, "any", "active", "inactive"))
            {
                error = "Parameter 'state' must be one of: any, active, inactive.";
                return false;
            }

            if (!IsOneOf(interactable, "any", "true", "false"))
            {
                error = "Parameter 'interactable' must be one of: any, true, false.";
                return false;
            }

            if (maxResults < 1 || maxResults > AbsoluteMaxResults)
            {
                error = "Parameter 'maxResults' must be between 1 and 500.";
                return false;
            }

            return true;
        }

        private static bool Matches(GameObject gameObject, string path, string pathPrefix, string name, string component, string text, string state, string interactable)
        {
            if (pathPrefix != null && !path.StartsWith(pathPrefix, StringComparison.Ordinal))
            {
                return false;
            }

            if (!string.IsNullOrWhiteSpace(name) && gameObject.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) < 0)
            {
                return false;
            }

            if (!string.IsNullOrWhiteSpace(component) && !HasComponent(gameObject, component))
            {
                return false;
            }

            var objectText = GetText(gameObject);
            if (!string.IsNullOrWhiteSpace(text) && (objectText == null || objectText.IndexOf(text, StringComparison.OrdinalIgnoreCase) < 0))
            {
                return false;
            }

            if (string.Equals(state, "active", StringComparison.OrdinalIgnoreCase) && !gameObject.activeInHierarchy)
            {
                return false;
            }

            if (string.Equals(state, "inactive", StringComparison.OrdinalIgnoreCase) && gameObject.activeInHierarchy)
            {
                return false;
            }

            if (!string.Equals(interactable, "any", StringComparison.OrdinalIgnoreCase))
            {
                var selectable = gameObject.GetComponent<Selectable>();
                if (selectable == null || selectable.interactable != string.Equals(interactable, "true", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool HasComponent(GameObject gameObject, string query)
        {
            var components = gameObject.GetComponents<UnityEngine.Component>();
            for (var index = 0; index < components.Length; index++)
            {
                var candidate = components[index];
                if (candidate == null)
                {
                    continue;
                }

                var type = candidate.GetType();
                if (string.Equals(type.Name, query, StringComparison.Ordinal)
                    || string.Equals(type.FullName, query, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static Dictionary<string, object> Snapshot(GameObject gameObject)
        {
            var components = new List<object>();
            var attached = gameObject.GetComponents<UnityEngine.Component>();
            for (var index = 0; index < attached.Length; index++)
            {
                if (attached[index] != null)
                {
                    components.Add(attached[index].GetType().Name);
                }
            }

            var screenCenter = GetScreenCenter(gameObject);
            var selectable = gameObject.GetComponent<Selectable>();
            return new Dictionary<string, object>
            {
                { "name", gameObject.name },
                { "path", AIBridgeGameObjectResolver.GetHierarchyPath(gameObject) },
                { "instanceId", gameObject.GetInstanceID() },
                { "activeSelf", gameObject.activeSelf },
                { "activeInHierarchy", gameObject.activeInHierarchy },
                { "components", components },
                { "text", GetText(gameObject) },
                { "interactable", selectable == null ? (object)null : selectable.interactable },
                { "screenRect", GetScreenRect(gameObject) },
                { "screenCenter", screenCenter }
            };
        }

        private static string GetText(GameObject gameObject)
        {
            var components = gameObject.GetComponents<UnityEngine.Component>();
            for (var index = 0; index < components.Length; index++)
            {
                var candidate = components[index];
                if (candidate == null || !IsTmpText(candidate.GetType()))
                {
                    continue;
                }

                var textProperty = candidate.GetType().GetProperty("text", BindingFlags.Instance | BindingFlags.Public);
                var tmpText = textProperty == null ? null : textProperty.GetValue(candidate, null) as string;
                if (tmpText != null)
                {
                    return tmpText;
                }
            }

            var uiText = gameObject.GetComponent<Text>();
            return uiText == null ? null : uiText.text;
        }

        private static bool IsTmpText(Type type)
        {
            while (type != null)
            {
                if (type.FullName == "TMPro.TMP_Text")
                {
                    return true;
                }

                type = type.BaseType;
            }

            return false;
        }


        private static Dictionary<string, object> GetScreenRect(GameObject gameObject)
        {
            var rectTransform = gameObject.GetComponent<RectTransform>();
            if (rectTransform == null)
            {
                return null;
            }

            var canvas = gameObject.GetComponentInParent<Canvas>();
            var camera = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var corners = new Vector3[4];
            rectTransform.GetWorldCorners(corners);
            var min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            var max = min;
            for (var index = 1; index < corners.Length; index++)
            {
                var point = RectTransformUtility.WorldToScreenPoint(camera, corners[index]);
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }

            return new Dictionary<string, object>
            {
                { "x", min.x },
                { "y", min.y },
                { "width", max.x - min.x },
                { "height", max.y - min.y }
            };
        }

        private static Dictionary<string, object> GetScreenCenter(GameObject gameObject)
        {
            var rectTransform = gameObject.GetComponent<RectTransform>();
            if (rectTransform != null)
            {
                var canvas = gameObject.GetComponentInParent<Canvas>();
                var camera = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                return Position(RectTransformUtility.WorldToScreenPoint(camera, rectTransform.position));
            }

            var renderer = gameObject.GetComponent<Renderer>();
            if (renderer != null && Camera.main != null)
            {
                return Position(Camera.main.WorldToScreenPoint(renderer.bounds.center));
            }

            return null;
        }

        private static int CompareByPathAndInstanceId(GameObject left, GameObject right)
        {
            var byPath = string.Compare(AIBridgeGameObjectResolver.GetHierarchyPath(left), AIBridgeGameObjectResolver.GetHierarchyPath(right), StringComparison.Ordinal);
            return byPath != 0 ? byPath : left.GetInstanceID().CompareTo(right.GetInstanceID());
        }

        private static bool IsOneOf(string value, params string[] choices)
        {
            for (var index = 0; index < choices.Length; index++)
            {
                if (string.Equals(value, choices[index], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static Dictionary<string, object> Position(Vector2 position)
        {
            return new Dictionary<string, object>
            {
                { "x", position.x },
                { "y", position.y }
            };
        }
    }
}
