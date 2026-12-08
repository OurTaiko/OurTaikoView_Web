using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace OurTaiko
{
    [DisallowMultipleComponent]
    public sealed class AudioBus : MonoBehaviour
    {
        AudioSource source;
        AudioEngine engine;
        SettingManager settings;
        float authoredVolume, fade = 1;
        public AudioGroup Group { get; private set; } = AudioGroup.Effects;
        readonly Dictionary<AudioClip, AudioGroup> effectGroups = new();
        readonly Dictionary<AudioGroup, AudioSource> unityEffects = new();
        public float MainOutputVolume => engine != null && engine.Native ? main?.OutputVolume ?? 0 : source != null ? source.volume : 0;
        float Volume(AudioGroup group) => source.mute ? 0 : authoredVolume * settings.Settings.audio.volume.Gain(group);
        // The main sound's own fade (a play's music under its ending), over its group's volume.
        float MainVolume => Volume(Group) * fade;
        public float Fade => fade;
        public void SetFade(float value)
        {
            fade = Math.Max(0, Math.Min(1, value));
            if (engine != null && engine.Native) main?.SetVolume(MainVolume);
            else if (source != null) source.volume = Mathf.Clamp01(MainVolume);
        }
        public void SetGroup(AudioGroup group) { Group = group; ApplyVolumes(settings.Settings); }
        void ApplyVolumes(GameSettings unused)
        {
            if (engine == null || source == null) return;
            if (engine.Native)
            {
                main?.SetVolume(MainVolume);
                foreach (var pair in tracks) pair.Value.SetVolume(Volume(Group));
                foreach (var pair in effects) pair.Value.SetVolume(Volume(effectGroups.TryGetValue(pair.Key, out var group) ? group : Group));
            }
            else
            {
                source.volume = Mathf.Clamp01(MainVolume);
                foreach (var pair in unityEffects) pair.Value.volume = Mathf.Clamp01(Volume(pair.Key));
            }
        }
        readonly Dictionary<AudioClip, NativeAudioSample> tracks = new();
        readonly Dictionary<AudioClip, NativeAudioSample> effects = new();
        NativeAudioSample main;
        AudioClip mainClip;
        SongDefinition song;
        double seek, scheduledAt;
        bool pending;
        public int PreparedEffects => effects.Count;
        public static int LiveNativeStreams => NativeAudioSample.LiveStreams;
        public double Length => engine != null && engine.Native ? main?.Length ?? 0 : source.clip != null ? source.clip.length : 0;
        public int ActiveVoices
        {
            get { int n = pending || main?.Playing == true ? 1 : 0; foreach (var sample in effects.Values) if (sample.Playing) n++; return n; }
        }
        public bool IsPlaying => engine != null && engine.Native ? ActiveVoices > 0 : UnityPlaying;
        bool UnityPlaying
        {
            get { if (source != null && source.isPlaying) return true; foreach (var output in unityEffects.Values) if (output != null && output.isPlaying) return true; return false; }
        }
        public double Position => engine != null && engine.Native ? pending ? seek : main?.Position ?? seek : source != null ? source.time : 0;
        internal static AudioBus Get(AudioSource source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var bus = source.GetComponent<AudioBus>() ?? source.gameObject.AddComponent<AudioBus>();
            if (bus.source == null)
            {
                bus.source = source; bus.authoredVolume = source.volume;
                bus.settings = SettingManager.EnsureInstance();
                bus.settings.Changed += bus.ApplyVolumes;
            }
            bus.engine = AudioEngine.EnsureInstance();
            source.playOnAwake = false;
            return bus;
        }
        void ReleaseMain()
        {
            pending = false;
            main?.Stop();
            if (main != null && (mainClip == null || !tracks.ContainsKey(mainClip))) main.Dispose();
            main = null; mainClip = null; song = null;
        }
        public void SetSong(SongDefinition value, bool gameplay = true)
        {
            ReleaseMain(); song = value; source.clip = value.music; fade = 1; SetGroup(AudioGroup.Track);
            if (!engine.Native) return;
            main = (NativeAudioSample)value.TakePreparedAudio();
#if UNITY_WEBGL && !UNITY_EDITOR
            if (main == null && value.webAudioBuffer != 0) main = NativeAudioSample.FromWebBuffer(value.webAudioBuffer, engine, true, gameplay);
#endif
            if (main == null)
            {
                byte[] bytes = !string.IsNullOrEmpty(value.audioPath) ? File.ReadAllBytes(value.audioPath)
                    : value.music != null ? AudioAssetCatalog.Read(value.music) : null;
                if (bytes != null) main = new NativeAudioSample(bytes, engine, true, gameplay);
            }
        }
        NativeAudioSample Load(AudioClip clip)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return NativeAudioSample.FromWebBuffer(WebAudio.Clip(clip), engine, false);
#else
            return new NativeAudioSample(AudioAssetCatalog.Read(clip), engine, false);
#endif
        }
        public void PrepareMain()
        {
            if (!engine.Native || song != null || source.clip == null || mainClip == source.clip) return;
            ReleaseMain(); mainClip = source.clip;
            if (!tracks.TryGetValue(mainClip, out main)) main = Load(mainClip);
        }
        public void PrepareTracks(params AudioClip[] clips)
        {
            if (!engine.Native || clips == null) return;
            foreach (var clip in clips)
                if (clip != null && !tracks.ContainsKey(clip)) tracks.Add(clip, Load(clip));
        }
        public void PrepareEffects(params AudioClip[] clips)
        {
            if (!engine.Native || clips == null) return;
            foreach (var clip in clips)
                if (clip != null && !effects.ContainsKey(clip)) effects.Add(clip, Load(clip));
        }
        // The main sound's position for a clock to follow while it plays (the game's AudioBus
        // .ClockPosition). OurTaikoView_Web: only BASS (never in the WebGL player) gives one; Web Audio
        // and Unity audio schedule playback themselves and the clock runs free, so null.
        public double? ClockPosition(double rate)
            => engine.Backend == AudioBackend.Bass && IsPlaying ? Position + engine.Timing.PositionLead * rate : null;
        // The game starts a song with its lead-in of silence in one BASS stream (AudioBus.PlayAfter).
        // OurTaikoView_Web has no such stream: false, so the play starts the music when its clock
        // reaches it, as before.
        public bool PlayAfter(double seconds) => false;
        public void Play(double? at = null)
        {
            if (!engine.Native)
            {
                if (source.clip == null) return;
                ApplyVolumes(settings.Settings);
                source.time = (float)seek;
                if (at.HasValue) source.PlayScheduled(at.Value); else source.Play();
                return;
            }
            PrepareMain();
            if (main == null) return;
            if (engine.Backend == AudioBackend.WebAudio)
            {
                // The browser starts the voice on its own clock instead of at the next frame.
                pending = false;
                main.Play(MainVolume, source.loop, seek, source.pitch, at.HasValue ? at.Value - GameTimeline.AudioNow : null);
                return;
            }
            scheduledAt = at ?? GameTimeline.AudioNow; pending = true;
            Update();
        }
        void Update()
        {
            // Like MajdataPlay's game clock, trigger native playback when the countdown expires.
            if (!pending || GameTimeline.AudioNow < scheduledAt) return;
            pending = false;
            main.Play(MainVolume, source.loop, seek, source.pitch);
        }
        public void OneShot(AudioClip clip, AudioGroup? group = null)
        {
            if (clip == null) return;
            var selected = group ?? Group;
            if (!engine.Native)
            {
                if (!unityEffects.TryGetValue(selected, out var output))
                {
                    output = source.gameObject.AddComponent<AudioSource>();
                    output.playOnAwake = false; output.outputAudioMixerGroup = source.outputAudioMixerGroup;
                    unityEffects.Add(selected, output);
                }
                output.pitch = source.pitch; output.volume = Mathf.Clamp01(Volume(selected));
                output.PlayOneShot(clip); return;
            }
            PrepareEffects(clip);
            if (!effects.ContainsKey(clip)) return;
            // MajdataPlay rewinds the existing sample; it does not allocate overlapping voices.
            effectGroups[clip] = selected;
            effects[clip].Play(Volume(selected), false);
        }
        public void Seek(double seconds)
        {
            seek = Math.Max(0, seconds);
            if (!engine.Native && source.clip != null) source.time = (float)seek;
        }
        public void Stop()
        {
            pending = false; seek = 0; source?.Stop(); main?.Stop();
            foreach (var sample in effects.Values) sample.Stop();
            foreach (var output in unityEffects.Values) output.Stop();
        }
        // Stops the main sound where it is, so the next Play resumes from there.
        public void Pause()
        {
            double at = Position; Stop(); seek = at;
        }
        public void Release()
        {
            ReleaseMain();
            foreach (var sample in effects.Values) sample.Dispose();
            foreach (var sample in tracks.Values) sample.Dispose();
            effects.Clear(); tracks.Clear(); effectGroups.Clear();
            foreach (var output in unityEffects.Values) if (output != null) Destroy(output);
            unityEffects.Clear();
        }
        void OnDisable() => Stop();
        void OnDestroy()
        {
            if (settings != null) settings.Changed -= ApplyVolumes;
            Release();
        }
    }

    public static class AudioPlayback
    {
        public static void SetAudioGroup(this AudioSource source, AudioGroup group) { if (source != null) AudioBus.Get(source).SetGroup(group); }
        public static void SetAudioSong(this AudioSource source, SongDefinition song, bool gameplay = true) => AudioBus.Get(source).SetSong(song, gameplay);
        public static double AudioLength(this AudioSource source) => AudioBus.Get(source).Length;
        public static void PlayAudio(this AudioSource source) => AudioBus.Get(source).Play();
        public static bool PlayAudioAfter(this AudioSource source, double seconds) => AudioBus.Get(source).PlayAfter(seconds);
        public static void SetAudioFade(this AudioSource source, float fade) => AudioBus.Get(source).SetFade(fade);
        public static float AudioFade(this AudioSource source) => AudioBus.Get(source).Fade;
        public static void PlayAudioScheduled(this AudioSource source, double clockTime) => AudioBus.Get(source).Play(clockTime);
        public static void PlayAudioOneShot(this AudioSource source, AudioClip clip, AudioGroup? group = null) => AudioBus.Get(source).OneShot(clip, group);
        public static void StopAudio(this AudioSource source)
        {
            if (source == null) return;
            var bus = source.GetComponent<AudioBus>();
            if (bus != null) bus.Stop(); else source.Stop();
        }
        public static void PauseAudio(this AudioSource source) { if (source != null) AudioBus.Get(source).Pause(); }
        public static bool IsAudioPlaying(this AudioSource source) => source != null && AudioBus.Get(source).IsPlaying;
        public static double AudioPosition(this AudioSource source) => AudioBus.Get(source).Position;
        public static double? AudioClockPosition(this AudioSource source, double rate) => AudioBus.Get(source).ClockPosition(rate);
        public static void SeekAudio(this AudioSource source, double seconds) => AudioBus.Get(source).Seek(seconds);
        public static void PrepareAudio(this AudioSource source) => AudioBus.Get(source).PrepareMain();
        public static void PrepareAudioTracks(this AudioSource source, params AudioClip[] clips) => AudioBus.Get(source).PrepareTracks(clips);
        public static void PrepareAudioEffects(this AudioSource source, params AudioClip[] clips) => AudioBus.Get(source).PrepareEffects(clips);
    }
}
