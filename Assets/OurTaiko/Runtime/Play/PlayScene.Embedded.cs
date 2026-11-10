using UnityEngine;
namespace OurTaiko
{
    public sealed partial class PlayScene
    {
        public object EmbeddedState() => new { paused = IsPaused, autoPlay, replay = IsReplay, time = SongTime, branch = Session?.CurrentBranch.ToString(), forcedBranch = Session?.ForcedBranch?.ToString(), stage = Practice != null ? PracticeStage.ToString() : null,
            good = Session?.Good ?? 0, bad = Session?.Bad ?? 0, score = Session?.Score ?? 0,
            position = Practice?.Position ?? 0, first = Practice?.First ?? 0, speed = Practice?.Speed ?? 1,
            drumVolume = Mathf.RoundToInt(SettingManager.EnsureInstance().Settings.audio.volume.drum * 100),
            // The background movie: whether a frame of it is on screen, and how far in it is (-1: none open).
            movie = movie != null && movie.IsShowing, moviePosition = movie != null && movie.HasMovie && movie.player.IsPrepared ? movie.player.Position : -1 };
        public void EmbeddedPause()
        {
            // A start that is still scrolling back to its lead-in is cancelled as well.
            if (Session == null || IsFinished || IsPaused && !practiceRewinding) return;
            // As the pause key: an attempt that was playing stops here, for the timing review.
            if (!IsPaused) PracticeAttemptStopped?.Invoke(Session);
            PausePractice(false);
        }
        public void EmbeddedStart()
        {
            if (Session == null || !IsPaused || IsFinished || pausePanel.activeSelf) return;
            pauseOpenedFrame = -1;
            PracticeStage = PracticeStage.Speed;
            ConfirmPractice();
        }
        public void EmbeddedRestart()
        {
            if (Session == null) return;
            if (pausePanel.activeSelf) { pausePanel.SetActive(false); RestorePracticePads(); }
            PracticeAttemptCleared?.Invoke();
            PausePractice(true);
        }
        // The embedded player is the practice scene alone: there is no normal play to switch to, so the
        // pause menu loses the mode-switch button (PlayScene.ModeSwitch.cs's AddModeSwitch is not called).
        void RemoveModeSwitch()
        {
            if (pauseMenu == null || pauseMenu.modeSwitch == null) return;
            int index = System.Array.IndexOf(pauseMenu.buttons, pauseMenu.modeSwitch);
            if (index < 0) return;
            // The buttons below it move up one place each, so the list has no gap.
            for (int i = pauseMenu.buttons.Length - 1; i > index; i--)
                ((RectTransform)pauseMenu.buttons[i].transform).anchoredPosition = ((RectTransform)pauseMenu.buttons[i - 1].transform).anchoredPosition;
            pauseMenu.buttons = System.Array.FindAll(pauseMenu.buttons, button => button != pauseMenu.modeSwitch);
            pauseMenu.modeSwitch.gameObject.SetActive(false);
        }
        public void EmbeddedStop()
        {
            songClock.Pause(); IsPaused = true;
            music.StopAudio(); hitAudio.StopAudio();
            enabled = false;
        }
    }
}
