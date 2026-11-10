using System.Collections;
using System.Linq;
using NUnit.Framework;
using OurTaiko.Online;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace OurTaiko.Tests
{
    // OurTaikoPlay's ReplayFlowTests, started the way the embedded player starts a chart (the game's
    // test goes through the menu scene and SceneSwitcher.Play, which this project does not build):
    // the practice scene shows a recorded play (SceneSwitcher.Replay), the record strikes the drum,
    // and opening it at a later measure starts with what the play had by then.
    public sealed class EmbeddedReplayFlowTests
    {
        [UnityTest]
        public IEnumerator ARecordedPlayIsShownAgainAndOpensPartWayWithItsScore()
        {
            const string tja = "TITLE:Replay\nBPM:240\nCOURSE:Oni\nLEVEL:1\n#START\n1212,\n1212,\n1212,\n1212,\n#END";
            var song = ScriptableObject.CreateInstance<SongDefinition>(); song.name = "Replay Test";
            song.chart = new TextAsset(tja);
            song.music = AudioClip.Create("Replay test", 44100 * 8, 1, 44100, false);
            // あべこべ: the record's presses are the swapped colours. The fifth note is left alone, and the
            // last is hit 40 ms late (可).
            var notes = TjaParser.Parse(tja).Notes;
            var record = new PlayRecord { Inverse = true };
            for (int i = 0; i < notes.Count; i++)
                if (i != 4) record.Inputs.Add((notes[i].Time * 1000 + (i == notes.Count - 1 ? 40 : 0), PlayRecord.TypeOf(!notes[i].IsKa, i % 2 == 1)));
            record = PlayRecord.FromJson(record.ToJson());
            try
            {
                var bridge = WebPlayerBridge.Instance;
                Assert.That(bridge, Is.Not.Null);
                typeof(WebPlayerBridge).GetProperty(nameof(WebPlayerBridge.Song)).SetValue(bridge, song);
                var switcher = SceneSwitcher.EnsureInstance();
                // ConfigureEmbedded selects the song, which clears an earlier replay; the record follows it.
                switcher.ConfigureEmbedded(song, "Oni", false);
                switcher.Replay = record;
                yield return SceneManager.LoadSceneAsync(SceneSwitcher.PracticeScene);
                var play = Object.FindFirstObjectByType<PlayScene>();
                yield return Waits.Until(() => play.Practice != null && play.IsPaused && !switcher.IsInputBlocked);
                yield return null;
                Assert.That(play.IsReplay, Is.True);
                Assert.That(play.Session.Chart.Notes.Select(n => n.IsKa), Is.EqualTo(notes.Select(n => !n.IsKa)), "The record's options rebuilt the chart.");
                Assert.That(play.Session.ForcedBranch, Is.Null);
                Assert.That(play.PracticeStage, Is.EqualTo(PracticeStage.Measure));
                Assert.That(play.drumPad == null || !play.drumPad.gameObject.activeSelf, Is.True, "Nobody plays a replay.");

                PlaySession ended = null;
                play.PracticeAttemptStopped += attempt => ended = attempt;
                // Outside a browser the bridge logs what it would post to the page.
                string finished = null;
                Application.LogCallback read = (message, _, _) => { if (message.Contains("\"type\":\"finished\"")) finished = message; };
                Application.logMessageReceived += read;
                play.ConfirmPractice(); yield return null; yield return null;
                Assert.That(play.ChoosingPracticeSpeed, Is.True);
                play.ConfirmPractice();
                yield return Waits.Until(() => !play.IsPaused);
                int sounds = play.DrumSounds;
                yield return Waits.Until(() => ended != null, seconds: 40);
                Assert.That((ended.Good, ended.Ok, ended.Bad), Is.EqualTo((14, 1, 1)));
                Application.logMessageReceived -= read;
                Assert.That(finished, Does.Contain("\"payload\":{\"replay\":{\"score\":" + ended.Score + ",\"good\":14,\"ok\":1,\"bad\":1,"), "The page is told how the replay came out.");
                Assert.That(Newtonsoft.Json.JsonConvert.SerializeObject(play.EmbeddedState()), Does.Contain("\"replay\":true"));
                Assert.That(ended.MaxCombo, Is.EqualTo(11));
                Assert.That(ended.TimingOffsetMs(notes.Count - 1), Is.EqualTo(40).Within(0.01), "The offsets are the play's own.");
                Assert.That(play.DrumSounds - sounds, Is.EqualTo(15), "One drum sound a recorded press.");

                // Back at the first measure, paused. The third measure opens with the measures before it judged.
                yield return Waits.Until(() => play.IsPaused && play.PracticeStage == PracticeStage.Measure);
                yield return null;
                play.MovePractice(1); yield return null; play.MovePractice(1); yield return null;
                play.ConfirmPractice(); yield return null; yield return null;
                play.ConfirmPractice();
                yield return Waits.Until(() => !play.IsPaused);
                // Playback starts in the lead-in before that measure, with what the play had there.
                Assert.That(play.Session.Good, Is.InRange(1, 7));
                Assert.That(play.Session.Score, Is.GreaterThan(0));
                ended = null;
                yield return Waits.Until(() => ended != null, seconds: 40);
                Assert.That((ended.Good, ended.Ok, ended.Bad, ended.MaxCombo), Is.EqualTo((14, 1, 1, 11)));
            }
            finally
            {
                if (WebPlayerBridge.Instance != null) WebPlayerBridge.Instance.Exit();
                Object.Destroy(song.music);
                Object.Destroy(song.chart);
                Object.Destroy(song);
            }
        }

        // The embedded player has no normal play to switch to: its pause menu is Resume, Restart and Back.
        [UnityTest]
        public IEnumerator ThePauseMenuOffersNoModeSwitch()
        {
            var song = ScriptableObject.CreateInstance<SongDefinition>(); song.name = "Mode Switch Test";
            song.chart = new TextAsset("TITLE:Menu\nBPM:240\nCOURSE:Oni\nLEVEL:1\n#START\n1212,\n#END");
            song.music = AudioClip.Create("Menu test", 44100 * 4, 1, 44100, false);
            try
            {
                typeof(WebPlayerBridge).GetProperty(nameof(WebPlayerBridge.Song)).SetValue(WebPlayerBridge.Instance, song);
                var switcher = SceneSwitcher.EnsureInstance();
                switcher.ConfigureEmbedded(song, "Oni", false);
                yield return SceneManager.LoadSceneAsync(SceneSwitcher.PracticeScene);
                var play = Object.FindFirstObjectByType<PlayScene>();
                yield return Waits.Until(() => play.Practice != null && play.IsPaused && !switcher.IsInputBlocked);
                var menu = play.pauseMenu;
                Assert.That(menu.modeSwitch.gameObject.activeSelf, Is.False);
                Assert.That(menu.buttons, Has.Length.EqualTo(3));
                Assert.That(menu.buttons, Has.None.SameAs(menu.modeSwitch));
                var places = menu.buttons.Select(b => ((RectTransform)b.transform).anchoredPosition.y).ToArray();
                Assert.That(places[0] - places[1], Is.EqualTo(places[1] - places[2]).Within(0.01f), "The remaining buttons are evenly spaced.");
            }
            finally
            {
                if (WebPlayerBridge.Instance != null) WebPlayerBridge.Instance.Exit();
                Object.Destroy(song.music);
                Object.Destroy(song.chart);
                Object.Destroy(song);
            }
        }
    }
}
