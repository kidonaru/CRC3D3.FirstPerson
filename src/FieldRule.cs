using System;

namespace CRC3D3.FirstPerson;

public static class FieldRule
{
    /// <summary>
    /// フィールドで一人称にしておくべきか。
    /// otherFpsActive はプラグインが開いていないゲームの一人称（グローバル FPSCamera か、他所が開いた CrcMove.FPSCamera）があること。
    /// gameUiOpen は受付やショップのような、ゲームの画面（常に出ている時計などを除く）が開いていること。
    /// ownsFps の間はカメラモードが FPS なので、isFieldCameraMode を見ない。
    /// </summary>
    public static bool ShouldBeActive(bool fieldEnabled, bool hasPlayer, bool advRunning,
                                      bool loading, bool photoMode, bool otherFpsActive, bool gameUiOpen,
                                      bool ownsFps, bool isFieldCameraMode)
    {
        if (!fieldEnabled || !hasPlayer || advRunning || loading || photoMode || otherFpsActive || gameUiOpen)
            return false;
        return ownsFps || isFieldCameraMode;
    }

    /// <summary>
    /// プラグインが開いている一人称を閉じるべきかを返す。
    /// orbitStopped はゲームの軌道カメラが止まっている（CameraMain.cameraType が Free）こと。
    /// </summary>
    public static bool ShouldStopOwned(bool active, bool samePlayer, bool isFpsMode, bool orbitStopped)
    {
        return !active || !samePlayer || !isFpsMode || !orbitStopped;
    }

    /// <summary>このフレームでマウスによる見回しを受け付けるか。フィールドの TPS カメラと同じ操作にそろえる。</summary>
    public static bool CanLook(bool inputEnabled, bool manualInputBlocked, bool cursorLocked, bool clickToRotate,
                               bool leftClickToRotate, bool rightClickToRotate, bool leftHeld, bool rightHeld)
    {
        if (!inputEnabled || manualInputBlocked)
            return false;
        if (cursorLocked)
            return true;
        return clickToRotate && ((leftClickToRotate && leftHeld) || (rightClickToRotate && rightHeld));
    }

    /// <summary>
    /// このフレームでドラッグによる見回しが続いているか。カーソルが画面内でボタンを押した瞬間（dragPressed）に始まり、
    /// 離すまではカーソルが画面の外にあっても続く。
    /// </summary>
    public static bool UpdateDragging(bool dragHeld, bool dragPressed, bool wasDragging, bool inScreen)
    {
        return dragHeld && (wasDragging || (dragPressed && inScreen));
    }

    /// <summary>
    /// ホイールでずらす前の基準の視野角（度）を返す。カメラの今の視野角 current が、前のフレームで当てた applied から
    /// 変わっていればゲームが変えたものとして current を新しい基準にし、変わっていなければ baseFov のままにする。
    /// </summary>
    public static float ResolveBaseFov(float current, float applied, float baseFov)
    {
        const float tolerance = 0.001f;
        return Math.Abs(current - applied) > tolerance ? current : baseFov;
    }

    /// <summary>Unity のオイラー角（度）を -180 より大きく 180 以下の角度に直す。</summary>
    public static float ToSignedAngle(float euler)
    {
        var angle = euler % 360f;
        if (angle > 180f)
            return angle - 360f;
        if (angle <= -180f)
            return angle + 360f;
        return angle;
    }

    /// <summary>
    /// 回転前の pitch（度、下向きが正）に delta を足し、±limit に収めた値を返す。
    /// 収めたとき clamped が true になる。
    /// </summary>
    public static float ApplyPitch(float currentPitch, float delta, float limit, out bool clamped)
    {
        var pitch = currentPitch + delta;
        clamped = pitch > limit || pitch < -limit;
        return Math.Clamp(pitch, -limit, limit);
    }
}
