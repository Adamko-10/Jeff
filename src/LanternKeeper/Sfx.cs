using System;
using System.IO;
using UnityEngine;

namespace LanternKeeper;

/// The sounds. Built in: synthesized in code at start-up (our own, no recorded audio).
/// On top of that, a WAV file in the mod's "sounds" folder replaces the sound with the same name
/// (cast, castfail, fizzle, bind, chainbreak, charge, radio, banish, crumble, hum, chime, choir). Those files are
/// whatever the player put there (on Adam's PC: DOORS sounds); they're never part of the mod itself.
internal static class Sfx
{
    private const int Rate = 44100;

    internal static AudioClip Chime;      // the crucifix lights up (built-in cast)
    internal static AudioClip Choir;      // the binding swell (built-in cast)
    internal static AudioClip Cast;       // the whole cast, if a file gives one (replaces Chime + Choir)
    internal static AudioClip CastFail;   // the whole cast on a level 3 monster, ending as the cross shatters (file only)
    internal static AudioClip Charge;     // the cross rises out of the hand (file only)
    internal static AudioClip Banish;     // the final flash
    internal static AudioClip Bind;       // the chains lock on a level 3 monster
    internal static AudioClip ChainBreak; // the stun ends and the chains snap
    internal static AudioClip Fizzle;     // nothing to aim at
    internal static AudioClip Crumble;    // the crucifix turns to dust
    internal static AudioClip Hum;        // Billy's "hm-hm" greeting
    internal static AudioClip Radio;      // music from Billy's radio (file only)

    private static System.Random _rng = new System.Random(618);

    internal static void Build()
    {
        Chime = Make("LK Chime", 2.2f, t =>
            Bell(t, 1046.5f, 2.2f) * 0.55f + Bell(t - 0.11f, 1568f, 2.6f) * 0.4f + Bell(t - 0.24f, 2093f, 3f) * 0.25f);

        // A major chord sung by soft detuned voices, swelling in over the whole bind.
        float[] chord = { 220f, 277.18f, 329.63f, 440f, 554.37f };
        const float choirLength = CrucifixItem.BanishBindTime + 0.6f;
        Choir = Make("LK Choir", choirLength, t =>
        {
            float env = Mathf.Clamp01(t / 2.5f) * Mathf.Clamp01((choirLength - t) / 0.8f) * (0.8f + 0.2f * Mathf.Clamp01(t / choirLength));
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

        Bind = Make("LK Bind", 1.6f, t =>
        {
            float thud = Mathf.Sin(2f * Mathf.PI * (60f + 50f * Mathf.Exp(-t * 6f)) * t) * Mathf.Exp(-t * 3.5f);
            return thud * 0.8f + Bell(t, 880f, 1.2f) * 0.35f + Bell(t - 0.06f, 1318.5f, 1.4f) * 0.25f;
        });

        // Metal links snapping: a few sharp clinks over a short rattle.
        ChainBreak = Make("LK Chain Break", 1.2f, t =>
        {
            float clinks = Bell(t, 2480f, 0.35f) * 0.45f + Bell(t - 0.07f, 3120f, 0.3f) * 0.35f + Bell(t - 0.16f, 2760f, 0.4f) * 0.3f + Bell(t - 0.3f, 3550f, 0.25f) * 0.2f;
            float rattle = Noise() * 0.35f * Mathf.Exp(-t * 7f) * (0.5f + 0.5f * Mathf.Sin(t * 180f));
            return Mathf.Clamp(clinks + rattle, -1f, 1f);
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

        LoadFiles();
    }

    // ---------- sound files ----------

    private static void LoadFiles()
    {
        string dir = Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "sounds");
        if (!Directory.Exists(dir)) return;
        var loaded = new System.Collections.Generic.List<string>();
        foreach (string file in Directory.GetFiles(dir, "*.wav"))
        {
            string name = Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
            AudioClip clip;
            try
            {
                clip = LoadWav(file, "LK " + name);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Couldn't read sounds/{Path.GetFileName(file)}: {e.Message}");
                continue;
            }
            switch (name)
            {
                case "cast": Cast = clip; break;
                case "castfail": CastFail = clip; break;
                case "charge": Charge = clip; break;
                case "banish": Banish = clip; break;
                case "bind": Bind = clip; break;
                case "chainbreak": ChainBreak = clip; break;
                case "fizzle": Fizzle = clip; break;
                case "crumble": Crumble = clip; break;
                case "hum": Hum = clip; break;
                case "radio": Radio = clip; break;
                case "chime": Chime = clip; break;
                case "choir": Choir = clip; break;
                default:
                    Plugin.Log.LogWarning($"sounds/{Path.GetFileName(file)}: no sound has that name, so it isn't used.");
                    continue;
            }
            loaded.Add($"{name} ({clip.length:0.0} s)");
        }
        if (loaded.Count > 0) Plugin.Log.LogInfo("Sound files from the sounds folder: " + string.Join(", ", loaded) + ".");
    }

    /// Reads a PCM WAV file (16-bit, or 32-bit float), any rate, mono or stereo.
    private static AudioClip LoadWav(string path, string name)
    {
        byte[] b = File.ReadAllBytes(path);
        if (b.Length < 44 || b[0] != 'R' || b[1] != 'I' || b[2] != 'F' || b[3] != 'F' || b[8] != 'W' || b[9] != 'A' || b[10] != 'V' || b[11] != 'E')
            throw new Exception("not a WAV file");
        int channels = 0, rate = 0, bits = 0, format = 0, dataStart = -1, dataLength = 0;
        int p = 12;
        while (p + 8 <= b.Length)
        {
            string id = System.Text.Encoding.ASCII.GetString(b, p, 4);
            int size = BitConverter.ToInt32(b, p + 4);
            if (id == "fmt ")
            {
                format = BitConverter.ToUInt16(b, p + 8);
                channels = BitConverter.ToUInt16(b, p + 10);
                rate = BitConverter.ToInt32(b, p + 12);
                bits = BitConverter.ToUInt16(b, p + 22);
            }
            else if (id == "data")
            {
                dataStart = p + 8;
                dataLength = Math.Min(size, b.Length - dataStart);
                break;
            }
            p += 8 + size + (size & 1);
        }
        if (dataStart < 0 || channels < 1 || rate <= 0) throw new Exception("no audio data");
        float[] data;
        if (format == 1 && bits == 16)
        {
            data = new float[dataLength / 2];
            for (int i = 0; i < data.Length; i++) data[i] = BitConverter.ToInt16(b, dataStart + i * 2) / 32768f;
        }
        else if (format == 3 && bits == 32)
        {
            data = new float[dataLength / 4];
            for (int i = 0; i < data.Length; i++) data[i] = BitConverter.ToSingle(b, dataStart + i * 4);
        }
        else throw new Exception($"unsupported WAV format {format}, {bits}-bit (use 16-bit PCM)");

        AudioClip clip = AudioClip.Create(name, data.Length / channels, channels, rate, false);
        clip.SetData(data, 0);
        UnityEngine.Object.DontDestroyOnLoad(clip);
        return clip;
    }

    // ---------- making sounds ----------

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

    // ---------- playing ----------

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

    /// Fades a playing sound out over a few seconds, then removes it.
    internal static void FadeOut(AudioSource src, float seconds)
    {
        if (!src) return;
        src.gameObject.AddComponent<SfxFade>().Begin(src, seconds);
    }

    /// Music from Billy's radio: loops, through the game's music volume. Thin like a small speaker up close,
    /// muffled further away.
    internal static AudioSource PlayRadio(Transform parent, Vector3 localPos, float volume)
    {
        if (!Radio || volume <= 0f) return null;
        var go = new GameObject("LK Radio");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var src = go.AddComponent<AudioSource>();
        src.clip = Radio;
        src.loop = true;
        src.volume = volume;
        src.spatialBlend = 1f;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.minDistance = 1.5f;
        src.maxDistance = 24f;
        src.dopplerLevel = 0f;
        if (AudioManager.instance && AudioManager.instance.MusicMasterGroup)
            src.outputAudioMixerGroup = AudioManager.instance.MusicMasterGroup;
        go.AddComponent<AudioHighPassFilter>().cutoffFrequency = 220f;
        go.AddComponent<AudioLowPassFilter>();
        go.AddComponent<RadioMuffle>();
        src.Play();
        return src;
    }
}

internal class SfxFade : MonoBehaviour
{
    private AudioSource _src;
    private float _speed, _start;

    internal void Begin(AudioSource src, float seconds)
    {
        _src = src;
        _start = src.volume;
        _speed = _start / Mathf.Max(0.05f, seconds);
    }

    private void Update()
    {
        if (!_src) return;
        _src.volume = Mathf.MoveTowards(_src.volume, 0f, _speed * Time.deltaTime);
        if (_src.volume <= 0.001f) Destroy(gameObject);
    }
}

/// Muffles the radio with distance (like a radio heard from another room).
internal class RadioMuffle : MonoBehaviour
{
    private AudioLowPassFilter _lp;

    private void Awake() => _lp = GetComponent<AudioLowPassFilter>();

    private void Update()
    {
        Camera cam = Camera.main;
        if (!_lp || !cam) return;
        float d = Vector3.Distance(cam.transform.position, transform.position);
        _lp.cutoffFrequency = Mathf.Lerp(12000f, 900f, Mathf.InverseLerp(3f, 16f, d));
    }
}
