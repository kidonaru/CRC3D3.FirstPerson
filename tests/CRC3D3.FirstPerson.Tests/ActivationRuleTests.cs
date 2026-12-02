using CRC3D3.FirstPerson;
using Xunit;

namespace CRC3D3.FirstPerson.Tests;

public class ActivationRuleTests
{
    [Theory]
    //          enabled adv    gameFps photo  hasMan lookOnly
    [InlineData(true,   true,  false,  false, true,  true,  ViewMode.ManEyes)]   // 主人公がいれば主人公を優先
    [InlineData(true,   true,  false,  false, true,  false, ViewMode.ManEyes)]
    [InlineData(true,   true,  false,  false, false, true,  ViewMode.LookOnly)]  // 体が無い場面
    [InlineData(true,   true,  false,  false, false, false, ViewMode.None)]      // 見回しだけを設定で切っている
    [InlineData(false,  true,  false,  false, true,  true,  ViewMode.None)]      // OFF
    [InlineData(true,   false, false,  false, true,  true,  ViewMode.None)]      // ADV 外
    [InlineData(true,   true,  true,   false, true,  true,  ViewMode.None)]      // ゲーム自身の一人称モード中
    [InlineData(true,   true,  false,  true,  true,  true,  ViewMode.None)]      // 撮影モード中
    [InlineData(true,   true,  false,  true,  false, true,  ViewMode.None)]      // 撮影モード中は見回しだけの目線にもしない
    public void Decide(bool enabled, bool adv, bool gameFps, bool photo, bool hasMan, bool lookOnly, ViewMode expected)
        => Assert.Equal(expected, ActivationRule.Decide(enabled, adv, gameFps, photo, hasMan, lookOnly));

    [Theory]
    //          adv    romance romanceMode
    [InlineData(true,  false,  false, true)]    // ロマンスモード外は ADV の設定に従う
    [InlineData(false, true,   false, false)]
    [InlineData(true,  false,  true,  false)]   // ロマンスモード中はロマンスの設定に従う
    [InlineData(false, true,   true,  true)]
    public void IsEnabled(bool adv, bool romance, bool romanceMode, bool expected)
        => Assert.Equal(expected, ActivationRule.IsEnabled(adv, romance, romanceMode));

    [Theory]
    //          カメラまで 目の原点からの水平距離 上限
    [InlineData(2f,      30f,    10f, true)]    // 場面の中にいる
    [InlineData(10f,     30f,    10f, true)]    // 上限ちょうどは場面の中
    [InlineData(80f,     30f,    10f, false)]   // カメラから遠い（場面に出ていないキャラの置き場）
    [InlineData(2f,      0f,     10f, false)]   // 原点の真上に置かれている
    [InlineData(2f,      0.04f,  10f, false)]   // 待機モーションで原点から少しずれている
    [InlineData(2f,      0.6f,   10f, true)]    // 原点とみなす範囲の外
    public void IsManInScene(float distanceToCamera, float horizontalDistanceFromOrigin, float maxDistance, bool expected)
        => Assert.Equal(expected, ActivationRule.IsManInScene(distanceToCamera, horizontalDistanceFromOrigin, maxDistance));

    [Theory]
    //          adv    romance player
    [InlineData(true,  false,  false, ToggleTarget.Adv)]
    [InlineData(true,  false,  true,  ToggleTarget.Adv)]       // フィールドの会話中も ADV を切り替える
    [InlineData(true,  true,   true,  ToggleTarget.Romance)]
    [InlineData(false, false,  true,  ToggleTarget.Field)]
    [InlineData(false, true,   true,  ToggleTarget.Field)]     // ADV 外に残ったロマンスの状態は見ない
    [InlineData(false, false,  false, ToggleTarget.None)]      // タイトルなど
    public void DecideToggleTarget(bool adv, bool romance, bool player, ToggleTarget expected)
        => Assert.Equal(expected, ActivationRule.DecideToggleTarget(adv, romance, player));
}
