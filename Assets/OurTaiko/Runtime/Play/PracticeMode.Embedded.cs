namespace OurTaiko
{
    // OurTaikoView_Web: the page drives practice through the bridge (PlayScene.Embedded.cs) besides the
    // drum and the keys. These are the pause drawer's own steps, reached without its input guards.
    public partial class PracticeMode
    {
        // As the pause key: an attempt that is playing stops on the drawer where it is (the timing
        // review shows it); one still scrolling back to its lead-in is called off there too.
        internal void EmbeddedPause()
        {
            if (Progress == null || scene.IsFinished || scene.IsPaused && !rewinding) return;
            if (!scene.IsPaused) AttemptStopped?.Invoke(scene.Session);
            Pause(false);
        }

        // The drawer's Start Practice: the attempt starts from the cursor's measure at the chosen speed.
        internal void EmbeddedStart()
        {
            if (Progress == null || !scene.IsPaused || scene.IsFinished || rewinding) return;
            Resume();
        }

        // As the drawer's restart, also while an attempt plays: the attempt is thrown away and the
        // drawer opens (or stays open) on the first measure.
        internal void EmbeddedRestart()
        {
            if (Progress == null || scene.IsFinished) return;
            AttemptCleared?.Invoke();
            furthest = 0;
            ResetAttempt(Progress.Target);
            Pause(true);
        }
    }
}
