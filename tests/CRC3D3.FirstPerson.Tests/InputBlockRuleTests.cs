using Xunit;

namespace CRC3D3.FirstPerson.Tests
{
    public class InputBlockRuleTests
    {
        [Theory]
        [InlineData(false, false, false, false)]
        [InlineData(false, false, true, false)]
        [InlineData(false, true, false, false)]
        [InlineData(false, true, true, false)]
        [InlineData(true, false, false, false)]
        [InlineData(true, false, true, true)]
        [InlineData(true, true, false, true)]
        [InlineData(true, true, true, true)]
        public void 表示中でウィンドウ上またはそこで始めた押下だけマウスを止める(
            bool shown, bool over, bool started, bool expected)
        {
            Assert.Equal(expected, InputBlockRule.ShouldBlockMouse(shown, over, started));
        }

        [Theory]
        [InlineData(false, false, false)]
        [InlineData(false, true, false)]
        [InlineData(true, false, false)]
        [InlineData(true, true, true)]
        public void 表示中で入力欄にフォーカスがあるときだけキーを止める(
            bool shown, bool focused, bool expected)
        {
            Assert.Equal(expected, InputBlockRule.ShouldBlockGameKeys(shown, focused));
        }
    }
}
