using System;
using CRC;
using CRC.UI;
using CrcMove;
using CrcMove.Controller;
using Scourt.Utility;
using UnityEngine;
using FieldFpsCamera = CrcMove.FPSCamera;

namespace CRC3D3.FirstPerson
{
    /// <summary>フィールドで、ゲームの CrcMove.FPSCamera を開いたり閉じたりして主人公の目線にする。</summary>
    internal sealed class FieldFirstPerson
    {
        private readonly Settings _settings;
        private FieldFpsCamera _camera;
        private Maid _maid;
        private bool _savedIsControl;
        private bool _savedClickRotate;
        private LookAngles _zoom;
        private float _baseFov;
        private float _appliedFov;
        private bool _fovApplied;
        private GameUIAdapter _uiOwner;
        private UIBase[] _gameUis;

        public FieldFirstPerson(Settings settings)
        {
            _settings = settings;
        }

        /// <summary>プラグインが開いた一人称が、今も開いたときの主人公のまま動いているか。</summary>
        public bool OwnsFps => _camera != null && FieldFpsCamera.Instance == _camera && _camera.m_Maid == _maid;

        /// <summary>開始時に控えた、終了時に戻すカメラモード（TPS 系）。OwnsFps の間だけ意味を持つ。</summary>
        public PlayerMoveController.CameraMode BackupCameraMode { get; private set; }

        public void Tick()
        {
            try
            {
                SyncCore();
                if (OwnsFps)
                    UpdateZoom(PlayerMoveController.Instance);
            }
            catch (Exception exception)
            {
                HandleException(exception);
            }
        }

        /// <summary>
        /// 一人称を開く・閉じる・開き直すの判定だけを今すぐ行う。ホイールのズームは進めない。
        /// ゲームがフレームの途中でカメラを作り直した直後に呼ぶと、その描画から一人称に戻せる。
        /// </summary>
        public void Sync()
        {
            try
            {
                SyncCore();
            }
            catch (Exception exception)
            {
                HandleException(exception);
            }
        }

        private void SyncCore()
        {
            if (_camera != null && !OwnsFps)
                Release();

            var controller = PlayerMoveController.Instance;
            var player = controller != null ? controller.maid : null;
            var mainCamera = GameMain.MainCamera;
            if (OwnsFps && FieldRule.ShouldStopOwned(
                    active: IsActive(controller, player),
                    samePlayer: player == _maid,
                    isFpsMode: controller != null &&
                               controller.GetCurrentCameraMode() == PlayerMoveController.CameraMode.FPS,
                    orbitStopped: mainCamera != null && mainCamera.cameraType == CameraMain.CameraType.Free))
                Stop();

            // 閉じた次のフレームまで開き直しを待つ案は採らない。その間の描画に、ゲームが作り直した TPS カメラや原点を向いたカメラが映る
            if (!OwnsFps && IsActive(controller, player))
                TryStart(controller);
        }

        private bool IsActive(PlayerMoveController controller, Maid player)
        {
            var owns = OwnsFps;
            return FieldRule.ShouldBeActive(
                fieldEnabled: _settings.FieldEnabled.Value,
                hasPlayer: player != null,
                advRunning: IsAdvRunning(),
                loading: IsLoading(),
                photoMode: TargetFinder.IsPhotoModeActive(),
                otherFpsActive: IsOtherFpsActive(owns),
                gameUiOpen: IsGameUiOpen(),
                ownsFps: owns,
                isFieldCameraMode: controller != null && controller.IsFieldCameraMode);
        }

        /// <summary>プラグインが開いた一人称なら終了してゲームのカメラに戻す。開いていなければ何もしない。</summary>
        public void Stop()
        {
            if (_camera == null)
                return;
            try
            {
                if (!OwnsFps)
                    return;
                var controller = PlayerMoveController.Instance;
                if (controller != null && controller.maid == _maid)
                {
                    var current = controller.GetCurrentCameraMode();
                    // 控えたモードへ戻す案は採らない。一人称の最中に外からモードを変えられたとき、その選択を EndFPSMode が上書きする
                    if (current != PlayerMoveController.CameraMode.FPS)
                        FieldFpsCamera.m_BackupCameraMode = current;
                }
                var cursor = Cursor.lockState;
                try
                {
                    FieldFpsCamera.EndFPSMode();
                }
                finally
                {
                    Cursor.lockState = cursor;
                }
                Plugin.Log.LogInfo("フィールドの一人称を解除しました");
            }
            finally
            {
                Release();
            }
        }

        /// <summary>保持している視野角のずらし量を 0 にする。カメラへの反映は次の Tick で行う。</summary>
        public void ResetZoom()
        {
            _zoom.Reset();
        }

        /// <summary>一人称を解除する。解除時の例外はログに記録し、呼び出し元には伝播しない。</summary>
        public void Shutdown()
        {
            try
            {
                Stop();
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError($"フィールドの一人称を解除できませんでした: {exception}");
            }
        }

        private void TryStart(PlayerMoveController controller)
        {
            var maid = controller.maid;
            var body = maid.body0;
            if (body == null || body.trsEyeL == null || body.trsHead == null)
                return;

            _savedIsControl = FieldFpsCamera.isControl;
            _savedClickRotate = FieldFpsCamera.clickRotate;
            var cursor = Cursor.lockState;
            try
            {
                FieldFpsCamera.clickRotate = false;
                _camera = FieldFpsCamera.StartFPSMode(maid, cursorLock: false);
                _maid = maid;
            }
            catch
            {
                try
                {
                    if (FieldFpsCamera.Instance != null)
                        FieldFpsCamera.EndFPSMode();
                }
                finally
                {
                    Release();
                    Cursor.lockState = cursor;
                }
                throw;
            }
            Cursor.lockState = cursor;
            _baseFov = GameMain.MainCamera.camera.fieldOfView;
            _appliedFov = _baseFov;

            var backup = FieldFpsCamera.m_BackupCameraMode;
            if (!IsTpsMode(backup))
            {
                backup = controller.NormalizeFieldCameraMode(controller.ConfiguredCameraMode);
                FieldFpsCamera.m_BackupCameraMode = backup;
            }
            BackupCameraMode = backup;
            Plugin.Log.LogInfo("フィールドを主人公の目線にしました");
        }

        private void UpdateZoom(PlayerMoveController controller)
        {
            var mainCamera = GameMain.MainCamera;
            var camera = mainCamera.camera;
            _baseFov = FieldRule.ResolveBaseFov(camera.fieldOfView, _appliedFov, _baseFov);
            if (controller.inputEnabled && !mainCamera.manualInputBlocked && !Plugin.ShouldBlockMouse())
            {
                var wheel = InputUtility.NInput.GetAxis("Mouse ScrollWheel");
                if (wheel != 0f)
                    _zoom.AddZoom(wheel, _settings.ZoomSpeed.Value, _baseFov);
            }
            _appliedFov = LookAngles.ComposeFov(_baseFov, _zoom);
            camera.fieldOfView = _appliedFov;
            _fovApplied = true;
        }

        private void Release()
        {
            if (_fovApplied)
            {
                _fovApplied = false;
                // Stop だけで戻す案は採らない。外から一人称を解かれた経路で拡大したまま残り、次の開始でずらし量が二重にかかる
                var mainCamera = GameMain.MainCamera;
                if (mainCamera != null && mainCamera.camera != null)
                    mainCamera.camera.fieldOfView =
                        FieldRule.ResolveBaseFov(mainCamera.camera.fieldOfView, _appliedFov, _baseFov);
            }
            _camera = null;
            _maid = null;
            FieldFpsCamera.isControl = _savedIsControl;
            FieldFpsCamera.clickRotate = _savedClickRotate;
        }

        private void HandleException(Exception exception)
        {
            try
            {
                Stop();
            }
            catch (Exception restoreException)
            {
                Plugin.Log.LogError($"フィールドの一人称を解除できませんでした: {restoreException}");
            }
            finally
            {
                _settings.FieldEnabled.Value = false;
                Plugin.Log.LogError($"フィールドの一人称でエラーが発生したため無効にしました: {exception}");
            }
        }

        private static bool IsTpsMode(PlayerMoveController.CameraMode mode)
        {
            return mode == PlayerMoveController.CameraMode.TPS_Head ||
                   mode == PlayerMoveController.CameraMode.TPS_Shoulder ||
                   mode == PlayerMoveController.CameraMode.TPS_HoldingHand;
        }

        private static bool IsAdvRunning()
        {
            return GameMain.GameManager != null && GameMain.GameManager.isADVMode;
        }

        private static bool IsLoading()
        {
            return CRC.Save.GameSaveManager.IsLoading || MoveManager.Instance == null || MoveManager.Instance.IsLoading;
        }

        private bool IsGameUiOpen()
        {
            var gameManager = GameMain.GameManager;
            var gameUI = gameManager != null ? gameManager.gameUI : null;
            if (gameUI == null)
                return false;
            // 毎フレーム FindObjectsOfType で探す案は採らない。シーン全体を走査するので、Tick ごとに呼ぶには重い
            if (gameUI != _uiOwner)
            {
                _uiOwner = gameUI;
                _gameUis = gameUI.GetComponentsInChildren<UIBase>(includeInactive: true);
            }
            foreach (var ui in _gameUis)
            {
                if (ui != null && !IsHud(ui) && (ui.IsOpen || ui.InOperation))
                    return true;
            }
            return false;
        }

        private static bool IsHud(UIBase ui)
        {
            // すべての UIBase を止める理由にする案は採らない。時計は歩行中も常に開いていて、案内とイベント地点の詳細も歩行中に出るため、ふだんの移動まで一人称が解ける
            return ui is ClockWindowManager || ui is NavigationWindowManager || ui is EventPointDetailsUIManager;
        }

        private static bool IsOtherFpsActive(bool ownsFps)
        {
            return global::FPSCamera.Instance != null || (FieldFpsCamera.Instance != null && !ownsFps);
        }
    }
}
