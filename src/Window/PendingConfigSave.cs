namespace CRC3D3.FirstPerson
{
    /// <summary>
    /// 保存待ちの状態を保持する。保存成功時の MarkSaved または外部編集を優先する Discard で解除する。
    /// </summary>
    public sealed class PendingConfigSave
    {
        public bool IsDirty { get; private set; }

        public void MarkDirty()
        {
            IsDirty = true;
        }

        public void Discard()
        {
            IsDirty = false;
        }

        public bool ShouldSave(bool mouseButtonHeld)
        {
            return IsDirty && !mouseButtonHeld;
        }

        public void MarkSaved()
        {
            IsDirty = false;
        }
    }
}
