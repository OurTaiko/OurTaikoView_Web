namespace OurTaiko
{
    // OurTaikoView_Web: the page's chart is played in the practice scene (WebPlayerBridge), as the
    // request it built; null clears it when the page closes the player.
    public sealed partial class SceneSwitcher
    {
        public void ConfigureEmbedded(PlayRequest request)
        {
            PracticeMode = true;
            if (request != null) Select(request);
            else { Request = null; practiceEntry = null; }
        }
    }
}
