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
                // Paused on the pause drawer, whose setup rows are practice's menu.
                menu = PauseMenuOpen,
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
            if (Session != null) Practice?.EmbeddedRestart();
        }

        // The embedded player is the practice scene alone: there is no normal play to switch to, so the
        // pause drawer loses the mode-switch row (PlayScene.ModeSwitch.cs's AddModeSwitch is not called).
        void RemoveModeSwitch()
        {
            if (pauseMenu != null) pauseMenu.HideModeSwitch();
        }

        public void EmbeddedStop()
        {
            HaltPlayback();
            enabled = false;
        }
    }
}
