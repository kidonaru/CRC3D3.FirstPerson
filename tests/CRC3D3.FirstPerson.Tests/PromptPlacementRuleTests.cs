using CRC3D3.FirstPerson;
using Xunit;

namespace CRC3D3.FirstPerson.Tests;

public class PromptPlacementRuleTests
{
    // 1920x1080 の画面に、基準点から左右 231px・上下 32.5px の枠を、端から 16px 内側へ収める
    // 基準点が動ける範囲は x: 247〜1673、y: 48.5〜1031.5、中心は (960, 540)
    private static (float X, float Y) Place(float x, float y, float depth, float width = 1920f)
        => PromptPlacementRule.Place(x, y, depth, width, 1080f, 231f, 231f, 32.5f, 32.5f, 16f);

    [Theory]
    //          x       y       depth  expectedX expectedY
    [InlineData(900f,   500f,   1f,    900f,     500f)]    // 画面内ならそのまま
    [InlineData(2035f,  456f,   1f,    1673f,    456f)]    // 右へはみ出すと右端で止まる
    [InlineData(-100f,  2000f,  1f,    247f,     1031.5f)] // 左上へはみ出すと角で止まる
    [InlineData(100f,   540f,   -1f,   1673f,    540f)]    // 後ろの対象は反転した点の逆側（右）の端へ
    [InlineData(860f,   440f,   -1f,   1451.5f,  1031.5f)] // 後ろの対象は中心からの方向を保って端へ
    [InlineData(960f,   540f,   -1f,   960f,     48.5f)]   // 真後ろは下端へ
    public void Place_KeepsPromptInScreen(float x, float y, float depth, float expectedX, float expectedY)
    {
        var (placedX, placedY) = Place(x, y, depth);
        Assert.Equal(expectedX, placedX, 2);
        Assert.Equal(expectedY, placedY, 2);
    }

    [Fact]
    public void Place_KeepsRearDirectionWithAsymmetricFrame()
    {
        var (placedX, placedY) = PromptPlacementRule.Place(950f, 540f, -1f, 1920f, 1080f,
            left: 100f, right: 300f, bottom: 32.5f, top: 32.5f, margin: 16f);
        Assert.Equal(1604f, placedX, 2);
        Assert.Equal(540f, placedY, 2);
    }

    [Fact]
    public void Place_CentersPromptWiderThanScreen()
    {
        var (placedX, _) = Place(0f, 540f, 1f, width: 100f);
        Assert.Equal(50f, placedX, 2);
    }
}
