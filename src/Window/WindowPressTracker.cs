namespace CRC3D3.FirstPerson
{
    /// <summary>
    /// 押下の開始位置を、すべてのボタンを離したフレームまで保持する。
    /// 同じフレーム番号では最初の呼び出しの結果を返す。
    /// </summary>
    public sealed class WindowPressTracker
    {
        private bool _hasFrame;
        private int _frame;
        private bool _wasHeld;
        private bool _startedOnWindow;
        private bool _result;

        public bool Update(int frame, bool anyButtonHeld, bool mouseOverWindow)
        {
            if (_hasFrame && _frame == frame)
                return _result;

            if (anyButtonHeld && !_wasHeld)
                _startedOnWindow = mouseOverWindow;

            _result = (anyButtonHeld || _wasHeld) && _startedOnWindow;
            _wasHeld = anyButtonHeld;
            _frame = frame;
            _hasFrame = true;
            return _result;
        }
    }
}
