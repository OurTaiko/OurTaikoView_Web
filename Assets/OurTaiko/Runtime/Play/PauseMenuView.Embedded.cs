namespace OurTaiko
{
    // OurTaikoView_Web: the embedded player is practice alone, so the drawer has no mode-switch row
    // (the game greys it out where it is not offered; here it is never offered).
    public sealed partial class PauseMenuView
    {
        public void HideModeSwitch()
        {
            if (!built) Build();
            modeRow.Shown = false;
            Layout();
        }
    }
}
