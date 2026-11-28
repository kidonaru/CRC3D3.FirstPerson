using COM3D2.MotionTimelineEditor;
using CrcMove;
using CrcMove.Controller;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace CRC3D3.FirstPerson
{
    internal sealed class WindowManager : WindowManagerBase
    {
        private readonly WindowSettings _settings;
        private readonly WindowPressTracker _pressTracker = new WindowPressTracker();
        private CameraMain _inputDisabledCamera;
        private EventSystem _disabledEventSystem;
        private bool _isCameraPressInProgress;
        private bool _isCameraDragFromOutside;
        private CameraMain _cursorUnlockedCamera;
        private bool _clickToRotateBeforeUnlock;

        internal MainWindow MainWindow { get; }

        public WindowManager(WindowSettings settings, MainWindow mainWindow)
        {
            _settings = settings;
            MainWindow = mainWindow;
        }

        public override void Init()
        {
            base.Init();
            GUIScale.scale = UIScaleClient.Resolve(_settings.UIScale.Value);
            AddWindow(MainWindow);
            AddWindow(ColorPickerWindow.instance);
            AddWindow(ComboBoxPopupWindow.instance);
            AddWindow(DialogPopupWindow.instance);
        }

        public override void Update()
        {
            GUIScale.scale = UIScaleClient.Resolve(_settings.UIScale.Value);
            base.Update();
        }

        internal bool IsMouseOverAnyWindow()
        {
            foreach (var window in windows)
                if (window.isShowWnd && MTEUtils.IsMouseOverWindowRect(window.windowRect))
                    return true;
            return false;
        }

        internal bool ShouldBlockMouse(bool isWindowShown)
        {
            var overWindow = IsMouseOverAnyWindow();
            var held = Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetMouseButton(2);
            return InputBlockRule.ShouldBlockMouse(isWindowShown, overWindow,
                _pressTracker.Update(Time.frameCount, held, overWindow));
        }

        protected override void OnAfterUpdate()
        {
            var overWindow = IsMouseOverAnyWindow();
            UpdateCameraDragFromOutside(overWindow);
            UpdateCameraControl(overWindow && !_isCameraDragFromOutside);
            UpdateUIInput(overWindow);
            UpdateFieldCursor(MainWindow.isShowWnd);
        }

        protected override void OnBeforeCloseWindows()
        {
            RestoreInputBlock();
            UpdateFieldCursor(false);
        }

        public override void OnChangedSceneLevel(Scene scene, LoadSceneMode sceneMode)
        {
            RestoreInputBlock();
            base.OnChangedSceneLevel(scene, sceneMode);
        }

        private void UpdateFieldCursor(bool isWindowShown)
        {
            var isUnlockedByPlugin = _cursorUnlockedCamera != null;
            var action = FieldCursorRule.Decide(isWindowShown, Cursor.lockState == CursorLockMode.Locked,
                IsFieldMoveMode(), isUnlockedByPlugin);
            if (action == FieldCursorRule.Action.Unlock)
            {
                var mainCamera = GameMain.MainCamera;
                if (mainCamera == null)
                    return;
                // 毎回元の値を覚える形は採らない。ゲームが再ロックすると自分が書いた true を覚えてしまう
                if (mainCamera != _cursorUnlockedCamera)
                {
                    if (isUnlockedByPlugin)
                        _cursorUnlockedCamera.clickToRotate = _clickToRotateBeforeUnlock;
                    _clickToRotateBeforeUnlock = mainCamera.clickToRotate;
                }
                Cursor.lockState = CursorLockMode.None;
                mainCamera.clickToRotate = true;
                _cursorUnlockedCamera = mainCamera;
                return;
            }
            if (isWindowShown)
                return;
            if (action == FieldCursorRule.Action.Relock)
                Cursor.lockState = CursorLockMode.Locked;
            if (isUnlockedByPlugin)
                _cursorUnlockedCamera.clickToRotate = _clickToRotateBeforeUnlock;
            _cursorUnlockedCamera = null;
        }

        private static bool IsFieldMoveMode()
        {
            var controller = PlayerMoveController.Instance;
            return controller != null && controller.playerInput != null
                && controller.playerInput.currentMode == PlayerInput.Mode.Move;
        }

        private void UpdateCameraDragFromOutside(bool overWindow)
        {
            if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1) && !Input.GetMouseButton(2))
            {
                _isCameraPressInProgress = false;
                _isCameraDragFromOutside = false;
                return;
            }
            if (_isCameraPressInProgress)
                return;
            _isCameraPressInProgress = true;
            _isCameraDragFromOutside = !overWindow;
        }

        private void UpdateCameraControl(bool shouldBlock)
        {
            if (!shouldBlock)
            {
                RestoreCameraControl();
                return;
            }
            var camera = GameMain.MainCamera;
            if (camera == _inputDisabledCamera)
            {
                if (camera != null)
                    camera.inputEnabled = false;
                return;
            }
            RestoreCameraControl();
            // 無効なカメラまで覚える形は採らない。ゲームが止めたものを閉じるときに有効へ戻してしまう
            if (camera != null && camera.inputEnabled)
            {
                camera.inputEnabled = false;
                _inputDisabledCamera = camera;
            }
        }

        private void RestoreCameraControl()
        {
            if (_inputDisabledCamera != null)
                _inputDisabledCamera.inputEnabled = true;
            _inputDisabledCamera = null;
        }

        private void UpdateUIInput(bool shouldBlock)
        {
            if (!shouldBlock)
            {
                RestoreUIInput();
                return;
            }
            if (_disabledEventSystem != null)
                return;
            var eventSystem = EventSystem.current;
            if (eventSystem != null && eventSystem.enabled)
            {
                eventSystem.enabled = false;
                _disabledEventSystem = eventSystem;
            }
        }

        private void RestoreUIInput()
        {
            if (_disabledEventSystem != null)
                _disabledEventSystem.enabled = true;
            _disabledEventSystem = null;
        }

        private void RestoreInputBlock()
        {
            RestoreCameraControl();
            RestoreUIInput();
            _isCameraPressInProgress = false;
            _isCameraDragFromOutside = false;
        }
    }
}
