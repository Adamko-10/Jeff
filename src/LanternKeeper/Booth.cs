using System.Linq;
using TMPro;
using UnityEngine;

namespace LanternKeeper;

/// Billy's shop booth (Adam, 2026-11-21: "make a little shop thing like he has in the original game like model it
/// and make it dark so u only see his eyes"): a small wooden kiosk around him, open at the front above his counter,
/// a sign on top, a lamp over the counter. Inside it's dark: a black veil across the window hides him and only his
/// eyes glow through (BillyBody.GlowEyes). Our own build from boxes. Only with Billy's model; the built-in lantern
/// look keeps the plain counter.
/// Billy's space: on the floor at his spot, +Z towards the customer; his counter is at z 0.675-1.225, top 0.93.
internal static class Booth
{
    internal const float HalfWidth = 0.88f, Height = 2.5f, Back = -0.46f, Front = 0.64f;
    private const float WindowHalf = 0.59f, WindowBottom = 0.95f, WindowTop = 1.94f;
    private static readonly Color LampColor = new Color(1f, 0.72f, 0.42f);

    internal static void Build(Transform npc)
    {
        Transform booth = MeshKit.Pivot(npc, "Booth", Vector3.zero);
        Material wood = Art.Lit(new Color(0.2f, 0.12f, 0.07f), 0f, 0.2f);
        Material woodDark = Art.Lit(new Color(0.1f, 0.06f, 0.035f), 0f, 0.2f);
        Material woodLight = Art.Lit(new Color(0.36f, 0.24f, 0.13f), 0f, 0.25f);
        Material iron = Art.Lit(new Color(0.12f, 0.12f, 0.13f), 0.3f, 0.4f);

        float depth = Front - Back, midZ = (Front + Back) * 0.5f;
        float windowMid = (WindowBottom + WindowTop) * 0.5f, windowH = WindowTop - WindowBottom;

        // Walls (solid: players bump into them) and the roof.
        Solid(Box(booth, "Back Wall", woodDark, new Vector3(0f, Height * 0.5f, Back + 0.02f), new Vector3(HalfWidth * 2f, Height, 0.04f)));
        Solid(Box(booth, "Side L", wood, new Vector3(-HalfWidth + 0.02f, Height * 0.5f, midZ), new Vector3(0.04f, Height, depth)));
        Solid(Box(booth, "Side R", wood, new Vector3(HalfWidth - 0.02f, Height * 0.5f, midZ), new Vector3(0.04f, Height, depth)));
        Box(booth, "Roof", woodDark, new Vector3(0f, Height + 0.025f, midZ + 0.06f), new Vector3(HalfWidth * 2f + 0.12f, 0.05f, depth + 0.24f));
        Box(booth, "Roof Trim", woodLight, new Vector3(0f, Height - 0.03f, Front + 0.18f), new Vector3(HalfWidth * 2f + 0.14f, 0.12f, 0.035f));
        // Corner posts.
        foreach (float x in new[] { -HalfWidth, HalfWidth })
        foreach (float z in new[] { Back + 0.04f, Front })
            Box(booth, "Post", woodDark, new Vector3(x, Height * 0.5f, z), new Vector3(0.08f, Height, 0.08f));

        // The front: solid below and beside the window, a header with the sign above it.
        Box(booth, "Front Low", wood, new Vector3(0f, WindowBottom * 0.5f, Front), new Vector3(HalfWidth * 2f, WindowBottom, 0.04f));
        float side = HalfWidth - WindowHalf;
        Box(booth, "Front L", wood, new Vector3(-(WindowHalf + side * 0.5f), windowMid, Front), new Vector3(side, windowH, 0.04f));
        Box(booth, "Front R", wood, new Vector3(WindowHalf + side * 0.5f, windowMid, Front), new Vector3(side, windowH, 0.04f));
        Box(booth, "Header", wood, new Vector3(0f, (WindowTop + Height) * 0.5f, Front), new Vector3(HalfWidth * 2f, Height - WindowTop, 0.04f));
        // Window frame.
        Box(booth, "Frame Top", woodDark, new Vector3(0f, WindowTop + 0.02f, Front + 0.025f), new Vector3(WindowHalf * 2f + 0.1f, 0.06f, 0.05f));
        Box(booth, "Frame L", woodDark, new Vector3(-WindowHalf - 0.03f, windowMid, Front + 0.025f), new Vector3(0.06f, windowH + 0.06f, 0.05f));
        Box(booth, "Frame R", woodDark, new Vector3(WindowHalf + 0.03f, windowMid, Front + 0.025f), new Vector3(0.06f, windowH + 0.06f, 0.05f));
        Box(booth, "Sill", woodLight, new Vector3(0f, WindowBottom - 0.01f, Front + 0.02f), new Vector3(WindowHalf * 2f + 0.12f, 0.04f, 0.1f));

        // The sign.
        Box(booth, "Sign", woodLight, new Vector3(0f, 2.22f, Front + 0.045f), new Vector3(1.24f, 0.32f, 0.035f), new Vector3(0f, 0f, -1.5f));
        Box(booth, "Sign Edge", woodDark, new Vector3(0f, 2.22f, Front + 0.035f), new Vector3(1.3f, 0.38f, 0.02f), new Vector3(0f, 0f, -1.5f));
        SignText(booth, new Vector3(0f, 2.215f, Front + 0.065f), "BILLY'S");

        // Darkness inside: a black veil across the window (the side walls keep side views out).
        MeshKit.Part(booth, "Darkness", MeshKit.Quad, Art.Veil(0.93f), new Vector3(0f, windowMid, Front - 0.03f),
            new Vector3(WindowHalf * 2f + 0.04f, windowH + 0.04f, 1f), new Vector3(0f, 180f, 0f), false);

        // Two small lamps hanging from the roof trim, either side of the sign, lighting the counter.
        Material bulb = Art.Lit(LampColor, 0f, 0f, LampColor * 2.5f);
        foreach (float x in new[] { -0.74f, 0.74f })
        {
            Box(booth, "Lamp Arm", iron, new Vector3(x, 2.36f, Front + 0.2f), new Vector3(0.025f, 0.18f, 0.025f));
            MeshKit.Part(booth, "Lamp Shade", MeshKit.Frustum(0.08f, 0.03f, 0.06f, 16), iron, new Vector3(x, 2.21f, Front + 0.2f), Vector3.one);
            MeshKit.Part(booth, "Lamp Bulb", MeshKit.Sphere, bulb, new Vector3(x, 2.2f, Front + 0.2f), Vector3.one * 0.045f, default, false);
            var lampGo = new GameObject("Lamp Light");
            lampGo.transform.SetParent(booth, false);
            lampGo.transform.localPosition = new Vector3(x * 0.8f, 2.1f, Front + 0.35f);
            Light lamp = lampGo.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = LampColor;
            lamp.range = 2.4f;
            lamp.intensity = 0.75f;
            lamp.shadows = LightShadows.None;
        }

        // A few things on the counter (left of the crucifix spot; the candle is on the far left, the radio back right).
        Material red = Art.Lit(new Color(0.35f, 0.07f, 0.06f), 0f, 0.3f);
        Material green = Art.Lit(new Color(0.08f, 0.2f, 0.12f), 0f, 0.3f);
        Material paper = Art.Lit(new Color(0.8f, 0.75f, 0.62f), 0f, 0.1f);
        Material glass = Art.Lit(new Color(0.25f, 0.35f, 0.3f), 0f, 0.8f);
        Material cork = Art.Lit(new Color(0.45f, 0.32f, 0.18f), 0f, 0.2f);
        Box(booth, "Book", red, new Vector3(-0.22f, 0.955f, 0.98f), new Vector3(0.2f, 0.04f, 0.15f), new Vector3(0f, 12f, 0f));
        Box(booth, "Book", green, new Vector3(-0.21f, 0.99f, 0.97f), new Vector3(0.17f, 0.035f, 0.13f), new Vector3(0f, -8f, 0f));
        Box(booth, "Note", paper, new Vector3(-0.06f, 0.938f, 1.13f), new Vector3(0.12f, 0.004f, 0.09f), new Vector3(0f, 20f, 0f));
        MeshKit.Part(booth, "Jar", MeshKit.Cylinder, glass, new Vector3(0.36f, 1.0f, 1.08f), new Vector3(0.08f, 0.065f, 0.08f));
        MeshKit.Part(booth, "Jar Cork", MeshKit.Cylinder, cork, new Vector3(0.36f, 1.075f, 1.08f), new Vector3(0.06f, 0.015f, 0.06f));
    }

    private static GameObject Box(Transform parent, string name, Material mat, Vector3 pos, Vector3 size, Vector3 euler = default)
        => MeshKit.Part(parent, name, MeshKit.Cube, mat, pos, size, euler);

    private static void Solid(GameObject go)
    {
        go.AddComponent<BoxCollider>();
        go.layer = 0;
    }

    /// Painted letters on the sign, in one of the game's own fonts.
    private static void SignText(Transform parent, Vector3 pos, string text)
    {
        try
        {
            var go = new GameObject("Sign Text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, -1.5f); // TextMeshPro reads from -Z; customers look from +Z
            var tmp = go.AddComponent<TextMeshPro>();
            TMP_FontAsset font = Resources.FindObjectsOfTypeAll<TMP_FontAsset>()
                .Where(f => f)
                .OrderByDescending(f => f.name.ToLowerInvariant().Contains("teko") || f.name.ToLowerInvariant().Contains("bold"))
                .FirstOrDefault() ?? TMP_Settings.defaultFontAsset;
            if (font) tmp.font = font;
            tmp.text = text;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.2f;
            tmp.fontSizeMax = 8f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.characterSpacing = 6f;
            tmp.color = new Color(0.93f, 0.85f, 0.66f);
            tmp.rectTransform.sizeDelta = new Vector2(1.1f, 0.25f);
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
        }
        catch (System.Exception e)
        {
            Plugin.Log.LogWarning("Couldn't write the sign on Billy's booth: " + e.Message);
        }
    }
}
