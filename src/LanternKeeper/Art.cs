using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LanternKeeper;

/// Materials and textures made in code (no asset bundle, no Unity editor needed).
internal static class Art
{
    private static Shader _lit;
    private static Shader _additive;
    private static bool _searched;
    private static Material _fallbackLit;
    private static Material _fallbackParticle;

    private static Texture2D _glow;
    private static Texture2D _beam;
    private static Texture2D _sigil;
    private static Texture2D _ring;

    private static readonly int Color_ = Shader.PropertyToID("_Color");
    private static readonly int TintColor = Shader.PropertyToID("_TintColor");
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int Emission = Shader.PropertyToID("_EmissionColor");

    /// A real game material to fall back on if the Standard shader isn't in the build.
    internal static void SetFallbacks(Material lit, Material particle)
    {
        if (lit && !_fallbackLit) _fallbackLit = lit;
        if (particle && !_fallbackParticle) _fallbackParticle = particle;
    }

    private static void FindShaders()
    {
        if (_searched) return;
        _searched = true;
        _lit = Shader.Find("Standard");
        foreach (string name in new[]
                 {
                     "Legacy Shaders/Particles/Additive", "Particles/Additive", "Mobile/Particles/Additive",
                     "Legacy Shaders/Particles/Additive (Soft)", "Particles/Standard Unlit", "Sprites/Default"
                 })
        {
            _additive = Shader.Find(name);
            if (_additive) break;
        }
        if (!_additive)
        {
            _additive = Resources.FindObjectsOfTypeAll<Shader>()
                .FirstOrDefault(s => s && s.name.Contains("Additive"));
        }
        Plugin.Log.LogInfo($"Shaders: lit = {(_lit ? _lit.name : "none (using a game material)")}, glow = {(_additive ? _additive.name : "none (using a game particle material)")}");
    }

    internal static Material Lit(Color color, float metallic = 0f, float smoothness = 0.3f, Color? emission = null)
    {
        FindShaders();
        Material m;
        if (_lit) m = new Material(_lit);
        else if (_fallbackLit) m = new Material(_fallbackLit);
        else m = new Material(Shader.Find("Diffuse") ?? Shader.Find("Unlit/Color"));
        m.name = "LK Lit";
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", null);
        if (m.HasProperty(Color_)) m.SetColor(Color_, color);
        if (m.HasProperty(BaseColor)) m.SetColor(BaseColor, color);
        // REPO's rooms have almost no reflections, so fully metallic surfaces render nearly black (seen in the
        // first test: the counter's brass cross). Keep metals mostly diffuse; their colour does the work.
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", Mathf.Min(metallic, 0.3f));
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
        if (emission.HasValue) SetEmission(m, emission.Value);
        return m;
    }

    internal static void SetEmission(Material m, Color c)
    {
        if (!m || !m.HasProperty(Emission)) return;
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        m.SetColor(Emission, c);
    }

    /// Additive glow material: black is invisible, bright colours glow.
    internal static Material Glow(Color tint, Texture2D tex = null)
    {
        FindShaders();
        Material m;
        if (_additive) m = new Material(_additive);
        else if (_fallbackParticle) m = new Material(_fallbackParticle);
        else m = new Material(Shader.Find("Sprites/Default"));
        m.name = "LK Glow";
        m.mainTexture = tex ? tex : GlowTex;
        SetTint(m, tint);
        if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
        m.renderQueue = 3100;
        return m;
    }

    internal static void SetTint(Material m, Color c)
    {
        if (!m) return;
        // The legacy additive shader doubles its tint, so halve it to keep colours as given.
        if (m.HasProperty(TintColor)) m.SetColor(TintColor, new Color(c.r * 0.5f, c.g * 0.5f, c.b * 0.5f, c.a * 0.5f));
        if (m.HasProperty(Color_)) m.SetColor(Color_, c);
        if (m.HasProperty(BaseColor)) m.SetColor(BaseColor, c);
    }

    /// Soft round dot.
    internal static Texture2D GlowTex => _glow ? _glow : _glow = MakeTex(64, (u, v) =>
    {
        float d = Mathf.Clamp01(Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f);
        float a = Mathf.Pow(1f - d, 2.2f);
        return new Color(1f, 1f, 1f, a) * a;
    });

    /// A shaft of light: bright at the bottom (v = 0), fading towards the top, fading to nothing at both sides.
    internal static Texture2D ShaftTex => _beam ? _beam : _beam = MakeTex(64, (u, v) =>
    {
        float side = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 2f);
        float a = Mathf.Pow(1f - v, 1.5f) * side * Mathf.Clamp01(v * 12f + 0.35f);
        return new Color(a, a, a, a);
    });

    /// For line renderers: even along the line, soft across it.
    internal static Texture2D LineTex => _line ? _line : _line = MakeTex(32, (u, v) =>
    {
        float a = Mathf.Pow(Mathf.Sin(v * Mathf.PI), 2.5f);
        return new Color(a, a, a, a);
    });

    private static Texture2D _line;

    /// A glowing cross: a bright solid core with a soft halo around it.
    internal static Texture2D CrossTex => _cross ? _cross : _cross = MakeTex(128, (u, v) =>
    {
        float dv = Mathf.Max(Mathf.Abs(u - 0.5f) - 0.06f, Mathf.Abs(v - 0.5f) - 0.42f);       // the upright
        float dh = Mathf.Max(Mathf.Abs(u - 0.5f) - 0.27f, Mathf.Abs(v - 0.665f) - 0.055f);    // the crossbar
        float d = Mathf.Max(0f, Mathf.Min(dv, dh));
        float core = d <= 0f ? 1f : Mathf.Exp(-d / 0.012f);
        float halo = Mathf.Exp(-d / 0.07f) * 0.55f;
        float a = Mathf.Clamp01(core + halo) * Mathf.Clamp01((0.5f - Mathf.Max(Mathf.Abs(u - 0.5f), Mathf.Abs(v - 0.5f))) * 12f);
        return new Color(a, a, a, a);
    });

    private static Texture2D _cross;

    /// God rays: uneven streaks of light fanning out from a bright centre.
    internal static Texture2D RaysTex => _rays ? _rays : _rays = MakeTex(256, (u, v) =>
    {
        Vector2 p = new Vector2(u - 0.5f, v - 0.5f) * 2f;
        float r = p.magnitude;
        float ang = Mathf.Atan2(p.y, p.x);
        float streaks = Mathf.Pow(Mathf.Abs(Mathf.Sin(ang * 7f) * 0.55f + Mathf.Sin(ang * 13f + 1.3f) * 0.3f + Mathf.Sin(ang * 23f + 4.1f) * 0.15f), 5f);
        float a = streaks * Mathf.Pow(Mathf.Clamp01(1f - r), 1.6f) + Mathf.Exp(-r * r / 0.02f) * 0.8f;
        a = Mathf.Clamp01(a) * Mathf.Clamp01((1f - r) * 8f);
        return new Color(a, a, a, a);
    });

    private static Texture2D _rays;
    private static Shader _alpha;

    /// A flat see-through black (an even darkness, e.g. inside Billy's booth). Drawn before the additive glows.
    internal static Material Veil(float alpha)
    {
        Material m = Smoke(new Color(0f, 0f, 0f, alpha));
        m.name = "LK Veil";
        m.mainTexture = Texture2D.whiteTexture;
        m.renderQueue = 3000;
        return m;
    }

    /// Alpha-blended soft puffs (dark ash, smoke): unlike the additive glow, these can be darker than what's behind.
    internal static Material Smoke(Color tint)
    {
        if (!_alpha)
            foreach (string name in new[] { "Legacy Shaders/Particles/Alpha Blended", "Particles/Alpha Blended", "Mobile/Particles/Alpha Blended", "Sprites/Default" })
            {
                _alpha = Shader.Find(name);
                if (_alpha) break;
            }
        var m = new Material(_alpha ? _alpha : Shader.Find("Sprites/Default")) { name = "LK Smoke", mainTexture = GlowTex };
        if (m.HasProperty(TintColor)) m.SetColor(TintColor, new Color(tint.r * 0.5f, tint.g * 0.5f, tint.b * 0.5f, tint.a * 0.5f)); // the legacy shader doubles it
        if (m.HasProperty(Color_)) m.SetColor(Color_, tint);
        m.renderQueue = 3050;
        return m;
    }

    /// Thin glowing ring.
    internal static Texture2D RingTex => _ring ? _ring : _ring = MakeTex(128, (u, v) =>
    {
        float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
        float a = Mathf.Exp(-Mathf.Pow((d - 0.85f) / 0.07f, 2f));
        return new Color(a, a, a, a);
    });

    /// The ground sigil: two rings, a cross, and tick marks (our own design).
    internal static Texture2D SigilTex => _sigil ? _sigil : _sigil = MakeTex(256, (u, v) =>
    {
        Vector2 p = new Vector2(u - 0.5f, v - 0.5f) * 2f;
        float r = p.magnitude;
        float ang = Mathf.Atan2(p.y, p.x);
        float a = 0f;
        a += Band(r, 0.95f, 0.022f) + Band(r, 0.86f, 0.012f) + Band(r, 0.52f, 0.016f) * 0.8f;
        // Tick marks between the outer rings.
        float tick = Mathf.Abs(Mathf.Sin(ang * 12f));
        if (r > 0.87f && r < 0.94f) a += Mathf.Clamp01((tick - 0.93f) * 14f);
        // A cross inside the inner ring.
        if (r < 0.5f)
        {
            float bar = Mathf.Min(Mathf.Abs(p.x), Mathf.Abs(p.y + 0.1f) * (Mathf.Abs(p.x) < 0.3f ? 1f : 99f));
            a += Mathf.Exp(-Mathf.Pow(bar / 0.03f, 2f));
        }
        // Small diamonds on the middle ring.
        float dia = Mathf.Abs(Mathf.Sin(ang * 4f + 0.785f));
        if (r > 0.58f && r < 0.8f && dia > 0.985f) a += 0.9f;
        a = Mathf.Clamp01(a) * Mathf.Clamp01((1f - r) * 20f);
        return new Color(a, a, a, a);
    });

    private static float Band(float r, float center, float width) => Mathf.Exp(-Mathf.Pow((r - center) / width, 2f));

    private static Texture2D MakeTex(int size, System.Func<float, float, Color> f, TextureWrapMode wrap = TextureWrapMode.Clamp)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = wrap, filterMode = FilterMode.Bilinear, name = "LK Tex" };
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
            px[y * size + x] = f((x + 0.5f) / size, (y + 0.5f) / size);
        tex.SetPixels(px);
        tex.Apply(true, false);
        Object.DontDestroyOnLoad(tex);
        return tex;
    }
}

/// Simple meshes made in code.
internal static class MeshKit
{
    private static readonly Dictionary<PrimitiveType, Mesh> Primitives = new();

    internal static Mesh Primitive(PrimitiveType type)
    {
        if (Primitives.TryGetValue(type, out Mesh m) && m) return m;
        GameObject tmp = GameObject.CreatePrimitive(type);
        m = tmp.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(tmp);
        Primitives[type] = m;
        return m;
    }

    internal static Mesh Cube => Primitive(PrimitiveType.Cube);
    internal static Mesh Sphere => Primitive(PrimitiveType.Sphere);
    internal static Mesh Cylinder => Primitive(PrimitiveType.Cylinder);
    internal static Mesh Quad => Primitive(PrimitiveType.Quad);

    /// A cone with its top cut off, from y = 0 to y = height. Closed at both ends.
    internal static Mesh Frustum(float rBottom, float rTop, float height, int segments = 20, float angleOffset = 0f)
    {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var uv = new List<Vector2>();
        var t = new List<int>();
        float slope = (rBottom - rTop) / height;
        for (int i = 0; i <= segments; i++)
        {
            float a = angleOffset + i * Mathf.PI * 2f / segments;
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 normal = new Vector3(dir.x, slope, dir.z).normalized;
            v.Add(dir * rBottom); n.Add(normal); uv.Add(new Vector2(i / (float)segments, 0f));
            v.Add(dir * rTop + Vector3.up * height); n.Add(normal); uv.Add(new Vector2(i / (float)segments, 1f));
        }
        for (int i = 0; i < segments; i++)
        {
            int b = i * 2;
            t.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
        }
        Cap(v, n, uv, t, rBottom, 0f, segments, angleOffset, false);
        Cap(v, n, uv, t, rTop, height, segments, angleOffset, true);
        return Build(v, n, uv, t, "LK Frustum");
    }

    /// An open tube from y = 0 to y = height; v runs from 0 at the bottom to 1 at the top.
    internal static Mesh Tube(float radius, float height, int segments = 24)
    {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var uv = new List<Vector2>();
        var t = new List<int>();
        for (int i = 0; i <= segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            v.Add(dir * radius); n.Add(dir); uv.Add(new Vector2(i / (float)segments, 0f));
            v.Add(dir * radius + Vector3.up * height); n.Add(dir); uv.Add(new Vector2(i / (float)segments, 1f));
        }
        for (int i = 0; i < segments; i++)
        {
            int b = i * 2;
            // Both faces, so it shows from inside and outside.
            t.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
            t.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
        }
        return Build(v, n, uv, t, "LK Tube");
    }

    /// A ring (torus) lying flat in the XZ plane.
    internal static Mesh Torus(float radius, float thickness, int segments = 24, int sides = 8)
    {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var uv = new List<Vector2>();
        var t = new List<int>();
        for (int i = 0; i <= segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            var c = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            for (int j = 0; j <= sides; j++)
            {
                float b = j * Mathf.PI * 2f / sides;
                Vector3 normal = c * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                v.Add(c * radius + normal * thickness); n.Add(normal);
                uv.Add(new Vector2(i / (float)segments, j / (float)sides));
            }
        }
        for (int i = 0; i < segments; i++)
        for (int j = 0; j < sides; j++)
        {
            int a0 = i * (sides + 1) + j, a1 = a0 + sides + 1;
            t.AddRange(new[] { a0, a0 + 1, a1, a1, a0 + 1, a1 + 1 });
        }
        return Build(v, n, uv, t, "LK Torus");
    }

    private static void Cap(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t, float r, float y, int seg, float off, bool up)
    {
        int c = v.Count;
        v.Add(new Vector3(0f, y, 0f)); n.Add(up ? Vector3.up : Vector3.down); uv.Add(new Vector2(0.5f, 0.5f));
        for (int i = 0; i <= seg; i++)
        {
            float a = off + i * Mathf.PI * 2f / seg;
            v.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r)); n.Add(up ? Vector3.up : Vector3.down);
            uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
        }
        for (int i = 0; i < seg; i++)
        {
            if (up) t.AddRange(new[] { c, c + i + 2, c + i + 1 });
            else t.AddRange(new[] { c, c + i + 1, c + i + 2 });
        }
    }

    private static Mesh Build(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t, string name)
    {
        var m = new Mesh { name = name };
        m.SetVertices(v);
        m.SetNormals(n);
        m.SetUVs(0, uv);
        m.SetTriangles(t, 0);
        m.RecalculateBounds();
        Object.DontDestroyOnLoad(m);
        return m;
    }

    /// Adds a mesh part under a parent.
    internal static GameObject Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Vector3 scale, Vector3 euler = default, bool shadows = true)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = shadows;
        return go;
    }

    internal static Transform Pivot(Transform parent, string name, Vector3 pos, Vector3 euler = default)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        return go.transform;
    }
}
