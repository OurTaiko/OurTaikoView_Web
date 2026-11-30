namespace OurTaiko
{
    // OurTaikoView_Web: the page drives practice through the bridge (PlayScene.Embedded.cs) besides the
    // drum and the keys. These are the menu's own steps, reached without its input guards.
    public partial class PracticeMode
    {
        // As the pause key: an attempt that is playing stops on the menu where it is (the timing review
        // shows it); one still scrolling back to its lead-in is called off there too.
        internal void EmbeddedPause()
        {
            if (Progress == null || scene.IsFinished || scene.IsPaused && !rewinding) return;
            if (!scene.IsPaused) AttemptStopped?.Invoke(scene.Session);
            Pause(false);
        }

        // The menu's confirm on its last page: the attempt starts from the cursor's measure at the
        // chosen speed, whichever page the menu was on.
        internal void EmbeddedStart()
        {
            if (Progress == null || !scene.IsPaused || scene.IsFinished || scene.PauseMenuOpen || rewinding) return;
            Stage = PracticeStage.Speed;
            Confirm();
        }

        // As the pause menu's restart: the attempt is thrown away and the menu returns to the first
        // measure. The caller has closed the pause menu if it was open.
        internal void EmbeddedRestart()
        {
            if (Progress == null) return;
            AttemptCleared?.Invoke();
            furthest = 0;
            ResetAttempt(Progress.Target);
            Pause(true);
        }
    }
}
