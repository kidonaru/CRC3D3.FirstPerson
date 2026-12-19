using System;
using BepInEx;
using BepInEx.Logging;
using COM3D2.MotionTimelineEditor;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CRC3D3.FirstPerson
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    public class Plugin : BaseUnityPlugin
    {
        private const float ConfigCheckIntervalSeconds = 1f;

        private sealed class GUIOption : GUIOptionBase
        {
            public override Color accentColor => Color.cyan;
        }

        /// <summary>
        /// ウィンドウがマウスの入力を止めているかを返す。ウィンドウが無い・閉じているときは false。
        /// 呼ぶたびに押下の追跡を進める（同じフレームの 2 回目以降は最初の結果を返す）ので、毎フレーム呼ぶこと。
        /// </summary>
        internal static Func<bool> ShouldBlockMouse = () => false;
        internal static ManualLogSource Log;
        internal static Settings Settings;
        internal static FirstPersonController Controller;
        internal static FieldFirstPerson Field;

        /// <summary>プラグインが有効で、毎フレームの Tick が回っているか。OnDisable の後もパッチは残るので、パッチから一人称を開くときに見る。</summary>
        internal static bool IsRunning { get; private set; }

        private Harmony _harmony;
        private bool _callbacksRegistered;
        private WindowSettings _windowSettings;
        private ConfigFileWatcher _configFileWatcher;
        private float _nextConfigCheckTime;

        private WindowManager _windowManager;
        private KeyBind _toggleKey;
        private bool _isWindowShown;

        internal WindowManager WindowManager => _windowManager;

        internal bool IsWindowShown
        {
            get => _isWindowShown;
            set
            {
                if (_isWindowShown == value || _windowManager == null)
                    return;
                _isWindowShown = value;
                if (value)
                {
                    _windowManager.OnLoad();
                    _windowManager.OnPluginEnable();
                }
                else
                    _windowManager.OnPluginDisable();
            }
        }

        private void Awake()
        {
            Log = Logger;
            MTEUtils.logOutput = WriteMteLog;
            Settings = new Settings(Config);
            _windowSettings = new WindowSettings(Config);
            _configFileWatcher = new ConfigFileWatcher(Config);
            _toggleKey = ParseToggleKey(_windowSettings.ToggleKey.Value);
            _windowSettings.ToggleKey.SettingChanged += OnToggleKeyChanged;
            Settings.AdvEnabled.SettingChanged += OnAdvEnabledSettingChanged;
            Settings.RomanceEnabled.SettingChanged += OnRomanceEnabledSettingChanged;
            Settings.FieldEnabled.SettingChanged += OnFieldEnabledSettingChanged;
            Controller = new FirstPersonController(Settings);
            Field = new FieldFirstPerson(Settings);
            _harmony = Harmony.CreateAndPatchAll(typeof(Patches), MyPluginInfo.PLUGIN_GUID);
            // 入れ子クラスにまとめて外側だけを渡す案は採らない。PatchAll(Type) は渡した型に宣言されたパッチしか見ない
            _harmony.PatchAll(typeof(FpsCameraInitPatch));
            _harmony.PatchAll(typeof(FpsCameraHeadVisiblePatch));
            _harmony.PatchAll(typeof(LoadSavePatch));
            _harmony.PatchAll(typeof(KeepCursorVisiblePatch));
            _harmony.PatchAll(typeof(FpsCameraUpdatePatch));
            _harmony.PatchAll(typeof(EnterAdvModePatch));
            _harmony.PatchAll(typeof(CameraStateCapturePatch));
            _harmony.PatchAll(typeof(CameraSetupPatch));
            _harmony.PatchAll(typeof(InteractPromptPatch));
            _harmony.PatchAll(typeof(OcclusionCameraPatch));
            // 閉じている間は判定を呼ばない案は採らない。閉じている間のボタンの解放を押下の追跡が見ず、開き直した後に窓の外で始めた押下まで遮断する
            ShouldBlockMouse = () => _windowManager?.ShouldBlockMouse(IsWindowShown) ?? false;
            GameInputGuard.Install(() => _toggleKey, () => ShouldBlockMouse(),
                () => InputBlockRule.ShouldBlockGameKeys(IsWindowShown, GUIUtility.keyboardControl != 0));
            SceneManager.sceneLoaded += OnSceneLoaded;
            Log.LogInfo($"{MyPluginInfo.PLUGIN_NAME} {MyPluginInfo.PLUGIN_VERSION} を読み込みました");
        }

        private void Start()
        {
            try
            {
                GUIView.option = new GUIOption();
                var mainWindow = new MainWindow(_windowSettings, Config, _configFileWatcher);
                mainWindow.Closed = () => IsWindowShown = false;
                var manager = new WindowManager(_windowSettings, mainWindow);
                manager.Init();
                _windowManager = manager;
            }
            catch (Exception e)
            {
                Log.LogError($"設定ウィンドウを初期化できませんでした: {e}");
            }
        }

        private void OnEnable()
        {
            IsRunning = true;
            if (_callbacksRegistered)
                return;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
            _callbacksRegistered = true;
        }

        private void Update()
        {
            try
            {
                if (Time.unscaledTime >= _nextConfigCheckTime)
                {
                    _nextConfigCheckTime = Time.unscaledTime + ConfigCheckIntervalSeconds;
                    if (_configFileWatcher.ReloadIfFileChanged())
                        _windowManager?.MainWindow.DiscardPendingChanges();
                }
                if (_toggleKey.GetKeyDown())
                    IsWindowShown = !IsWindowShown;
                if (IsWindowShown)
                    _windowManager.Update();
                UpdateFirstPerson();
            }
            catch (Exception e)
            {
                CloseWindowOnError(e);
            }
        }

        private void OnGUI()
        {
            if (!IsWindowShown)
                return;
            try
            {
                _windowManager.OnGUI();
            }
            catch (Exception e)
            {
                CloseWindowOnError(e);
            }
        }

        private void UpdateFirstPerson()
        {
            var typing = IsWindowShown && GUIUtility.keyboardControl != 0;
            if (!typing && Settings.ToggleFirstPersonKey.Value.IsDown())
                ToggleFirstPerson();
            if (!typing && Settings.ResetLookKey.Value.IsDown())
            {
                Controller.ResetLook();
                Field.ResetZoom();
            }
            // ADV の Tick の後に回す案は採らない。同じフレームで ADV 側がフィールドの一人称をゲームの一人称と見て止まる
            Field.Tick();
            Controller.Tick();
        }

        private static void ToggleFirstPerson()
        {
            var controller = CrcMove.Controller.PlayerMoveController.Instance;
            var target = ActivationRule.DecideToggleTarget(TargetFinder.IsAdvRunning(),
                TargetFinder.IsRomanceModeActive(), controller != null && controller.maid != null);
            switch (target)
            {
                case ToggleTarget.Adv:
                    Settings.AdvEnabled.Value = !Settings.AdvEnabled.Value;
                    break;
                case ToggleTarget.Romance:
                    Settings.RomanceEnabled.Value = !Settings.RomanceEnabled.Value;
                    break;
                case ToggleTarget.Field:
                    Settings.FieldEnabled.Value = !Settings.FieldEnabled.Value;
                    break;
                default:
                    Log.LogInfo("一人称を切り替えられる場面ではないため、切り替えキーを無視しました");
                    break;
            }
        }

        private void CloseSettingsWindow()
        {
            try
            {
                IsWindowShown = false;
            }
            catch (Exception e)
            {
                Log.LogError($"設定ウィンドウを終了できませんでした: {e}");
            }
        }

        private void OnDisable()
        {
            IsRunning = false;
            CloseSettingsWindow();
            RemoveCallbacks();
            Field?.Shutdown();
            if (Controller != null)
                Controller.Shutdown();
        }

        private void OnDestroy()
        {
            CloseSettingsWindow();
            try
            {
                RemoveCallbacks();
                Field?.Shutdown();
                if (Controller != null)
                    Controller.Shutdown();
            }
            finally
            {
                if (Settings != null)
                {
                    Settings.AdvEnabled.SettingChanged -= OnAdvEnabledSettingChanged;
                    Settings.RomanceEnabled.SettingChanged -= OnRomanceEnabledSettingChanged;
                    Settings.FieldEnabled.SettingChanged -= OnFieldEnabledSettingChanged;
                }
                SceneManager.sceneLoaded -= OnSceneLoaded;
                if (_windowSettings != null)
                    _windowSettings.ToggleKey.SettingChanged -= OnToggleKeyChanged;
                _windowManager?.MainWindow.Dispose();
                ShouldBlockMouse = () => false;
                GameInputGuard.Uninstall();
                _configFileWatcher?.Dispose();
                _harmony?.UnpatchSelf();
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            try
            {
                if (scene.name == "SceneTitle")
                    IsWindowShown = false;
                _windowManager?.OnChangedSceneLevel(scene, mode);
            }
            catch (Exception e)
            {
                CloseWindowOnError(e);
            }
        }

        private void OnToggleKeyChanged(object sender, EventArgs e)
        {
            _toggleKey = ParseToggleKey(_windowSettings.ToggleKey.Value);
        }

        internal static KeyBind ParseToggleKey(string text)
        {
            var bind = new KeyBind(text ?? "");
            if (IsUsableToggleKeyCode(bind.keyCode))
                return bind;
            Log.LogWarning($"開閉キーを読み取れないため {WindowSettings.DefaultToggleKey} を使います: {text}");
            return new KeyBind(WindowSettings.DefaultToggleKey);
        }

        internal static bool IsUsableToggleKeyCode(KeyCode keyCode)
        {
            switch (keyCode)
            {
                case KeyCode.None:
                case KeyCode.LeftAlt:
                case KeyCode.RightAlt:
                case KeyCode.AltGr:
                case KeyCode.LeftControl:
                case KeyCode.RightControl:
                case KeyCode.LeftShift:
                case KeyCode.RightShift:
                case KeyCode.LeftCommand:
                case KeyCode.RightCommand:
                case KeyCode.LeftWindows:
                case KeyCode.RightWindows:
                // Enter とマウスのボタンを通す形は採らない。ADV の文送りは InputManager の VirtualKeyCode を経ないので、開閉と同時に文が進む
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                case KeyCode.Mouse0:
                case KeyCode.Mouse1:
                case KeyCode.Mouse2:
                case KeyCode.Mouse3:
                case KeyCode.Mouse4:
                case KeyCode.Mouse5:
                case KeyCode.Mouse6:
                    return false;
                default:
                    return Enum.IsDefined(typeof(KeyCode), keyCode);
            }
        }

        private void CloseWindowOnError(Exception error)
        {
            Log.LogError($"ウィンドウの処理で例外が出たため閉じます: {error}");
            try
            {
                IsWindowShown = false;
            }
            catch (Exception e)
            {
                Log.LogError($"ウィンドウを閉じる処理に失敗しました: {e}");
            }
        }

        private static void WriteMteLog(MTEUtils.LogLevel level, string message, Exception e)
        {
            switch (level)
            {
                case MTEUtils.LogLevel.Exception:
                    Log.LogError($"ウィンドウ部品の処理で例外が出ました: {e}");
                    break;
                case MTEUtils.LogLevel.Error:
                    Log.LogError(message);
                    break;
                case MTEUtils.LogLevel.Warning:
                    Log.LogWarning(message);
                    break;
                case MTEUtils.LogLevel.Debug:
                    Log.LogDebug(message);
                    break;
                default:
                    Log.LogInfo(message);
                    break;
            }
        }

        private void OnAdvEnabledSettingChanged(object sender, EventArgs e)
        {
            Log.LogInfo(Settings.AdvEnabled.Value ? "ADV の一人称を有効にしました" : "ADV の一人称を無効にしました");
        }

        private void OnRomanceEnabledSettingChanged(object sender, EventArgs e)
        {
            Log.LogInfo(Settings.RomanceEnabled.Value ? "ロマンスモードの一人称を有効にしました" : "ロマンスモードの一人称を無効にしました");
        }

        private void OnFieldEnabledSettingChanged(object sender, EventArgs e)
        {
            Log.LogInfo(Settings.FieldEnabled.Value ? "フィールドの一人称を有効にしました" : "フィールドの一人称を無効にしました");
        }

        private void RemoveCallbacks()
        {
            if (!_callbacksRegistered)
                return;
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            _callbacksRegistered = false;
        }

        private static void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            var fieldCamera = CrcMove.FPSCamera.Instance;
            if (fieldCamera != null && GameMain.MainCamera != null && camera == GameMain.MainCamera.camera)
                FpsCameraUpdatePatch.FollowHead(fieldCamera);
            if (Controller != null)
                Controller.OnBeginCameraRendering(camera);
        }

        private static void OnEndCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (Controller != null)
                Controller.OnEndCameraRendering(camera);
        }
    }
}
