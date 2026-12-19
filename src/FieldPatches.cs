using System;
using CRC;
using CRC.Save;
using CrcMove;
using CrcMove.Controller;
using HarmonyLib;
using Scourt.Utility;
using UnityEngine;
using FieldFpsCamera = CrcMove.FPSCamera;

namespace CRC3D3.FirstPerson
{
    /// <summary>ゲームの CrcMove.FPSCamera が目の高さを足元の高さに重ねて足す不具合を、すべての使い方で直す。</summary>
    [HarmonyPatch(typeof(FieldFpsCamera), nameof(FieldFpsCamera.Init))]
    internal static class FpsCameraInitPatch
    {
        private static void Prefix(FieldFpsCamera __instance)
        {
            var maid = __instance.m_Maid;
            if (maid == null || maid.body0 == null || maid.body0.trsEyeL == null)
                return;
            __instance.m_MaidEyePosY = maid.body0.trsEyeL.position.y - maid.transform.position.y;
        }
    }

    /// <summary>主人公の頭が破棄された後に CrcMove.FPSCamera を閉じても、頭の表示の切り替えで止まらないようにする（すべての使い方に適用）。</summary>
    [HarmonyPatch(typeof(FieldFpsCamera), nameof(FieldFpsCamera.ChangeHeadVisible))]
    internal static class FpsCameraHeadVisiblePatch
    {
        private static bool Prefix(FieldFpsCamera __instance)
        {
            var maid = __instance.m_Maid;
            // 頭が無くてもゲームの処理に任せる案は採らない。EndFPSMode が例外で途中終了し、一人称カメラが残って毎フレーム例外を出す
            return maid != null && maid.body0 != null && maid.body0.trsHead != null;
        }
    }

    /// <summary>CrcMove.FPSCamera の毎フレームの処理に、見回しの操作・上下の制限・isFollowY の高さの補正を足す。</summary>
    [HarmonyPatch(typeof(FieldFpsCamera), "Update")]
    internal static class FpsCameraUpdatePatch
    {
        /// <summary>FPSCamera.Update が回転を足した後、慣性に掛ける減衰率（ゲームの k_DampeningX / Y）。</summary>
        private const float Dampening = 0.8f;

        private static FieldFpsCamera s_DragCamera;
        private static bool s_Dragging;

        internal struct State
        {
            public bool Owned;
            public bool? SavedInputBlocked;
            public float Pitch;
            public float Yaw;
        }

        private static void Prefix(FieldFpsCamera __instance, out State __state)
        {
            __state = default;
            if (!IsOwnedByPlugin(__instance))
                return;
            // 状態を 1 つの bool だけで持つ案は採らない。ドラッグ中に一人称が解けると、次に開いたカメラへ押下中の扱いが持ち越される
            if (s_DragCamera != __instance)
            {
                s_DragCamera = __instance;
                s_Dragging = false;
            }
            var angles = __instance.transform.eulerAngles;
            var state = new State
            {
                Owned = true,
                Pitch = FieldRule.ToSignedAngle(angles.x),
                Yaw = angles.y
            };
            __state = state;

            var mainCamera = GameMain.MainCamera;
            var orbit = mainCamera.orbitCamera;
            var controller = PlayerMoveController.Instance;
            var blocked = mainCamera.manualInputBlocked;
            var cursorLocked = Cursor.lockState == CursorLockMode.Locked;
            var canLook = FieldRule.CanLook(
                inputEnabled: controller != null && controller.inputEnabled,
                manualInputBlocked: blocked,
                cursorLocked: cursorLocked,
                clickToRotate: orbit.clickToRotate,
                leftClickToRotate: orbit.leftClickToRotate,
                rightClickToRotate: orbit.rightClickToRotate,
                leftHeld: InputUtility.GetMouseButton(InputUtility.MouseButtonType.Left),
                rightHeld: InputUtility.GetMouseButton(InputUtility.MouseButtonType.Right));
            var mouse = Input.mousePosition;
            var inScreen = mouse.x >= 0f && mouse.x < Screen.width && mouse.y >= 0f && mouse.y < Screen.height;
            var dragHeld = canLook && !cursorLocked;
            var dragPressed = dragHeld && orbit.clickToRotate && !Plugin.ShouldBlockMouse() &&
                ((orbit.leftClickToRotate && InputUtility.GetMouseButtonDown(InputUtility.MouseButtonType.Left)) ||
                 (orbit.rightClickToRotate && InputUtility.GetMouseButtonDown(InputUtility.MouseButtonType.Right)));
            s_Dragging = FieldRule.UpdateDragging(dragHeld, dragPressed, s_Dragging, inScreen);
            if (cursorLocked ? canLook : s_Dragging)
            {
                // ゲームの判定に任せる案は採らない。FPSCamera.Update はカーソルが画面の外にあると入力を読まず、ドラッグが画面の端で止まる
                if (!inScreen)
                {
                    __instance.m_XVelocity += InputUtility.NInput.GetAxis("Mouse X") * FieldFpsCamera.xSpeed;
                    __instance.m_YVelocity -= InputUtility.NInput.GetAxis("Mouse Y") * FieldFpsCamera.ySpeed;
                }
                return;
            }

            // 入力を止めるだけにする案は採らない。たまった慣性がそのまま回転に足され、見回し中にメニューを開くと回り続ける
            __instance.m_XVelocity = 0f;
            __instance.m_YVelocity = 0f;
            state.SavedInputBlocked = blocked;
            __state = state;
            mainCamera.manualInputBlocked = true;
        }

        private static void Postfix(FieldFpsCamera __instance, ref State __state)
        {
            var transform = __instance.transform;
            FollowHead(__instance);

            if (!__state.Owned || __instance.m_IsSetAngle)
                return;
            // 回転後の姿勢から角度を逆算する案は採らない。1 フレームで 180 度近く回ると、上へ回したのに下の限界へ飛ぶ
            var pitch = FieldRule.ApplyPitch(__state.Pitch, __instance.m_YVelocity / Dampening,
                Plugin.Settings.FieldPitchLimit.Value, out var clamped);
            if (clamped)
                __instance.m_YVelocity = 0f;
            var yaw = __state.Yaw + __instance.m_XVelocity / Dampening;
            transform.eulerAngles = new Vector3(pitch, yaw, 0f);
        }

        private static Exception Finalizer(ref State __state, Exception __exception)
        {
            if (__state.SavedInputBlocked.HasValue && GameMain.MainCamera != null)
                GameMain.MainCamera.manualInputBlocked = __state.SavedInputBlocked.Value;
            return __exception;
        }

        /// <summary>
        /// FPSCamera.Update と同じ規則でカメラを頭の位置へ置く。描画の直前にも呼び、
        /// LateUpdate で他のプラグインが変えた姿勢（キックボードの前傾など）に合わせる。
        /// </summary>
        internal static void FollowHead(FieldFpsCamera camera)
        {
            var maid = camera.m_Maid;
            if (camera.m_IsSetAngle || maid == null || maid.body0 == null ||
                maid.body0.trsHead == null || maid.body0.trsEyeL == null)
                return;
            var head = maid.body0.trsHead.position;
            var y = FieldFpsCamera.isFollowY
                ? maid.body0.trsEyeL.position.y
                : maid.transform.position.y + camera.m_MaidEyePosY;
            camera.transform.position = new Vector3(head.x, y, head.z);
        }

        private static bool IsOwnedByPlugin(FieldFpsCamera instance)
        {
            var field = Plugin.Field;
            return field != null && field.OwnsFps && instance == FieldFpsCamera.Instance;
        }
    }

    /// <summary>フィールドの一人称の間、「E 話しかける」などの操作案内を画面の内側へ、なめらかに動かす。</summary>
    [HarmonyPatch(typeof(SimpleExplanationPop), "Update")]
    internal static class InteractPromptPatch
    {
        private const float Margin = 16f;

        private static readonly AccessTools.FieldRef<SimpleExplanationPop, bool> s_Operation =
            AccessTools.FieldRefAccess<SimpleExplanationPop, bool>("m_operation");
        private static readonly AccessTools.FieldRef<SimpleExplanationPop, GameObject> s_Frame =
            AccessTools.FieldRefAccess<SimpleExplanationPop, GameObject>("m_simpleExplanation");
        private static readonly Vector3[] s_Corners = new Vector3[4];

        private static SimpleExplanationPop s_LastPop;
        private static int s_LastFrame = -1;
        private static Vector2 s_Shown;
        private static Vector2 s_Velocity;

        private static void Postfix(SimpleExplanationPop __instance)
        {
            var field = Plugin.Field;
            // m_operation を見ずに動かす案は採らない。Update が位置を書かないフレームに、前のフレームで動かした位置をさらに動かしてしまう
            if (field == null || !field.OwnsFps || !s_Operation(__instance))
                return;
            var frame = s_Frame(__instance);
            if (frame == null || !(frame.transform is RectTransform rect))
                return;

            var transform = __instance.transform;
            var anchor = transform.position;
            rect.GetWorldCorners(s_Corners);
            var left = anchor.x - s_Corners[0].x;
            var right = s_Corners[2].x - anchor.x;
            var bottom = anchor.y - s_Corners[0].y;
            var top = s_Corners[2].y - anchor.y;
            var (x, y) = PromptPlacementRule.Place(anchor.x, anchor.y, anchor.z, Screen.width, Screen.height,
                left, right, bottom, top, Margin);

            var goal = new Vector2(x, y);
            var frameCount = Time.frameCount;
            var smoothTime = Plugin.Settings.FieldPromptSmoothTime.Value;
            // 開いた直後からなめらかにする案は採らない。前に閉じた位置から画面を横切って流れてくる
            if (smoothTime <= 0f || s_LastPop != __instance || s_LastFrame != frameCount - 1)
            {
                s_Shown = goal;
                s_Velocity = Vector2.zero;
            }
            else
            {
                s_Shown = Vector2.SmoothDamp(s_Shown, goal, ref s_Velocity, smoothTime);
                // 目標だけを画面内に収める案は採らない。画面や枠の大きさが変わると、補間の途中の位置が画面の外に出る
                var (shownX, shownY) = PromptPlacementRule.Place(s_Shown.x, s_Shown.y, 1f, Screen.width, Screen.height,
                    left, right, bottom, top, Margin);
                s_Shown = new Vector2(shownX, shownY);
            }
            s_LastPop = __instance;
            s_LastFrame = frameCount;
            transform.position = new Vector3(s_Shown.x, s_Shown.y, anchor.z);
        }
    }

    /// <summary>ADV に入る前にフィールドの一人称を解き、ADV が控えるカメラモードを TPS にする。</summary>
    [HarmonyPatch(typeof(GameManager), nameof(GameManager.EnterAdvMode))]
    internal static class EnterAdvModePatch
    {
        private static void Prefix()
        {
            Plugin.Field?.Shutdown();
        }
    }

    /// <summary>設定が ON なら、フィールドで移動が始まるたびにゲームがかけるカーソルのロックを、F1 で外したときと同じ状態に戻す。</summary>
    [HarmonyPatch(typeof(PlayerMoveController), "ApplyStartMove")]
    internal static class KeepCursorVisiblePatch
    {
        private static void Postfix(PlayerMoveController __instance)
        {
            if (!Plugin.Settings.FieldKeepCursorVisible.Value)
                return;
            Cursor.lockState = CursorLockMode.None;
            __instance.m_DrawCamera.clickToRotate = true;
        }
    }

    /// <summary>
    /// エレベーターの到着などでゲームが TPS のカメラを作り直したら、同じフレームのうちに一人称を開き直す。
    /// CameraSetup は一人称の最中でも軌道カメラを動かし、FPSCamera と位置を取り合わせる。
    /// </summary>
    [HarmonyPatch(typeof(PlayerMoveController), nameof(PlayerMoveController.CameraSetup))]
    internal static class CameraSetupPatch
    {
        private static void Postfix()
        {
            if (Plugin.IsRunning)
                Plugin.Field?.Sync();
        }
    }

    /// <summary>セーブのロードでキャラが作り直される前に、フィールドの一人称を解く。</summary>
    [HarmonyPatch(typeof(GameSaveManager), nameof(GameSaveManager.LoadFromVirtualDirectory))]
    internal static class LoadSavePatch
    {
        private static void Prefix()
        {
            Plugin.Field?.Shutdown();
        }
    }

    /// <summary>フィールドの一人称の最中にセーブしても、ロード時に FPSCamera の無い FPS モードへ戻らないようにする。</summary>
    [HarmonyPatch(typeof(PlayerMoveCameraStateSaveData), nameof(PlayerMoveCameraStateSaveData.Capture))]
    internal static class CameraStateCapturePatch
    {
        private static void Postfix(PlayerMoveCameraStateSaveData __result)
        {
            var field = Plugin.Field;
            if (__result != null && field != null && field.OwnsFps)
                __result.cameraMode = field.BackupCameraMode;
        }
    }
}
