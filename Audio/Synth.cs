using System;

namespace DMD.Audio
{
    /// <summary>
    /// Offline procedural synthesiser. Builds the atmospheric music loops and every sound effect at startup,
    /// so the game ships without audio files. All output is 16-bit PCM.
    /// </summary>
    public static class Synth
    {
        public const int Rate = 44100;
        const float TAU = MathF.PI * 2f;

        static float Mtof(float n) => 440f * MathF.Pow(2f, (n - 69f) / 12f);

        // ------------------------------------------------------------------ helpers
        sealed class Noise
        {
            uint _s;
            public Noise(uint s) { _s = s == 0 ? 1 : s; }
            public float Next() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return (_s >> 8) * (2f / 16777216f) - 1f; }
        }

        struct OnePole
        {
            float _z;
            public float Lp(float x, float a) { _z += a * (x - _z); return _z; }
        }

        /// <summary>Freeverb-style mono reverb (4 combs + 2 allpasses), fed stereo with different tunings.</summary>
        sealed class Reverb
        {
            readonly float[][] _comb; readonly int[] _ci; readonly float[] _cf;
            readonly float[][] _ap; readonly int[] _ai;
            readonly float _fb;
            public Reverb(int offset, float fb)
            {
                int[] cl = { 1557, 1617, 1491, 1422, 1277, 1356 };
                int[] al = { 556, 441, 341 };
                _comb = new float[cl.Length][]; _ci = new int[cl.Length]; _cf = new float[cl.Length];
                for (int i = 0; i < cl.Length; i++) _comb[i] = new float[(int)((cl[i] + offset) * 1.6f)];
                _ap = new float[al.Length][]; _ai = new int[al.Length];
                for (int i = 0; i < al.Length; i++) _ap[i] = new float[al[i] + offset / 2];
                _fb = fb;
            }
            public float Process(float x)
            {
                float o = 0;
                for (int i = 0; i < _comb.Length; i++)
                {
                    var b = _comb[i]; int p = _ci[i];
                    float y = b[p];
                    _cf[i] = y * 0.6f + _cf[i] * 0.4f; // damping
                    b[p] = x + _cf[i] * _fb;
                    _ci[i] = (p + 1) % b.Length;
                    o += y;
                }
                o *= 0.18f;
                for (int i = 0; i < _ap.Length; i++)
                {
                    var b = _ap[i]; int p = _ai[i];
                    float bo = b[p];
                    b[p] = o + bo * 0.5f;
                    o = bo - o;
                    _ai[i] = (p + 1) % b.Length;
                }
                return o;
            }
        }

        static float Saw(float ph) => 2f * (ph - MathF.Floor(ph + 0.5f));
        static float Tri(float ph) { float p = ph - MathF.Floor(ph); return p < 0.5f ? 4f * p - 1f : 3f - 4f * p; }
        static float Sq(float ph) => (ph - MathF.Floor(ph)) < 0.5f ? 1f : -1f;
        static float SoftClip(float x) => MathF.Tanh(x);

        public static byte[] ToPcm16(float[] l, float[] r)
        {
            var bytes = new byte[l.Length * 4];
            for (int i = 0; i < l.Length; i++)
            {
                short a = (short)(Math.Clamp(l[i], -1f, 1f) * 32000f);
                short b = (short)(Math.Clamp(r[i], -1f, 1f) * 32000f);
                bytes[i * 4] = (byte)a; bytes[i * 4 + 1] = (byte)(a >> 8);
                bytes[i * 4 + 2] = (byte)b; bytes[i * 4 + 3] = (byte)(b >> 8);
            }
            return bytes;
        }

        public static byte[] ToPcm16Mono(float[] m)
        {
            var bytes = new byte[m.Length * 2];
            for (int i = 0; i < m.Length; i++)
            {
                short a = (short)(Math.Clamp(m[i], -1f, 1f) * 32000f);
                bytes[i * 2] = (byte)a; bytes[i * 2 + 1] = (byte)(a >> 8);
            }
            return bytes;
        }

        static void Normalize(float[] l, float[] r, float peak)
        {
            float m = 0.0001f;
            for (int i = 0; i < l.Length; i++) { m = MathF.Max(m, MathF.Abs(l[i])); if (r != null) m = MathF.Max(m, MathF.Abs(r[i])); }
            float g = peak / m;
            for (int i = 0; i < l.Length; i++) { l[i] *= g; if (r != null) r[i] *= g; }
        }

        // ------------------------------------------------------------------ music
        public enum Track { Menu, Game, Boss }

        /// <summary>Renders a seamless stereo loop. <paramref name="progress"/> receives 0..1.</summary>
        public static (float[] l, float[] r) Music(Track track, Action<float> progress)
        {
            float bpm = track switch { Track.Menu => 56f, Track.Game => 68f, _ => 92f };
            float beat = 60f / bpm;
            int bars = track == Track.Boss ? 16 : 12;
            float barLen = beat * 4;
            float loopSec = bars * barLen;
            float tailSec = 5f;
            int n = (int)(loopSec * Rate), nt = (int)((loopSec + tailSec) * Rate);
            var L = new float[nt]; var R = new float[nt];
            var wetL = new float[nt]; var wetR = new float[nt];

            // D minor / phrygian flavours. Chords as midi roots + intervals.
            int[][] prog = track switch
            {
                Track.Menu => new[] { new[] { 50, 53, 57, 62 }, new[] { 46, 53, 58, 62 }, new[] { 43, 50, 55, 58 }, new[] { 45, 52, 57, 61 } },
                Track.Game => new[] { new[] { 50, 53, 57, 60 }, new[] { 51, 55, 58, 62 }, new[] { 48, 51, 55, 60 }, new[] { 46, 50, 53, 57 } },
                _ => new[] { new[] { 50, 53, 56, 62 }, new[] { 51, 54, 58, 63 }, new[] { 50, 53, 56, 60 }, new[] { 49, 52, 56, 61 } },
            };
            int[] scale = { 0, 1, 3, 5, 7, 8, 10 }; // phrygian
            var noise = new Noise((uint)(track + 11) * 7919u);
            var rnd = new Noise((uint)(track + 3) * 104729u);

            int chordBars = track == Track.Boss ? 2 : 3;
            float chordLen = chordBars * barLen;

            // --- PAD + DRONE ---
            OnePole lpL = default, lpR = default;
            float[] phL = new float[4], phR = new float[4];
            float dronePh = 0, drone5 = 0;
            for (int i = 0; i < nt; i++)
            {
                float t = (i % n) / (float)Rate;
                int ci = (int)(t / chordLen) % prog.Length;
                float ct = t - MathF.Floor(t / chordLen) * chordLen;
                var ch = prog[ci];
                var prev = prog[(ci + prog.Length - 1) % prog.Length];
                float xf = MathF.Min(1f, ct / 1.8f); // smooth chord crossfade
                float sL = 0, sR = 0;
                for (int v = 0; v < 4; v++)
                {
                    float f = Mtof(prev[v]) * (1 - xf) + Mtof(ch[v]) * xf;
                    phL[v] += f * 0.9971f / Rate; phR[v] += f * 1.0029f / Rate;
                    float w = 0.55f * Saw(phL[v]) + 0.45f * Tri(phL[v] * 0.5f);
                    float w2 = 0.55f * Saw(phR[v]) + 0.45f * Tri(phR[v] * 0.5f);
                    sL += w; sR += w2;
                }
                float lfo = 0.5f + 0.5f * MathF.Sin(TAU * t / (loopSec / 3f));
                float cut = (track == Track.Boss ? 0.035f : 0.018f) + 0.02f * lfo;
                float pad = 0.11f;
                float pl = lpL.Lp(sL, cut) * pad, pr = lpR.Lp(sR, cut) * pad;

                float root = Mtof(prog[ci][0] - 12);
                dronePh += root / Rate; drone5 += root * 1.5f / Rate;
                float dr = (MathF.Sin(TAU * dronePh) * 0.22f + MathF.Sin(TAU * drone5) * 0.08f) * (0.75f + 0.25f * MathF.Sin(TAU * t * 0.11f));

                L[i] += pl + dr; R[i] += pr + dr;
                wetL[i] += pl * 0.9f; wetR[i] += pr * 0.9f;

                // wind: filtered noise sweeping
                float nz = noise.Next();
                float wind = nz * (0.025f + 0.02f * MathF.Sin(TAU * t * 0.07f + 1.3f));
                L[i] += wind * (0.6f + 0.4f * MathF.Sin(TAU * t * 0.05f));
                R[i] += wind * (0.6f + 0.4f * MathF.Cos(TAU * t * 0.05f));
                if ((i & 0xFFFF) == 0) progress?.Invoke(0.45f * i / nt);
            }
            // smooth the wind by a lowpass pass
            {
                OnePole a = default, b = default;
                for (int i = 0; i < nt; i++) { L[i] = L[i] * 0.4f + a.Lp(L[i], 0.15f) * 0.6f; R[i] = R[i] * 0.4f + b.Lp(R[i], 0.15f) * 0.6f; }
            }

            // --- BELLS (FM) with ping-pong delay ---
            float step = track == Track.Menu ? beat : beat / 2f;
            int steps = (int)(loopSec / step);
            for (int s = 0; s < steps; s++)
            {
                float prob = track == Track.Menu ? 0.45f : track == Track.Game ? 0.35f : 0.5f;
                if ((rnd.Next() * 0.5f + 0.5f) > prob) continue;
                float st = s * step;
                int ci = (int)(st / chordLen) % prog.Length;
                int deg = (int)((rnd.Next() * 0.5f + 0.5f) * 7) % 7;
                int oct = (rnd.Next() > 0.3f) ? 1 : 2;
                float note = prog[ci][0] + 12 * oct + scale[deg];
                float f = Mtof(note);
                float amp = 0.07f + 0.04f * (rnd.Next() * 0.5f + 0.5f);
                float pan = rnd.Next() * 0.6f;
                int start = (int)(st * Rate), len = (int)(2.6f * Rate);
                for (int k = 0; k < len; k++)
                {
                    int idx = start + k;
                    if (idx >= nt) break;
                    float kt = k / (float)Rate;
                    float env = MathF.Exp(-kt * 2.4f) * MathF.Min(1, kt * 400);
                    float mod = MathF.Sin(TAU * f * 3.5f * kt) * 2.2f * MathF.Exp(-kt * 5f);
                    float v = MathF.Sin(TAU * f * kt + mod) * env * amp;
                    L[idx] += v * (1 - pan); R[idx] += v * (1 + pan);
                    wetL[idx] += v * 1.2f; wetR[idx] += v * 1.2f;
                }
            }
            progress?.Invoke(0.55f);

            // --- rhythm for game / boss ---
            if (track != Track.Menu)
            {
                int beats = (int)(loopSec / beat);
                OnePole bassLp = default;
                float bassPh = 0;
                for (int b = 0; b < beats; b++)
                {
                    float bt = b * beat;
                    int ci = (int)(bt / chordLen) % prog.Length;
                    // heartbeat kick: lub-dub on beat 1 and 3 (game) / every beat (boss)
                    bool kick = track == Track.Boss || b % 2 == 0;
                    if (kick)
                    {
                        Kick(L, R, (int)(bt * Rate), track == Track.Boss ? 0.55f : 0.42f);
                        Kick(L, R, (int)((bt + beat * 0.22f) * Rate), track == Track.Boss ? 0.3f : 0.22f);
                    }
                    // ticks
                    for (int sub = 0; sub < 2; sub++)
                    {
                        int st = (int)((bt + sub * beat / 2 + beat / 4) * Rate);
                        float a = track == Track.Boss ? 0.05f : 0.03f;
                        for (int k = 0; k < 1500 && st + k < nt; k++)
                        {
                            float v = noise.Next() * a * MathF.Exp(-k / 220f);
                            L[st + k] += v * 0.7f; R[st + k] += v;
                        }
                    }
                    // bass ostinato (8ths)
                    for (int e = 0; e < 2; e++)
                    {
                        int st = (int)((bt + e * beat / 2) * Rate);
                        int len = (int)(beat / 2 * Rate);
                        int[] pat = track == Track.Boss ? new[] { 0, 0, 1, 0, 0, 3, 1, 0 } : new[] { 0, 0, 7, 0, 5, 0, 3, 0 };
                        float f = Mtof(prog[ci][0] - 12 + pat[(b * 2 + e) % 8]);
                        for (int k = 0; k < len && st + k < nt; k++)
                        {
                            bassPh += f / Rate;
                            float env = MathF.Exp(-k / (float)Rate * 5f);
                            float v = bassLp.Lp(Saw(bassPh) + 0.5f * Sq(bassPh * 0.5f), 0.04f + 0.08f * env) * env * (track == Track.Boss ? 0.32f : 0.2f);
                            L[st + k] += v; R[st + k] += v;
                        }
                    }
                    if (track == Track.Boss && b % 8 == 7)
                    {
                        // toms roll
                        for (int tm = 0; tm < 4; tm++) Tom(L, R, (int)((bt + tm * beat / 4) * Rate), 110 - tm * 12, 0.35f);
                    }
                }
            }
            progress?.Invoke(0.7f);

            // --- reverb bus ---
            var rvL = new Reverb(0, 0.86f); var rvR = new Reverb(23, 0.86f);
            float wet = track == Track.Menu ? 0.9f : 0.6f;
            for (int i = 0; i < nt; i++)
            {
                L[i] += rvL.Process(wetL[i] * 0.5f) * wet;
                R[i] += rvR.Process(wetR[i] * 0.5f) * wet;
                if ((i & 0xFFFF) == 0) progress?.Invoke(0.7f + 0.25f * i / nt);
            }

            // fold the tail onto the start so the loop is seamless
            var oL = new float[n]; var oR = new float[n];
            Array.Copy(L, oL, n); Array.Copy(R, oR, n);
            for (int i = n; i < nt; i++) { oL[i - n] += L[i]; oR[i - n] += R[i]; }
            for (int i = 0; i < n; i++) { oL[i] = SoftClip(oL[i] * 1.2f); oR[i] = SoftClip(oR[i] * 1.2f); }
            Normalize(oL, oR, 0.82f);
            progress?.Invoke(1f);
            return (oL, oR);
        }

        static void Kick(float[] L, float[] R, int start, float amp)
        {
            float ph = 0;
            for (int k = 0; k < (int)(0.35f * Rate) && start + k < L.Length; k++)
            {
                float t = k / (float)Rate;
                float f = 38f + 70f * MathF.Exp(-t * 28f);
                ph += f / Rate;
                float v = MathF.Sin(TAU * ph) * MathF.Exp(-t * 9f) * amp;
                L[start + k] += v; R[start + k] += v;
            }
        }

        static void Tom(float[] L, float[] R, int start, float f0, float amp)
        {
            float ph = 0;
            for (int k = 0; k < (int)(0.3f * Rate) && start + k < L.Length; k++)
            {
                float t = k / (float)Rate;
                ph += (f0 * (1 + 0.5f * MathF.Exp(-t * 20))) / Rate;
                float v = MathF.Sin(TAU * ph) * MathF.Exp(-t * 11f) * amp;
                L[start + k] += v * 0.8f; R[start + k] += v;
            }
        }

        // ------------------------------------------------------------------ sound effects
        public static readonly string[] SfxNames =
        {
            "click", "hover", "place", "sell", "error", "melee", "shoot", "magic", "rivet", "rifle", "zap",
            "boom", "hit", "death", "death_big", "leak", "wave", "boss", "levelup", "evolve", "gate_hit",
            "spell_shock", "spell_cleave", "spell_rift", "spell_shards", "spell_grid", "spell_acid", "spell_frost",
            "spell_volley", "telegraph", "depth", "gameover", "unit_down", "burrow", "coin",
        };

        public static float[] Sfx(string name)
        {
            var nz = new Noise((uint)name.GetHashCode() | 1u);
            float[] Buf(float sec) => new float[(int)(sec * Rate)];
            float[] b;
            switch (name)
            {
                case "click":
                    b = Buf(0.05f);
                    for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; b[i] = Sq(1100 * t) * MathF.Exp(-t * 80) * 0.35f; }
                    break;
                case "hover":
                    b = Buf(0.03f);
                    for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; b[i] = MathF.Sin(TAU * 820 * t) * MathF.Exp(-t * 120) * 0.2f; }
                    break;
                case "place":
                    b = Buf(0.22f);
                    { float ph = 0; for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; ph += (55 + 90 * MathF.Exp(-t * 25)) / Rate; b[i] = (MathF.Sin(TAU * ph) * 0.7f + nz.Next() * 0.4f * MathF.Exp(-t * 60)) * MathF.Exp(-t * 14); } }
                    break;
                case "sell":
                case "coin":
                    b = Buf(0.25f);
                    for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; float f = t < 0.07f ? 1500 : 2100; b[i] = Sq(f * t) * 0.18f * MathF.Exp(-(t < 0.07f ? t : t - 0.07f) * 22); }
                    break;
                case "error":
                    b = Buf(0.18f);
                    for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; b[i] = Sq(130 * t) * 0.25f * (t < 0.08f || t > 0.11f ? 1 : 0) * MathF.Exp(-t * 6); }
                    break;
                case "melee":
                    b = Buf(0.12f);
                    { OnePole lp = default; for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; b[i] = (lp.Lp(nz.Next(), 0.3f) * 0.7f + MathF.Sin(TAU * 1700 * t) * 0.15f) * MathF.Exp(-t * 35); } }
                    break;
                case "shoot":
                    b = Buf(0.09f);
                    { float ph = 0; for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; ph += (900 - 6000 * t) / Rate; b[i] = Sq(ph) * 0.18f * MathF.Exp(-t * 30); } }
                    break;
                case "magic":
                    b = Buf(0.16f);
                    { float ph = 0; for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; ph += (500 + 3000 * t + 60 * MathF.Sin(TAU * 40 * t)) / Rate; b[i] = MathF.Sin(TAU * ph) * 0.22f * MathF.Exp(-t * 18); } }
                    break;
                case "rivet":
                    b = Buf(0.05f);
                    for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; b[i] = (nz.Next() * 0.4f + Sq(2400 * t) * 0.2f) * MathF.Exp(-t * 90); }
                    break;
                case "rifle":
                    b = Buf(0.2f);
                    { OnePole lp = default; float ph = 0; for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; ph += (90 + 200 * MathF.Exp(-t * 40)) / Rate; b[i] = (nz.Next() * 0.5f * MathF.Exp(-t * 50) + lp.Lp(MathF.Sin(TAU * ph), 0.5f) * 0.5f * MathF.Exp(-t * 18)); } }
                    break;
                case "zap":
                    b = Buf(0.14f);
                    { float f = 300; for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; if (i % 600 == 0) f = 200 + (nz.Next() * 0.5f + 0.5f) * 1400; b[i] = Sq(f * t) * 0.16f * MathF.Exp(-t * 12) + nz.Next() * 0.06f * MathF.Exp(-t * 20); } }
                    break;
                case "boom":
                case "gate_hit":
                    b = Buf(name == "boom" ? 0.6f : 0.45f);
                    { OnePole lp = default; float ph = 0; for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; ph += (40 + 60 * MathF.Exp(-t * 12)) / Rate; b[i] = lp.Lp(nz.Next(), 0.08f + 0.3f * MathF.Exp(-t * 10)) * 0.9f * MathF.Exp(-t * 6) + MathF.Sin(TAU * ph) * 0.6f * MathF.Exp(-t * 7); } }
                    break;
                case "hit":
                    b = Buf(0.04f);
                    for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; b[i] = nz.Next() * 0.25f * MathF.Exp(-t * 120); }
                    break;
                case "death":
                case "death_big":
                    b = Buf(name == "death" ? 0.18f : 0.5f);
                    { OnePole lp = default; float ph = 0; float k = name == "death" ? 20 : 7; for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; ph += (300 * MathF.Exp(-t * 8) + 50) / Rate; b[i] = (lp.Lp(nz.Next(), 0.25f) * 0.6f + Saw(ph) * 0.25f) * MathF.Exp(-t * k); } }
                    break;
                case "leak":
                    b = Buf(0.45f);
                    for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; float f = t < 0.2f ? 220 : 165; b[i] = (Saw(f * t) * 0.3f + Sq(f * 0.5f * t) * 0.1f) * MathF.Min(1, (0.45f - t) * 10); }
                    break;
                case "wave":
                    b = Buf(1.6f);
                    { OnePole lp = default; for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; float env = MathF.Min(1, t * 3) * MathF.Min(1, (1.6f - t) * 2.5f); b[i] = lp.Lp(Saw(98 * t) + Saw(98.6f * 1.5f * t) * 0.6f + Saw(49 * t) * 0.5f, 0.05f + 0.05f * env) * env * 0.5f; } }
                    break;
                case "boss":
                    b = Buf(2.0f);
                    { OnePole lp = default; float ph = 0; for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; ph += (55 + 25 * MathF.Sin(TAU * 7 * t)) / Rate; float env = MathF.Min(1, t * 4) * MathF.Min(1, (2f - t) * 1.5f); b[i] = SoftClip((Saw(ph) * 0.8f + lp.Lp(nz.Next(), 0.1f) * 1.2f) * 1.5f) * env * 0.45f; } }
                    break;
                case "levelup":
                    b = Buf(0.6f);
                    { float[] ns = { 74, 77, 81, 86 }; for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; int k = Math.Min(3, (int)(t / 0.09f)); float lt = t - k * 0.09f; b[i] = MathF.Sin(TAU * Mtof(ns[k]) * lt) * 0.22f * MathF.Exp(-lt * 6); } }
                    break;
                case "evolve":
                case "depth":
                    b = Buf(2.4f);
                    {
                        int[] ch = name == "evolve" ? new[] { 50, 57, 62, 66, 69 } : new[] { 38, 45, 50, 53, 56 };
                        for (int i = 0; i < b.Length; i++)
                        {
                            float t = i / (float)Rate; float env = MathF.Min(1, t * 1.5f) * MathF.Exp(-MathF.Max(0, t - 0.8f) * 1.8f);
                            float s = 0; foreach (var nn in ch) s += Saw(Mtof(nn) * t * 1.002f) * 0.5f + MathF.Sin(TAU * Mtof(nn + 12) * t) * 0.3f;
                            b[i] = s * env * 0.08f + (name == "evolve" ? MathF.Sin(TAU * Mtof(86 + (int)(t * 8) % 5) * t) * 0.04f * env : 0);
                        }
                        OnePole lp = default; for (int i = 0; i < b.Length; i++) b[i] = lp.Lp(b[i], 0.2f);
                    }
                    break;
                case "gameover":
                    b = Buf(3.0f);
                    for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; float f = 110 * MathF.Pow(0.5f, t / 3f); b[i] = (Saw(f * t) * 0.3f + MathF.Sin(TAU * f * 0.5f * t) * 0.4f) * MathF.Min(1, t * 5) * MathF.Min(1, (3 - t) * 1.2f) * 0.5f; }
                    { OnePole lp = default; for (int i = 0; i < b.Length; i++) b[i] = lp.Lp(b[i], 0.1f); }
                    break;
                case "spell_shock":
                    b = Buf(0.8f);
                    { OnePole lp = default; float ph = 0; for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; ph += (45 + 120 * MathF.Exp(-t * 15)) / Rate; b[i] = MathF.Sin(TAU * ph) * 0.7f * MathF.Exp(-t * 5) + lp.Lp(nz.Next(), 0.2f) * 0.5f * MathF.Exp(-t * 8) + MathF.Sin(TAU * 1240 * t) * 0.08f * MathF.Exp(-t * 6); } }
                    break;
                case "spell_cleave":
                    b = Buf(0.6f);
                    { OnePole lp = default; for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; float a = MathF.Sin(MathF.PI * MathF.Min(1, t / 0.35f)); b[i] = lp.Lp(nz.Next(), 0.05f + 0.4f * a) * a * 0.9f; } }
                    break;
                case "spell_rift":
                    b = Buf(1.5f);
                    { OnePole lp = default; float ph = 0; for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; float suck = MathF.Min(1, t / 1.1f); ph += (200 * (1 - suck) + 40) / Rate; float imp = t > 1.1f ? MathF.Exp(-(t - 1.1f) * 8) : 0; b[i] = MathF.Sin(TAU * ph) * 0.3f * suck * (t < 1.1f ? 1 : 0) + lp.Lp(nz.Next(), 0.1f) * (0.3f * suck * (t < 1.1f ? 1 : 0) + 1.0f * imp); } }
                    break;
                case "spell_shards":
                    b = Buf(1.2f);
                    for (int k = 0; k < 14; k++)
                    {
                        int st = (int)((k * 0.07f + (nz.Next() * 0.5f + 0.5f) * 0.05f) * Rate); float f = 1800 + (nz.Next() * 0.5f + 0.5f) * 1800;
                        for (int i = 0; i < 6000 && st + i < b.Length; i++) { float t = i / (float)Rate; b[st + i] += MathF.Sin(TAU * f * t) * 0.12f * MathF.Exp(-t * 30) + nz.Next() * 0.05f * MathF.Exp(-t * 80); }
                    }
                    break;
                case "spell_grid":
                    b = Buf(1.0f);
                    { float f = 300; for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; if (i % 400 == 0) f = 120 + (nz.Next() * 0.5f + 0.5f) * 900; b[i] = (Sq(f * t) * 0.15f + nz.Next() * 0.1f) * (0.6f + 0.4f * MathF.Sin(TAU * 4 * t)) * MathF.Min(1, (1 - t) * 3); } }
                    break;
                case "spell_acid":
                    b = Buf(1.0f);
                    for (int k = 0; k < 10; k++)
                    {
                        int st = (int)(k * 0.08f * Rate); float f0 = 200 + k * 13;
                        for (int i = 0; i < 5000 && st + i < b.Length; i++) { float t = i / (float)Rate; b[st + i] += MathF.Sin(TAU * (f0 + 900 * t) * t) * 0.15f * MathF.Exp(-t * 25); }
                    }
                    break;
                case "spell_frost":
                    b = Buf(1.2f);
                    for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; float s = 0; for (int h = 0; h < 4; h++) s += MathF.Sin(TAU * (2093 + h * 517) * t + h) * MathF.Exp(-t * (3 + h)); b[i] = s * 0.07f + nz.Next() * 0.08f * MathF.Exp(-t * 4); }
                    break;
                case "spell_volley":
                    b = Buf(1.4f);
                    for (int k = 0; k < 12; k++)
                    {
                        int st = (int)((0.4f + k * 0.08f) * Rate);
                        for (int i = 0; i < 6000 && st + i < b.Length; i++) { float t = i / (float)Rate; b[st + i] += nz.Next() * 0.35f * MathF.Exp(-t * 60) + MathF.Sin(TAU * (120 - t * 200) * t) * 0.2f * MathF.Exp(-t * 25); }
                    }
                    break;
                case "telegraph":
                    b = Buf(1.5f);
                    for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; float f = 180 + 260 * t; b[i] = (Saw(f * t) * 0.15f + Saw(f * 1.01f * t) * 0.15f) * MathF.Min(1, t * 2); }
                    { OnePole lp = default; for (int i = 0; i < b.Length; i++) b[i] = lp.Lp(b[i], 0.12f); }
                    break;
                case "unit_down":
                    b = Buf(0.4f);
                    { float ph = 0; for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; ph += (400 * MathF.Exp(-t * 6) + 60) / Rate; b[i] = (Sq(ph) * 0.15f + nz.Next() * 0.15f) * MathF.Exp(-t * 7); } }
                    break;
                case "burrow":
                    b = Buf(1.0f);
                    { OnePole lp = default; for (int i = 0; i < b.Length; i++) { float t = i / (float)Rate; b[i] = lp.Lp(nz.Next(), 0.04f) * 1.6f * MathF.Sin(MathF.PI * t) + MathF.Sin(TAU * 45 * t) * 0.3f * MathF.Sin(MathF.PI * t); } }
                    break;
                default:
                    b = Buf(0.05f);
                    break;
            }
            Normalize(b, null, name.StartsWith("spell") || name is "boom" or "boss" or "evolve" or "depth" or "gameover" or "wave" ? 0.85f : 0.6f);
            return b;
        }
    }
}
