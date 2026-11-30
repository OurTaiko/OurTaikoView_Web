using UnityEngine;
namespace OurTaiko
{
    // OurTaikoView_Web: what the page reads and drives through WebPlayerBridge. The embedded player is
    // Play.Practice alone (PracticeMode, or ReplayMode watching a record).
    public sealed partial class PlayScene
    {
        bool IsReplay => Practice is ReplayMode;

        public object EmbeddedState()
        {
            var progress = Practice?.Progress;
            return new
            {
                paused = IsPaused, autoPlay, replay = IsReplay, time = SongTime,
                branch = Session?.CurrentBranch.ToString(), forcedBranch = Session?.ForcedBranch?.ToString(),
                stage = progress != null ? Practice.Stage.ToString() : null,
                good = Session?.Good ?? 0, bad = Session?.Bad ?? 0, score = Session?.Score ?? 0,
                position = progress?.Position ?? 0, first = progress?.First ?? 0, speed = progress?.Speed ?? 1,
                drumVolume = Mathf.RoundToInt(SettingManager.EnsureInstance().Settings.audio.volume.drum * 100),
                // The background movie: whether a frame of it is on screen, and how far in it is (-1: none open).
                movie = movie != null && movie.IsShowing,
                moviePosition = movie != null && movie.HasMovie && movie.player.IsPrepared ? movie.player.Position : -1,
            };
        }

        public void EmbeddedPause()
        {
            if (Session != null) Practice?.EmbeddedPause();
        }

        public void EmbeddedStart()
        {
            if (Session == null) return;
            // A page's start is not the drum press that opened the menu this frame.
            pauseOpenedFrame = -1;
            Practice?.EmbeddedStart();
        }

        public void EmbeddedRestart()
        {
            if (Session == null) return;
            if (pausePanel.activeSelf) { pausePanel.SetActive(false); RestorePads(); }
            Practice?.EmbeddedRestart();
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
            HaltPlayback();
            enabled = false;
        }
    }
}
