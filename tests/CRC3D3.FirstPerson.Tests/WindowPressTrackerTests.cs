using Xunit;

namespace CRC3D3.FirstPerson.Tests
{
    public class WindowPressTrackerTests
    {
        [Fact]
        public void ウィンドウで始めた押下は外で離したフレームまで保持する()
        {
            var tracker = new WindowPressTracker();
            Assert.True(tracker.Update(1, true, true));
            Assert.True(tracker.Update(2, true, false));
            Assert.True(tracker.Update(3, false, false));
            Assert.False(tracker.Update(4, false, false));
        }

        [Fact]
        public void 外で押してからウィンドウへ入っても開始位置を変えない()
        {
            var tracker = new WindowPressTracker();
            Assert.False(tracker.Update(1, true, false));
            Assert.False(tracker.Update(2, true, true));
            Assert.False(tracker.Update(3, false, true));
        }

        [Fact]
        public void 同一フレームの呼び出しは引数が変わっても最初の値を返す()
        {
            var tracker = new WindowPressTracker();
            Assert.True(tracker.Update(0, true, true));
            Assert.True(tracker.Update(0, false, false));
            Assert.True(tracker.Update(1, true, false));
            Assert.True(tracker.Update(2, false, false));
            Assert.True(tracker.Update(2, false, false));
            Assert.False(tracker.Update(3, false, false));
        }

        [Fact]
        public void 離した次の押下では開始位置を再判定する()
        {
            var tracker = new WindowPressTracker();
            Assert.True(tracker.Update(1, true, true));
            Assert.True(tracker.Update(2, false, false));
            Assert.False(tracker.Update(3, true, false));
            Assert.False(tracker.Update(4, false, false));
            Assert.True(tracker.Update(5, true, true));
        }
    }
}
