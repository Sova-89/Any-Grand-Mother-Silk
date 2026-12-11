using System;
using System.Collections.Generic;

namespace AnyGms
{
    /// <summary>All numbers of one fight derived from the single Level knob.
    /// M is the speed factor: Level 1 = x1.6, Level 2 = x2.2. Every duration is divided by M^k,
    /// where k says how hard that kind of time is compressed:
    ///   wind-ups k~0.9 (never below their floor), idle gaps k~0.6, hand overlap k~1.3.</summary>
    public sealed class Tune
    {
        public readonly float Level, M;
        public readonly bool Overlap, OverlapAttacks, EarlyCombos, Debug;
        public readonly int Needles, SpikeFloorsMax;
        public readonly bool SpikeStorm;
        public readonly float SpikeStagger;
        public readonly float NeedleDelay;

        public Tune(float level, bool overlap, bool overlapAttacks, bool earlyCombos, bool debug, int needles, float needleDelay, bool spikeStorm = false, int spikeMax = 5, float spikeStagger = 0.5f)
        {
            Level = level; M = 1f + 0.6f * level;
            Overlap = overlap; OverlapAttacks = overlapAttacks; EarlyCombos = earlyCombos; Debug = debug;
            Needles = needles; NeedleDelay = needleDelay;
            SpikeStorm = spikeStorm; SpikeFloorsMax = spikeMax; SpikeStagger = spikeStagger;
        }

        /// <summary>v shortened by M^k, but never below floor (and never raised if it was already shorter).</summary>
        public float Dur(float v, double k, float floor)
        {
            if (v <= floor) return v;
            float nv = (float)(v / Math.Pow(M, k));
            return nv < floor ? floor : nv;
        }

        /// <summary>Plain speed-up of a number (projectile speed etc.): +frac per Level.</summary>
        public float Up(float v, float fracPerLevel) => v * (1f + fracPerLevel * Level);

        /// <summary>Animation speed: base multiplier (at Level 1) scaled by Level; never makes the clip
        /// shorter than minSeconds (so telegraphs stay readable).</summary>
        public float ClipMult(float baseMult, float clipSeconds, float minSeconds)
        {
            float m = 1f + (baseMult - 1f) * Level;
            if (minSeconds > 0f && clipSeconds > 0f) m = Math.Min(m, Math.Max(1f, clipSeconds / minSeconds));
            return Math.Max(1f, m);
        }

        /// <summary>Per-clip speed table for the boss body (base multiplier at Level 1, minimum clip length in seconds).</summary>
        public static readonly Dictionary<string, KeyValuePair<float, float>> Clips = new Dictionary<string, KeyValuePair<float, float>>
        {
            { "DashSlash Antic",   new KeyValuePair<float, float>(1.50f, 0.50f) },  // dash wind-up 0.83 s -> ~0.55 s, not below 0.5
            { "DashSlash",         new KeyValuePair<float, float>(1.20f, 0f) },
            { "DashSlash Recover", new KeyValuePair<float, float>(1.20f, 0f) },
            { "DashSlash End",     new KeyValuePair<float, float>(1.30f, 0f) },
            { "Cast",              new KeyValuePair<float, float>(1.45f, 1.20f) },  // web cast 1.75 s -> ~1.2 s
            { "Dash Antic",        new KeyValuePair<float, float>(1.30f, 0.35f) },
            { "Dash",              new KeyValuePair<float, float>(1.20f, 0f) },
            { "Drift B",           new KeyValuePair<float, float>(1.20f, 0f) },
            { "Drift F",           new KeyValuePair<float, float>(1.20f, 0f) },
            { "Drift F Recover",   new KeyValuePair<float, float>(1.20f, 0f) },
            { "Turn Recover",      new KeyValuePair<float, float>(1.20f, 0f) },
        };
    }
}
