namespace CRC3D3.FirstPerson
{
    public static class InputBlockRule
    {
        public static bool ShouldBlockMouse(bool windowShown, bool mouseOverAnyWindow, bool pressStartedOnWindow)
        {
            return windowShown && (mouseOverAnyWindow || pressStartedOnWindow);
        }

        public static bool ShouldBlockGameKeys(bool windowShown, bool textFieldFocused)
        {
            return windowShown && textFieldFocused;
        }
    }
}
