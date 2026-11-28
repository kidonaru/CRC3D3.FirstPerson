using System;

namespace CRC3D3.FirstPerson;

/// <summary>「E 話しかける」などの操作案内を、一人称で画面の外へはみ出さない位置へ動かす計算。</summary>
public static class PromptPlacementRule
{
    /// <summary>
    /// 案内の基準点を、見える枠が画面の端から margin だけ内側に収まる位置へ動かして返す（px、左下原点）。
    /// (x, y, depth) は WorldToScreenPoint の結果で、depth が負ならカメラの後ろにある。
    /// left / right / bottom / top は、基準点から見える枠の各辺までの距離。
    /// カメラの前にある対象は軸ごとに端で止め、後ろにある対象は画面の中心から対象の方向へ伸ばした線が端に当たる位置へ置く。
    /// </summary>
    public static (float X, float Y) Place(float x, float y, float depth, float screenWidth, float screenHeight,
                                           float left, float right, float bottom, float top, float margin)
    {
        var (minX, maxX) = Range(margin + left, screenWidth - margin - right);
        var (minY, maxY) = Range(margin + bottom, screenHeight - margin - top);
        if (depth >= 0f)
            return (Math.Clamp(x, minX, maxX), Math.Clamp(y, minY, maxY));

        var centerX = (minX + maxX) * 0.5f;
        var centerY = (minY + maxY) * 0.5f;
        // 後ろの対象を軸ごとに止める案は採らない。WorldToScreenPoint は後ろの点を画面の中心について反転させるので、対象と逆の端に出る
        // 方向を可動範囲の中心から測る案は採らない。枠が基準点の左右で非対称だと画面の中心とずれ、方向が逆転しうる
        var dx = screenWidth * 0.5f - x;
        var dy = screenHeight * 0.5f - y;
        if (dx == 0f && dy == 0f)
            dy = -1f;
        var halfX = (maxX - minX) * 0.5f;
        var halfY = (maxY - minY) * 0.5f;
        var scale = Math.Min(dx != 0f ? halfX / Math.Abs(dx) : float.MaxValue,
                             dy != 0f ? halfY / Math.Abs(dy) : float.MaxValue);
        return (centerX + dx * scale, centerY + dy * scale);
    }

    private static (float Min, float Max) Range(float min, float max)
    {
        if (min <= max)
            return (min, max);
        var center = (min + max) * 0.5f;
        return (center, center);
    }
}
