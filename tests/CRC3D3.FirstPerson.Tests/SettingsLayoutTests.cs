using System.Linq;
using Xunit;

namespace CRC3D3.FirstPerson.Tests
{
    public class SettingsLayoutTests
    {
        [Fact]
        public void 設定の全行は指定された組と過不足なく一致し重複しない()
        {
            var expected = new[]
            {
                ("General", "AdvEnabled"), ("General", "RomanceEnabled"), ("General", "FieldEnabled"),
                ("General", "ToggleFirstPersonKey"), ("General", "ResetLookKey"),
                ("Window", "ToggleKey"), ("Window", "UIScale"),
                ("Camera", "FieldOfView"), ("Camera", "OffsetForward"),
                ("Camera", "OffsetUp"), ("Camera", "FollowHeadRotation"),
                ("Camera", "RomanceFollowHeadRotation"),
                ("Camera", "FollowSmoothTime"), ("Camera", "FollowOffSettleTime"),
                ("Camera", "StabilizeAngle"),
                ("Camera", "PositionSmoothTime"), ("Camera", "FocusStrength"),
                ("Camera", "FocusMaxAngle"),
                ("Camera", "MaxManDistance"), ("Look", "Sensitivity"), ("Look", "PitchLimit"),
                ("Look", "ZoomSpeed"), ("Look", "LookAroundWithoutMan"),
                ("Field", "PitchLimit"),
                ("Field", "KeepCursorVisible"), ("Field", "PromptSmoothTime"),
                ("Camera", "HideHead")
            };
            var actual = SettingsLayout.Tabs.SelectMany(tab => tab.Rows)
                .Select(row => (row.Section, row.Key)).ToArray();

            Assert.Equal(expected.Length, actual.Length);
            Assert.Equal(actual.Length, actual.Distinct().Count());
            Assert.True(expected.ToHashSet().SetEquals(actual));
        }

        [Fact]
        public void タブは全体からフィールドの順で所定の行数を持つ()
        {
            Assert.Equal(new[] { "全体", "カメラ", "見回し", "フィールド" },
                SettingsLayout.Tabs.Select(tab => tab.Title));
            Assert.Equal(new[] { "General", "Camera", "Look", "Field" },
                SettingsLayout.Tabs.Select(tab => tab.Section));
            Assert.Equal(new[] { 7, 13, 4, 3 },
                SettingsLayout.Tabs.Select(tab => tab.Rows.Count));
            Assert.All(SettingsLayout.Tabs, tab =>
                Assert.All(tab.Rows.Where(row => row.Section != "Window"),
                    row => Assert.Equal(tab.Section, row.Section)));
        }

        [Theory]
        [InlineData("General", "ToggleKey")]
        [InlineData("General", "Enabled")]
        [InlineData("Field", "Enabled")]
        [InlineData("Head", "HideHead")]
        public void 廃止した項目は表に含めない(string section, string key)
        {
            Assert.DoesNotContain(SettingsLayout.Tabs.SelectMany(tab => tab.Rows),
                row => row.Section == section && row.Key == key);
        }

        [Theory]
        [InlineData("General", "AdvEnabled", true)]
        [InlineData("General", "RomanceEnabled", true)]
        [InlineData("General", "FieldEnabled", true)]
        [InlineData("General", "ToggleFirstPersonKey", true)]
        [InlineData("General", "ResetLookKey", true)]
        [InlineData("Window", "ToggleKey", true)]
        [InlineData("Window", "UIScale", true)]
        [InlineData("Window", "X", true)]
        [InlineData("Camera", "FieldOfView", false)]
        [InlineData("Field", "PitchLimit", false)]
        public void リセットでは一人称の有効状態とキーとウィンドウ設定を残す(
            string section, string key, bool expected)
        {
            Assert.Equal(expected, SettingsLayout.IsKeptOnReset(new Row(section, key, "表示名")));
        }
    }
}
