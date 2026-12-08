namespace OurTaiko
{
    // OurTaikoView_Web has no settings overlay. Of the game's SettingsOverlay it keeps the held-key
    // timing the pause drawer's arrows repeat with (PauseMenuButton), unchanged.
    public static class SettingsOverlay
    {
        // Seconds a key or stepper is held before it starts to repeat.
        public const float RepeatDelay = 0.35f;
        // Seconds between repeats after a key or stepper has been held this long.
        public static float RepeatInterval(float heldFor) => heldFor > 1.5f ? 0.025f : heldFor > 0.8f ? 0.05f : 0.09f;
    }
}
