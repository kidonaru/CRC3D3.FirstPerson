using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.FirstPerson
{
    internal sealed class MainWindow : DockableWindowBase
    {
        private const int WindowId = 815380;
        private const int MinContentWidth = 320;
        private const int MinContentHeight = 210;
        private const float RowHeight = 20f;
        private const float SaveRetryIntervalSeconds = 1f;
        private readonly WindowSettings _settings;
        private readonly ConfigFile _config;
        private readonly ConfigFileWatcher _watcher;
        private readonly PendingConfigSave _pendingSave = new PendingConfigSave();
        private readonly GUIView _rootView = new GUIView();
        private readonly GUIView _contentView = new GUIView();
        private readonly HashSet<string> _warnedRows = new HashSet<string>();
        private readonly string[] _tabTitles = SettingsLayout.Tabs.Select(tab => tab.Title).ToArray();
        private RectInt? _unsavedPlacement;
        private bool _saveSuspended;
        private bool _originalSaveOnConfigSet;
        private float _nextSaveTime;
        private bool _warnedSaveFailure;
        private int _selectedTab;
        private float _tabScroll;
        private sealed class KeyTextState
        {
            public string Text;
            public string LastValue;
            public string Error;
        }

        private readonly Dictionary<ConfigEntryBase, KeyTextState> _keyTexts = new Dictionary<ConfigEntryBase, KeyTextState>();

        internal Action Closed { get; set; }
        protected override int windowId => WindowId;
        protected override string windowTitle => "FirstPerson " + MyPluginInfo.PLUGIN_VERSION;
        protected override int minWidth => Mathf.CeilToInt(MinContentWidth * GUIScale.scale);
        protected override int minHeight => Mathf.CeilToInt(MinContentHeight * GUIScale.scale);

        public MainWindow(WindowSettings windowSettings, ConfigFile config, ConfigFileWatcher watcher)
        {
            _settings = windowSettings;
            _config = config;
            _watcher = watcher;
            _config.SettingChanged += OnSettingChanged;
        }

        /// <summary>設定変更イベントの購読を解除する。ウィンドウを閉じてから呼ぶこと。</summary>
        internal void Dispose()
        {
            _config.SettingChanged -= OnSettingChanged;
        }

        private void OnSettingChanged(object sender, SettingChangedEventArgs e)
        {
            if (_saveSuspended && !_watcher.IsReloading)
                _pendingSave.MarkDirty();
        }

        public override void Init()
        {
            base.Init();
            InitView();
        }

        public override void OnLoad()
        {
            if (!_saveSuspended)
            {
                _originalSaveOnConfigSet = _config.SaveOnConfigSet;
                _config.SaveOnConfigSet = false;
                _saveSuspended = true;
            }
            isShowWnd = true;
            _keyTexts.Clear();
            base.OnLoad();
        }

        public override void Update()
        {
            base.Update();
            var rect = windowRect;
            if (rect.width < minWidth || rect.height < minHeight)
            {
                rect.width = Mathf.Max(rect.width, minWidth);
                rect.height = Mathf.Max(rect.height, minHeight);
                rect.x = Mathf.Max(Mathf.Min(rect.x, Screen.width - rect.width), 0f);
                rect.y = Mathf.Max(Mathf.Min(rect.y, Screen.height - rect.height), 0f);
                windowRect = rect;
            }
            if (!Input.GetMouseButton(0))
                FlushPlacement();
            if (_pendingSave.ShouldSave(Input.GetMouseButton(0)) && Time.unscaledTime >= _nextSaveTime)
                SavePending();
        }

        public override void Close()
        {
            try
            {
                FlushPlacement();
                SavePending();
            }
            finally
            {
                if (_saveSuspended)
                {
                    _config.SaveOnConfigSet = _originalSaveOnConfigSet;
                    _saveSuspended = false;
                }
                base.Close();
                Closed?.Invoke();
            }
        }

        public override void OnScreenSizeChanged()
        {
            var rect = windowRect;
            rect.width = Mathf.Max(Mathf.Min(rect.width, Screen.width), minWidth);
            rect.height = Mathf.Max(Mathf.Min(rect.height, Screen.height), minHeight);
            windowRect = rect;
            base.OnScreenSizeChanged();
        }

        protected override void LoadPlacement(out int x, out int y, out int width, out int height)
        {
            width = Mathf.Max(Mathf.Min(_settings.WindowWidth.Value < 0 ? 360 : _settings.WindowWidth.Value, Screen.width), minWidth);
            height = Mathf.Max(Mathf.Min(_settings.WindowHeight.Value < 0 ? 480 : _settings.WindowHeight.Value, Screen.height), minHeight);
            x = _settings.WindowX.Value;
            y = _settings.WindowY.Value;
            if (x < 0 || y < 0)
            {
                x = Mathf.Max(Screen.width - width - 30, 0);
                y = 100;
            }
        }

        protected override void StorePlacement(int x, int y, int width, int height)
        {
            _unsavedPlacement = new RectInt(x, y, width, height);
        }

        protected override void OnSizeChanged(int width, int height) => InitView();

        private void InitView()
        {
            _rootView.Init(localWindowRect);
            _contentView.parent = _rootView;
            _contentView.Init(contentRect);
        }

        /// <summary>外部ファイルを読み込んだ後、古い保存待ちの変更を破棄する。</summary>
        internal void DiscardPendingChanges()
        {
            _pendingSave.Discard();
            _unsavedPlacement = null;
        }

        /// <summary>外部ファイルの変更を優先して読み直し、異なる値だけを反映して保存待ちにする。</summary>
        public void ApplyValue(ConfigEntryBase entry, object value)
        {
            if (_watcher.ReloadIfFileChanged())
                DiscardPendingChanges();
            if (Equals(entry.BoxedValue, value))
                return;
            entry.BoxedValue = value;
            _pendingSave.MarkDirty();
        }

        private void FlushPlacement()
        {
            if (!_unsavedPlacement.HasValue)
                return;
            if (_watcher.ReloadIfFileChanged())
            {
                DiscardPendingChanges();
                return;
            }
            var rect = _unsavedPlacement.Value;
            _unsavedPlacement = null;
            _settings.SetPlacement(rect);
            _pendingSave.MarkDirty();
        }

        private void SavePending()
        {
            if (!_pendingSave.IsDirty)
                return;
            try
            {
                if (_watcher.ReloadIfFileChanged())
                {
                    DiscardPendingChanges();
                    return;
                }
                // 読み直しに失敗したまま保存する形は採らない。未読の外部の編集を、メモリの古い値で上書きしてしまう
                if (_watcher.HasUnreadFileChange())
                {
                    DelayNextSave();
                    return;
                }
                _config.Save();
                _watcher.NoteFileWritten();
                _pendingSave.MarkSaved();
                _warnedSaveFailure = false;
            }
            catch (Exception e)
            {
                DelayNextSave();
                // 失敗のたびに警告する形は採らない。ロックが解けるまで毎秒同じ警告がログを埋める
                if (_warnedSaveFailure)
                    return;
                _warnedSaveFailure = true;
                Plugin.Log.LogWarning($"設定を保存できませんでした。保存できるまで再試行します: {e}");
            }
        }

        private void DelayNextSave() => _nextSaveTime = Time.unscaledTime + SaveRetryIntervalSeconds;

        private void SelectTab(int index)
        {
            _selectedTab = index;
            GUI.FocusControl(null);
            GUIUtility.keyboardControl = 0;
            ColorPickerWindow.instance.Close();
            ComboBoxPopupWindow.instance.Close();
        }

        protected override void DrawContent()
        {
            _rootView.ResetLayout();
            var view = _contentView;
            view.ResetLayout();
            var tabRect = view.GetDrawRect(-1, TabBarDrawer.TAB_HEIGHT);
            // タブ用の別ポップアップは採らない。登録したウィンドウ群の外に入力遮断の対象が増えてしまう
            if (Event.current.type == EventType.MouseDown && Event.current.button == 1
                && tabRect.Contains(Event.current.mousePosition))
                Event.current.Use();
            TabBarDrawer.Draw(WindowId, _tabTitles, _selectedTab, new TabBarDrawer.Geometry
            {
                x = tabRect.x, y = tabRect.y, availableWidth = tabRect.width,
                headerHeight = tabRect.yMax
            }, ref _tabScroll, (index, _) => SelectTab(index), SelectTab);
            view.NextElement(tabRect);
            view.AddSpace(5);
            view.BeginScrollView(-1, Mathf.Max(1, view.viewRect.height - view.currentPos.y - 5), GUIView.AutoScrollViewRect, false, true);
            foreach (var row in SettingsLayout.Tabs[_selectedTab].Rows)
                DrawRow(view, row);
            if (_selectedTab == 0)
                DrawResetAll(view);
            view.EndScrollView();
            ComboBoxPopupWindow.instance.ProcessFocus(_rootView, this);
        }

        private void DrawRow(GUIView view, Row row)
        {
            var definition = new ConfigDefinition(row.Section, row.Key);
            if (!_config.ContainsKey(definition))
            {
                WarnRow(row);
                return;
            }
            var entry = _config[definition];
            if (entry.SettingType == typeof(float) && entry.Description.AcceptableValues is AcceptableValueRange<float> range)
            {
                view.DrawLabel(row.Label, -1, RowHeight, tooltip: entry.Description.Description);
                view.DrawSliderValue(new GUIView.SliderOption
                {
                    label = null, width = -1, fieldType = FloatFieldType.F3,
                    min = range.MinValue, max = range.MaxValue, defaultValue = (float)entry.DefaultValue,
                    value = (float)entry.BoxedValue, onChanged = value => ApplyValue(entry, value),
                    tooltip = entry.Description.Description
                });
            }
            else if (entry.SettingType == typeof(bool))
                view.DrawToggle(row.Label, (bool)entry.BoxedValue, -1, RowHeight, value => ApplyValue(entry, value), entry.Description.Description);
            else if (entry.SettingType == typeof(KeyboardShortcut) || (row.Section == "Window" && row.Key == "ToggleKey"))
                DrawKeyText(view, row, entry);
            else
                WarnRow(row);
            view.AddSpace(4);
        }

        private static bool IsDefinedKey(KeyCode key) => Enum.IsDefined(typeof(KeyCode), key);

        /// <summary>入力欄に出す現在値。KeyboardShortcut は ApplyKeyText がそのまま読み直せる形（キーなしは None）で返す。</summary>
        private static string KeyTextOf(ConfigEntryBase entry)
        {
            return entry.BoxedValue is KeyboardShortcut shortcut ? shortcut.Serialize() : entry.BoxedValue.ToString();
        }

        private void DrawKeyText(GUIView view, Row row, ConfigEntryBase entry)
        {
            var current = KeyTextOf(entry);
            if (!_keyTexts.TryGetValue(entry, out var state))
            {
                state = new KeyTextState();
                _keyTexts.Add(entry, state);
            }
            if (state.LastValue != current)
            {
                state.Text = state.LastValue = current;
                state.Error = null;
            }
            view.DrawLabel(row.Label, -1, RowHeight, tooltip: entry.Description.Description);
            view.DrawTextField(null, 0, state.Text, -1, RowHeight, value => state.Text = value);
            if (view.DrawButton("適用", 60, RowHeight))
            {
                state.Error = ApplyKeyText(entry, state.Text);
                if (state.Error == null)
                    state.LastValue = KeyTextOf(entry);
            }
            if (state.Error != null)
                view.DrawLabel(state.Error, -1, RowHeight, textColor: Color.red);
        }

        /// <summary>入力したキーを検証して反映する。成功したら null、失敗したら理由を返す。</summary>
        internal string ApplyKeyText(ConfigEntryBase entry, string text)
        {
            text = (text ?? "").Trim();
            if (entry.SettingType == typeof(KeyboardShortcut))
            {
                KeyboardShortcut shortcut;
                try
                {
                    shortcut = KeyboardShortcut.Deserialize(text);
                }
                catch (ArgumentException)
                {
                    return "キー名を読めません";
                }
                if (shortcut.Equals(KeyboardShortcut.Empty) && text.Length != 0 && text != "None")
                    return "キー名を読めません";
                if (!IsDefinedKey(shortcut.MainKey))
                    return "キー名を読めません";
                foreach (var modifier in shortcut.Modifiers)
                {
                    if (!IsDefinedKey(modifier))
                        return "キー名を読めません";
                }
                ApplyValue(entry, shortcut);
                return null;
            }
            if (entry.Definition.Section == "Window" && entry.Definition.Key == "ToggleKey")
            {
                if (!Plugin.IsUsableToggleKeyCode(new KeyBind(text).keyCode))
                    return "キー名が不正か、修飾キーだけ・Enter・マウスのボタンです";
                ApplyValue(entry, text);
                return null;
            }
            return "この項目はキーの入力に対応していません";
        }

        private void DrawResetAll(GUIView view)
        {
            view.AddSpace(10);
            // 押してすぐ戻す形は採らない。全項目の調整を 1 回の誤クリックで失う
            if (view.DrawButton("すべて既定に戻す", 200, RowHeight))
                DialogPopupWindow.ShowConfirmDialog("設定をすべて既定に戻しますか？\n（一人称の ON/OFF・キーの割り当て・ウィンドウの設定は残します）", ResetAll);
        }

        /// <summary>全項目のうち、一人称の ON/OFF・キーの割り当て・Window セクションを残して既定値へ戻す。</summary>
        public void ResetAll()
        {
            foreach (var row in SettingsLayout.Tabs.SelectMany(tab => tab.Rows))
            {
                if (SettingsLayout.IsKeptOnReset(row))
                    continue;
                var definition = new ConfigDefinition(row.Section, row.Key);
                if (_config.ContainsKey(definition))
                    ApplyValue(_config[definition], _config[definition].DefaultValue);
            }
        }

        private void WarnRow(Row row)
        {
            var key = row.Section + "/" + row.Key;
            if (_warnedRows.Add(key))
                Plugin.Log.LogWarning($"設定の行を表示できません。項目または対応する部品がありません: {key}");
        }
    }
}
