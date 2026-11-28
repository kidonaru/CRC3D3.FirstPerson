using System;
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
}
