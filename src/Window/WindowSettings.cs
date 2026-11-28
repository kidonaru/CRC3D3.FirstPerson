using BepInEx.Configuration;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.FirstPerson
{
    internal sealed class WindowSettings
    {
        public const string DefaultToggleKey = "Alt+T";

        public readonly ConfigEntry<string> ToggleKey;
        public readonly ConfigEntry<float> UIScale;
        public readonly ConfigEntry<int> WindowX;
        public readonly ConfigEntry<int> WindowY;
        public readonly ConfigEntry<int> WindowWidth;
        public readonly ConfigEntry<int> WindowHeight;

        private readonly ConfigFile _config;

        public WindowSettings(ConfigFile config)
        {
            _config = config;
            ToggleKey = config.Bind("Window", "ToggleKey", DefaultToggleKey,
                "ウィンドウを開閉するキー。Ctrl・Shift・Alt と Unity の KeyCode 名を + でつなぎます（例: Alt+T、Ctrl+Shift+F5）。読めない値や、修飾キーだけ・Enter・マウスのボタンの値は既定のキーになります。");
            UIScale = config.Bind("Window", "UIScale", 1f,
                new ConfigDescription("ウィンドウの表示倍率。", new AcceptableValueRange<float>(GUIScale.MinScale, GUIScale.MaxScale)));
            WindowX = config.Bind("Window", "X", -1, "ウィンドウの位置（左）。負の値なら画面の右寄せで開きます。");
            WindowY = config.Bind("Window", "Y", -1, "ウィンドウの位置（上）。負の値なら画面の右寄せで開きます。");
            WindowWidth = config.Bind("Window", "Width", -1, "ウィンドウの幅。負の値なら既定の大きさで開きます。");
            WindowHeight = config.Bind("Window", "Height", -1, "ウィンドウの高さ。負の値なら既定の大きさで開きます。");
        }

        /// <summary>ウィンドウの位置と大きさを設定へ反映する。ファイルへの保存は呼び出し側で行う。</summary>
        public void SetPlacement(RectInt rect)
        {
            var saveOnConfigSet = _config.SaveOnConfigSet;
            _config.SaveOnConfigSet = false;
            try
            {
                WindowX.Value = rect.x;
                WindowY.Value = rect.y;
                WindowWidth.Value = rect.width;
                WindowHeight.Value = rect.height;
            }
            finally
            {
                _config.SaveOnConfigSet = saveOnConfigSet;
            }
        }
    }
}
