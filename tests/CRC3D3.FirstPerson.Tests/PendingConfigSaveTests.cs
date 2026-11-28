using Xunit;

namespace CRC3D3.FirstPerson.Tests
{
    public class PendingConfigSaveTests
    {
        [Fact]
        public void 未変更なら保存しない()
        {
            var pending = new PendingConfigSave();
            Assert.False(pending.IsDirty);
            Assert.False(pending.ShouldSave(false));
        }

        [Fact]
        public void 押下中は保存せず離した後は成功の通知まで保存を再試行する()
        {
            var pending = new PendingConfigSave();
            pending.MarkDirty();
            Assert.True(pending.IsDirty);
            Assert.False(pending.ShouldSave(true));
            Assert.True(pending.ShouldSave(false));
            Assert.True(pending.IsDirty);
            Assert.True(pending.ShouldSave(false));
            pending.MarkSaved();
            Assert.False(pending.IsDirty);
            Assert.False(pending.ShouldSave(false));
            pending.MarkDirty();
            Assert.True(pending.ShouldSave(false));
        }

        [Fact]
        public void 外部の編集を読み込んだら未保存の変更を捨てる()
        {
            var pending = new PendingConfigSave();
            pending.MarkDirty();
            pending.Discard();
            Assert.False(pending.IsDirty);
            Assert.False(pending.ShouldSave(false));
        }
    }
}
