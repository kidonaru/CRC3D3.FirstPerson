namespace CRC3D3.FirstPerson;

public enum ViewMode
{
    None,
    ManEyes,
    LookOnly
}

public enum ToggleTarget
{
    None,
    Adv,
    Romance,
    Field
}

public static class ActivationRule
{
    /// <summary>目がワールド原点の真上に置かれているとみなす水平距離（m）。</summary>
    public const float OriginRadius = 0.5f;

    /// <summary>
    /// 主人公がいまの場面に出ているか。目がゲームのカメラから maxDistance（m）より遠い、または原点の真上にあるなら false。
    /// horizontalDistanceFromOrigin は目の位置の、原点からの水平（XZ 平面）距離。
    /// </summary>
    public static bool IsManInScene(float distanceToCamera, float horizontalDistanceFromOrigin, float maxDistance)
    {
        return horizontalDistanceFromOrigin > OriginRadius && distanceToCamera <= maxDistance;
    }

    /// <summary>ADV の一人称を使ってよいか。ロマンスモードの間は romanceEnabled、それ以外は advEnabled に従う。</summary>
    public static bool IsEnabled(bool advEnabled, bool romanceEnabled, bool romanceMode)
    {
        return romanceMode ? romanceEnabled : advEnabled;
    }

    /// <summary>
    /// 切り替えキーで ON / OFF する設定を、いまの場面から選ぶ。ADV 中はロマンスモードかどうかで分け、
    /// ADV 外でフィールドの主人公がいればフィールド、どちらでもなければ None。
    /// </summary>
    public static ToggleTarget DecideToggleTarget(bool advRunning, bool romanceMode, bool hasFieldPlayer)
    {
        if (advRunning)
            return romanceMode ? ToggleTarget.Romance : ToggleTarget.Adv;
        return hasFieldPlayer ? ToggleTarget.Field : ToggleTarget.None;
    }

    /// <summary>現在のフレームで適用する目線を返す。主人公がいる場合は ManEyes を優先する。撮影モード中は None。</summary>
    public static ViewMode Decide(bool enabled, bool advRunning, bool gameFpsActive, bool photoMode,
                                  bool hasMan, bool lookAroundWithoutMan)
    {
        if (!enabled || !advRunning || gameFpsActive || photoMode)
            return ViewMode.None;
        if (hasMan)
            return ViewMode.ManEyes;
        return lookAroundWithoutMan ? ViewMode.LookOnly : ViewMode.None;
    }
}
