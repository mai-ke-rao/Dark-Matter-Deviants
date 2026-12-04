using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Xna.Framework.Audio;

namespace DMD.Audio
{
    /// <summary>
    /// Generates all audio on a worker thread during boot, then plays SFX (throttled so hundreds of enemies
    /// don't turn into noise) and crossfades between the three music loops.
    /// </summary>
    public static class AudioManager
    {
        static readonly Dictionary<string, SoundEffect> Sfx = new();
        static readonly Dictionary<string, double> LastPlay = new();
        static readonly Dictionary<Synth.Track, SoundEffectInstance> Music = new();
        static readonly Dictionary<Synth.Track, float> MusicVol = new();
        static Synth.Track? _want;
        static volatile float _progress;
        static volatile bool _ready;
        static Task _job;
        static double _clock;
        static bool _disabled;

        public static float MasterVolume = 0.8f, MusicVolume = 0.6f, SfxVolume = 0.75f;
        public static float Progress => _progress;
        public static bool Ready => _ready;
        /// <summary>Extra music gain used to duck under pause menus.</summary>
        public static float Duck = 1f;

        static readonly Dictionary<string, float> Gain = new()
        {
            ["hover"] = 0.35f, ["click"] = 0.6f, ["hit"] = 0.35f, ["rivet"] = 0.45f, ["shoot"] = 0.5f,
            ["melee"] = 0.55f, ["magic"] = 0.5f, ["rifle"] = 0.6f, ["zap"] = 0.5f, ["death"] = 0.45f,
            ["death_big"] = 0.8f, ["coin"] = 0.35f, ["telegraph"] = 0.7f,
        };
        static readonly Dictionary<string, double> MinGap = new()
        {
            ["hit"] = 0.05, ["death"] = 0.045, ["rivet"] = 0.05, ["shoot"] = 0.05, ["melee"] = 0.06,
            ["magic"] = 0.06, ["rifle"] = 0.07, ["zap"] = 0.08, ["coin"] = 0.08, ["hover"] = 0.05,
        };

        public static void BeginGenerate()
        {
            _job = Task.Run(() =>
            {
                try
                {
                    int total = Synth.SfxNames.Length + 3 * 12;
                    int done = 0;
                    var sfxData = new Dictionary<string, byte[]>();
                    foreach (var n in Synth.SfxNames)
                    {
                        sfxData[n] = Synth.ToPcm16Mono(Synth.Sfx(n));
                        _progress = ++done / (float)total;
                    }
                    var mus = new Dictionary<Synth.Track, byte[]>();
                    foreach (Synth.Track t in Enum.GetValues(typeof(Synth.Track)))
                    {
                        int baseDone = done;
                        var (l, r) = Synth.Music(t, p => _progress = (baseDone + p * 12) / total);
                        mus[t] = Synth.ToPcm16(l, r);
                        done += 12;
                    }
                    _pendingSfx = sfxData;
                    _pendingMusic = mus;
                }
                catch (Exception)
                {
                    _disabled = true;
                }
                _progress = 1;
                _generated = true;
            });
        }

        static volatile bool _generated;
        static Dictionary<string, byte[]> _pendingSfx;
        static Dictionary<Synth.Track, byte[]> _pendingMusic;

        /// <summary>Creates the OpenAL buffers on the main thread once the worker has produced PCM.</summary>
        static void FinalizeBuffers()
        {
            try
            {
                if (_pendingSfx != null)
                    foreach (var kv in _pendingSfx) Sfx[kv.Key] = new SoundEffect(kv.Value, Synth.Rate, AudioChannels.Mono);
                if (_pendingMusic != null)
                    foreach (var kv in _pendingMusic)
                    {
                        var se = new SoundEffect(kv.Value, Synth.Rate, AudioChannels.Stereo);
                        var inst = se.CreateInstance();
                        inst.IsLooped = true;
                        inst.Volume = 0;
                        Music[kv.Key] = inst;
                        MusicVol[kv.Key] = 0;
                    }
            }
            catch (Exception)
            {
                // No audio device (e.g. remote desktop without sound): run silent.
                _disabled = true;
            }
            _pendingSfx = null;
            _pendingMusic = null;
            _ready = true;
        }

        public static void Play(string name, float vol = 1f, float pitch = 0f, float pan = 0f)
        {
            if (!_ready || _disabled) return;
            if (!Sfx.TryGetValue(name, out var se)) return;
            if (MinGap.TryGetValue(name, out var gap) && LastPlay.TryGetValue(name, out var last) && _clock - last < gap) return;
            LastPlay[name] = _clock;
            float g = Gain.TryGetValue(name, out var gg) ? gg : 1f;
            float v = Math.Clamp(vol * g * SfxVolume * MasterVolume, 0, 1);
            if (v <= 0.001f) return;
            try { se.Play(v, Math.Clamp(pitch, -1, 1), Math.Clamp(pan, -1, 1)); } catch { }
        }

        /// <summary>Random slight pitch so repeated sounds feel alive.</summary>
        public static void PlayVar(string name, float vol = 1f, float pan = 0f)
        {
            float p = (float)(Random.Shared.NextDouble() * 0.2 - 0.1);
            Play(name, vol, p, pan);
        }

        public static void PlayMusic(Synth.Track t) => _want = t;
        public static void StopMusic() => _want = null;

        public static void Update(float dt)
        {
            _clock += dt;
            if (_generated && !_ready) FinalizeBuffers();
            if (!_ready || _disabled) return;
            foreach (var kv in Music)
            {
                float target = _want == kv.Key ? 1f : 0f;
                float v = MusicVol[kv.Key];
                v += Math.Sign(target - v) * dt / 2.0f; // 2 s crossfade
                v = Math.Clamp(v, 0, 1);
                MusicVol[kv.Key] = v;
                var inst = kv.Value;
                try
                {
                    inst.Volume = Math.Clamp(v * v * MusicVolume * MasterVolume * Duck * 0.85f, 0, 1);
                    if (v > 0 && inst.State != SoundState.Playing) inst.Play();
                    else if (v <= 0 && inst.State == SoundState.Playing) inst.Stop();
                }
                catch { }
            }
        }
    }
}
