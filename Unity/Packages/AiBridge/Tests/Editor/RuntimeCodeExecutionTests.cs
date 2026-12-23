using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using AIBridge.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.TestTools;

namespace AIBridge.Editor.Tests
{
    public class RuntimeCodeExecutionTests
    {
        [Test]
        public void CompileForRuntime_RuntimeSafeCode_ProducesAssembly()
        {
            var runner = new CSharpCodeRunner(true);

            var result = runner.CompileForRuntime("return UnityEngine.Application.platform.ToString();");

            Assert.That(result.Success, Is.True, result.ErrorMessage);
            Assert.That(result.CompiledAssemblyBytes, Is.Not.Null.And.Not.Empty);
            Assert.That(result.EntryTypeName, Is.EqualTo("CodeExecutor"));
            Assert.That(result.EntryMethodName, Is.EqualTo("Execute"));
        }

        [Test]
        public void CompileForRuntime_UnityEditorCode_IsRejected()
        {
            var runner = new CSharpCodeRunner(true);

            var result = runner.CompileForRuntime(
                "return UnityEditor.Selection.activeObject == null ? null : UnityEditor.Selection.activeObject.name;");

            Assert.That(result.Success, Is.False);
        }

        [Test]
        public void RuntimeProtocol_UsesSelfSpecificEndpoints()
        {
            Assert.That(AIBridgeProtocol.HealthPath, Is.EqualTo("/aibridge-self/health"));
            Assert.That(AIBridgeProtocol.CodeExecutePath, Is.EqualTo("/aibridge-self/code/execute"));
            Assert.That(AIBridgeProtocol.CommandExecutePath, Is.EqualTo("/aibridge-self/command/execute"));
            Assert.That(AIBridgeProtocol.ArtifactPathPrefix, Is.EqualTo("/aibridge-self/artifacts/"));
            Assert.That(AIBridgeProtocol.CodeExecuteAction, Is.EqualTo("aibridge-self.code.execute"));
            Assert.That(AIBridgeProtocol.CommandExecuteAction, Is.EqualTo("aibridge-self.command.execute"));
        }

        [Test]
        public void RuntimeProtocol_NormalizesExecutionTimeout()
        {
            Assert.That(
                AIBridgeProtocol.NormalizeTimeoutMs(0),
                Is.EqualTo(AIBridgeProtocol.DefaultExecutionTimeoutMs));
            Assert.That(
                AIBridgeProtocol.NormalizeTimeoutMs(1),
                Is.EqualTo(AIBridgeProtocol.MinExecutionTimeoutMs));
            Assert.That(
                AIBridgeProtocol.NormalizeTimeoutMs(int.MaxValue),
                Is.EqualTo(AIBridgeProtocol.MaxExecutionTimeoutMs));
        }

        [Test]
        public void PackageRoot_UsesResolvedPackageLocation()
        {
            var packageInfo = UnityEditor.PackageManager.PackageInfo.FindForAssembly(
                typeof(AIBridge).Assembly);

            Assert.That(packageInfo, Is.Not.Null);
            Assert.That(
                Path.GetFullPath(AIBridge.PackageRoot),
                Is.EqualTo(Path.GetFullPath(packageInfo.resolvedPath)));
            Assert.That(
                File.Exists(Path.Combine(AIBridge.PackageRoot, "Skill~", "SKILL.md")),
                Is.True);
        }

        [Test]
        public void RuntimeProtocol_CommandRequest_PreservesRoutingFields()
        {
            var request = new AIBridgeSelfCommandExecuteRequest
            {
                id = "request-id",
                action = AIBridgeProtocol.CommandExecuteAction,
                type = "EditorCommand_Log",
                parameters = new Dictionary<string, object>
                {
                    { "message", "Hello Player" },
                    { "logType", "Warning" }
                },
                timeoutMs = 12345
            };

            Assert.That(request.id, Is.EqualTo("request-id"));
            Assert.That(request.action, Is.EqualTo("aibridge-self.command.execute"));
            Assert.That(request.type, Is.EqualTo("EditorCommand_Log"));
            Assert.That(request.parameters["message"], Is.EqualTo("Hello Player"));
            Assert.That(request.parameters["logType"], Is.EqualTo("Warning"));
            Assert.That(request.timeoutMs, Is.EqualTo(12345));
        }

        [TestCase("EditorCommand_Log")]
        [TestCase("Log")]
        [TestCase("GetLogsCommand_StartCapture")]
        [TestCase("GetLogsCommand_StopCapture")]
        [TestCase("InputSimulationCommand_Click")]
        [TestCase("InputSimulationCommand_Drag")]
        [TestCase("InputSimulationCommand_LongPress")]
        [TestCase("ObjectStateCommand_Assert")]
        [TestCase("ObjectStateCommand_Wait")]
        [TestCase("ObjectQueryCommand_Find")]
        [TestCase("ActionSequenceCommand_Execute")]
        [TestCase("ScreenshotCommand_Image")]
        [TestCase("ScreenshotCommand_Gif")]
        public void RuntimeCommandRegistry_MigratedCommandsAreRegistered(string command)
        {
            Assert.That(AIBridgeCommandRegistry.TryGet(command, out var handler), Is.True);
            Assert.That(handler, Is.Not.Null);
        }

        [Test]
        public void RuntimeCommandParameters_AreCaseInsensitiveAndConvertNumbers()
        {
            var getter = new AIBridgeParameterGetter(new Dictionary<string, object>
            {
                { "COUNT", 25L },
                { "Scale", 0.5d }
            });

            Assert.That(getter.GetInt32("count", 0), Is.EqualTo(25));
            Assert.That(getter.GetSingle("scale", 0f), Is.EqualTo(0.5f));
        }

        [Test]
        public void MigratedEditorCommands_ExposeRuntimeRoutingParameters()
        {
            var methods = new[]
            {
                typeof(AIBridgeLogCommands).GetMethod(nameof(AIBridgeLogCommands.Log)),
                typeof(AIBridgeLogCommands).GetMethod(nameof(AIBridgeLogCommands.GetLogs)),
                typeof(AIBridgeLogCommands).GetMethod(nameof(AIBridgeLogCommands.StartCapture)),
                typeof(AIBridgeLogCommands).GetMethod(nameof(AIBridgeLogCommands.StopCapture)),
                GetRegisteredMethod("InputSimulationCommand_Click"),
                GetRegisteredMethod("InputSimulationCommand_Drag"),
                GetRegisteredMethod("InputSimulationCommand_LongPress"),
                typeof(AIBridgeObjectStateCommands).GetMethod(nameof(AIBridgeObjectStateCommands.Assert)),
                typeof(AIBridgeObjectStateCommands).GetMethod(nameof(AIBridgeObjectStateCommands.Wait)),
                typeof(AIBridgeObjectQueryCommands).GetMethod(nameof(AIBridgeObjectQueryCommands.Find)),
                typeof(AIBridgeActionSequenceCommands).GetMethod(nameof(AIBridgeActionSequenceCommands.Execute)),
                typeof(AIBridgeScreenshotCommands).GetMethod(nameof(AIBridgeScreenshotCommands.Image)),
                typeof(AIBridgeScreenshotCommands).GetMethod(nameof(AIBridgeScreenshotCommands.Gif))
            };

            foreach (var method in methods)
            {
                Assert.That(method, Is.Not.Null);
                Assert.That(method.DeclaringType.Assembly, Is.EqualTo(typeof(AIBridgeProtocol).Assembly));
                Assert.That(method.GetCustomAttribute<AIBridgeAttribute>(), Is.Not.Null);
                Assert.That(method.GetParameters(), Has.Some.Property("Name").EqualTo("url"));
                Assert.That(method.GetParameters(), Has.Some.Property("Name").EqualTo("runtimeTimeout"));
            }
        }

        [TestCase("EditorCommand_Log", typeof(AIBridgeLogCommands), nameof(AIBridgeLogCommands.Log))]
        [TestCase("Log", typeof(AIBridgeLogCommands), nameof(AIBridgeLogCommands.GetLogs))]
        [TestCase("GetLogsCommand_StartCapture", typeof(AIBridgeLogCommands), nameof(AIBridgeLogCommands.StartCapture))]
        [TestCase("GetLogsCommand_StopCapture", typeof(AIBridgeLogCommands), nameof(AIBridgeLogCommands.StopCapture))]
        [TestCase("InputSimulationCommand_Click", typeof(AIBridgeInputCommands), nameof(AIBridgeInputCommands.Click))]
        [TestCase("InputSimulationCommand_Drag", typeof(AIBridgeInputCommands), nameof(AIBridgeInputCommands.Drag))]
        [TestCase("InputSimulationCommand_LongPress", typeof(AIBridgeInputCommands), nameof(AIBridgeInputCommands.LongPress))]
        [TestCase("ObjectStateCommand_Assert", typeof(AIBridgeObjectStateCommands), nameof(AIBridgeObjectStateCommands.Assert))]
        [TestCase("ObjectStateCommand_Wait", typeof(AIBridgeObjectStateCommands), nameof(AIBridgeObjectStateCommands.Wait))]
        [TestCase("ObjectQueryCommand_Find", typeof(AIBridgeObjectQueryCommands), nameof(AIBridgeObjectQueryCommands.Find))]
        [TestCase("ActionSequenceCommand_Execute", typeof(AIBridgeActionSequenceCommands), nameof(AIBridgeActionSequenceCommands.Execute))]
        [TestCase("ScreenshotCommand_Image", typeof(AIBridgeScreenshotCommands), nameof(AIBridgeScreenshotCommands.Image))]
        [TestCase("ScreenshotCommand_Gif", typeof(AIBridgeScreenshotCommands), nameof(AIBridgeScreenshotCommands.Gif))]
        public void CommandRegistry_MigratedCommandsUseRuntimeTypedMethods(
            string commandName,
            Type declaringType,
            string methodName)
        {
            Assert.That(CommandRegistry.TryGetCommand(commandName, out var entry), Is.True);
            Assert.That(entry.Method.DeclaringType, Is.EqualTo(declaringType));
            Assert.That(entry.Method.Name, Is.EqualTo(methodName));
            Assert.That(entry.Parameters, Has.None.Property("ParameterType")
                .EqualTo(typeof(AIBridgeCommandContext)));
        }

        [Test]
        public void CommandParamBinder_RuntimeTypedMethod_BindsBusinessAndTransportParameters()
        {
            Assert.That(
                CommandRegistry.TryGetCommand("InputSimulationCommand_LongPress", out var entry),
                Is.True);
            var request = new CommandRequest
            {
                @params = new Dictionary<string, object>
                {
                    { "path", "Canvas/Button" },
                    { "duration", 1250L },
                    { "url", "http://device:8080" },
                    { "runtimeTimeout", 20000L }
                }
            };

            Assert.That(
                CommandParamBinder.TryBind(entry, request, out var args, out var error),
                Is.True,
                error);
            Assert.That(args[0], Is.EqualTo("Canvas/Button"));
            Assert.That(args[3], Is.EqualTo(1250));
            Assert.That(args[4], Is.EqualTo("http://device:8080"));
            Assert.That(args[5], Is.EqualTo(20000));
            Assert.That(args[6], Is.False);
        }

        [Test]
        public void ObjectStateCommand_WaitBindsBusinessAndTransportParameters()
        {
            Assert.That(
                CommandRegistry.TryGetCommand("ObjectStateCommand_Wait", out var entry),
                Is.True);
            var request = new CommandRequest
            {
                @params = new Dictionary<string, object>
                {
                    { "condition", "inactive" },
                    { "path", "Canvas/Panel" },
                    { "instanceId", -123L },
                    { "waitTimeout", 7000L },
                    { "pollInterval", 50L },
                    { "url", "http://device:27182" },
                    { "runtimeTimeout", 10000L }
                }
            };

            Assert.That(
                CommandParamBinder.TryBind(entry, request, out var args, out var error),
                Is.True,
                error);
            Assert.That(args[0], Is.EqualTo("inactive"));
            Assert.That(args[1], Is.EqualTo("Canvas/Panel"));
            Assert.That(args[2], Is.EqualTo(-123L));
            Assert.That(args[3], Is.EqualTo(7000));
            Assert.That(args[4], Is.EqualTo(50));
            Assert.That(args[5], Is.EqualTo("http://device:27182"));
            Assert.That(args[6], Is.EqualTo(10000));
        }

        [Test]
        public void ObjectStateCommands_AssertAndWaitSupportAllConditions()
        {
            var name = "AIBridgeObjectState_" + Guid.NewGuid().ToString("N");
            var target = new UnityEngine.GameObject(name);
            var resolver = new AIBridgePathInputTargetResolver();

            try
            {
                AssertObjectStateSuccess(
                    ExecuteObjectState(AIBridgeObjectStateCommands.RunAssert(
                        "exists", name, null, resolver)),
                    "exists",
                    true);
                AssertObjectStateSuccess(
                    ExecuteObjectState(AIBridgeObjectStateCommands.RunAssert(
                        "active", name, null, resolver)),
                    "active",
                    true);
                AssertObjectStateSuccess(
                    ExecuteObjectState(AIBridgeObjectStateCommands.RunWait(
                        "exists", name, null, 100, 10, resolver)),
                    "exists",
                    true);
                AssertObjectStateSuccess(
                    ExecuteObjectState(AIBridgeObjectStateCommands.RunWait(
                        "active", name, null, 100, 10, resolver)),
                    "active",
                    true);

                target.SetActive(false);

                AssertObjectStateSuccess(
                    ExecuteObjectState(AIBridgeObjectStateCommands.RunAssert(
                        "inactive", name, null, resolver)),
                    "inactive",
                    false);
                AssertObjectStateSuccess(
                    ExecuteObjectState(AIBridgeObjectStateCommands.RunWait(
                        "inactive", name, null, 100, 10, resolver)),
                    "inactive",
                    false);
                AssertObjectStateMissingSuccess(
                    ExecuteObjectState(AIBridgeObjectStateCommands.RunAssert(
                        "missing", "AIBridgeMissing_" + Guid.NewGuid().ToString("N"), null, resolver)));
                AssertObjectStateMissingSuccess(
                    ExecuteObjectState(AIBridgeObjectStateCommands.RunWait(
                        "missing", "AIBridgeMissing_" + Guid.NewGuid().ToString("N"), null, 100, 10, resolver)));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(target);
            }
        }

        [Test]
        public void ObjectStateCommand_AssertFailureContainsObservationSnapshot()
        {
            var missingPath = "AIBridgeMissing_" + Guid.NewGuid().ToString("N");

            var outcome = ExecuteObjectState(AIBridgeObjectStateCommands.RunAssert(
                "active",
                missingPath,
                null,
                new AIBridgePathInputTargetResolver()));

            Assert.That(outcome.Success, Is.False);
            Assert.That(outcome.ErrorCode, Is.EqualTo("assertion_failed"));
            Assert.That(outcome.ErrorMessage, Does.Contain("exists=false"));
            var snapshot = outcome.Result as Dictionary<string, object>;
            Assert.That(snapshot, Is.Not.Null);
            Assert.That(snapshot["condition"], Is.EqualTo("active"));
            Assert.That(snapshot["exists"], Is.False);
            Assert.That(snapshot.ContainsKey("activeInHierarchy"), Is.False);
            Assert.That(snapshot["path"], Is.EqualTo(missingPath));
            Assert.That(snapshot["elapsedMs"], Is.EqualTo(0));
            Assert.That(snapshot["pollCount"], Is.EqualTo(1));

            var editorResult = CommandResult.Failure(
                outcome.ErrorCode + ": " + outcome.ErrorMessage,
                outcome.Result);
            Assert.That(editorResult.data, Is.SameAs(outcome.Result));
        }

        [Test]
        public void ObjectStateCommand_WaitTimeoutContainsPollingDiagnostics()
        {
            var outcome = ExecuteObjectState(AIBridgeObjectStateCommands.RunWait(
                "exists",
                "AIBridgeMissing_" + Guid.NewGuid().ToString("N"),
                null,
                5,
                1,
                new AIBridgePathInputTargetResolver()));

            Assert.That(outcome.Success, Is.False);
            Assert.That(outcome.ErrorCode, Is.EqualTo("wait_timeout"));
            Assert.That(outcome.ErrorMessage, Does.Contain("Timed out after 5 ms"));
            var snapshot = outcome.Result as Dictionary<string, object>;
            Assert.That(snapshot, Is.Not.Null);
            Assert.That(snapshot["exists"], Is.False);
            Assert.That((int)snapshot["elapsedMs"], Is.GreaterThanOrEqualTo(5));
            Assert.That((int)snapshot["pollCount"], Is.GreaterThan(1));
        }

        [Test]
        public void ObjectStateCommands_InvalidConditionAndWaitOptionsFailBinding()
        {
            var resolver = new AIBridgePathInputTargetResolver();
            var invalidCondition = ExecuteObjectState(AIBridgeObjectStateCommands.RunAssert(
                "Active",
                "AnyPath",
                null,
                resolver));
            var invalidTimeout = ExecuteObjectState(AIBridgeObjectStateCommands.RunWait(
                "exists",
                "AnyPath",
                null,
                0,
                10,
                resolver));
            var invalidPollInterval = ExecuteObjectState(AIBridgeObjectStateCommands.RunWait(
                "exists",
                "AnyPath",
                null,
                10,
                0,
                resolver));

            Assert.That(invalidCondition.ErrorCode, Is.EqualTo("binding_failed"));
            Assert.That(invalidTimeout.ErrorCode, Is.EqualTo("binding_failed"));
            Assert.That(invalidPollInterval.ErrorCode, Is.EqualTo("binding_failed"));
        }

        [Test]
        public void DragPointParser_AcceptsMixedPathCoordinateAndInstanceIdPoints()
        {
            var rawPoints = new object[]
            {
                new Dictionary<string, object> { { "path", "Canvas/Item" } },
                new Dictionary<string, object>
                {
                    { "path", "Canvas/Duplicate" },
                    { "instanceId", -456L }
                },
                new Dictionary<string, object> { { "x", 480L }, { "y", 720L } },
                new Dictionary<string, object> { { "instanceId", -123L } },
                new Dictionary<string, object> { { "path", "Canvas/Slot" } }
            };

            var success = AIBridgeDragPointParser.TryParse(rawPoints, out var points, out var error);

            Assert.That(success, Is.True, error);
            Assert.That(points, Has.Count.EqualTo(5));
            Assert.That(points[0].Path, Is.EqualTo("Canvas/Item"));
            Assert.That(points[1].Path, Is.EqualTo("Canvas/Duplicate"));
            Assert.That(points[1].InstanceId, Is.EqualTo(-456));
            Assert.That(points[2].Position.Value, Is.EqualTo(new UnityEngine.Vector2(480, 720)));
            Assert.That(points[3].InstanceId, Is.EqualTo(-123));
            Assert.That(points[4].Path, Is.EqualTo("Canvas/Slot"));
        }

        [Test]
        public void RuntimeInputResolver_DuplicatePathRequiresMatchingInstanceId()
        {
            var name = "AIBridgeDuplicate_" + Guid.NewGuid().ToString("N");
            var first = new UnityEngine.GameObject(name);
            var second = new UnityEngine.GameObject(name);

            try
            {
                var resolver = new AIBridgePathInputTargetResolver();
                var resolved = resolver.TryResolve(
                    AIBridgeInputTarget.FromPath(name),
                    out var gameObject,
                    out var errorCode,
                    out var errorMessage);

                Assert.That(resolved, Is.False);
                Assert.That(gameObject, Is.Null);
                Assert.That(errorCode, Is.EqualTo("ambiguous_path"));
                Assert.That(errorMessage, Does.Contain("Provide path + instanceId"));

                resolved = resolver.TryResolve(
                    AIBridgeInputTarget.FromPath(name, second.GetInstanceID()),
                    out gameObject,
                    out errorCode,
                    out errorMessage);

                Assert.That(resolved, Is.True, errorMessage);
                Assert.That(gameObject, Is.SameAs(second));
                Assert.That(errorCode, Is.Null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(first);
                UnityEngine.Object.DestroyImmediate(second);
            }
        }

        [Test]
        public void RuntimeInputResolver_InstanceIdAloneRequiresPath()
        {
            var resolved = new AIBridgePathInputTargetResolver().TryResolve(
                AIBridgeInputTarget.FromInstanceId(123),
                out var gameObject,
                out var errorCode,
                out var errorMessage);

            Assert.That(resolved, Is.False);
            Assert.That(gameObject, Is.Null);
            Assert.That(errorCode, Is.EqualTo("path_required"));
            Assert.That(errorMessage, Does.Contain("requires 'path'"));
        }

        [Test]
        public void EditorInputResolver_PathFindsInactiveLoadedObject()
        {
            var root = new UnityEngine.GameObject(
                "AIBridgeInactiveRoot_" + Guid.NewGuid().ToString("N"));
            var child = new UnityEngine.GameObject("Child");
            child.transform.SetParent(root.transform);
            root.SetActive(false);

            try
            {
                Assert.That(
                    CommandRegistry.TryGetCommand("ObjectStateCommand_Assert", out _),
                    Is.True);
                var path = AIBridgeGameObjectResolver.GetHierarchyPath(child);
                var resolved = AIBridgeCommandHost.Current.InputResolver.TryResolve(
                    AIBridgeInputTarget.FromPath(path),
                    out var gameObject,
                    out var errorCode,
                    out var errorMessage);

                Assert.That(resolved, Is.True, errorMessage);
                Assert.That(gameObject, Is.SameAs(child));
                Assert.That(gameObject.activeInHierarchy, Is.False);
                Assert.That(errorCode, Is.Null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ScreenshotGifOptions_NormalizeSharedLimits()
        {
            var success = AIBridgeScreenshotGifOptions.TryNormalize(
                500,
                0.01f,
                5f,
                500,
                100,
                out var options,
                out var error);

            Assert.That(success, Is.True, error);
            Assert.That(options.FrameCount, Is.EqualTo(200));
            Assert.That(options.Delay, Is.EqualTo(0.1f));
            Assert.That(options.Scale, Is.EqualTo(1f));
            Assert.That(options.ColorCount, Is.EqualTo(256));
            Assert.That(options.Fps, Is.EqualTo(30));
        }

        [Test]
        public void LogService_InvalidTypeReturnsBindingFailure()
        {
            var result = AIBridgeLogService.Emit("message", "Verbose");

            Assert.That(result.Success, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo("binding_failed"));
        }

        [Test]
        public void RuntimeCommandRegistry_RetiredInputCommandsAreNotRegistered()
        {
            var retiredCommands = new[]
            {
                "InputSimulationCommand_ClickByInstanceId",
                "InputSimulationCommand_ClickAt",
                "InputSimulationCommand_DragByInstanceId",
                "InputSimulationCommand_LongPressByInstanceId"
            };

            foreach (var command in retiredCommands)
            {
                Assert.That(AIBridgeCommandRegistry.TryGet(command, out var handler), Is.False);
                Assert.That(handler, Is.Null);
            }
        }

        [Test]
        public void CommandRegistry_BuiltInCommandsAreRegisteredExplicitly()
        {
            Assert.That(
                CommandRegistry.TryGetCommand("EditorCommand_Play", out var entry),
                Is.True);
            Assert.That(entry.Method, Is.EqualTo(typeof(EditorCommand).GetMethod(nameof(EditorCommand.Play))));
            Assert.That(
                typeof(CommandRegistry).GetMethod("Scan", BindingFlags.Public | BindingFlags.Static),
                Is.Null);
        }

        [Test]
        public void CommandRegistry_RegisterExistingMethod_IsIdempotent()
        {
            var first = CommandRegistry.Register(typeof(EditorCommand), nameof(EditorCommand.Play));
            var second = CommandRegistry.Register(first.Method);

            Assert.That(second, Is.SameAs(first));
        }

        [Test]
        public void ObjectQueryCommand_FiltersSortsAndLimitsResults()
        {
            var root = new UnityEngine.GameObject("AIBridgeQuery_" + Guid.NewGuid().ToString("N"));
            var beta = new UnityEngine.GameObject("ItemBeta");
            var alpha = new UnityEngine.GameObject("ItemAlpha");
            beta.transform.SetParent(root.transform);
            alpha.transform.SetParent(root.transform);
            try
            {
                var outcome = ExecuteObjectState(AIBridgeObjectQueryCommands.RunFind(
                    AIBridgeGameObjectResolver.GetHierarchyPath(root), "Item", "Transform", null, "active", "any", 1));
                Assert.That(outcome.Success, Is.True, outcome.ErrorMessage);
                var result = outcome.Result as Dictionary<string, object>;
                Assert.That(result["count"], Is.EqualTo(1));
                Assert.That(result["truncated"], Is.True);
                var items = result["items"] as List<object>;
                var first = items[0] as Dictionary<string, object>;
                Assert.That(first["path"], Does.EndWith("/ItemAlpha"));
                Assert.That(first.ContainsKey("screenRect"), Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ObjectQueryCommand_FiltersTextInteractableAndInactiveWithSnapshots()
        {
            var root = new UnityEngine.GameObject("AIBridgeQueryFilters_" + Guid.NewGuid().ToString("N"));
            var label = new UnityEngine.GameObject("ReadyLabel", typeof(UnityEngine.RectTransform));
            var disabledButton = new UnityEngine.GameObject("DisabledButton", typeof(UnityEngine.RectTransform));
            var inactive = new UnityEngine.GameObject("InactiveItem");
            label.transform.SetParent(root.transform);
            disabledButton.transform.SetParent(root.transform);
            inactive.transform.SetParent(root.transform);
            label.AddComponent<Text>().text = "Ready to play";
            disabledButton.AddComponent<Button>().interactable = false;
            inactive.SetActive(false);
            try
            {
                var textOutcome = ExecuteObjectState(AIBridgeObjectQueryCommands.RunFind(
                    null, "ReadyLabel", null, "ready", "active", "any", 10));
                Assert.That(textOutcome.Success, Is.True, textOutcome.ErrorMessage);
                var textItem = FirstQueryItem(textOutcome);
                Assert.That(textItem["text"], Is.EqualTo("Ready to play"));
                Assert.That(textItem["activeInHierarchy"], Is.True);
                Assert.That(textItem["components"] as List<object>, Does.Contain("Text"));
                Assert.That(textItem.ContainsKey("screenRect"), Is.True);
                Assert.That(textItem.ContainsKey("screenCenter"), Is.True);

                var interactableOutcome = ExecuteObjectState(AIBridgeObjectQueryCommands.RunFind(
                    null, "DisabledButton", null, null, "active", "false", 10));
                Assert.That(FirstQueryItem(interactableOutcome)["interactable"], Is.False);

                var inactiveOutcome = ExecuteObjectState(AIBridgeObjectQueryCommands.RunFind(
                    null, "InactiveItem", null, null, "inactive", "any", 10));
                Assert.That(FirstQueryItem(inactiveOutcome)["activeInHierarchy"], Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ObjectQueryCommand_TmpTextTakesPrecedenceInFilteringAndSnapshot()
        {
            var root = new UnityEngine.GameObject("AIBridgeQueryTmp_" + Guid.NewGuid().ToString("N"));
            var label = new UnityEngine.GameObject("TmpLabel", typeof(UnityEngine.RectTransform));
            label.transform.SetParent(root.transform);
            try
            {
                var fallbackText = label.AddComponent<Text>();
                fallbackText.text = "Legacy label";
                var tmpTextType = Type.GetType("TMPro.TextMeshProUGUI, Unity.TextMeshPro");
                Assert.That(tmpTextType, Is.Not.Null, "TextMeshPro package must be available for this test.");
                var tmpText = label.AddComponent(tmpTextType);
                tmpTextType.GetProperty("text").SetValue(tmpText, "TMP label");

                var outcome = ExecuteObjectState(AIBridgeObjectQueryCommands.RunFind(
                    null, "TmpLabel", null, "tmp label", "active", "any", 10));
                var item = FirstQueryItem(outcome);
                Assert.That(item["text"], Is.EqualTo("TMP label"));
                Assert.That(item["components"] as List<object>, Does.Contain("TextMeshProUGUI"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ObjectQueryCommand_RejectsUnfilteredAndInvalidOptions()
        {
            var unfiltered = ExecuteObjectState(AIBridgeObjectQueryCommands.RunFind(null, null, null, null, "any", "any", 1));
            var invalidMax = ExecuteObjectState(AIBridgeObjectQueryCommands.RunFind(null, "x", null, null, "any", "any", 501));
            Assert.That(unfiltered.ErrorCode, Is.EqualTo("binding_failed"));
            Assert.That(invalidMax.ErrorCode, Is.EqualTo("binding_failed"));
        }

        [Test]
        public void ActionSequence_RejectsTooManyStepsAndMissingReference()
        {
            var tooMany = new List<object>();
            for (var index = 0; index < 51; index++)
            {
                tooMany.Add(new Dictionary<string, object> { { "type", "startLogCapture" } });
            }

            var tooManyOutcome = ExecuteObjectState(AIBridgeActionSequenceCommands.RunExecute(tooMany, AIBridgeCommandHost.Current, null));
            var missingRefOutcome = ExecuteObjectState(AIBridgeActionSequenceCommands.RunExecute(
                new object[] { new Dictionary<string, object> { { "type", "assert" }, { "condition", "exists" }, { "targetRef", "unknown" } } },
                AIBridgeCommandHost.Current,
                null));
            Assert.That(tooManyOutcome.ErrorCode, Is.EqualTo("binding_failed"));
            AssertSequenceFailure(missingRefOutcome, "sequence_reference_missing", 0, "assert");
        }

        [Test]
        public void ActionSequence_QuerySaveAsFeedsAssert()
        {
            var name = "AIBridgeSequence_" + Guid.NewGuid().ToString("N");
            var target = new UnityEngine.GameObject(name);
            try
            {
                var outcome = ExecuteObjectState(AIBridgeActionSequenceCommands.RunExecute(
                    new object[]
                    {
                        new Dictionary<string, object>
                        {
                            { "type", "query" },
                            { "name", name },
                            { "saveAs", "target" }
                        },
                        new Dictionary<string, object>
                        {
                            { "type", "assert" },
                            { "condition", "exists" },
                            { "targetRef", "target" }
                        }
                    },
                    AIBridgeCommandHost.Current,
                    null));
                Assert.That(outcome.Success, Is.True, outcome.ErrorMessage);
                var result = outcome.Result as Dictionary<string, object>;
                Assert.That(result["completed"], Is.True);
                Assert.That(result["stepCount"], Is.EqualTo(2));
                Assert.That((result["steps"] as List<object>).Count, Is.EqualTo(2));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(target);
            }
        }

        [Test]
        public void ActionSequence_DragTargetRefPrependsSavedTarget()
        {
            var name = "AIBridgeSequenceDrag_" + Guid.NewGuid().ToString("N");
            var target = new UnityEngine.GameObject(name);
            try
            {
                var outcome = ExecuteObjectState(AIBridgeActionSequenceCommands.RunExecute(
                    new object[]
                    {
                        new Dictionary<string, object> { { "type", "query" }, { "name", name }, { "saveAs", "source" } },
                        new Dictionary<string, object>
                        {
                            { "type", "drag" },
                            { "targetRef", "source" },
                            { "points", new object[] { new Dictionary<string, object> { { "x", 10L }, { "y", 20L } } } }
                        }
                    },
                    AIBridgeCommandHost.Current,
                    null));
                Assert.That(outcome.ErrorCode, Is.EqualTo("sequence_step_failed"));
                var result = outcome.Result as Dictionary<string, object>;
                Assert.That(result["failedStep"], Is.EqualTo(1));
                Assert.That(result["failedType"], Is.EqualTo("drag"));
                var failed = (result["steps"] as List<object>)[1] as Dictionary<string, object>;
                Assert.That(failed["errorCode"], Is.EqualTo("not_playing"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(target);
            }
        }

        [Test]
        public void ActionSequence_TryBuildDragPointsInjectsTargetAndPreservesPointsForParser()
        {
            var targetType = typeof(AIBridgeActionSequenceCommands).GetNestedType(
                "AIBridgeSequenceTarget", BindingFlags.NonPublic);
            var constructor = targetType.GetConstructor(
                BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(string), typeof(int) }, null);
            var target = constructor.Invoke(new object[] { "Canvas/SavedSource", -123 });
            var jObjectType = FindLoadedType("Newtonsoft.Json.Linq.JObject");
            Assert.That(jObjectType, Is.Not.Null, "Runtime JSON support must be loaded for sequence parsing.");
            var parse = jObjectType.GetMethod("Parse", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
            var step = parse.Invoke(null, new object[]
            {
                "{\"type\":\"drag\",\"targetRef\":\"source\",\"points\":[{\"x\":10,\"y\":20},{\"path\":\"Canvas/Drop\",\"instanceId\":-456}]}"
            });
            var build = typeof(AIBridgeActionSequenceCommands).GetMethod(
                "TryBuildDragPoints", BindingFlags.NonPublic | BindingFlags.Static);
            var arguments = new object[] { step, target, null, null };

            var built = (bool)build.Invoke(null, arguments);
            var points = arguments[2];
            var error = arguments[3] as string;

            Assert.That(built, Is.True, error);
            Assert.That(AIBridgeDragPointParser.TryParse(points, out var parsed, out error), Is.True, error);
            Assert.That(parsed, Has.Count.EqualTo(3));
            Assert.That(parsed[0].Path, Is.EqualTo("Canvas/SavedSource"));
            Assert.That(parsed[0].InstanceId, Is.EqualTo(-123));
            Assert.That(parsed[1].Position.Value, Is.EqualTo(new UnityEngine.Vector2(10, 20)));
            Assert.That(parsed[2].Path, Is.EqualTo("Canvas/Drop"));
            Assert.That(parsed[2].InstanceId, Is.EqualTo(-456));
        }

        [Test]
        public void ActionSequence_StructuralFailuresContainStepResults()
        {
            var missingCondition = ExecuteObjectState(AIBridgeActionSequenceCommands.RunExecute(
                new object[] { new Dictionary<string, object> { { "type", "assert" }, { "path", "Any" } } },
                AIBridgeCommandHost.Current,
                null));
            AssertSequenceFailure(missingCondition, "binding_failed", 0, "assert");

            var zeroResults = ExecuteObjectState(AIBridgeActionSequenceCommands.RunExecute(
                new object[] { new Dictionary<string, object> { { "type", "query" }, { "name", "AIBridgeNoResult_" + Guid.NewGuid().ToString("N") }, { "saveAs", "target" } } },
                AIBridgeCommandHost.Current,
                null));
            AssertSequenceFailure(zeroResults, "sequence_reference_ambiguous", 0, "query");
        }

        [Test]
        public void ActionSequence_RejectsMultipleAndDuplicateSavedReferencesWithStructuredResult()
        {
            var sharedName = "AIBridgeSequenceMultiple_" + Guid.NewGuid().ToString("N");
            var first = new UnityEngine.GameObject(sharedName);
            var second = new UnityEngine.GameObject(sharedName);
            var uniqueName = "AIBridgeSequenceDuplicate_" + Guid.NewGuid().ToString("N");
            var unique = new UnityEngine.GameObject(uniqueName);
            try
            {
                var multiple = ExecuteObjectState(AIBridgeActionSequenceCommands.RunExecute(
                    new object[] { new Dictionary<string, object> { { "type", "query" }, { "name", sharedName }, { "saveAs", "target" } } },
                    AIBridgeCommandHost.Current,
                    null));
                AssertSequenceFailure(multiple, "sequence_reference_ambiguous", 0, "query");

                var duplicate = ExecuteObjectState(AIBridgeActionSequenceCommands.RunExecute(
                    new object[]
                    {
                        new Dictionary<string, object> { { "type", "query" }, { "name", uniqueName }, { "saveAs", "target" } },
                        new Dictionary<string, object> { { "type", "query" }, { "name", uniqueName }, { "saveAs", "target" } }
                    },
                    AIBridgeCommandHost.Current,
                    null));
                AssertSequenceFailure(duplicate, "sequence_reference_duplicate", 1, "query");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(first);
                UnityEngine.Object.DestroyImmediate(second);
                UnityEngine.Object.DestroyImmediate(unique);
            }
        }

        [Test]
        public void ActionSequence_RejectsTransportAndNestedSequenceFields()
        {
            var transportOutcome = ExecuteObjectState(AIBridgeActionSequenceCommands.RunExecute(
                new object[]
                {
                    new Dictionary<string, object> { { "type", "startLogCapture" }, { "runtimeTimeout", 1000L } }
                },
                AIBridgeCommandHost.Current,
                null));
            var nestedOutcome = ExecuteObjectState(AIBridgeActionSequenceCommands.RunExecute(
                new object[]
                {
                    new Dictionary<string, object> { { "type", "query" }, { "name", "x" }, { "sequence", new object[0] } }
                },
                AIBridgeCommandHost.Current,
                null));
            AssertSequenceFailure(transportOutcome, "binding_failed", 0, "startLogCapture");
            AssertSequenceFailure(nestedOutcome, "binding_failed", 0, "query");
        }

        [Test]
        public void InputCommands_PreserveLegacySignaturesAndExposeDryRunLast()
        {
            AssertInputCommandSignature(
                "InputSimulationCommand_Click",
                nameof(AIBridgeInputCommands.Click),
                new[] { typeof(string), typeof(object), typeof(object), typeof(string), typeof(int) });
            AssertInputCommandSignature(
                "InputSimulationCommand_Drag",
                nameof(AIBridgeInputCommands.Drag),
                new[] { typeof(object), typeof(string), typeof(int) });
            AssertInputCommandSignature(
                "InputSimulationCommand_LongPress",
                nameof(AIBridgeInputCommands.LongPress),
                new[] { typeof(string), typeof(object), typeof(object), typeof(int), typeof(string), typeof(int) });

            // These calls must remain source-compatible without optional-overload ambiguity.
            Assert.That(AIBridgeInputCommands.Click(null, null, null), Is.Not.Null);
            Assert.That(AIBridgeInputCommands.Click(null, null, null, null, 1), Is.Not.Null);
            Assert.That(AIBridgeInputCommands.Drag(new object[0]), Is.Not.Null);
            Assert.That(AIBridgeInputCommands.Drag(new object[0], null, 1), Is.Not.Null);
            Assert.That(AIBridgeInputCommands.LongPress(null, null, null, 1), Is.Not.Null);
            Assert.That(AIBridgeInputCommands.LongPress(null, null, null, 1, null, 1), Is.Not.Null);
        }

        [UnityTest]
        public System.Collections.IEnumerator InputCommands_RunClickDryRunDoesNotDispatchAndExecutionReportsEvidence()
        {
            yield return new EnterPlayMode();

            var canvas = new UnityEngine.GameObject("AIBridgeInputTestCanvas", typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var target = new UnityEngine.GameObject("AIBridgeInputTestTarget", typeof(UnityEngine.RectTransform));
            target.transform.SetParent(canvas.transform);
            var createdEventSystem = UnityEngine.EventSystems.EventSystem.current == null
                ? new UnityEngine.GameObject("AIBridgeInputTestEventSystem").AddComponent<UnityEngine.EventSystems.EventSystem>().gameObject
                : null;
            var raycaster = canvas.AddComponent<InputTestRaycaster>();
            raycaster.Target = target;
            var clickCount = 0;
            var trigger = target.AddComponent<EventTrigger>();
            trigger.triggers = new List<EventTrigger.Entry>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick, callback = new EventTrigger.TriggerEvent() };
            entry.callback.AddListener(_ => clickCount++);
            trigger.triggers.Add(entry);
            var resolver = new FixedInputTargetResolver(target);
            var path = AIBridgeGameObjectResolver.GetHierarchyPath(target);
            try
            {
                var dryRunOutcome = ExecuteObjectState(AIBridgeInputCommands.RunClick(path, null, null, true, resolver));
                Assert.That(dryRunOutcome.Success, Is.True, dryRunOutcome.ErrorMessage);
                var dryRunResult = dryRunOutcome.Result as Dictionary<string, object>;
                var resolvedTarget = dryRunResult["resolvedTarget"] as Dictionary<string, object>;
                var raycastHits = dryRunResult["raycastHits"] as List<object>;
                var handlers = dryRunResult["handlers"] as Dictionary<string, object>;
                Assert.That(dryRunResult["dryRun"], Is.True);
                Assert.That(resolvedTarget["path"], Is.EqualTo(path));
                Assert.That(resolvedTarget["instanceId"], Is.EqualTo(target.GetInstanceID()));
                Assert.That(raycastHits, Has.Count.EqualTo(1));
                Assert.That((raycastHits[0] as Dictionary<string, object>)["path"], Is.EqualTo(path));
                Assert.That(handlers["pointerClick"], Is.True);
                Assert.That(clickCount, Is.EqualTo(0));
                Assert.That(dryRunResult.ContainsKey("eventEvidence"), Is.False);

                var executionOutcome = ExecuteObjectState(AIBridgeInputCommands.RunClick(path, null, null, false, resolver));
                Assert.That(executionOutcome.Success, Is.True, executionOutcome.ErrorMessage);
                var executionResult = executionOutcome.Result as Dictionary<string, object>;
                var eventEvidence = executionResult["eventEvidence"] as Dictionary<string, object>;
                Assert.That(executionResult["dryRun"], Is.False);
                Assert.That(eventEvidence["pointerClick"], Is.True);
                Assert.That(eventEvidence.ContainsKey("eventUsed"), Is.True);
                Assert.That(clickCount, Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvas);
                if (createdEventSystem != null)
                {
                    UnityEngine.Object.DestroyImmediate(createdEventSystem);
                }
            }

            yield return new ExitPlayMode();
        }

        [Test]
        public void ActionSequence_StopsAtFailedStep()
        {
            var outcome = ExecuteObjectState(AIBridgeActionSequenceCommands.RunExecute(
                new object[]
                {
                    new Dictionary<string, object> { { "type", "startLogCapture" } },
                    new Dictionary<string, object> { { "type", "assert" }, { "condition", "exists" }, { "path", "AIBridgeMissing_" + Guid.NewGuid().ToString("N") } },
                    new Dictionary<string, object> { { "type", "stopLogCapture" } }
                },
                AIBridgeCommandHost.Current,
                null));
            Assert.That(outcome.ErrorCode, Is.EqualTo("sequence_step_failed"));
            var result = outcome.Result as Dictionary<string, object>;
            Assert.That(result["failedStep"], Is.EqualTo(1));
            Assert.That((result["steps"] as List<object>).Count, Is.EqualTo(2));
            AIBridgeLogService.StopAndReset();
        }

        private static Type FindLoadedType(string fullName)
        {
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (var index = 0; index < assemblies.Length; index++)
            {
                var type = assemblies[index].GetType(fullName, false);
                if (type != null)
                {
                    return type;
                }
            }

            return null;
        }


        private sealed class InputTestRaycaster : BaseRaycaster
        {
            public UnityEngine.GameObject Target { get; set; }

            public override UnityEngine.Camera eventCamera
            {
                get { return null; }
            }

            public override void Raycast(PointerEventData eventData, List<RaycastResult> resultAppendList)
            {
                resultAppendList.Add(new RaycastResult
                {
                    gameObject = Target,
                    module = this,
                    distance = 0f,
                    index = resultAppendList.Count
                });
            }
        }

        private sealed class FixedInputTargetResolver : IAIBridgeInputTargetResolver
        {
            private readonly UnityEngine.GameObject _target;

            public FixedInputTargetResolver(UnityEngine.GameObject target)
            {
                _target = target;
            }

            public bool TryResolve(
                AIBridgeInputTarget input,
                out UnityEngine.GameObject gameObject,
                out string errorCode,
                out string errorMessage)
            {
                gameObject = _target;
                errorCode = null;
                errorMessage = null;
                return true;
            }
        }


        private static System.Reflection.MethodInfo GetRegisteredMethod(string commandName)
        {
            Assert.That(CommandRegistry.TryGetCommand(commandName, out var entry), Is.True);
            return entry.Method;
        }

        private static void AssertInputCommandSignature(
            string commandName,
            string methodName,
            Type[] legacyParameterTypes)
        {
            var command = GetRegisteredMethod(commandName);
            var commandParameters = command.GetParameters();
            Assert.That(command.GetCustomAttribute<AIBridgeAttribute>(), Is.Not.Null);
            Assert.That(commandParameters[commandParameters.Length - 1].Name, Is.EqualTo("dryRun"));
            Assert.That(commandParameters[commandParameters.Length - 1].HasDefaultValue, Is.True);
            for (var index = 0; index < legacyParameterTypes.Length; index++)
            {
                Assert.That(commandParameters[index].ParameterType, Is.EqualTo(legacyParameterTypes[index]));
            }

            var legacy = typeof(AIBridgeInputCommands).GetMethod(
                methodName,
                BindingFlags.Public | BindingFlags.Static,
                null,
                legacyParameterTypes,
                null);
            Assert.That(legacy, Is.Not.Null);
            Assert.That(legacy.GetCustomAttribute<AIBridgeAttribute>(), Is.Null);
            Assert.That(legacy.GetParameters(), Has.None.Property("HasDefaultValue").EqualTo(true));
        }

        private static Dictionary<string, object> FirstQueryItem(AIBridgeCommandOutcome outcome)
        {
            Assert.That(outcome.Success, Is.True, outcome.ErrorMessage);
            var result = outcome.Result as Dictionary<string, object>;
            var items = result["items"] as List<object>;
            Assert.That(items, Is.Not.Null.And.Not.Empty);
            return items[0] as Dictionary<string, object>;
        }

        private static void AssertSequenceFailure(
            AIBridgeCommandOutcome outcome,
            string errorCode,
            int failedStep,
            string failedType)
        {
            Assert.That(outcome.Success, Is.False);
            Assert.That(outcome.ErrorCode, Is.EqualTo(errorCode));
            var result = outcome.Result as Dictionary<string, object>;
            Assert.That(result, Is.Not.Null);
            Assert.That(result["completed"], Is.False);
            Assert.That(result["failedStep"], Is.EqualTo(failedStep));
            Assert.That(result["failedType"], Is.EqualTo(failedType));
            var steps = result["steps"] as List<object>;
            Assert.That(steps, Is.Not.Null.And.Not.Empty);
            var failed = steps[steps.Count - 1] as Dictionary<string, object>;
            Assert.That(failed["errorCode"], Is.EqualTo(errorCode));
            Assert.That(failed.ContainsKey("errorMessage"), Is.True);
            Assert.That(failed.ContainsKey("result"), Is.True);
        }


        private static void AssertObjectStateMissingSuccess(AIBridgeCommandOutcome outcome)
        {
            Assert.That(outcome.Success, Is.True, outcome.ErrorMessage);
            var snapshot = outcome.Result as Dictionary<string, object>;
            Assert.That(snapshot["condition"], Is.EqualTo("missing"));
            Assert.That(snapshot["exists"], Is.False);
            Assert.That(snapshot.ContainsKey("activeInHierarchy"), Is.False);
        }


        private static AIBridgeCommandOutcome ExecuteObjectState(
            System.Collections.IEnumerator routine)
        {
            var stack = new Stack<System.Collections.IEnumerator>();
            stack.Push(routine);
            AIBridgeCommandOutcome outcome = null;
            while (stack.Count > 0)
            {
                var current = stack.Peek();
                if (!current.MoveNext())
                {
                    stack.Pop();
                    continue;
                }

                var customYield = current.Current as UnityEngine.CustomYieldInstruction;
                if (customYield != null)
                {
                    while (customYield.keepWaiting)
                    {
                        System.Threading.Thread.Sleep(1);
                    }
                    continue;
                }

                var nested = current.Current as System.Collections.IEnumerator;
                if (nested != null)
                {
                    stack.Push(nested);
                    continue;
                }

                var currentOutcome = current.Current as AIBridgeCommandOutcome;
                if (currentOutcome != null)
                {
                    outcome = currentOutcome;
                }
            }

            Assert.That(outcome, Is.Not.Null);
            return outcome;
        }

        private static void AssertObjectStateSuccess(
            AIBridgeCommandOutcome outcome,
            string condition,
            bool activeInHierarchy)
        {
            Assert.That(outcome.Success, Is.True, outcome.ErrorMessage);
            var snapshot = outcome.Result as Dictionary<string, object>;
            Assert.That(snapshot, Is.Not.Null);
            Assert.That(snapshot["condition"], Is.EqualTo(condition));
            Assert.That(snapshot["exists"], Is.True);
            Assert.That(snapshot["activeInHierarchy"], Is.EqualTo(activeInHierarchy));
            Assert.That((int)snapshot["pollCount"], Is.EqualTo(1));
        }


        [Test]
        public void HybridClrInstaller_AddsGitDependencyAndPreservesManifest()
        {
            var directory = Path.Combine(Path.GetTempPath(), "AIBridgeSelfTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var manifestPath = Path.Combine(directory, "manifest.json");
            File.WriteAllText(
                manifestPath,
                "{\"dependencies\":{\"com.unity.test-framework\":\"1.1.33\"},\"testables\":[\"example\"]}");

            try
            {
                var utilityType = typeof(AIBridgeSettingsWindow).Assembly.GetType(
                    "AIBridge.Editor.AIBridgeHybridClrUtility",
                    true);
                var installMethod = utilityType.GetMethod(
                    "TryInstallToManifest",
                    BindingFlags.NonPublic | BindingFlags.Static);
                var args = new object[] { manifestPath, false, null };

                var success = (bool)installMethod.Invoke(null, args);
                var manifest = File.ReadAllText(manifestPath);

                Assert.That(success, Is.True, args[2] as string);
                Assert.That((bool)args[1], Is.True);
                Assert.That(manifest, Does.Contain("\"com.unity.test-framework\": \"1.1.33\""));
                Assert.That(
                    manifest,
                    Does.Contain(
                        "\"com.code-philosophy.hybridclr\": \"https://github.com/focus-creative-games/hybridclr_unity.git\""));
                Assert.That(manifest, Does.Contain("\"testables\""));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }
    }
}
