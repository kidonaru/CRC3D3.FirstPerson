using System;
using Bg.OcclusionCulling;
using HarmonyLib;

namespace CRC3D3.FirstPerson
{
    [HarmonyPatch(typeof(UltimateOrbitCamera), "Update")]
    internal static class Patches
    {
        private static void Prefix(UltimateOrbitCamera __instance, out bool? __state)
        {
            __state = null;
            var controller = Plugin.Controller;
            var mainCamera = GameMain.MainCamera;
            if (controller == null || __instance == null ||
                mainCamera == null || __instance.gameObject != mainCamera.gameObject)
                return;

            // 書き戻しを Tick だけに任せる案は採らない。Plugin.Update より先にここが動くと、描画の例外で残った一人称の姿勢から軌道カメラが状態を逆算する
            controller.RestorePendingCamera();
            if (!controller.IsActive)
                return;

            __state = __instance.manualInputBlocked;
            __instance.manualInputBlocked = true;
        }

        private static Exception Finalizer(UltimateOrbitCamera __instance, ref bool? __state,
            Exception __exception)
        {
            if (__state.HasValue && __instance != null)
                __instance.manualInputBlocked = __state.Value;
            return __exception;
        }
    }

    /// <summary>一人称で描いている間、ゲームの遮蔽判定（キャラと背景のカリング）にも描画と同じカメラ姿勢を使わせる。</summary>
    [HarmonyPatch(typeof(GPUOnlyRenderer), nameof(GPUOnlyRenderer.UpdateCameraMatricesAndBeginFrame))]
    internal static class OcclusionCameraPatch
    {
        private static void Prefix(out CameraPose? __state)
        {
            __state = null;
            var controller = Plugin.Controller;
            var mainCamera = GameMain.MainCamera;
            if (controller == null || mainCamera == null || mainCamera.camera == null)
                return;
            // ここで目の姿勢を計算し直す案は採らない。目の位置の平滑化は描画ごとに進むので、1 フレームに 2 回進んで描画とずれる
            var pose = controller.RenderedPose;
            if (pose == null)
                return;

            var camera = mainCamera.camera;
            __state = CameraPose.Capture(camera);
            pose.Value.ApplyTo(camera);
        }

        private static Exception Finalizer(ref CameraPose? __state, Exception __exception)
        {
            var mainCamera = GameMain.MainCamera;
            if (__state.HasValue && mainCamera != null && mainCamera.camera != null)
                __state.Value.ApplyTo(mainCamera.camera);
            return __exception;
        }
    }
}
