using System;
using System.Collections;
using System.Runtime.InteropServices;
using Newtonsoft.Json;
using UnityEngine;

namespace OurTaiko
{
    // The browser validates parent origin/source before delivering JSON here.
    public sealed partial class WebPlayerBridge : MonoBehaviour
    {
        public static WebPlayerBridge Instance { get; private set; }
        public SongDefinition Song { get; private set; }
        PlayScene player;
        Coroutine loading;
        int decodingBuffer;
        string requestId = "";
        int generation;
        bool ready;
        [Serializable] public sealed class Command
        {
            public string channel, type, requestId;
            public Payload payload;
        }
        [Serializable] public sealed class Payload
        {
            public string chartText, audioType, course = "Oni";
            public string audioDecode = "native";
            public bool practice = true, autoPlay, replay;
            // replay: the recording to show (Online.PlayRecord, version 1 or 2) as JSON text.
            public string replayData;
            public bool audioTransferred;
            // The background movie: a blob: URL the page made from the transferred movieBytes (optional).
            public string movieUrl;
            // setDrumVolume: 0-100, the hit-sound (Drum group) volume.
            public float? volume;
        }
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void OurTaikoViewEmit(string json);
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            Instance = new GameObject("WebPlayerBridge").AddComponent<WebPlayerBridge>();
            DontDestroyOnLoad(Instance.gameObject);
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLInput.captureAllKeyboardInput = false;
#endif
        }
        IEnumerator Start()
        {
            yield return null;
            Emit("ready");
        }
        public void Receive(string json)
        {
            Command command;
            try { command = JsonConvert.DeserializeObject<Command>(json); }
            catch { Emit("error", new { code = "INVALID_MESSAGE" }); return; }
            if (command == null || command.channel != "ourtaiko-view") return;
            if (command.type == "hello") { Emit("ready"); return; }
            // Accepted with or without a loaded chart; it also changes hit sounds that are still sounding.
            if (command.type == "setDrumVolume")
            {
                float? volume = command.payload?.volume;
                if (!volume.HasValue || float.IsNaN(volume.Value) || volume < 0 || volume > 100)
                { Emit("error", new { code = "INVALID_VOLUME" }, command.requestId); return; }
                var manager = SettingManager.EnsureInstance();
                var settings = manager.Settings.Clone();
                settings.audio.volume.drum = volume.Value / 100f;
                manager.Set(settings);
                return;
            }
            if (command.type == "load")
            {
                var value = command.payload;
                // A replay is shown in the practice scene, struck by its record: never together with autoplay.
                if (value == null || (!value.practice && !value.autoPlay) || (value.replay && (!value.practice || value.autoPlay)))
                { Emit("error", new { code = "INVALID_MODE" }, command.requestId); return; }
                if (value.replay && ReadReplay(value.replayData) == null)
                { Emit("error", new { code = "INVALID_REPLAY" }, command.requestId); return; }
                if (!value.audioTransferred || string.IsNullOrEmpty(command.requestId) || string.IsNullOrWhiteSpace(value.chartText))
                { Emit("error", new { code = "INVALID_RESOURCE" }, command.requestId); return; }
                if (value.chartText?.Length > 4 * 1024 * 1024)
                { Emit("error", new { code = "CHART_TOO_LARGE" }, command.requestId); return; }
                if (!string.IsNullOrEmpty(value.movieUrl) && !value.movieUrl.StartsWith("blob:", StringComparison.Ordinal))
                { Emit("error", new { code = "INVALID_MOVIE" }, command.requestId); return; }
                if (value.audioDecode != null && value.audioDecode != "native" && value.audioDecode != "software")
                { Emit("error", new { code = "INVALID_AUDIO_DECODE" }, command.requestId); return; }
                if (SceneSwitcher.EnsureInstance().IsSwitching) { Emit("error", new { code = "BUSY" }, command.requestId); return; }
                CancelLoading();
                player?.EmbeddedStop(); player = null; ready = false;
                requestId = command.requestId;
                loading = StartCoroutine(Load(value, generation));
                return;
            }
            if (command.type == "unload") { Exit(); return; }
            if (!ready || player == null) { Emit("error", new { code = "NOT_LOADED" }, command.requestId); return; }
            switch (command.type)
            {
                case "getState": Emit("state", player.EmbeddedState(), command.requestId); break;
                case "start": case "resume": player.EmbeddedStart(); break;
                case "pause": player.EmbeddedPause(); break;
                case "restart": player.EmbeddedRestart(); break;
                default: Emit("error", new { code = "UNKNOWN_COMMAND" }, command.requestId); break;
            }
        }
        IEnumerator Load(Payload value, int ticket)
        {
            Emit("loading", new { stage = "chart" });
            string chart = value.chartText;
            try
            {
                // Validate exactly as practice plays it: on a fixed route, which is chosen in its menu,
                // reading the block the 1P seat plays (SongDefinition.Parse resolves it the same way).
                var difficulty = SongInfo.DifficultyOf(value.course ?? "");
                var block = difficulty.HasValue ? SongInfo.Read(chart).PlayedBlock(difficulty.Value, "p1") : null;
                var parsed = TjaParser.Parse(chart, block?.Course ?? value.course, block?.Side ?? "single");
                // A replay evaluates the branches as the play did, which needs every route written out.
                _ = value.replay ? new PlaySession(parsed) : new PlaySession(parsed, 0, BranchRoute.Normal);
            }
            catch (Exception error) { Debug.LogException(error); Fail("INVALID_CHART", error.Message); yield break; }
            yield return DecodeAudio(value);
            if (ticket != generation || decodingBuffer == 0) yield break;
#if UNITY_WEBGL && !UNITY_EDITOR
            int buffer = decodingBuffer;
            decodingBuffer = 0;
            if (ticket != generation) { WebAudio.Release(buffer); yield break; }
            var old = Song;
            Song = ScriptableObject.CreateInstance<SongDefinition>();
            Song.name = "Embedded chart";
            Song.chart = new TextAsset(chart); Song.music = null; Song.webAudioBuffer = buffer; Song.course = value.course;
            Song.moviePath = string.IsNullOrEmpty(value.movieUrl) ? null : value.movieUrl;
            var switcher = SceneSwitcher.EnsureInstance();
            while (switcher.IsSwitching) yield return null;
            switcher.ConfigureEmbedded(Song, value.course, value.autoPlay);
            // After ConfigureEmbedded, which clears it; PlayScene.TakeReplay reads it on Start.
            switcher.Replay = value.replay ? ReadReplay(value.replayData) : null;
            var transition = switcher.SwitchSceneAsync(SceneSwitcher.PracticeScene);
            while (!transition.IsCompleted) yield return null;
            Release(old);
            loading = null;
            if (transition.IsFaulted) Fail("SCENE_LOAD_FAILED");
#else
            Fail("WEB_PLAYER_REQUIRED");
            yield break;
#endif
        }
        public void Attach(PlayScene value)
        {
            player = value; ready = true;
            Emit("loaded", new { duration = value.music.AudioLength() });
        }
        public void Finished(PlayResult result) => Emit("finished", result);
        // A replay played to its end: the record judged again, for the page to set beside the stored score.
        public void FinishedReplay(PlaySession session) => Emit("finished", new { replay = ReplaySummary(session) });

        public static Online.PlayRecord ReadReplay(string json)
        {
            if (string.IsNullOrWhiteSpace(json) || json.Length > 8 * 1024 * 1024) return null;
            try { return Online.PlayRecord.FromJson(Newtonsoft.Json.Linq.JToken.Parse(json)); }
            catch (JsonException) { return null; }
        }

        // The counts of the play and how early or late its hits were (ms on judged notes; negative is
        // early). meanMs is null without a hit and deviationMs (the standard deviation) below two.
        public static object ReplaySummary(PlaySession session)
        {
            int early = 0, late = 0, count = 0;
            double mean = 0, m2 = 0;
            foreach (var hit in session.HitTimings)
            {
                if (hit.OffsetMs < 0) early++; else if (hit.OffsetMs > 0) late++;
                double delta = hit.OffsetMs - mean;
                mean += delta / ++count;
                m2 += delta * (hit.OffsetMs - mean);
            }
            return new
            {
                score = session.Score, good = session.Good, ok = session.Ok, bad = session.Bad, drumroll = session.Rolls,
                maxCombo = session.MaxCombo, hits = count, early, late,
                meanMs = count > 0 ? Math.Round(mean, 2) : (double?)null,
                deviationMs = count > 1 ? Math.Round(Math.Sqrt(Math.Max(0, m2 / count)), 2) : (double?)null,
            };
        }
        public void Exit()
        {
            CancelLoading(); player?.EmbeddedStop(); player = null; ready = false;
            var old = Song; Song = null;
            SceneSwitcher.EnsureInstance().ConfigureEmbedded(null, null, false);
            Release(old); Emit("exit");
        }
        void Fail(string code, string detail = null)
        {
            loading = null;
            WebAudio.CancelPendingClips();
            WebAudio.Release(decodingBuffer); decodingBuffer = 0;
            Emit("error", new { code, detail });
        }
        void CancelLoading()
        {
            generation++;
            if (loading != null) StopCoroutine(loading);
            loading = null;
            WebAudio.CancelPendingClips();
            WebAudio.Release(decodingBuffer); decodingBuffer = 0;
        }
        static void Release(SongDefinition song)
        {
            if (song == null) return;
            if (song.music != null) Destroy(song.music);
            WebAudio.Release(song.webAudioBuffer); song.webAudioBuffer = 0;
            if (song.chart != null) Destroy(song.chart);
            Destroy(song);
        }
        void Emit(string type, object payload = null, string id = null)
        {
            string json = JsonConvert.SerializeObject(new { channel = "ourtaiko-view", type, requestId = id ?? requestId, payload });
#if UNITY_WEBGL && !UNITY_EDITOR
            OurTaikoViewEmit(json);
#else
            Debug.Log(json);
#endif
        }
    }
}
