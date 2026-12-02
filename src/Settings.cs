using BepInEx.Configuration;
using UnityEngine;

namespace CRC3D3.FirstPerson
{
    internal sealed class Settings
    {
        public readonly ConfigEntry<bool> AdvEnabled;
        public readonly ConfigEntry<bool> RomanceEnabled;
        public readonly ConfigEntry<KeyboardShortcut> ToggleFirstPersonKey;
        public readonly ConfigEntry<KeyboardShortcut> ResetLookKey;
        public readonly ConfigEntry<float> FieldOfView;
        public readonly ConfigEntry<float> OffsetForward;
        public readonly ConfigEntry<float> OffsetUp;
        public readonly ConfigEntry<bool> FollowHeadRotation;
        public readonly ConfigEntry<bool> RomanceFollowHeadRotation;
        public readonly ConfigEntry<float> FollowSmoothTime;
        public readonly ConfigEntry<float> FollowOffSettleTime;
        public readonly ConfigEntry<float> StabilizeAngle;
        public readonly ConfigEntry<float> PositionSmoothTime;
        public readonly ConfigEntry<float> FocusStrength;
        public readonly ConfigEntry<float> FocusMaxAngle;
        public readonly ConfigEntry<float> MaxManDistance;
        public readonly ConfigEntry<float> Sensitivity;
        public readonly ConfigEntry<float> PitchLimit;
        public readonly ConfigEntry<float> ZoomSpeed;
        public readonly ConfigEntry<bool> HideHead;
        public readonly ConfigEntry<bool> LookAroundWithoutMan;
        public readonly ConfigEntry<bool> FieldEnabled;
        public readonly ConfigEntry<float> FieldPitchLimit;
        public readonly ConfigEntry<bool> FieldKeepCursorVisible;
        public readonly ConfigEntry<float> FieldPromptSmoothTime;

        public Settings(ConfigFile config)
        {
            AdvEnabled = config.Bind("General", "AdvEnabled", false, "ADV で主人公の目線にします。");
            RomanceEnabled = config.Bind("General", "RomanceEnabled", true,
                "ロマンスモードで主人公の目線にします。ロマンスモードの間は AdvEnabled ではなくこちらに従います。");
            ToggleFirstPersonKey = config.Bind("General", "ToggleFirstPersonKey", new KeyboardShortcut(KeyCode.F8),
                "いまの場面の一人称の ON / OFF を切り替えるキー。ADV では AdvEnabled、ロマンスモードでは RomanceEnabled、フィールドでは FieldEnabled を切り替えます。");
            ResetLookKey = config.Bind("General", "ResetLookKey", new KeyboardShortcut(KeyCode.V), "見回し量をリセットするキー。");
            FieldOfView = config.Bind("Camera", "FieldOfView", 35f,
                new ConfigDescription("一人称中の視野角（度）。", new AcceptableValueRange<float>(20f, 120f)));
            OffsetForward = config.Bind("Camera", "OffsetForward", 0f,
                new ConfigDescription("目の位置から前後へのずらし量（m）。", new AcceptableValueRange<float>(-0.5f, 0.5f)));
            OffsetUp = config.Bind("Camera", "OffsetUp", 0f,
                new ConfigDescription("目の位置から上下へのずらし量（m）。", new AcceptableValueRange<float>(-0.5f, 0.5f)));
            FollowHeadRotation = config.Bind("Camera", "FollowHeadRotation", false, "ADV で、主人公の頭の向きに追従します。ロマンスモードの間は RomanceFollowHeadRotation に従います。");
            RomanceFollowHeadRotation = config.Bind("Camera", "RomanceFollowHeadRotation", false,
                "ロマンスモードで、主人公の頭の向きに追従します。");
            FollowSmoothTime = config.Bind("Camera", "FollowSmoothTime", 0.2f,
                new ConfigDescription("頭の向きへの追従のなめらかさ（秒）。0 で即時に追従します。", new AcceptableValueRange<float>(0f, 2f)));
            FollowOffSettleTime = config.Bind("Camera", "FollowOffSettleTime", 1f,
                new ConfigDescription("頭の向きに追従しない間、一人称に入った直後・場面転換・カメラのカットのあとこの時間（秒）は頭の向きを取り直し続け、そのあと固定します。姿勢が付く前の仮の向きで固定されるのを防ぎます。", new AcceptableValueRange<float>(0f, 5f)));
            StabilizeAngle = config.Bind("Camera", "StabilizeAngle", 4f,
                new ConfigDescription("頭の向きの揺れをこの角度（度）まで無視し、超えたときだけ追従します。0 で揺れもそのまま追います。", new AcceptableValueRange<float>(0f, 20f)));
            PositionSmoothTime = config.Bind("Camera", "PositionSmoothTime", 0.1f,
                new ConfigDescription("目の位置への追従のなめらかさ（秒）。0 で即時に追従します。", new AcceptableValueRange<float>(0f, 1f)));
            FocusStrength = config.Bind("Camera", "FocusStrength", 0.5f,
                new ConfigDescription("向きを、話しているキャラの顔へ寄せる強さ。0 で頭の向きのまま、1 で話者の顔を正面にします。", new AcceptableValueRange<float>(0f, 1f)));
            FocusMaxAngle = config.Bind("Camera", "FocusMaxAngle", 60f,
                new ConfigDescription("話者の顔への向きが頭の向きからこの角度（度）より離れているときは寄せません。横に並んだ相手へ半分だけ寄せて、どちらでもない向きを映すのを防ぎます。180 で常に寄せます。", new AcceptableValueRange<float>(0f, 180f)));
            MaxManDistance = config.Bind("Camera", "MaxManDistance", 10f,
                new ConfigDescription("主人公の目がゲームのカメラからこの距離（m）より遠いと、体が無い場面として扱います。目がワールド原点の真上に置かれた主人公も同じ扱いです。", new AcceptableValueRange<float>(1f, 100f)));
            Sensitivity = config.Bind("Look", "Sensitivity", 2f,
                new ConfigDescription("右ドラッグで見回すときの感度。", new AcceptableValueRange<float>(0.1f, 10f)));
            PitchLimit = config.Bind("Look", "PitchLimit", 85f,
                new ConfigDescription("ADV とロマンスモードの一人称で、上下に向ける角度の限界（度）。頭の向きと見回し量を足した向きもこの角度で止めます。", new AcceptableValueRange<float>(30f, 89f)));
            ZoomSpeed = config.Bind("Look", "ZoomSpeed", 50f,
                new ConfigDescription("ホイールで拡大・縮小するときの速さ（ホイールの軸量 1 あたりの視野角の変化、度）。", new AcceptableValueRange<float>(1f, 200f)));
            HideHead = config.Bind("Camera", "HideHead", true, "主人公の頭を映さず、影だけを残します。");
            LookAroundWithoutMan = config.Bind("Look", "LookAroundWithoutMan", true, "主人公の体が無い場面でも、その場で見回せるようにします。");
            FieldEnabled = config.Bind("General", "FieldEnabled", true, "フィールドで主人公の目線にします。");
            FieldPitchLimit = config.Bind("Field", "PitchLimit", 80f,
                new ConfigDescription("フィールドの一人称で、上下に見回せる角度（度）。", new AcceptableValueRange<float>(30f, 89f)));
            FieldKeepCursorVisible = config.Bind("Field", "KeepCursorVisible", false,
                "フィールドで移動が始まるたびにゲームがカーソルをロックして消すのをやめ、表示したままにします（一人称かどうかに関係なく効きます）。F1 でのロックの切り替えは使えます。");
            FieldPromptSmoothTime = config.Bind("Field", "PromptSmoothTime", 0.1f,
                new ConfigDescription("フィールドの一人称で、「E 話しかける」などの操作案内が動くときのなめらかさ（秒）。0 で即時に動きます。", new AcceptableValueRange<float>(0f, 1f)));
        }
    }
}
