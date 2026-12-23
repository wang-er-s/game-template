using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using UnityEngine;

namespace AIBridge.Runtime
{
    public static class AIBridgeObjectStateCommands
    {
        public const int DefaultWaitTimeoutMs = 5000;
        public const int DefaultPollIntervalMs = 100;

        [AIBridge(
            "立即断言 GameObject 状态。condition 可选 exists、missing、active、inactive；Runtime 重名路径需同时提供 path + instanceId",
            "AIBridgeCLI ObjectStateCommand_Assert --condition active --path \"Canvas/Button\" --raw",
            "ObjectStateCommand_Assert")]
        public static IEnumerator Assert(
            [Description("期望状态：exists、missing、active、inactive")] string condition,
            [Description("GameObject 的完整层级路径")] string path = null,
            [Description("GameObject 的实例 ID；Editor 可单独使用，Runtime 必须与 path 一起使用")]
            object instanceId = null,
            [Description("手机 Runtime URL；为空时在 Editor 执行")] string url = null,
            [Description("手机 Runtime 执行超时，单位毫秒")]
            int runtimeTimeout = AIBridgeProtocol.DefaultExecutionTimeoutMs)
        {
            yield return RunAssert(
                condition,
                path,
                instanceId,
                AIBridgeCommandHost.Current.InputResolver);
        }

        [AIBridge(
            "等待 GameObject 满足指定状态。condition 可选 exists、missing、active、inactive；Runtime 重名路径需同时提供 path + instanceId",
            "AIBridgeCLI ObjectStateCommand_Wait --condition active --path \"Canvas/Button\" --waitTimeout 5000 --pollInterval 100 --raw --timeout 10000",
            "ObjectStateCommand_Wait")]
        public static IEnumerator Wait(
            [Description("期望状态：exists、missing、active、inactive")] string condition,
            [Description("GameObject 的完整层级路径")] string path = null,
            [Description("GameObject 的实例 ID；Editor 可单独使用，Runtime 必须与 path 一起使用")]
            object instanceId = null,
            [Description("业务等待超时，单位毫秒，必须为正数")]
            int waitTimeout = DefaultWaitTimeoutMs,
            [Description("状态轮询间隔，单位毫秒，必须为正数")]
            int pollInterval = DefaultPollIntervalMs,
            [Description("手机 Runtime URL；为空时在 Editor 执行")] string url = null,
            [Description("手机 Runtime 执行超时，单位毫秒")]
            int runtimeTimeout = AIBridgeProtocol.DefaultExecutionTimeoutMs)
        {
            yield return RunWait(
                condition,
                path,
                instanceId,
                waitTimeout,
                pollInterval,
                AIBridgeCommandHost.Current.InputResolver);
        }

        public static IEnumerator ExecuteAssert(AIBridgeCommandContext context)
        {
            yield return RunAssert(
                context.Parameters.GetRequiredString("condition"),
                context.Parameters.GetObject("path"),
                context.Parameters.GetObject("instanceId"),
                context.Host.InputResolver);
        }

        public static IEnumerator ExecuteWait(AIBridgeCommandContext context)
        {
            yield return RunWait(
                context.Parameters.GetRequiredString("condition"),
                context.Parameters.GetObject("path"),
                context.Parameters.GetObject("instanceId"),
                context.Parameters.GetInt32("waitTimeout", DefaultWaitTimeoutMs),
                context.Parameters.GetInt32("pollInterval", DefaultPollIntervalMs),
                context.Host.InputResolver);
        }

        public static IEnumerator RunAssert(
            string condition,
            object path,
            object instanceId,
            IAIBridgeInputTargetResolver resolver)
        {
            AIBridgeInputTarget target;
            AIBridgeCommandOutcome failure;
            if (!TryPrepare(condition, path, instanceId, resolver, out target, out failure))
            {
                yield return failure;
                yield break;
            }

            Dictionary<string, object> snapshot;
            if (!TryObserve(target, condition, resolver, 0, 1, out snapshot, out failure))
            {
                yield return failure;
                yield break;
            }

            if (Matches(condition, snapshot))
            {
                yield return AIBridgeCommandOutcome.Succeeded(snapshot);
                yield break;
            }

            yield return AIBridgeCommandOutcome.Failed(
                "assertion_failed",
                "Expected object condition '" + condition + "', but observed " +
                FormatObservedState(snapshot) + ".",
                snapshot);
        }

        public static IEnumerator RunWait(
            string condition,
            object path,
            object instanceId,
            int waitTimeout,
            int pollInterval,
            IAIBridgeInputTargetResolver resolver)
        {
            AIBridgeInputTarget target;
            AIBridgeCommandOutcome failure;
            if (!TryPrepare(condition, path, instanceId, resolver, out target, out failure))
            {
                yield return failure;
                yield break;
            }

            if (waitTimeout <= 0)
            {
                yield return AIBridgeCommandOutcome.Failed(
                    "binding_failed",
                    "Parameter 'waitTimeout' must be a positive integer.");
                yield break;
            }

            if (pollInterval <= 0)
            {
                yield return AIBridgeCommandOutcome.Failed(
                    "binding_failed",
                    "Parameter 'pollInterval' must be a positive integer.");
                yield break;
            }

            var startedAt = Time.realtimeSinceStartup;
            var pollCount = 0;
            while (true)
            {
                var elapsed = Math.Max(0f, (Time.realtimeSinceStartup - startedAt) * 1000f);
                pollCount++;

                Dictionary<string, object> snapshot;
                if (!TryObserve(
                        target,
                        condition,
                        resolver,
                        Mathf.CeilToInt(elapsed),
                        pollCount,
                        out snapshot,
                        out failure))
                {
                    yield return failure;
                    yield break;
                }

                if (Matches(condition, snapshot))
                {
                    yield return AIBridgeCommandOutcome.Succeeded(snapshot);
                    yield break;
                }

                if (elapsed >= waitTimeout)
                {
                    yield return AIBridgeCommandOutcome.Failed(
                        "wait_timeout",
                        "Timed out after " + waitTimeout + " ms waiting for object condition '" +
                        condition + "'; observed " + FormatObservedState(snapshot) + ".",
                        snapshot);
                    yield break;
                }

                var remaining = waitTimeout - elapsed;
                var delayMs = Math.Min(pollInterval, remaining);
                yield return new WaitForSecondsRealtime(delayMs / 1000f);
            }
        }

        private static bool TryPrepare(
            string condition,
            object path,
            object instanceId,
            IAIBridgeInputTargetResolver resolver,
            out AIBridgeInputTarget target,
            out AIBridgeCommandOutcome failure)
        {
            target = null;
            failure = null;
            if (condition != "exists" && condition != "missing" && condition != "active" && condition != "inactive")
            {
                failure = AIBridgeCommandOutcome.Failed(
                    "binding_failed",
                    "Parameter 'condition' must be one of: exists, missing, active, inactive.");
                return false;
            }

            string error;
            if (!AIBridgeInputTargetParser.TryParse(path, null, instanceId, out target, out error))
            {
                failure = AIBridgeCommandOutcome.Failed("binding_failed", error);
                return false;
            }

            if (resolver == null)
            {
                failure = AIBridgeCommandOutcome.Failed(
                    "resolver_missing",
                    "Object state target resolver is required.");
                return false;
            }

            return true;
        }

        private static bool TryObserve(
            AIBridgeInputTarget target,
            string condition,
            IAIBridgeInputTargetResolver resolver,
            int elapsedMs,
            int pollCount,
            out Dictionary<string, object> snapshot,
            out AIBridgeCommandOutcome failure)
        {
            GameObject gameObject;
            string errorCode;
            string errorMessage;
            var exists = resolver.TryResolve(
                target,
                out gameObject,
                out errorCode,
                out errorMessage);
            if (!exists && errorCode != "target_not_found")
            {
                snapshot = null;
                failure = AIBridgeCommandOutcome.Failed(errorCode, errorMessage);
                return false;
            }

            snapshot = new Dictionary<string, object>
            {
                { "condition", condition },
                { "exists", exists },
                {
                    "path",
                    exists
                        ? AIBridgeGameObjectResolver.GetHierarchyPath(gameObject)
                        : target.Path == null ? null : target.Path.Trim('/')
                },
                {
                    "instanceId",
                    exists
                        ? (object)gameObject.GetInstanceID()
                        : target.InstanceId.HasValue ? (object)target.InstanceId.Value : null
                },
                { "elapsedMs", elapsedMs },
                { "pollCount", pollCount }
            };
            if (exists)
            {
                snapshot.Add("activeInHierarchy", gameObject.activeInHierarchy);
            }

            failure = null;
            return true;
        }

        private static bool Matches(string condition, Dictionary<string, object> snapshot)
        {
            var exists = (bool)snapshot["exists"];
            if (condition == "exists")
            {
                return exists;
            }

            if (condition == "missing")
            {
                return !exists;
            }

            if (!exists)
            {
                return false;
            }

            var isActive = (bool)snapshot["activeInHierarchy"];
            return condition == "active" ? isActive : !isActive;
        }

        private static string FormatObservedState(Dictionary<string, object> snapshot)
        {
            if (!(bool)snapshot["exists"])
            {
                return "exists=false";
            }

            return "exists=true, activeInHierarchy=" +
                ((bool)snapshot["activeInHierarchy"] ? "true" : "false");
        }
    }
}
