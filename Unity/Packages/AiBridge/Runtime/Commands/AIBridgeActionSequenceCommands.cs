using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using Newtonsoft.Json.Linq;

namespace AIBridge.Runtime
{
    public static class AIBridgeActionSequenceCommands
    {
        private const int MaxSteps = 50;

        [AIBridge(
            "串行执行 query、click、drag、longPress、wait、assert、日志捕获和截图步骤；最多 50 步，任一步失败立即停止",
            "AIBridgeCLI ActionSequenceCommand_Execute --steps '[{\"type\":\"query\",\"name\":\"Easy\",\"saveAs\":\"easy\"},{\"type\":\"click\",\"targetRef\":\"easy\"}]' --raw",
            "ActionSequenceCommand_Execute")]
        public static IEnumerator Execute(
            [Description("步骤数组；仅允许 query、click、drag、longPress、wait、assert、startLogCapture、getLogs、stopLogCapture、screenshot")]
            object steps,
            [Description("手机 Runtime URL；为空时在 Editor 执行")] string url = null,
            [Description("手机 Runtime 执行超时，单位毫秒")]
            int runtimeTimeout = AIBridgeProtocol.DefaultExecutionTimeoutMs)
        {
            yield return RunExecute(steps, AIBridgeCommandHost.Current, null);
        }

        public static IEnumerator ExecuteRuntime(AIBridgeCommandContext context)
        {
            yield return RunExecute(context.Parameters.GetRequiredObject("steps"), context.Host, () => context.IsClosed);
        }

        public static IEnumerator RunExecute(object rawSteps, AIBridgeCommandHost host, Func<bool> isCancelled)
        {
            JArray steps;
            string error;
            if (!TryGetSteps(rawSteps, out steps, out error))
            {
                yield return AIBridgeCommandOutcome.Failed("binding_failed", error);
                yield break;
            }

            var results = new List<object>();
            var references = new Dictionary<string, AIBridgeSequenceTarget>(StringComparer.Ordinal);
            for (var index = 0; index < steps.Count; index++)
            {
                if (isCancelled != null && isCancelled())
                {
                    yield break;
                }

                AIBridgeSequenceStep sequenceStep;
                string errorCode;
                if (!TryPrepareStep(steps[index], index, references, host, isCancelled, out sequenceStep, out errorCode, out error))
                {
                    yield return StructuredFailure(results, index, sequenceStep == null ? "unknown" : sequenceStep.Type, errorCode, "Step " + index + ": " + error, null);
                    yield break;
                }

                AIBridgeCommandOutcome outcome = null;
                yield return CaptureOutcome(sequenceStep.Routine, value => { outcome = value; });
                if (outcome == null)
                {
                    outcome = AIBridgeCommandOutcome.Succeeded();
                }

                var stepResult = new Dictionary<string, object>
                {
                    { "index", index },
                    { "type", sequenceStep.Type },
                    { "success", outcome.Success },
                    { "result", outcome.Result }
                };
                if (!outcome.Success)
                {
                    stepResult.Add("errorCode", outcome.ErrorCode);
                    stepResult.Add("errorMessage", outcome.ErrorMessage);
                    results.Add(stepResult);
                    yield return AIBridgeCommandOutcome.Failed(
                        "sequence_step_failed",
                        "Step " + index + " (" + sequenceStep.Type + ") failed: " + outcome.ErrorMessage,
                        FailureResult(results, index, sequenceStep.Type));
                    yield break;
                }

                if (!TrySaveReference(sequenceStep.Step, sequenceStep.Type, outcome.Result, references, out errorCode, out error))
                {
                    yield return StructuredFailure(results, index, sequenceStep.Type, errorCode, "Step " + index + ": " + error, outcome.Result);
                    yield break;
                }

                string saveAs;
                if (TryGetString(sequenceStep.Step, "saveAs", out saveAs))
                {
                    stepResult.Add("saveAs", saveAs);
                }

                results.Add(stepResult);
            }

            yield return AIBridgeCommandOutcome.Succeeded(new Dictionary<string, object>
            {
                { "completed", true },
                { "stepCount", steps.Count },
                { "steps", results }
            });
        }

        private static bool TryGetSteps(object rawSteps, out JArray steps, out string error)
        {
            steps = null;
            error = null;
            try
            {
                steps = rawSteps as JArray ?? JToken.FromObject(rawSteps) as JArray;
            }
            catch (Exception)
            {
                error = "Parameter 'steps' must be an array.";
                return false;
            }

            if (steps == null || steps.Count == 0 || steps.Count > MaxSteps)
            {
                error = "Parameter 'steps' must contain between 1 and 50 steps.";
                return false;
            }

            return true;
        }

        private static bool TryPrepareStep(
            JToken rawStep,
            int index,
            Dictionary<string, AIBridgeSequenceTarget> references,
            AIBridgeCommandHost host,
            Func<bool> isCancelled,
            out AIBridgeSequenceStep sequenceStep,
            out string errorCode,
            out string error)
        {
            sequenceStep = null;
            errorCode = "binding_failed";
            error = null;
            try
            {
                var step = rawStep as JObject;
                string type;
                if (step == null || !TryGetString(step, "type", out type) || !IsSupportedType(type))
                {
                    error = "must declare a supported 'type'.";
                    return false;
                }

                sequenceStep = new AIBridgeSequenceStep(step, type, null, null);
                if (!TryValidateStepFields(step, out error))
                {
                    return false;
                }

                AIBridgeSequenceTarget target;
                if (!TryResolveTargetReference(step, type, references, out target, out errorCode))
                {
                    var reference = GetString(step, "targetRef", null);
                    error = errorCode == "sequence_reference_missing"
                        ? "targetRef not found: " + reference + "."
                        : "invalid targetRef.";
                    return false;
                }

                IEnumerator routine;
                if (!TryCreateStepRoutine(step, type, target, host, isCancelled, out routine, out error))
                {
                    errorCode = "binding_failed";
                    return false;
                }

                sequenceStep = new AIBridgeSequenceStep(step, type, target, routine);
                return true;
            }
            catch (AIBridgeBindingException exception)
            {
                errorCode = "binding_failed";
                error = exception.Message;
                return false;
            }
            catch (Exception exception)
            {
                errorCode = "binding_failed";
                error = "Invalid step parameters: " + exception.Message;
                return false;
            }
        }

        private static bool TrySaveReference(
            JObject step,
            string type,
            object result,
            Dictionary<string, AIBridgeSequenceTarget> references,
            out string errorCode,
            out string error)
        {
            errorCode = "binding_failed";
            error = null;
            try
            {
                string saveAs;
                if (!TryGetString(step, "saveAs", out saveAs))
                {
                    return true;
                }

                if (type != "query")
                {
                    error = "saveAs is only valid for query.";
                    return false;
                }

                if (references.ContainsKey(saveAs))
                {
                    errorCode = "sequence_reference_duplicate";
                    error = "saveAs already exists: " + saveAs + ".";
                    return false;
                }

                AIBridgeSequenceTarget saved;
                if (!TrySaveQueryResult(result, out saved))
                {
                    errorCode = "sequence_reference_ambiguous";
                    error = "query saveAs requires exactly one result.";
                    return false;
                }

                references.Add(saveAs, saved);
                return true;
            }
            catch (AIBridgeBindingException exception)
            {
                error = exception.Message;
                return false;
            }
            catch (Exception exception)
            {
                error = "Invalid saveAs: " + exception.Message;
                return false;
            }
        }

        private static IEnumerator StructuredFailure(
            List<object> results,
            int failedStep,
            string failedType,
            string errorCode,
            string errorMessage,
            object result)
        {
            results.Add(new Dictionary<string, object>
            {
                { "index", failedStep },
                { "type", failedType },
                { "success", false },
                { "errorCode", errorCode },
                { "errorMessage", errorMessage },
                { "result", result }
            });
            yield return AIBridgeCommandOutcome.Failed(
                errorCode,
                errorMessage,
                FailureResult(results, failedStep, failedType));
        }


        private static bool TryValidateStepFields(JObject step, out string error)
        {
            error = null;
            if (GetObject(step, "url") != null || GetObject(step, "runtimeTimeout") != null)
            {
                error = "url and runtimeTimeout are only valid on the outer sequence request.";
                return false;
            }

            if (GetObject(step, "sequence") != null)
            {
                error = "Nested sequences are not supported.";
                return false;
            }

            return true;
        }


        private static bool TryCreateStepRoutine(JObject step, string type, AIBridgeSequenceTarget target, AIBridgeCommandHost host, Func<bool> isCancelled, out IEnumerator routine, out string error)
        {
            routine = null;
            error = null;
            switch (type)
            {
                case "query":
                    routine = AIBridgeObjectQueryCommands.RunFind(
                        GetString(step, "pathPrefix", null), GetString(step, "name", null), GetString(step, "component", null),
                        GetString(step, "text", null), GetString(step, "state", "any"), GetString(step, "interactable", "any"), GetInt(step, "maxResults", 100));
                    return true;
                case "click":
                    routine = AIBridgeInputCommands.RunClick(TargetPath(step, target), GetObject(step, "point"), TargetInstanceId(step, target), GetBool(step, "dryRun", false), host.InputResolver);
                    return true;
                case "drag":
                    object dragPoints;
                    if (!TryBuildDragPoints(step, target, out dragPoints, out error))
                    {
                        return false;
                    }

                    routine = AIBridgeInputCommands.RunDrag(dragPoints, GetBool(step, "dryRun", false), host.InputResolver);
                    return true;
                case "longPress":
                    routine = AIBridgeInputCommands.RunLongPress(TargetPath(step, target), GetObject(step, "point"), TargetInstanceId(step, target), GetInt(step, "duration", 1000), GetBool(step, "dryRun", false), host.InputResolver);
                    return true;
                case "wait":
                    routine = AIBridgeObjectStateCommands.RunWait(GetRequiredString(step, "condition"), TargetPath(step, target), TargetInstanceId(step, target), GetInt(step, "waitTimeout", AIBridgeObjectStateCommands.DefaultWaitTimeoutMs), GetInt(step, "pollInterval", AIBridgeObjectStateCommands.DefaultPollIntervalMs), host.InputResolver);
                    return true;
                case "assert":
                    routine = AIBridgeObjectStateCommands.RunAssert(GetRequiredString(step, "condition"), TargetPath(step, target), TargetInstanceId(step, target), host.InputResolver);
                    return true;
                case "startLogCapture":
                    routine = Outcome(AIBridgeLogService.StartCapture());
                    return true;
                case "getLogs":
                    routine = Outcome(AIBridgeLogService.GetLogs(GetString(step, "logType", "All"), GetString(step, "filter", null), GetInt(step, "count", 50), host.UseEditorLogHistory));
                    return true;
                case "stopLogCapture":
                    routine = Outcome(AIBridgeLogService.StopCapture());
                    return true;
                case "screenshot":
                    routine = AIBridgeScreenshotCommands.RunImage(host, isCancelled);
                    return true;
                default:
                    error = "Unsupported type.";
                    return false;
            }
        }

        private static bool TryBuildDragPoints(JObject step, AIBridgeSequenceTarget target, out object points, out string error)
        {
            points = GetObject(step, "points");
            error = null;
            if (target == null)
            {
                return true;
            }

            JArray subsequent;
            try
            {
                subsequent = points as JArray ?? JToken.FromObject(points) as JArray;
            }
            catch (Exception)
            {
                subsequent = null;
            }

            if (subsequent == null || subsequent.Count < 1)
            {
                error = "drag targetRef requires points with at least one subsequent point.";
                return false;
            }

            var combined = new JArray();
            combined.Add(new JObject
            {
                { "path", target.Path },
                { "instanceId", target.InstanceId }
            });
            for (var index = 0; index < subsequent.Count; index++)
            {
                combined.Add(subsequent[index].DeepClone());
            }

            points = combined;
            return true;
        }


        private static IEnumerator Outcome(AIBridgeLogServiceResult result)
        {
            yield return result.Success ? AIBridgeCommandOutcome.Succeeded(result.Data) : AIBridgeCommandOutcome.Failed(result.ErrorCode, result.ErrorMessage);
        }

        private static IEnumerator CaptureOutcome(IEnumerator routine, Action<AIBridgeCommandOutcome> completed)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(routine);
            while (stack.Count > 0)
            {
                var current = stack.Peek();
                bool moved;
                object yielded;
                try
                {
                    moved = current.MoveNext();
                    yielded = moved ? current.Current : null;
                }
                catch (AIBridgeBindingException exception)
                {
                    DisposeAll(stack);
                    completed(AIBridgeCommandOutcome.Failed("binding_failed", exception.Message));
                    yield break;
                }
                catch (Exception exception)
                {
                    DisposeAll(stack);
                    completed(AIBridgeCommandOutcome.Failed("execution_failed", exception.GetType().Name + ": " + exception.Message));
                    yield break;
                }

                if (!moved)
                {
                    Dispose(stack.Pop());
                    continue;
                }

                var outcome = yielded as AIBridgeCommandOutcome;
                if (outcome != null)
                {
                    DisposeAll(stack);
                    completed(outcome);
                    yield break;
                }

                var nested = yielded as IEnumerator;
                if (nested != null)
                {
                    stack.Push(nested);
                    continue;
                }

                yield return yielded;
            }

            completed(AIBridgeCommandOutcome.Succeeded());
        }

        private static bool TryResolveTargetReference(JObject step, string type, Dictionary<string, AIBridgeSequenceTarget> references, out AIBridgeSequenceTarget target, out string errorCode)
        {
            target = null;
            errorCode = null;
            string reference;
            if (!TryGetString(step, "targetRef", out reference))
            {
                return true;
            }

            if (type != "click" && type != "drag" && type != "longPress" && type != "wait" && type != "assert")
            {
                errorCode = "binding_failed";
                return false;
            }

            if (!references.TryGetValue(reference, out target))
            {
                errorCode = "sequence_reference_missing";
                return false;
            }

            if (GetObject(step, "path") != null || GetObject(step, "instanceId") != null || (type != "drag" && GetObject(step, "point") != null))
            {
                errorCode = "binding_failed";
                return false;
            }

            return true;
        }

        private static bool TrySaveQueryResult(object result, out AIBridgeSequenceTarget target)
        {
            target = null;
            var dictionary = result as IDictionary<string, object>;
            if (dictionary == null)
            {
                return false;
            }

            object itemsValue;
            if (!dictionary.TryGetValue("items", out itemsValue))
            {
                return false;
            }

            var items = itemsValue as IList<object>;
            object truncated;
            if (items == null || items.Count != 1
                || (dictionary.TryGetValue("truncated", out truncated) && Convert.ToBoolean(truncated)))
            {
                return false;
            }

            var item = items[0] as IDictionary<string, object>;
            object path;
            object instanceId;
            if (item == null || !item.TryGetValue("path", out path) || !item.TryGetValue("instanceId", out instanceId) || !(path is string))
            {
                return false;
            }

            try
            {
                target = new AIBridgeSequenceTarget((string)path, Convert.ToInt32(instanceId));
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static Dictionary<string, object> FailureResult(List<object> results, int failedStep, string failedType)
        {
            return new Dictionary<string, object>
            {
                { "completed", false },
                { "failedStep", failedStep },
                { "failedType", failedType },
                { "steps", results }
            };
        }

        private static bool IsSupportedType(string type)
        {
            return type == "query" || type == "click" || type == "drag" || type == "longPress" || type == "wait" || type == "assert" || type == "startLogCapture" || type == "getLogs" || type == "stopLogCapture" || type == "screenshot";
        }

        private static object GetObject(JObject step, string name)
        {
            JToken value;
            if (!step.TryGetValue(name, StringComparison.OrdinalIgnoreCase, out value) || value.Type == JTokenType.Null)
            {
                return null;
            }

            var scalar = value as JValue;
            return scalar == null ? (object)value : scalar.Value;
        }

        private static string GetString(JObject step, string name, string defaultValue)
        {
            JToken value;
            if (!step.TryGetValue(name, StringComparison.OrdinalIgnoreCase, out value) || value.Type == JTokenType.Null)
            {
                return defaultValue;
            }

            if (value.Type != JTokenType.String)
            {
                throw new AIBridgeBindingException("Parameter '" + name + "' must be a string.");
            }

            return value.Value<string>();
        }

        private static string GetRequiredString(JObject step, string name)
        {
            var value = GetString(step, name, null);
            if (string.IsNullOrEmpty(value))
            {
                throw new AIBridgeBindingException("Parameter '" + name + "' is required.");
            }

            return value;
        }

        private static bool TryGetString(JObject step, string name, out string value)
        {
            value = GetString(step, name, null);
            return !string.IsNullOrEmpty(value);
        }

        private static int GetInt(JObject step, string name, int defaultValue)
        {
            JToken value;
            return step.TryGetValue(name, StringComparison.OrdinalIgnoreCase, out value) && value.Type != JTokenType.Null ? value.Value<int>() : defaultValue;
        }

        private static bool GetBool(JObject step, string name, bool defaultValue)
        {
            JToken value;
            return step.TryGetValue(name, StringComparison.OrdinalIgnoreCase, out value) && value.Type != JTokenType.Null ? value.Value<bool>() : defaultValue;
        }

        private sealed class AIBridgeSequenceStep
        {
            public AIBridgeSequenceStep(JObject step, string type, AIBridgeSequenceTarget target, IEnumerator routine)
            {
                Step = step;
                Type = type;
                Target = target;
                Routine = routine;
            }

            public JObject Step { get; private set; }
            public string Type { get; private set; }
            public AIBridgeSequenceTarget Target { get; private set; }
            public IEnumerator Routine { get; private set; }
        }


        private static object TargetPath(JObject step, AIBridgeSequenceTarget target)
        {
            return target == null ? GetObject(step, "path") : target.Path;
        }

        private static object TargetInstanceId(JObject step, AIBridgeSequenceTarget target)
        {
            return target == null ? GetObject(step, "instanceId") : target.InstanceId;
        }

        private static void DisposeAll(Stack<IEnumerator> stack)
        {
            while (stack.Count > 0)
            {
                Dispose(stack.Pop());
            }
        }

        private static void Dispose(IEnumerator enumerator)
        {
            var disposable = enumerator as IDisposable;
            if (disposable != null)
            {
                disposable.Dispose();
            }
        }

        private sealed class AIBridgeSequenceTarget
        {
            public AIBridgeSequenceTarget(string path, int instanceId)
            {
                Path = path;
                InstanceId = instanceId;
            }

            public string Path { get; private set; }
            public int InstanceId { get; private set; }
        }
    }
}
