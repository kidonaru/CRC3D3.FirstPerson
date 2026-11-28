using System;

namespace CRC3D3.FirstPerson;

public struct LookAngles
{
    /// <summary>右を正とする見回しの水平角度（度）。AddInput 後は (-180, 180]。</summary>
    public float Yaw;

    /// <summary>下を正とする見回しの垂直角度（度）。AddInput 後は ±pitchLimit 以内。</summary>
    public float Pitch;

    /// <summary>ホイールで足した視野角のずらし量（度）。負で拡大。</summary>
    public float FovOffset;

    public const float MinFov = 10f;
    public const float MaxFov = 120f;

    /// <summary>マウスの移動量を見回し量に足す。pitchLimit（度）は上下の限界。</summary>
    public void AddInput(float mouseX, float mouseY, float sensitivity, float pitchLimit)
    {
        Yaw = NormalizeYaw(Yaw + mouseX * sensitivity);
        Pitch = ClampPitch(Pitch - mouseY * sensitivity, pitchLimit);
    }

    /// <summary>見回しの垂直角度を ±pitchLimit（度）に収める。</summary>
    public void LimitPitch(float pitchLimit)
    {
        Pitch = ClampPitch(Pitch, pitchLimit);
    }

    /// <summary>ホイール量で視野角をずらす。奥（正）で狭まる。baseFov と足した値が MinFov〜MaxFov に収まるよう止める。</summary>
    public void AddZoom(float wheel, float speed, float baseFov)
    {
        FovOffset = ClampFov(baseFov + FovOffset - wheel * speed) - baseFov;
    }

    public void Reset()
    {
        Yaw = 0f;
        Pitch = 0f;
        FovOffset = 0f;
    }

    /// <summary>
    /// 追う先の角度 goal を、目標 target との差が deadZone 以内なら据え置き、超えたら target から deadZone だけ手前へ寄せた値を返す（度、(-180, 180]）。
    /// </summary>
    public static float FollowWithDeadZone(float goal, float target, float deadZone)
    {
        var delta = NormalizeYaw(target - goal);
        if (Math.Abs(delta) <= deadZone)
            return NormalizeYaw(goal);
        return NormalizeYaw(target - Math.Sign(delta) * deadZone);
    }

    /// <summary>角度 from を to へ strength（0〜1）の割合だけ、近い回り方で寄せた値を返す（度、(-180, 180]）。</summary>
    public static float Blend(float from, float to, float strength)
    {
        return NormalizeYaw(from + NormalizeYaw(to - from) * strength);
    }

    /// <summary>基準の視野角にずらし量を足し、MinFov〜MaxFov に収めた値（度）。</summary>
    public static float ComposeFov(float baseFov, LookAngles offset)
    {
        return ClampFov(baseFov + offset.FovOffset);
    }

    private static float ClampFov(float fov)
    {
        return Math.Max(MinFov, Math.Min(MaxFov, fov));
    }

    /// <summary>基準角度と見回し量を合成する。単位は度で、yaw は (-180, 180]、pitch は ±pitchLimit 以内。</summary>
    public static (float yaw, float pitch) Compose(float baseYaw, float basePitch, LookAngles offset, float pitchLimit)
    {
        return (NormalizeYaw(baseYaw + offset.Yaw), ClampPitch(basePitch + offset.Pitch, pitchLimit));
    }

    private static float NormalizeYaw(float yaw)
    {
        yaw %= 360f;
        if (yaw <= -180f)
            return yaw + 360f;
        if (yaw > 180f)
            return yaw - 360f;
        return yaw;
    }

    private static float ClampPitch(float pitch, float pitchLimit)
    {
        return Math.Max(-pitchLimit, Math.Min(pitchLimit, pitch));
    }
}
