using CRC3D3.FirstPerson;
using Xunit;

namespace CRC3D3.FirstPerson.Tests;

public class LookAnglesTests
{
    [Fact]
    public void AddInput_右へ動かすとYawが増え上へ動かすとPitchが減る()
    {
        var look = new LookAngles();

        look.AddInput(10f, 5f, 2f, 85f);

        Assert.Equal(20f, look.Yaw, 3);
        Assert.Equal(-10f, look.Pitch, 3);
    }

    [Fact]
    public void AddInput_Pitchは上下の限界で止まる()
    {
        var look = new LookAngles();

        look.AddInput(0f, -1000f, 1f, 60f);
        Assert.Equal(60f, look.Pitch, 3);

        look.AddInput(0f, 5000f, 1f, 60f);
        Assert.Equal(-60f, look.Pitch, 3);
    }

    [Theory]
    [InlineData(80f, 30f, 30f)]
    [InlineData(-80f, 30f, -30f)]
    [InlineData(20f, 30f, 20f)]
    public void LimitPitch_Pitchを限界の内側に収める(float pitch, float pitchLimit, float expected)
    {
        var look = new LookAngles { Yaw = 10f, Pitch = pitch };

        look.LimitPitch(pitchLimit);

        Assert.Equal(expected, look.Pitch, 3);
        Assert.Equal(10f, look.Yaw, 3);
    }

    [Theory]
    [InlineData(190f, -170f)]     // 右へ半周を超える
    [InlineData(-190f, 170f)]     // 左へ半周を超える
    [InlineData(180f, 180f)]      // 境界は 180 側に寄せる
    [InlineData(-180f, 180f)]
    [InlineData(750f, 30f)]       // 複数周
    public void AddInput_Yawは範囲内に正規化される(float input, float expected)
    {
        var look = new LookAngles();

        look.AddInput(input, 0f, 1f, 85f);

        Assert.Equal(expected, look.Yaw, 3);
    }

    [Fact]
    public void Reset_見回し量が0に戻る()
    {
        var look = new LookAngles();
        look.AddInput(30f, 30f, 1f, 85f);

        look.Reset();

        Assert.Equal(0f, look.Yaw);
        Assert.Equal(0f, look.Pitch);
    }

    [Fact]
    public void Compose_基準と見回し量を足しYawを正規化する()
    {
        var look = new LookAngles { Yaw = 20f, Pitch = 10f };

        var angles = LookAngles.Compose(170f, 5f, look, 85f);

        Assert.Equal(-170f, angles.yaw, 3);
        Assert.Equal(15f, angles.pitch, 3);
    }

    [Theory]
    [InlineData(60f, 60f, 85f, 85f)]
    [InlineData(-60f, -60f, 85f, -85f)]
    [InlineData(40f, 20f, 45f, 45f)]
    [InlineData(-40f, -20f, 45f, -45f)]
    public void Compose_合計のPitchも限界で止まる(float basePitch, float offsetPitch, float pitchLimit, float expected)
        => Assert.Equal(expected, LookAngles.Compose(0f, basePitch, new LookAngles { Pitch = offsetPitch }, pitchLimit).pitch, 3);

    [Fact]
    public void AddZoom_ホイールを奥へ回すとFOVが狭まり手前へ回すと広がる()
    {
        var look = new LookAngles();

        look.AddZoom(0.1f, 50f, 60f);
        Assert.Equal(-5f, look.FovOffset, 3);

        look.AddZoom(-0.3f, 50f, 60f);
        Assert.Equal(10f, look.FovOffset, 3);
    }

    [Theory]
    [InlineData(10f, -50f)]      // 狭める側は MinFov で止まる（60 → 10）
    [InlineData(-10f, 60f)]      // 広げる側は MaxFov で止まる（60 → 120）
    public void AddZoom_基準と足したFOVは範囲内で止まる(float wheel, float expected)
    {
        var look = new LookAngles();

        look.AddZoom(wheel, 50f, 60f);

        Assert.Equal(expected, look.FovOffset, 3);
    }

    [Fact]
    public void Reset_FOVのずらし量も0に戻る()
    {
        var look = new LookAngles();
        look.AddZoom(0.1f, 50f, 60f);

        look.Reset();

        Assert.Equal(0f, look.FovOffset);
    }

    [Theory]
    [InlineData(10f, 12f, 4f, 10f)]      // 不感帯の内側では追う先を動かさない
    [InlineData(10f, 6f, 4f, 10f)]
    [InlineData(10f, 20f, 4f, 16f)]      // 外側では、目標から不感帯の幅だけ手前まで動かす
    [InlineData(10f, 0f, 4f, 4f)]
    [InlineData(170f, -170f, 4f, -174f)] // ±180 をまたいでも近い側で比べる
    [InlineData(10f, 20f, 0f, 20f)]      // 幅 0 なら目標そのもの
    public void FollowWithDeadZone_小さな揺れを無視して大きな動きだけ追う(float goal, float target, float deadZone, float expected)
        => Assert.Equal(expected, LookAngles.FollowWithDeadZone(goal, target, deadZone), 3);

    [Theory]
    [InlineData(0f, 20f, 0.5f, 10f)]       // 半分だけ寄せる
    [InlineData(0f, 20f, 0f, 0f)]          // 強さ 0 なら元のまま
    [InlineData(0f, 20f, 1f, 20f)]         // 強さ 1 なら寄せる先そのもの
    [InlineData(170f, -170f, 0.5f, 180f)]  // ±180 をまたいでも近い側へ寄せる
    public void Blend_寄せる先へ強さの割合だけ近づける(float from, float to, float strength, float expected)
        => Assert.Equal(expected, LookAngles.Blend(from, to, strength), 3);

    [Theory]
    [InlineData(35f, -5f, 30f)]
    [InlineData(35f, -40f, 10f)]   // 基準が変わって範囲外になっても MinFov で止まる
    [InlineData(100f, 40f, 120f)]
    public void ComposeFov_基準にずらし量を足して範囲内に収める(float baseFov, float offset, float expected)
        => Assert.Equal(expected, LookAngles.ComposeFov(baseFov, new LookAngles { FovOffset = offset }), 3);
}
