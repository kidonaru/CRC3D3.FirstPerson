using System;
using System.Collections.Generic;

namespace CRC3D3.FirstPerson
{
    public static class SettingsLayout
    {
        public static IReadOnlyList<Tab> Tabs { get; } = Array.AsReadOnly(new[]
        {
            new Tab("全体", "General",
                new Row("General", "AdvEnabled", "ADV で有効にする"),
                new Row("General", "RomanceEnabled", "ロマンスモードで有効にする"),
                new Row("General", "FieldEnabled", "フィールドで有効にする"),
                new Row("General", "ToggleFirstPersonKey", "一人称の切り替えキー"),
                new Row("General", "ResetLookKey", "見回しのリセットキー"),
                new Row("Window", "ToggleKey", "開閉キー"),
                new Row("Window", "UIScale", "UI の倍率")),
            new Tab("カメラ", "Camera",
                new Row("Camera", "FieldOfView", "視野角"),
                new Row("Camera", "OffsetForward", "目の位置から前後へのずらし量"),
                new Row("Camera", "OffsetUp", "目の位置から上下へのずらし量"),
                new Row("Camera", "FollowHeadRotation", "ADV で主人公の頭の向きに追従する"),
                new Row("Camera", "RomanceFollowHeadRotation", "ロマンスモードで主人公の頭の向きに追従する"),
                new Row("Camera", "FollowSmoothTime", "頭の向きへの追従のなめらかさ"),
                new Row("Camera", "FollowOffSettleTime", "追従しないとき向きを取り直し続ける時間"),
                new Row("Camera", "StabilizeAngle", "頭の揺れを無視する幅"),
                new Row("Camera", "PositionSmoothTime", "目の位置への追従のなめらかさ"),
                new Row("Camera", "FocusStrength", "話者の顔へ向きを寄せる強さ"),
                new Row("Camera", "FocusMaxAngle", "話者へ寄せる頭の向きからの最大角度"),
                new Row("Camera", "MaxManDistance", "主人公の目とカメラの最大距離"),
                new Row("Camera", "HideHead", "主人公の頭を映さず影だけ残す")),
            new Tab("見回し", "Look",
                new Row("Look", "Sensitivity", "右ドラッグの見回し感度"),
                new Row("Look", "PitchLimit", "上下に向ける角度の限界"),
                new Row("Look", "ZoomSpeed", "ホイールの拡大・縮小の速さ"),
                new Row("Look", "LookAroundWithoutMan", "主人公の体が無くてもその場で見回す")),
            new Tab("フィールド", "Field",
                new Row("Field", "PitchLimit", "上下に見回せる角度"),
                new Row("Field", "KeepCursorVisible", "移動中もカーソルを表示する"),
                new Row("Field", "PromptSmoothTime", "操作案内の動きのなめらかさ"))
        });

        public static bool IsKeptOnReset(Row row)
        {
            return row.Section == "Window" ||
                (row.Section == "General" && (row.Key == "AdvEnabled" || row.Key == "RomanceEnabled" || row.Key == "FieldEnabled" || row.Key == "ToggleFirstPersonKey" || row.Key == "ResetLookKey"));
        }
    }

    public sealed class Tab
    {
        public string Title { get; }
        public string Section { get; }
        public IReadOnlyList<Row> Rows { get; }

        public Tab(string title, string section, params Row[] rows)
        {
            Title = title;
            Section = section;
            Rows = Array.AsReadOnly((Row[])rows.Clone());
        }
    }

    public sealed class Row
    {
        public string Section { get; }
        public string Key { get; }
        public string Label { get; }

        public Row(string section, string key, string label)
        {
            Section = section;
            Key = key;
            Label = label;
        }
    }
}
