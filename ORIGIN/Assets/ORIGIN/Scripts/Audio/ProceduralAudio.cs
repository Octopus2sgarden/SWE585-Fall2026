// ORIGIN - every sound in the game is synthesised here at start-up (no audio assets needed).
// Any clip can be replaced with a recorded one (e.g. CC0 sounds from Freesound) through the
// OriginTheme sound slots (or the older GameBootstrap slots). The music-box melody is an original tune written for ORIGIN.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Origin.Audio
{
    public enum Sfx
    {
        Chime, MusicBox, Whisper, Wind, CoreHum, Rumble, DoorSlide, Clank, Rattle, Pickup,
        Footstep, Land, Rung, Paper, Slot, Unlock, RhythmTick, Chalk
    }

    public static class ProceduralAudio
    {
        const int Rate = 44100;
        static readonly Dictionary<Sfx, AudioClip> cache = new Dictionary<Sfx, AudioClip>();
        static readonly Dictionary<Sfx, AudioClip> overrides = new Dictionary<Sfx, AudioClip>();

        public static void Override(Sfx s, AudioClip clip) { if (clip != null) overrides[s] = clip; }
        public static void ClearOverrides() => overrides.Clear();

        public static AudioClip Get(Sfx s)
        {
            if (overrides.TryGetValue(s, out var o) && o != null) return o;
            return Builtin(s);
        }

        /// <summary>The synthesized clip, ignoring overrides (the editor exports these as WAV files).</summary>
        public static AudioClip Builtin(Sfx s)
        {
            if (cache.TryGetValue(s, out var c) && c != null) return c;
            c = Make(s);
            cache[s] = c;
            return c;
        }

        static AudioClip Clip(string name, float[] data)
        {
            Normalize(data, 0.9f);
            var clip = AudioClip.Create("ORIGIN_" + name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static void Normalize(float[] d, float peak)
        {
            float m = 0f;
            for (int i = 0; i < d.Length; i++) m = Mathf.Max(m, Mathf.Abs(d[i]));
            if (m < 1e-6f) return;
            float k = peak / m;
            for (int i = 0; i < d.Length; i++) d[i] *= k;
        }

        static float[] Buf(float seconds) => new float[Mathf.CeilToInt(seconds * Rate)];
        static float Note(int semitonesFromA4) => 440f * Mathf.Pow(2f, semitonesFromA4 / 12f);

        static void AddBell(float[] d, float start, float f, float amp, float decay)
        {
            float[] ratios = { 1f, 2.76f, 5.4f, 8.93f };
            float[] amps = { 1f, 0.45f, 0.22f, 0.1f };
            int s0 = (int)(start * Rate);
            for (int i = s0; i < d.Length; i++)
            {
                float t = (i - s0) / (float)Rate;
                float env = Mathf.Exp(-t / decay) * Mathf.Min(1f, t * 400f);
                if (env < 1e-4f && t > 0.01f) break;   // the attack starts at 0: do not stop on the first sample
                float v = 0f;
                for (int p = 0; p < ratios.Length; p++)
                    v += amps[p] * Mathf.Sin(2f * Mathf.PI * f * ratios[p] * t) * Mathf.Exp(-t * p * 0.8f);
                d[i] += v * env * amp;
            }
        }

        static void AddPluck(float[] d, float start, float f, float amp, float decay)
        {
            int s0 = (int)(start * Rate);
            for (int i = s0; i < d.Length; i++)
            {
                float t = (i - s0) / (float)Rate;
                float env = Mathf.Exp(-t / decay) * Mathf.Min(1f, t * 600f);
                if (env < 1e-4f && t > 0.01f) break;   // the attack starts at 0: do not stop on the first sample
                float v = Mathf.Sin(2f * Mathf.PI * f * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * f * t) * Mathf.Exp(-t * 3f)
                          + 0.12f * Mathf.Sin(2f * Mathf.PI * f * 4.2f * t) * Mathf.Exp(-t * 9f);
                d[i] += v * env * amp;
            }
        }

        static void AddNoise(float[] d, float start, float dur, float amp, float lowpass, Func<float, float> env, int seed)
        {
            var rng = new System.Random(seed);
            int s0 = (int)(start * Rate), n = (int)(dur * Rate);
            float y = 0f;
            for (int i = 0; i < n && s0 + i < d.Length; i++)
            {
                float x = (float)(rng.NextDouble() * 2.0 - 1.0);
                y += lowpass * (x - y);
                d[s0 + i] += y * amp * env(i / (float)n);
            }
        }

        // original melody: (semitones from A5, beats). 3/4, a slightly sad music-box waltz.
        static readonly int[,] Melody =
        {
            { 7, 1 }, { 3, 1 }, { 0, 1 },  { 2, 1 }, { 3, 1 }, { 5, 1 },
            { 7, 2 }, { 10, 1 },           { 7, 1 }, { 5, 1 }, { 3, 1 },
            { 2, 3 },                       { 0, 1 }, { 3, 1 }, { 7, 1 },
            { 5, 1 }, { 2, 1 }, { -2, 1 }, { 0, 3 }
        };

        static float[] MelodyBuffer(float beat, int octaveShift, float decay, out float length)
        {
            int beats = 0;
            for (int i = 0; i < Melody.GetLength(0); i++) beats += Melody[i, 1];
            length = beats * beat + 1.5f;
            var d = Buf(length);
            float t = 0f;
            for (int i = 0; i < Melody.GetLength(0); i++)
            {
                float f = Note(12 + Melody[i, 0] + 12 * octaveShift);
                AddPluck(d, t, f, 0.6f, decay);
                t += Melody[i, 1] * beat;
            }
            // let the tail of the last note wrap to the start so the loop is seamless
            int loopLen = (int)(beats * beat * Rate);
            var loop = new float[loopLen];
            for (int i = 0; i < d.Length; i++) loop[i % loopLen] += d[i];
            return loop;
        }

        static AudioClip Make(Sfx s)
        {
            switch (s)
            {
                case Sfx.Chime:
                {
                    var d = Buf(2.4f);
                    AddBell(d, 0f, 660f, 1f, 0.8f);      // clear church-bell strike
                    AddBell(d, 0f, 330f, 0.6f, 1.1f);    // body an octave below, so it cuts through wind and rumble
                    return Clip("Chime", d);
                }
                case Sfx.MusicBox:
                    return Clip("MusicBox", MelodyBuffer(0.52f, 0, 0.9f, out _));
                case Sfx.Whisper:
                {
                    var d = MelodyBuffer(0.8f, -2, 1.4f, out _);
                    // breathy layer: noise shaped by the melody's own envelope
                    var rng = new System.Random(7);
                    float y = 0f, envF = 0f;
                    for (int i = 0; i < d.Length; i++)
                    {
                        envF += 0.001f * (Mathf.Abs(d[i]) - envF);
                        float x = (float)(rng.NextDouble() * 2.0 - 1.0);
                        y += 0.08f * (x - y);
                        d[i] = d[i] * 0.5f + y * envF * 18f;
                    }
                    return Clip("Whisper", d);
                }
                case Sfx.Wind:
                {
                    float len = 8f;
                    var d = Buf(len);
                    AddNoise(d, 0f, len, 1f, 0.02f, u => 0.55f + 0.45f * Mathf.Sin(u * Mathf.PI * 2f * 2f) * Mathf.Sin(u * Mathf.PI * 2f), 11);
                    return Clip("Wind", d);
                }
                case Sfx.CoreHum:
                {
                    float len = 4f;
                    var d = Buf(len);
                    for (int i = 0; i < d.Length; i++)
                    {
                        float t = i / (float)Rate;
                        d[i] = 0.6f * Mathf.Sin(2f * Mathf.PI * 55f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * 110f * t)
                             + 0.15f * Mathf.Sin(2f * Mathf.PI * 82.5f * t) * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 0.5f * t));
                    }
                    AddNoise(d, 0f, len, 0.15f, 0.05f, u => 1f, 3);
                    return Clip("CoreHum", d);
                }
                case Sfx.Rumble:
                {
                    var d = Buf(4.6f);
                    AddNoise(d, 0f, 4.6f, 1f, 0.01f, u => Mathf.Sin(u * Mathf.PI), 5);
                    for (int i = 0; i < d.Length; i++)
                    {
                        float t = i / (float)Rate;
                        d[i] += 0.25f * Mathf.Sin(2f * Mathf.PI * 38f * t) * Mathf.Sin(t / 4.6f * Mathf.PI) * (0.7f + 0.3f * Mathf.Sin(t * 31f));
                    }
                    return Clip("Rumble", d);
                }
                case Sfx.DoorSlide:
                {
                    var d = Buf(0.7f);
                    AddNoise(d, 0f, 0.7f, 1f, 0.15f, u => Mathf.Sin(u * Mathf.PI) * (1f - u * 0.5f), 13);
                    AddBell(d, 0.62f, 180f, 0.4f, 0.08f);
                    return Clip("DoorSlide", d);
                }
                case Sfx.Clank:
                {
                    var d = Buf(0.6f);
                    AddBell(d, 0f, 310f, 1f, 0.12f);
                    AddNoise(d, 0f, 0.05f, 0.8f, 0.6f, u => 1f - u, 17);
                    return Clip("Clank", d);
                }
                case Sfx.Rattle:
                {
                    var d = Buf(0.7f);
                    for (int k = 0; k < 5; k++) AddBell(d, k * 0.09f, 290f + k * 23f, 0.7f, 0.06f);
                    AddNoise(d, 0f, 0.45f, 0.5f, 0.5f, u => 1f - u, 19);
                    return Clip("Rattle", d);
                }
                case Sfx.Pickup:
                {
                    var d = Buf(1.6f);
                    int[] arp = { 12, 16, 19, 24 };
                    for (int k = 0; k < arp.Length; k++) AddPluck(d, k * 0.09f, Note(arp[k]), 0.5f, 0.6f);
                    return Clip("Pickup", d);
                }
                case Sfx.Footstep:
                {
                    var d = Buf(0.16f);
                    AddNoise(d, 0f, 0.16f, 1f, 0.12f, u => Mathf.Exp(-u * 6f), Environment.TickCount);
                    return Clip("Footstep", d);
                }
                case Sfx.Land:
                {
                    var d = Buf(0.4f);
                    AddNoise(d, 0f, 0.4f, 1f, 0.04f, u => Mathf.Exp(-u * 5f), 23);
                    return Clip("Land", d);
                }
                case Sfx.Rung:
                {
                    var d = Buf(0.2f);
                    AddBell(d, 0f, 620f, 0.6f, 0.04f);
                    return Clip("Rung", d);
                }
                case Sfx.Paper:
                {
                    var d = Buf(0.45f);
                    AddNoise(d, 0f, 0.45f, 1f, 0.7f, u => (0.4f + 0.6f * Mathf.Abs(Mathf.Sin(u * 23f))) * (1f - u), 29);
                    return Clip("Paper", d);
                }
                case Sfx.Slot:
                {
                    var d = Buf(1.4f);
                    AddBell(d, 0f, 240f, 0.8f, 0.1f);
                    AddBell(d, 0.12f, 1320f, 0.5f, 0.5f);
                    return Clip("Slot", d);
                }
                case Sfx.Unlock:
                {
                    var d = Buf(3.5f);
                    int[] chord = { -12, -5, 0, 4, 7 };
                    foreach (var c in chord) AddPluck(d, 0f, Note(c), 0.35f, 1.6f);
                    AddBell(d, 0.4f, 880f, 0.6f, 1f);
                    AddNoise(d, 0f, 3.5f, 0.3f, 0.02f, u => Mathf.Sin(u * Mathf.PI), 31);
                    return Clip("Unlock", d);
                }
                case Sfx.RhythmTick:
                {
                    var d = Buf(0.5f);
                    AddBell(d, 0f, 1500f, 0.5f, 0.03f);
                    AddBell(d, 0.18f, 1500f, 0.5f, 0.03f);
                    return Clip("RhythmTick", d);
                }
                case Sfx.Chalk:
                {
                    var d = Buf(0.3f);
                    AddNoise(d, 0f, 0.3f, 1f, 0.85f, u => (0.5f + 0.5f * Mathf.Sin(u * 40f)) * (1f - u), 37);
                    return Clip("Chalk", d);
                }
            }
            return Clip("Silence", Buf(0.1f));
        }
    }
}
