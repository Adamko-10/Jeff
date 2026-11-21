using UnityEngine;

namespace LanternKeeper;

/// What the shopkeeper's body does: stand behind the counter, look at a point, wave, gesture at the counter.
/// Billy's model (BillyBody) when billy.glb is there; otherwise the built-in lantern look (LanternBody).
internal abstract class KeeperBody : MonoBehaviour
{
    /// Where his head is (for sounds).
    internal abstract Vector3 HeadPosition { get; }

    /// Called every frame with the world point he should look at.
    internal abstract void Tick(float dt, float t, Vector3 look);

    internal abstract void Greet();

    /// Points at the counter (world position of the item on it).
    internal abstract void Offer(Vector3 counterSpot);

    /// 0 -> 1 -> 0 over the length, with quick ramps.
    protected static float Bell(float t, float length)
    {
        float a = Mathf.Clamp01(t / 0.35f);
        float b = Mathf.Clamp01((length - t) / 0.45f);
        return Mathf.SmoothStep(0f, 1f, Mathf.Min(a, b));
    }
}

/// The built-in look, made in code (the 1.0.0 keeper): tall and thin, a long dark coat, an old iron lantern
/// for a head. Shown when billy.glb is missing, e.g. for a friend who has the mod but not the model file.
internal class LanternBody : KeeperBody
{
    private static readonly Color FlameColor = new Color(1f, 0.7f, 0.32f);

    private Transform _head, _flame, _flameGlow;
    private Transform _armL, _foreL, _armR, _foreR;
    private readonly Transform[] _eyes = new Transform[2];
    private Light _light;
    private Material _flameMat, _glassMat;
    private float _nextBlink = 3f, _blink, _brighten;
    private float _waveT = -1f, _offerT = -1f;
    private Quaternion _headRot = Quaternion.identity;

    internal override Vector3 HeadPosition => _head.position;

    internal static LanternBody Create(Transform parent)
    {
        var go = new GameObject("Body");
        go.transform.SetParent(parent, false);
        var body = go.AddComponent<LanternBody>();
        body.Build();
        return body;
    }

    private void Build()
    {
        Transform body = transform;
        Material coat = Art.Lit(new Color(0.075f, 0.08f, 0.11f), 0f, 0.25f);
        Material coatEdge = Art.Lit(new Color(0.12f, 0.12f, 0.16f), 0f, 0.2f);
        Material brass = Art.Lit(new Color(0.78f, 0.58f, 0.28f), 1f, 0.55f, new Color(0.78f, 0.58f, 0.28f) * 0.08f);
        Material iron = Art.Lit(new Color(0.16f, 0.16f, 0.17f), 0.9f, 0.45f);
        Material scarf = Art.Lit(new Color(0.42f, 0.07f, 0.06f), 0f, 0.3f);
        Material skin = Art.Lit(new Color(0.62f, 0.6f, 0.56f), 0f, 0.35f);
        Material dark = Art.Lit(new Color(0.02f, 0.02f, 0.02f), 0f, 0.1f);
        _flameMat = Art.Lit(new Color(1f, 0.9f, 0.6f), 0f, 0f, FlameColor * 4f);
        _glassMat = Art.Glow(new Color(1f, 0.62f, 0.25f) * 0.18f);

        // Long coat, wide at the hem.
        MeshKit.Part(body, "Coat", MeshKit.Frustum(0.44f, 0.25f, 1.38f, 24), coat, Vector3.zero, Vector3.one);
        MeshKit.Part(body, "Hem", MeshKit.Torus(0.435f, 0.018f, 28, 6), brass, new Vector3(0f, 0.03f, 0f), Vector3.one, default, false);
        MeshKit.Part(body, "Seam", MeshKit.Cube, coatEdge, new Vector3(0f, 0.7f, 0.345f), new Vector3(0.03f, 1.3f, 0.02f), new Vector3(-7.5f, 0f, 0f));
        for (int i = 0; i < 4; i++)
        {
            float y = 0.55f + i * 0.2f;
            float r = Mathf.Lerp(0.44f, 0.25f, y / 1.38f);
            MeshKit.Part(body, "Button", MeshKit.Sphere, brass, new Vector3(0.05f, y, r + 0.005f), Vector3.one * 0.035f);
        }
        // Belt.
        MeshKit.Part(body, "Belt", MeshKit.Frustum(0.36f, 0.355f, 0.06f, 24), Art.Lit(new Color(0.18f, 0.1f, 0.06f), 0f, 0.4f), new Vector3(0f, 0.6f, 0f), Vector3.one);
        MeshKit.Part(body, "Buckle", MeshKit.Cube, brass, new Vector3(0f, 0.63f, 0.36f), new Vector3(0.07f, 0.07f, 0.02f));

        // Shoulders and collar.
        MeshKit.Part(body, "Chest", MeshKit.Frustum(0.25f, 0.31f, 0.24f, 24), coat, new Vector3(0f, 1.36f, 0f), Vector3.one);
        MeshKit.Part(body, "Shoulders", MeshKit.Sphere, coat, new Vector3(0f, 1.6f, 0f), new Vector3(0.64f, 0.16f, 0.4f));
        MeshKit.Part(body, "Scarf", MeshKit.Frustum(0.19f, 0.16f, 0.1f, 20), scarf, new Vector3(0f, 1.63f, 0f), Vector3.one);
        MeshKit.Part(body, "Scarf Tail", MeshKit.Cube, scarf, new Vector3(0.1f, 1.45f, 0.24f), new Vector3(0.09f, 0.32f, 0.03f), new Vector3(-12f, 0f, 8f));
        MeshKit.Part(body, "Collar", MeshKit.Frustum(0.17f, 0.21f, 0.16f, 20), coatEdge, new Vector3(0f, 1.66f, 0f), Vector3.one);
        MeshKit.Part(body, "Neck", MeshKit.Cylinder, iron, new Vector3(0f, 1.82f, 0f), new Vector3(0.07f, 0.06f, 0.07f));

        // The lantern head.
        _head = MeshKit.Pivot(body, "Head", new Vector3(0f, 1.88f, 0f));
        MeshKit.Part(_head, "Base", MeshKit.Cube, iron, new Vector3(0f, 0.02f, 0f), new Vector3(0.33f, 0.05f, 0.33f));
        MeshKit.Part(_head, "Base Rim", MeshKit.Cube, brass, new Vector3(0f, 0.05f, 0f), new Vector3(0.3f, 0.015f, 0.3f));
        foreach (var (x, z) in new[] { (1, 1), (1, -1), (-1, 1), (-1, -1) })
            MeshKit.Part(_head, "Post", MeshKit.Cube, iron, new Vector3(x * 0.14f, 0.23f, z * 0.14f), new Vector3(0.032f, 0.38f, 0.032f));
        MeshKit.Part(_head, "Top", MeshKit.Cube, iron, new Vector3(0f, 0.43f, 0f), new Vector3(0.34f, 0.04f, 0.34f));
        MeshKit.Part(_head, "Roof", MeshKit.Frustum(0.25f, 0.035f, 0.16f, 4, Mathf.PI / 4f), iron, new Vector3(0f, 0.45f, 0f), Vector3.one);
        MeshKit.Part(_head, "Cap", MeshKit.Sphere, brass, new Vector3(0f, 0.62f, 0f), Vector3.one * 0.05f);
        MeshKit.Part(_head, "Handle", MeshKit.Torus(0.07f, 0.012f, 20, 6), iron, new Vector3(0f, 0.68f, 0f), Vector3.one, new Vector3(90f, 0f, 0f));
        // Glass panes (soft glow) on four sides.
        for (int i = 0; i < 4; i++)
        {
            Quaternion q = Quaternion.Euler(0f, i * 90f, 0f);
            Vector3 p = q * new Vector3(0f, 0.23f, 0.128f);
            MeshKit.Part(_head, "Glass", MeshKit.Quad, _glassMat, p, new Vector3(0.25f, 0.34f, 1f), new Vector3(0f, i * 90f + 180f, 0f), false);
            MeshKit.Part(_head, "Glass Back", MeshKit.Quad, _glassMat, p, new Vector3(0.25f, 0.34f, 1f), new Vector3(0f, i * 90f, 0f), false);
        }
        // The flame, and two dark eyes in front of it.
        _flame = MeshKit.Part(_head, "Flame", MeshKit.Sphere, _flameMat, new Vector3(0f, 0.2f, 0f), new Vector3(0.09f, 0.15f, 0.09f), default, false).transform;
        _flameGlow = MeshKit.Part(_head, "Flame Glow", MeshKit.Quad, Art.Glow(FlameColor * 1.1f), new Vector3(0f, 0.22f, 0f), Vector3.one * 0.5f, default, false).transform;
        _eyes[0] = MeshKit.Part(_head, "Eye", MeshKit.Sphere, dark, new Vector3(-0.045f, 0.25f, 0.1f), new Vector3(0.035f, 0.05f, 0.012f), default, false).transform;
        _eyes[1] = MeshKit.Part(_head, "Eye", MeshKit.Sphere, dark, new Vector3(0.045f, 0.25f, 0.1f), new Vector3(0.035f, 0.05f, 0.012f), default, false).transform;

        var lightGo = new GameObject("Lantern Light");
        lightGo.transform.SetParent(_head, false);
        lightGo.transform.localPosition = new Vector3(0f, 0.22f, 0.05f);
        _light = lightGo.AddComponent<Light>();
        _light.type = LightType.Point;
        _light.color = FlameColor;
        _light.range = 7f;
        _light.intensity = 2.2f;
        _light.shadows = LightShadows.Soft;
        _light.shadowStrength = 0.6f;

        // Long arms with pale, thin fingers.
        _armL = Arm(-1, coat, brass, skin, out _foreL);
        _armR = Arm(1, coat, brass, skin, out _foreR);
    }

    private Transform Arm(int side, Material sleeve, Material cuff, Material skin, out Transform fore)
    {
        Transform shoulder = MeshKit.Pivot(transform, side < 0 ? "Arm L" : "Arm R", new Vector3(side * 0.31f, 1.56f, 0f), new Vector3(0f, 0f, side * 6f));
        MeshKit.Part(shoulder, "Upper", MeshKit.Cylinder, sleeve, new Vector3(0f, -0.25f, 0f), new Vector3(0.11f, 0.25f, 0.11f));
        fore = MeshKit.Pivot(shoulder, "Elbow", new Vector3(0f, -0.5f, 0f));
        MeshKit.Part(fore, "Lower", MeshKit.Cylinder, sleeve, new Vector3(0f, -0.22f, 0f), new Vector3(0.1f, 0.22f, 0.1f));
        MeshKit.Part(fore, "Cuff", MeshKit.Cylinder, cuff, new Vector3(0f, -0.43f, 0f), new Vector3(0.105f, 0.02f, 0.105f));
        Transform hand = MeshKit.Pivot(fore, "Hand", new Vector3(0f, -0.47f, 0f));
        MeshKit.Part(hand, "Palm", MeshKit.Sphere, skin, new Vector3(0f, -0.04f, 0f), new Vector3(0.075f, 0.1f, 0.04f));
        for (int f = 0; f < 4; f++)
        {
            float x = (f - 1.5f) * 0.018f;
            MeshKit.Part(hand, "Finger", MeshKit.Cube, skin, new Vector3(x, -0.12f - Mathf.Abs(f - 1.5f) * -0.006f, 0f), new Vector3(0.012f, 0.1f - Mathf.Abs(f - 1.5f) * 0.012f, 0.012f));
        }
        MeshKit.Part(hand, "Thumb", MeshKit.Cube, skin, new Vector3(-side * -0.04f, -0.06f, 0.02f), new Vector3(0.012f, 0.06f, 0.012f), new Vector3(0f, 0f, side * 30f));
        return shoulder;
    }

    internal override void Greet()
    {
        _waveT = 0f;
        _offerT = -1f;
        _brighten = 1f;
    }

    internal override void Offer(Vector3 counterSpot)
    {
        if (_waveT < 0f && _offerT < 0f) _offerT = 0f;
    }

    internal override void Tick(float dt, float t, Vector3 look)
    {
        // Breathing and a slow sway.
        transform.localScale = new Vector3(1f, 1f + 0.01f * Mathf.Sin(t * 1.5f), 1f);
        transform.localRotation = Quaternion.Euler(1.2f * Mathf.Sin(t * 0.55f), 0f, 1.4f * Mathf.Sin(t * 0.7f));

        // Flame flicker.
        _brighten = Mathf.MoveTowards(_brighten, 0f, dt * 0.6f);
        float flick = 0.82f + 0.32f * Mathf.PerlinNoise(t * 7f, 1.3f);
        _light.intensity = (2.1f + _brighten * 2.5f) * flick;
        _flame.localScale = new Vector3(0.09f, 0.15f * (0.9f + 0.2f * Mathf.PerlinNoise(t * 11f, 4f)), 0.09f) * (1f + _brighten * 0.3f);
        Art.SetEmission(_flameMat, FlameColor * (3.5f + _brighten * 3f) * flick);
        Art.SetTint(_glassMat, new Color(1f, 0.62f, 0.25f) * (0.14f + 0.06f * flick + _brighten * 0.1f));
        Camera cam = Camera.main;
        if (cam) _flameGlow.rotation = cam.transform.rotation;

        // Blinking.
        _nextBlink -= dt;
        if (_nextBlink <= 0f)
        {
            _blink = 0.16f;
            _nextBlink = Random.Range(2.5f, 6f);
        }
        _blink = Mathf.Max(0f, _blink - dt);
        float eyeY = _blink > 0f ? 0.008f : 0.05f;
        foreach (Transform e in _eyes) e.localScale = new Vector3(0.035f, eyeY, 0.012f);

        // Head follows the look target.
        Transform root = transform.parent;
        Vector3 local = root.InverseTransformPoint(look) - root.InverseTransformPoint(_head.position);
        float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -70f, 70f);
        float pitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -25f, 25f);
        float tilt = 6f * Mathf.Sin(t * 0.4f);
        _headRot = Quaternion.Slerp(_headRot, Quaternion.Euler(pitch, yaw, tilt), 1f - Mathf.Exp(-dt * 3f));
        _head.localRotation = _headRot;

        // Arms: idle, a wave, or offering the counter.
        float idleL = 4f * Mathf.Sin(t * 0.9f);
        float idleR = 4f * Mathf.Sin(t * 0.9f + 1.4f);
        Quaternion armR = Quaternion.Euler(idleR - 8f, 0f, 6f);
        Quaternion foreR = Quaternion.Euler(-12f, 0f, 0f);
        Quaternion armL = Quaternion.Euler(idleL - 8f, 0f, -6f);
        Quaternion foreL = Quaternion.Euler(-12f, 0f, 0f);
        if (_waveT >= 0f)
        {
            _waveT += dt;
            float up = Bell(_waveT, 2.2f);
            armR = Quaternion.Slerp(armR, Quaternion.Euler(-20f, 0f, 150f), up);
            foreR = Quaternion.Slerp(foreR, Quaternion.Euler(0f, 0f, 25f * Mathf.Sin(_waveT * 10f)), up);
            if (_waveT > 2.2f) _waveT = -1f;
        }
        if (_offerT >= 0f)
        {
            _offerT += dt;
            float o = Bell(_offerT, 2.6f);
            armL = Quaternion.Slerp(armL, Quaternion.Euler(-70f, 25f, -10f), o);
            foreL = Quaternion.Slerp(foreL, Quaternion.Euler(-35f, 0f, 0f), o);
            if (_offerT > 2.6f) _offerT = -1f;
        }
        float k = 1f - Mathf.Exp(-dt * 8f);
        _armR.localRotation = Quaternion.Slerp(_armR.localRotation, armR, k);
        _foreR.localRotation = Quaternion.Slerp(_foreR.localRotation, foreR, k);
        _armL.localRotation = Quaternion.Slerp(_armL.localRotation, armL, k);
        _foreL.localRotation = Quaternion.Slerp(_foreL.localRotation, foreL, k);
    }
}
