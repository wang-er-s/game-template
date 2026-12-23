using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.TestTools;

namespace ET.Tests.PlayMode
{
    [Category("Integration")]
    public sealed class UIDragHelperPlayModeTests
    {
        private const string DragContractHint =
            "\nWhy: UIDragHelper 必须在 ScreenSpaceCamera（多分辨率）与 ScreenSpaceOverlay 下保持跟手、命中一致且非中心按下不跳动。"
            + "\nFix: 检查 Unity/Assets/Scripts/Game/Framework/UI/UIDragHelper.cs 的相机解析与 ScreenPointToLocalPointInRectangle / RectangleContainsScreenPoint 调用。";

        private GameRuntimeTestHost host;
        private readonly List<Object> createdObjects = new List<Object>();
        private readonly List<RenderTexture> createdRenderTextures = new List<RenderTexture>();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            for (int i = this.createdObjects.Count - 1; i >= 0; i--)
            {
                Object obj = this.createdObjects[i];
                if (obj != null)
                {
                    Object.DestroyImmediate(obj);
                }
            }

            this.createdObjects.Clear();

            for (int i = this.createdRenderTextures.Count - 1; i >= 0; i--)
            {
                RenderTexture rt = this.createdRenderTextures[i];
                if (rt != null)
                {
                    rt.Release();
                    Object.DestroyImmediate(rt);
                }
            }

            this.createdRenderTextures.Clear();

            if (this.host != null)
            {
                GameRuntimeTestHost currentHost = this.host;
                this.host = null;
                yield return currentHost.DisposeAndCleanAsync();
            }
        }

        [UnityTest]
        public IEnumerator UIDragHelper_ScreenSpaceCamera_1080x1920_TracksWithoutJumpAndHitTests()
        {
            yield return this.RunScreenSpaceCameraDragScenario(1080, 1920);
        }

        [UnityTest]
        public IEnumerator UIDragHelper_ScreenSpaceCamera_1344x2992_TracksWithoutJumpAndHitTests()
        {
            yield return this.RunScreenSpaceCameraDragScenario(1344, 2992);
        }

        [UnityTest]
        public IEnumerator UIDragHelper_ScreenSpaceOverlay_TracksWithoutJumpAndHitTests()
        {
            this.host = new GameRuntimeTestHost();
            yield return this.host.BootToGameReady();

            GameObject canvasGo = new GameObject(
                "TestDragCanvas_Overlay",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            this.createdObjects.Add(canvasGo);

            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;

            ConfigureCanvasScaler(canvasGo.GetComponent<CanvasScaler>());
            Canvas.ForceUpdateCanvases();
            yield return this.host.WaitFrames(1);

            RectTransform canvasRect = canvasGo.GetComponent<RectTransform>();
            Assert.That(Screen.width, Is.GreaterThan(0), "Overlay viewport Screen.width must be positive." + DragContractHint);
            Assert.That(Screen.height, Is.GreaterThan(0), "Overlay viewport Screen.height must be positive." + DragContractHint);
            Assert.That(canvasRect.rect.width, Is.GreaterThan(0f), "Overlay canvas rect width must be positive." + DragContractHint);
            Assert.That(canvasRect.rect.height, Is.GreaterThan(0f), "Overlay canvas rect height must be positive." + DragContractHint);

            yield return this.VerifyDragScenario(canvasRect, eventCamera: null, $"Overlay({Screen.width}x{Screen.height})");
        }

        private IEnumerator RunScreenSpaceCameraDragScenario(int width, int height)
        {
            this.host = new GameRuntimeTestHost();
            yield return this.host.BootToGameReady();

            RenderTexture rt = new RenderTexture(width, height, 16);
            rt.Create();
            this.createdRenderTextures.Add(rt);

            GameObject camGo = new GameObject($"TestDragCamera_{width}x{height}", typeof(Camera));
            this.createdObjects.Add(camGo);
            camGo.transform.position = new Vector3(0f, 0f, -100f);

            Camera uiCamera = camGo.GetComponent<Camera>();
            uiCamera.orthographic = true;
            uiCamera.orthographicSize = 5f;
            uiCamera.clearFlags = CameraClearFlags.SolidColor;
            uiCamera.cullingMask = ~0;
            uiCamera.depth = 100f;
            uiCamera.targetTexture = rt;

            GameObject canvasGo = new GameObject(
                $"TestDragCanvas_{width}x{height}",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            this.createdObjects.Add(canvasGo);

            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = uiCamera;
            canvas.planeDistance = 100f;
            canvas.sortingOrder = 5000;

            ConfigureCanvasScaler(canvasGo.GetComponent<CanvasScaler>());
            Canvas.ForceUpdateCanvases();
            yield return this.host.WaitFrames(1);

            Assert.That(uiCamera.pixelWidth, Is.EqualTo(width), "UI camera pixelWidth should match RenderTexture width." + DragContractHint);
            Assert.That(uiCamera.pixelHeight, Is.EqualTo(height), "UI camera pixelHeight should match RenderTexture height." + DragContractHint);

            RectTransform canvasRect = canvasGo.GetComponent<RectTransform>();
            yield return this.VerifyDragScenario(canvasRect, uiCamera, $"ScreenSpaceCamera({width}x{height})");
        }

        private IEnumerator VerifyDragScenario(RectTransform canvasRect, Camera eventCamera, string scenarioLabel)
        {
            GameObject containerGo = new GameObject("Container", typeof(RectTransform));
            containerGo.transform.SetParent(canvasRect, false);
            RectTransform containerRect = containerGo.GetComponent<RectTransform>();
            containerRect.anchorMin = Vector2.zero;
            containerRect.anchorMax = Vector2.one;
            containerRect.offsetMin = Vector2.zero;
            containerRect.offsetMax = Vector2.zero;

            GameObject targetGo = new GameObject("DropTarget", typeof(RectTransform), typeof(Image));
            targetGo.transform.SetParent(containerRect, false);
            RectTransform targetRect = targetGo.GetComponent<RectTransform>();
            targetRect.sizeDelta = new Vector2(260f, 260f);
            targetRect.anchoredPosition = new Vector2(220f, 0f);
            targetGo.GetComponent<Image>().raycastTarget = false;

            GameObject draggableGo = new GameObject("Draggable", typeof(RectTransform), typeof(Image), typeof(UIPointerRelay));
            draggableGo.transform.SetParent(containerRect, false);
            RectTransform draggableRect = draggableGo.GetComponent<RectTransform>();
            draggableRect.sizeDelta = new Vector2(200f, 200f);
            Vector2 initialPos = new Vector2(-220f, 0f);
            draggableRect.anchoredPosition = initialPos;
            draggableGo.GetComponent<Image>().raycastTarget = true;

            Canvas.ForceUpdateCanvases();
            yield return this.host.WaitFrames(1);

            UIPointerRelay relay = draggableGo.GetComponent<UIPointerRelay>();
            Vector2 pressOffset = Vector2.zero;
            int pointerDownCount = 0;
            int dragStepCount = 0;
            bool firstDragRecorded = false;
            Vector2 firstDragAnchoredPos = Vector2.zero;
            bool lastContainsOnEnd = false;

            relay.PointerDown += eventData =>
            {
                if (UIDragHelper.GetLocalPoint(containerRect, eventData, out Vector2 localPoint))
                {
                    pressOffset = draggableRect.anchoredPosition - localPoint;
                    pointerDownCount++;
                }
            };

            relay.Drag += eventData =>
            {
                if (UIDragHelper.GetLocalPoint(containerRect, eventData, out Vector2 localPoint))
                {
                    draggableRect.anchoredPosition = localPoint + pressOffset;
                    dragStepCount++;
                    if (!firstDragRecorded)
                    {
                        firstDragRecorded = true;
                        firstDragAnchoredPos = draggableRect.anchoredPosition;
                    }
                }
            };

            relay.EndDrag += eventData =>
            {
                lastContainsOnEnd = UIDragHelper.Contains(targetRect, eventData);
            };

            // 1. Off-center press with zero movement must not jump the object toward pointer.
            Vector2 offCenterLocalOffset = new Vector2(55f, 45f);
            Vector2 offCenterStartScreen = WorldPointToScreen(
                eventCamera,
                draggableRect.TransformPoint(new Vector3(offCenterLocalOffset.x, offCenterLocalOffset.y, 0f)));

            bool noJumpDragDispatched = UIInputTestHelper.Drag(draggableGo, offCenterStartScreen, offCenterStartScreen, steps: 1);
            Assert.That(noJumpDragDispatched, Is.True, $"[{scenarioLabel}] Expected off-center drag start to hit draggable." + DragContractHint);
            Assert.That(pointerDownCount, Is.EqualTo(1), $"[{scenarioLabel}] PointerDown should fire once." + DragContractHint);
            Assert.That(firstDragRecorded, Is.True, $"[{scenarioLabel}] Drag callback should fire." + DragContractHint);
            Assert.That(
                Vector2.Distance(firstDragAnchoredPos, initialPos),
                Is.LessThan(1.5f),
                $"[{scenarioLabel}] Off-center press must not jump draggable (initial={initialPos}, after={firstDragAnchoredPos})." + DragContractHint);

            // 2. Drag from off-center point into DropTarget -> follows pointer with offset preserved and Contains == true.
            Vector2 targetCenterScreen = WorldPointToScreen(eventCamera, targetRect.TransformPoint(Vector3.zero));
            bool dragInDispatched = UIInputTestHelper.Drag(draggableGo, offCenterStartScreen, targetCenterScreen, steps: 4);
            Assert.That(dragInDispatched, Is.True, $"[{scenarioLabel}] Drag into target should dispatch." + DragContractHint);
            Assert.That(lastContainsOnEnd, Is.True, $"[{scenarioLabel}] UIDragHelper.Contains should return true inside DropTarget." + DragContractHint);

            Vector2 expectedPosAfterDragIn = targetRect.anchoredPosition - offCenterLocalOffset;
            Assert.That(
                Vector2.Distance(draggableRect.anchoredPosition, expectedPosAfterDragIn),
                Is.LessThan(2.0f),
                $"[{scenarioLabel}] Draggable should follow pointer preserving off-center offset (expected={expectedPosAfterDragIn}, actual={draggableRect.anchoredPosition})." + DragContractHint);

            // 3. Drag from new off-center point out of DropTarget -> follows pointer and Contains == false.
            Canvas.ForceUpdateCanvases();
            Vector2 secondStartScreen = WorldPointToScreen(
                eventCamera,
                draggableRect.TransformPoint(new Vector3(-35f, -30f, 0f)));
            Vector2 outsideLocalPos = new Vector2(-240f, -320f);
            Vector2 outsideScreen = WorldPointToScreen(
                eventCamera,
                containerRect.TransformPoint(new Vector3(outsideLocalPos.x, outsideLocalPos.y, 0f)));

            bool dragOutDispatched = UIInputTestHelper.Drag(draggableGo, secondStartScreen, outsideScreen, steps: 4);
            Assert.That(dragOutDispatched, Is.True, $"[{scenarioLabel}] Drag out of target should dispatch." + DragContractHint);
            Assert.That(lastContainsOnEnd, Is.False, $"[{scenarioLabel}] UIDragHelper.Contains should return false outside DropTarget." + DragContractHint);

            Vector2 expectedPosAfterDragOut = outsideLocalPos - new Vector2(-35f, -30f);
            Assert.That(
                Vector2.Distance(draggableRect.anchoredPosition, expectedPosAfterDragOut),
                Is.LessThan(2.0f),
                $"[{scenarioLabel}] Draggable should follow pointer outside target (expected={expectedPosAfterDragOut}, actual={draggableRect.anchoredPosition})." + DragContractHint);
            Assert.That(dragStepCount, Is.EqualTo(9), $"[{scenarioLabel}] Expected 1 + 4 + 4 drag steps." + DragContractHint);
        }

        private static void ConfigureCanvasScaler(CanvasScaler scaler)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
        }

        private static Vector2 WorldPointToScreen(Camera eventCamera, Vector3 worldPoint)
        {
            return RectTransformUtility.WorldToScreenPoint(eventCamera, worldPoint);
        }
    }
}
