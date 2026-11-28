using System;
using COM3D2.MotionTimelineEditor;
using CRC;
using HarmonyLib;
using Scourt.Utility;
using UnityEngine;

namespace CRC3D3.FirstPerson
{
    /// <summary>
    /// 設定ウィンドウの操作と競合するゲームのキー・マウス入力を遮断する。
    /// </summary>
    internal static class GameInputGuard
    {
        private static readonly string[] KeyMethods = { "GetKey", "GetKeyDown", "GetKeyUp" };
        private static readonly string[] MouseMethods = { "GetMouseButton", "GetMouseButtonDown", "GetMouseButtonUp" };

        private static Harmony _harmony;
        private static Func<KeyBind> _getToggleKey;
        private static Func<bool> _shouldBlockMouse;
        private static Func<bool> _shouldBlockGameKeys;
        private static bool _disabledAfterFailure;

        /// <summary>
        /// 現在の設定と遮断条件を返す関数を登録してパッチを当てる。重複呼び出しは何もしない。
        /// 初期化に失敗した場合はパッチを外してログを出し、例外を投げない。
        /// </summary>
        public static void Install(Func<KeyBind> getToggleKey, Func<bool> shouldBlockMouse, Func<bool> shouldBlockGameKeys)
        {
            if (_harmony != null)
                return;

            Harmony harmony = null;
            try
            {
                harmony = new Harmony(MyPluginInfo.PLUGIN_GUID + ".inputguard");
                _getToggleKey = getToggleKey;
                _shouldBlockMouse = shouldBlockMouse;
                _shouldBlockGameKeys = shouldBlockGameKeys;
                _disabledAfterFailure = false;
                foreach (var name in KeyMethods)
                    Patch(harmony, typeof(InputManager), name, typeof(VirtualKeyCode), nameof(KeyPrefix));
                foreach (var name in MouseMethods)
                    Patch(harmony, typeof(InputManager), name, typeof(MouseButtonType), nameof(MousePrefix));
                Patch(harmony, typeof(InputUtility), "GetKeyDown", typeof(KeyCode), nameof(ReturnPrefix));
                _harmony = harmony;
            }
            catch (Exception e)
            {
                // 例外を Awake へ投げ返す形は採らない。プラグインの初期化が途中で止まる
                try
                {
                    harmony?.UnpatchSelf();
                }
                catch (Exception cleanupError)
                {
                    Plugin.Log.LogError($"ゲーム入力の遮断: パッチを解除できませんでした。{cleanupError}");
                }
                _disabledAfterFailure = true;
                ClearCallbacks();
                Plugin.Log.LogError($"ゲーム入力の遮断を初期化できなかったため、遮断なしで動かします: {e}");
            }
        }

        public static void Uninstall()
        {
            if (_harmony == null)
                return;
            _harmony.UnpatchSelf();
            _harmony = null;
            ClearCallbacks();
        }

        private static void ClearCallbacks()
        {
            _getToggleKey = null;
            _shouldBlockMouse = null;
            _shouldBlockGameKeys = null;
        }

        private static void Patch(Harmony harmony, Type type, string name, Type argumentType, string prefixName)
        {
            var method = AccessTools.Method(type, name, new[] { argumentType });
            if (method == null)
            {
                Plugin.Log.LogWarning($"ゲーム入力の遮断: {type.FullName}.{name}({argumentType.FullName}) が見つかりません。この入力はゲームへ素通しします");
                return;
            }
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(GameInputGuard), prefixName));
        }

        private static bool KeyPrefix(VirtualKeyCode virtualKeyCode, ref bool __result)
        {
            if (_disabledAfterFailure)
                return true;
            try
            {
                // 開閉キーの照合を先にする形は採らない。全キー遮断中もキー表の検索と修飾キーの読み取りが走る
                if (!(_shouldBlockGameKeys?.Invoke() ?? false) && !IsReserved(virtualKeyCode))
                    return true;
                __result = false;
                return false;
            }
            catch (Exception e)
            {
                return DisableAfterFailure(e);
            }
        }

        private static bool MousePrefix(ref bool __result)
        {
            if (_disabledAfterFailure)
                return true;
            try
            {
                if (!(_shouldBlockMouse?.Invoke() ?? false))
                    return true;
                __result = false;
                return false;
            }
            catch (Exception e)
            {
                return DisableAfterFailure(e);
            }
        }

        private static bool ReturnPrefix(KeyCode key, ref bool __result)
        {
            if (_disabledAfterFailure)
                return true;
            try
            {
                if (key != KeyCode.Return || !(_shouldBlockGameKeys?.Invoke() ?? false))
                    return true;
                __result = false;
                return false;
            }
            catch (Exception e)
            {
                return DisableAfterFailure(e);
            }
        }

        private static bool DisableAfterFailure(Exception e)
        {
            // 例外をゲームへ投げ返す形は採らない。ゲームの入力処理が毎フレーム止まる
            if (!_disabledAfterFailure)
            {
                _disabledAfterFailure = true;
                Plugin.Log.LogError($"ゲーム入力の遮断: 判定に失敗しました。以後はゲームへ素通しします。{e}");
            }
            return true;
        }

        private static bool IsReserved(VirtualKeyCode virtualKeyCode)
        {
            var bind = _getToggleKey?.Invoke();
            // 先に修飾キーを読む形は採らない。無関係なキーの問い合わせでも Input を何度も読む
            if (bind == null || !InputManager.KeyCodeTable.TryGetValue(virtualKeyCode, out var gameKey) || gameKey != bind.keyCode)
                return false;

            var pressed = HotkeyInputRule.ToModifiers(
                Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl),
                Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift),
                Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt));
            var bindModifiers = HotkeyInputRule.ToModifiers(bind.ctrl, bind.shift, bind.alt);
            return HotkeyInputRule.IsReserved(bind.keyCode, bindModifiers, gameKey, pressed);
        }
    }
}
