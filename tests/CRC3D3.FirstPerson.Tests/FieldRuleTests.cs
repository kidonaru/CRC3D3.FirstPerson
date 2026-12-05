using CRC3D3.FirstPerson;
using Xunit;

namespace CRC3D3.FirstPerson.Tests;

public class FieldRuleTests
{
    [Theory]
    //          field  player adv    loading photo  otherFps ui     owns   tps
    [InlineData(true,  true,  false, false,  false, false,   false, false, true,  true)]   // 開始できる
    [InlineData(true,  true,  false, false,  false, false,   false, true,  false, true)]   // 開いた後はカメラモードが FPS
    [InlineData(false, true,  false, false,  false, false,   false, true,  false, false)]  // フィールドだけ OFF
    [InlineData(true,  false, false, false,  false, false,   false, false, true,  false)]  // プレイヤーがいない
    [InlineData(true,  true,  true,  false,  false, false,   false, true,  false, false)]  // ADV 中
    [InlineData(true,  true,  false, true,   false, false,   false, true,  false, false)]  // 読み込み中
    [InlineData(true,  true,  false, false,  true,  false,   false, true,  false, false)]  // フォトモード中
    [InlineData(true,  true,  false, false,  false, true,    false, false, true,  false)]  // ゲームの一人称が動いている
    [InlineData(true,  true,  false, false,  false, false,   true,  false, true,  false)]  // 受付などの画面が開いていると始めない
    [InlineData(true,  true,  false, false,  false, false,   true,  true,  false, false)]  // 一人称の最中に画面が開いたら解く
    [InlineData(true,  true,  false, false,  false, false,   false, false, false, false)]  // TPS 以外のカメラモード（Free など）
    public void ShouldBeActive(bool fieldEnabled, bool hasPlayer, bool adv, bool loading,
                               bool photo, bool otherFps, bool gameUiOpen, bool ownsFps, bool isFieldCameraMode,
                               bool expected)
        => Assert.Equal(expected, FieldRule.ShouldBeActive(fieldEnabled, hasPlayer, adv, loading,
                                                           photo, otherFps, gameUiOpen, ownsFps, isFieldCameraMode));

    [Theory]
    //          active samePl fpsMode orbitStopped expected
    [InlineData(true,  true,  true,   true,        false)] // 一人称のまま続ける
    [InlineData(false, true,  true,   true,        true)]  // 一人称にしておく場面でなくなった
    [InlineData(true,  false, true,   true,        true)]  // 主人公が替わった
    [InlineData(true,  true,  false,  true,        true)]  // 外からカメラモードを変えられた
    [InlineData(true,  true,  true,   false,       true)]  // エレベーターの後などで軌道カメラが動き出した
    public void ShouldStopOwned(bool active, bool samePlayer, bool isFpsMode, bool orbitStopped, bool expected)
        => Assert.Equal(expected, FieldRule.ShouldStopOwned(active, samePlayer, isFpsMode, orbitStopped));

    [Theory]
    //          input  blocked locked click  leftRot rightRot left   right
    [InlineData(false, false,  true,  false, true,   false,   false, false, false)] // メニューを開いている
    [InlineData(true,  true,   true,  false, true,   false,   false, false, false)] // ゲームが入力を止めている
    [InlineData(true,  false,  true,  false, true,   false,   false, false, true)]  // ロック中は動かすだけで見回す
    [InlineData(true,  false,  false, true,  true,   false,   true,  false, true)]  // 左ドラッグで回す設定
    [InlineData(true,  false,  false, true,  true,   false,   false, true,  false)] // 右は回さない設定
    [InlineData(true,  false,  false, true,  true,   false,   false, false, false)] // 押していない
    [InlineData(true,  false,  false, true,  false,  true,    false, true,  true)]  // 右ドラッグで回す設定
    [InlineData(true,  false,  false, false, true,   true,    true,  true,  false)] // ロック無しでドラッグ回転も無効
    public void CanLook(bool input, bool blocked, bool locked, bool click, bool leftRot, bool rightRot,
                        bool left, bool right, bool expected)
        => Assert.Equal(expected, FieldRule.CanLook(input, blocked, locked, click, leftRot, rightRot, left, right));

    [Theory]
    //          euler   signed
    [InlineData(0f,     0f)]
    [InlineData(10f,    10f)]
    [InlineData(350f,   -10f)]
    [InlineData(180f,   180f)]
    [InlineData(-30f,   -30f)]
    [InlineData(400f,   40f)]
    public void ToSignedAngle(float euler, float expected)
        => Assert.Equal(expected, FieldRule.ToSignedAngle(euler), 3);

    [Theory]
    //          current delta   limit  pitch  clamped
    [InlineData(0f,     10f,    80f,   10f,   false)]  // 範囲の中
    [InlineData(-70f,   -20f,   80f,   -80f,  true)]   // 上の限界で止まる
    [InlineData(-80f,   -120f,  80f,   -80f,  true)]   // 限界からさらに大きく上へ回しても下の限界へ飛ばない
    [InlineData(80f,    200f,   80f,   80f,   true)]   // 下も同じ
    [InlineData(-80f,   30f,    80f,   -50f,  false)]  // 限界から逆へは動かせる
    [InlineData(-85f,   2f,     80f,   -80f,  true)]   // 範囲の外から始まっても範囲に収める
    public void ApplyPitch(float current, float delta, float limit, float expectedPitch, bool expectedClamped)
    {
        var pitch = FieldRule.ApplyPitch(current, delta, limit, out var clamped);
        Assert.Equal(expectedPitch, pitch, 3);
        Assert.Equal(expectedClamped, clamped);
    }

    [Theory]
    //          current applied base   expected
    [InlineData(25f,    25f,    35f,   35f)]   // 前のフレームで当てた値のまま。基準はそのまま
    [InlineData(50f,    25f,    35f,   50f)]   // ゲームが視野角を変えた。その値を新しい基準にする
    [InlineData(25.00001f, 25f, 35f,   35f)]   // 浮動小数の誤差は変更とみなさない
    public void ResolveBaseFov(float current, float applied, float baseFov, float expected)
        => Assert.Equal(expected, FieldRule.ResolveBaseFov(current, applied, baseFov));

    [Theory]
    //          held   pressed wasDragging inScreen expected
    [InlineData(true,  true,   false,      true,    true)]   // 画面内で押した瞬間に始まる
    [InlineData(true,  true,   false,      false,   false)]  // 画面外で押した瞬間は始まらない
    [InlineData(true,  false,  false,      true,    false)]  // 画面外で押したまま画面内へ入っても始まらない
    [InlineData(true,  false,  true,       false,   true)]   // 始まった後は画面外でも続く
    [InlineData(true,  false,  true,       true,    true)]
    [InlineData(false, false,  true,       false,   false)]  // 離したら終わる
    [InlineData(false, false,  true,       true,    false)]
    public void UpdateDragging(bool held, bool pressed, bool wasDragging, bool inScreen, bool expected)
        => Assert.Equal(expected, FieldRule.UpdateDragging(held, pressed, wasDragging, inScreen));
}
