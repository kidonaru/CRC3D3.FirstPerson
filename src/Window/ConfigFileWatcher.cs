using System;
using System.IO;
using BepInEx.Configuration;

namespace CRC3D3.FirstPerson
{
    internal sealed class ConfigFileWatcher
    {
        private readonly ConfigFile _config;
        private DateTime _lastWriteTimeUtc;

        public bool IsReloading { get; private set; }

        public ConfigFileWatcher(ConfigFile config)
        {
            _config = config;
            _config.SettingChanged += OnSettingChanged;
            _lastWriteTimeUtc = ReadWriteTimeUtc();
        }

        /// <summary>cfg が書き換えられていれば読み直し、読めた項目を反映したときに true を返す。メインスレッドから呼ぶこと。</summary>
        public bool ReloadIfFileChanged()
        {
            // ファイルが無いときの読み直しは採らない。Reload が例外を投げ、1 秒おきに失敗し続ける
            if (!File.Exists(_config.ConfigFilePath)) return false;

            var writeTime = ReadWriteTimeUtc();
            if (writeTime == _lastWriteTimeUtc) return false;

            // 自動保存を有効にしたままの読み直しは採らない。値が変わるたびに cfg 全体が書き戻され、未読行の編集が消える
            var saveOnConfigSet = _config.SaveOnConfigSet;
            _config.SaveOnConfigSet = false;
            IsReloading = true;
            try
            {
                _config.Reload();
            }
            catch (IOException ex)
            {
                // 更新時刻を進める案は採らない。エディタが保存途中で掴んでいただけでも、次回の読み直しが飛ばされる
                Plugin.Log.LogDebug($"cfg の読み直しを次回に回します: {ex.Message}");
                return false;
            }
            catch (ArgumentException ex)
            {
                // IOException と同じ扱いは採らない。書式の誤りは待っても直らず、1 秒おきに同じ警告を出し続ける
                Plugin.Log.LogWarning($"cfg に読めない行があります。そこまでに読めた項目だけを反映します: {ex.Message}");
            }
            finally
            {
                IsReloading = false;
                _config.SaveOnConfigSet = saveOnConfigSet;
            }

            _lastWriteTimeUtc = writeTime;
            return true;
        }

        /// <summary>cfg ファイルに、まだ読み込めていない更新があるかを返す。</summary>
        public bool HasUnreadFileChange()
        {
            return File.Exists(_config.ConfigFilePath) && ReadWriteTimeUtc() != _lastWriteTimeUtc;
        }

        /// <summary>自分で ConfigFile.Save() に成功した直後に呼び、保存済みの更新時刻を記録する。</summary>
        public void NoteFileWritten()
        {
            _lastWriteTimeUtc = ReadWriteTimeUtc();
        }

        /// <summary>設定ファイルのイベント購読を外す。</summary>
        public void Dispose()
        {
            _config.SettingChanged -= OnSettingChanged;
        }

        private void OnSettingChanged(object sender, SettingChangedEventArgs e)
        {
            if (IsReloading) return;
            if (_config.SaveOnConfigSet)
                NoteFileWritten();
        }

        private DateTime ReadWriteTimeUtc() => File.GetLastWriteTimeUtc(_config.ConfigFilePath);
    }
}
