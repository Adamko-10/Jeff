using System;
using UnityEngine;

namespace LanternKeeper;

/// All sounds are synthesized in code at start-up (our own, no recorded audio).
internal static class Sfx
{
    private const int Rate = 44100;

    internal static AudioClip Chime;    // the crucifix lights up
    internal static AudioClip Choir;    // the binding swell
    internal static AudioClip Banish;   // the final flash
    internal static AudioClip StunHit;  // a level 3 monster is held
    internal static AudioClip Fizzle;   // nothing to aim at
    internal static AudioClip Crumble;  // the crucifix turns to dust
    internal static AudioClip Hum;      // the keeper's "hm-hm" greeting

    private static System.Random _rng = new System.Random(618);

    internal static void Build()
    {
        Chime = Make("LK Chime", 2.2f, t =>
            Bell(t, 1046.5f, 2.2f) * 0.55f + Bell(t - 0.11f, 1568f, 2.6f) * 0.4f + Bell(t - 0.24f, 2093f, 3f) * 0.25f);

        // A major chord sung by soft detuned voices, swelling in.
        float[] chord = { 220f, 277.18f, 329.63f, 440f, 554.37f };
        Choir = Make("LK Choir", 3.2f, t =>
        {
            float env = Mathf.Clamp01(t / 1.1f) * Mathf.Clamp01((3.2f - t) / 0.7f);
            float s = 0f;
            for (int i = 0; i < chord.Length; i++)
            {
                float vib = 1f + 0.004f * Mathf.Sin(2f * Mathf.PI * (4.6f + i * 0.3f) * t);
                for (int d = -1; d <= 1; d++)
                {
                    float f = chord[i] * vib * (1f + d * 0.0035f);
                    s += Mathf.Sin(2f * Mathf.PI * f * t) + 0.32f * Mathf.Sin(4f * Mathf.PI * f * t) + 0.12f * Mathf.Sin(6f * Mathf.PI * f * t);
                }
            }
            return s / (chord.Length * 3f * 1.5f) * env * 0.9f;
        });

        float lp = 0f;
        Banish = Make("LK Banish", 2.4f, t =>
        {
            float sweep = 30f + 70f * Mathf.Exp(-t * 2.2f);
            float boom = Mathf.Sin(2f * Mathf.PI * sweep * t) * Mathf.Exp(-t * 1.6f);
            lp += (Noise() - lp) * 0.08f;
            float rush = lp * Mathf.Exp(-t * 2.5f) * 1.6f;
            float shimmer = Bell(t - 0.05f, 1760f, 1.6f) * 0.35f + Bell(t - 0.09f, 2637f, 1.8f) * 0.2f;
            return Mathf.Clamp(boom * 0.9f + rush + shimmer, -1f, 1f) * Mathf.Clamp01(t / 0.01f);
        });

        StunHit = Make("LK Stun", 1.6f, t =>
        {
            float thud = Mathf.Sin(2f * Mathf.PI * (60f + 50f * Mathf.Exp(-t * 6f)) * t) * Mathf.Exp(-t * 3.5f);
            return thud * 0.8f + Bell(t, 880f, 1.2f) * 0.35f + Bell(t - 0.06f, 1318.5f, 1.4f) * 0.25f;
        });

        float lp2 = 0f;
        Fizzle = Make("LK Fizzle", 0.45f, t =>
        {
            lp2 += (Noise() - lp2) * Mathf.Lerp(0.5f, 0.05f, t / 0.45f);
            float tone = Mathf.Sin(2f * Mathf.PI * (700f - 900f * t) * t) * 0.3f;
            return (lp2 * 0.6f + tone) * Mathf.Exp(-t * 6f);
        });

        Crumble = Make("LK Crumble", 1.1f, t =>
        {
            float grains = (_rng.NextDouble() < 0.004 * Math.Exp(-t * 2.0)) ? Noise() * 1.5f : 0f;
            float hiss = Noise() * 0.12f * Mathf.Exp(-t * 3f);
            return Mathf.Clamp(grains + hiss + Bell(t, 2349f, 0.9f) * 0.15f, -1f, 1f);
        });

        // Two soft hummed notes, going up then down: a friendly "hm-hm".
        Hum = Make("LK Hum", 0.95f, t =>
        {
            float env1 = Note(t, 0.0f, 0.38f);
            float env2 = Note(t, 0.45f, 0.45f);
            float f = t < 0.42f ? 150f + 20f * t : 128f - 15f * (t - 0.45f);
            float voice = Mathf.Sin(2f * Mathf.PI * f * t) + 0.5f * Mathf.Sin(4f * Mathf.PI * f * t) + 0.25f * Mathf.Sin(6f * Mathf.PI * f * t) + 0.1f * Mathf.Sin(10f * Mathf.PI * f * t);
            return voice * (env1 + env2) * 0.35f;
        });
    }

    private static float Note(float t, float start, float length)
    {
        float x = (t - start) / length;
        if (x < 0f || x > 1f) return 0f;
        return Mathf.Sin(x * Mathf.PI);
    }

    /// A bell tone with inharmonic partials.
    private static float Bell(float t, float f, float decay)
    {
        if (t < 0f) return 0f;
        float e = Mathf.Exp(-t * (3f / decay));
        return (Mathf.Sin(2f * Mathf.PI * f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * f * 2.756f * t) * Mathf.Exp(-t * 2f)
                + 0.25f * Mathf.Sin(2f * Mathf.PI * f * 5.404f * t) * Mathf.Exp(-t * 4f)) * e * Mathf.Clamp01(t / 0.004f);
    }

    private static float Noise() => (float)(_rng.NextDouble() * 2.0 - 1.0);

    private static AudioClip Make(string name, float seconds, Func<float, float> f)
    {
        int count = Mathf.CeilToInt(seconds * Rate);
        var data = new float[count];
        for (int i = 0; i < count; i++) data[i] = Mathf.Clamp(f(i / (float)Rate), -1f, 1f);
        AudioClip clip = AudioClip.Create(name, count, 1, Rate, false);
        clip.SetData(data, 0);
        UnityEngine.Object.DontDestroyOnLoad(clip);
        return clip;
    }

    /// Plays a clip in 3D at a position, through the game's sound volume.
    internal static AudioSource Play(AudioClip clip, Vector3 position, float volume = 0.8f, float pitch = 1f, float maxDistance = 30f, Transform follow = null)
    {
        if (!clip) return null;
        var go = new GameObject("LK Sound " + clip.name);
        go.transform.position = position;
        if (follow) go.transform.SetParent(follow, true);
        var src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.volume = volume;
        src.pitch = pitch;
        src.spatialBlend = 1f;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.minDistance = 2f;
        src.maxDistance = maxDistance;
        src.dopplerLevel = 0f;
        if (AudioManager.instance && AudioManager.instance.SoundMasterGroup)
            src.outputAudioMixerGroup = AudioManager.instance.SoundMasterGroup;
        src.Play();
        UnityEngine.Object.Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.2f);
        return src;
    }
}
