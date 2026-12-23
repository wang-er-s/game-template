using DG.Tweening;
using UnityEngine;

namespace ET
{
    public class CameraMgrComponent : Singleton<CameraMgrComponent>, ISingletonAwake
    {
        public Camera CurCamera { get; private set; }
        private Camera2DFitScreen camera2DFitScreen;
        public float ScreenWidth => camera2DFitScreen.CameraViewWidth;
        public float ScreenHeight => camera2DFitScreen.CameraViewHeight;
        public float CameraSize => camera2DFitScreen.CameraSize;
        [StaticField]
        private static readonly Vector3 defaultCameraPos = new Vector3(0, 0, -10);
        public static Vector3 DefaultCameraPos => defaultCameraPos;
        private float screenRate;

        public void Awake()
        {
            CurCamera = Camera.main;
            camera2DFitScreen = CurCamera.GetComponent<Camera2DFitScreen>();
            UpdateCameraOrthographicSize();
        }

        public void UpdateCameraOrthographicSize()
        {
            CurCamera.orthographicSize = this.CameraSize;
        }

        public void MoveCameraToDefaultPosAndSize(bool tween = true, float tweenTime = 0.3f)
        {
            if (tween)
            {
                CurCamera.transform.DOMove(DefaultCameraPos, tweenTime);
                CurCamera.DOOrthoSize(this.CameraSize, tweenTime);
            }
            else
            {
                CurCamera.transform.position = DefaultCameraPos;
                CurCamera.orthographicSize = this.CameraSize;
            }
        }
    }
}