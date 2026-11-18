using Photon.Pun;
using REPOLib.Modules;
using UnityEngine;

namespace LanternKeeper;

/// The keeper is a network object (so every player sees him in the same spot);
/// his body is built in code on each player's machine.
internal static class KeeperFactory
{
    internal const string PrefabId = "LanternKeeper/Keeper";
    internal static PrefabRef Ref;

    internal static void Build()
    {
        var template = new GameObject("Lantern Keeper");
        template.transform.SetParent(PrefabHolder.Root, false);
        var view = template.AddComponent<PhotonView>();
        view.Synchronization = ViewSynchronization.Off;
        view.OwnershipTransfer = OwnershipOption.Fixed;
        template.AddComponent<LanternKeeperNpc>();
        Ref = NetworkPrefabs.RegisterNetworkPrefab(PrefabId, template);
    }
}

/// Tall and thin, in a long dark coat, with an old iron lantern for a head. Calm, a little eerie,
/// friendly to customers. Our own character.
public class LanternKeeperNpc : MonoBehaviour
{
    private static readonly Color FlameColor = new Color(1f, 0.7f, 0.32f);

    private Transform _body, _head, _flame, _flameGlow;
    private Transform _armL, _foreL, _armR, _foreR;
    private Transform[] _eyes = new Transform[2];
    private Light _light;
    private Material _flameMat, _glassMat, _candleGlowMat;
    private Transform _candleGlow;
    private Light _candleLight;

    private float _t;
    private float _nextBlink = 3f, _blink;
    private float _waveT = -1f, _waveCooldown;
    private float _offerT = -1f, _nextOffer = 12f;
    private float _brighten;
    private bool _playerWasNear;
    private Quaternion _headRot = Quaternion.identity;
    private Vector3 _idleLook;
    private float _nextIdleLook;

    /// The keeper in the current level, if any (every player has one once he spawns).
    internal static LanternKeeperNpc Current;

    private void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    internal bool HasCrucifixOnCounter()
    {
        Vector3 spot = CounterDisplaySpot;
        foreach (CrucifixItem c in FindObjectsByType<CrucifixItem>(FindObjectsSortMode.None))
            if (c && Vector3.Distance(c.transform.position, spot) < 0.8f) return true;
        return false;
    }

    private void Awake()
    {
        Current = this;
        BuildBody();
        BuildCounter();
        var col = gameObject.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, 1.05f, 0f);
        col.radius = 0.34f;
        col.height = 2.1f;
        gameObject.layer = 0;
        _t = Random.value * 10f;
    }

    // ---------- the body ----------

    private void BuildBody()
    {
        Material coat = Art.Lit(new Color(0.075f, 0.08f, 0.11f), 0f, 0.25f);
        Material coatEdge = Art.Lit(new Color(0.12f, 0.12f, 0.16f), 0f, 0.2f);
        Material brass = Art.Lit(new Color(0.78f, 0.58f, 0.28f), 1f, 0.55f, new Color(0.78f, 0.58f, 0.28f) * 0.08f);
        Material iron = Art.Lit(new Color(0.16f, 0.16f, 0.17f), 0.9f, 0.45f);
        Material scarf = Art.Lit(new Color(0.42f, 0.07f, 0.06f), 0f, 0.3f);
        Material skin = Art.Lit(new Color(0.62f, 0.6f, 0.56f), 0f, 0.35f);
        Material dark = Art.Lit(new Color(0.02f, 0.02f, 0.02f), 0f, 0.1f);
        _flameMat = Art.Lit(new Color(1f, 0.9f, 0.6f), 0f, 0f, FlameColor * 4f);
        _glassMat = Art.Glow(new Color(1f, 0.62f, 0.25f) * 0.18f);

        _body = MeshKit.Pivot(transform, "Body", Vector3.zero);

        // Long coat, wide at the hem.
        MeshKit.Part(_body, "Coat", MeshKit.Frustum(0.44f, 0.25f, 1.38f, 24), coat, Vector3.zero, Vector3.one);
        MeshKit.Part(_body, "Hem", MeshKit.Torus(0.435f, 0.018f, 28, 6), brass, new Vector3(0f, 0.03f, 0f), Vector3.one, default, false);
        MeshKit.Part(_body, "Seam", MeshKit.Cube, coatEdge, new Vector3(0f, 0.7f, 0.345f), new Vector3(0.03f, 1.3f, 0.02f), new Vector3(-7.5f, 0f, 0f));
        for (int i = 0; i < 4; i++)
        {
            float y = 0.55f + i * 0.2f;
            float r = Mathf.Lerp(0.44f, 0.25f, y / 1.38f);
            MeshKit.Part(_body, "Button", MeshKit.Sphere, brass, new Vector3(0.05f, y, r + 0.005f), Vector3.one * 0.035f);
        }
        // Belt.
        MeshKit.Part(_body, "Belt", MeshKit.Frustum(0.36f, 0.355f, 0.06f, 24), Art.Lit(new Color(0.18f, 0.1f, 0.06f), 0f, 0.4f), new Vector3(0f, 0.6f, 0f), Vector3.one);
        MeshKit.Part(_body, "Buckle", MeshKit.Cube, brass, new Vector3(0f, 0.63f, 0.36f), new Vector3(0.07f, 0.07f, 0.02f));

        // Shoulders and collar.
        MeshKit.Part(_body, "Chest", MeshKit.Frustum(0.25f, 0.31f, 0.24f, 24), coat, new Vector3(0f, 1.36f, 0f), Vector3.one);
        MeshKit.Part(_body, "Shoulders", MeshKit.Sphere, coat, new Vector3(0f, 1.6f, 0f), new Vector3(0.64f, 0.16f, 0.4f));
        MeshKit.Part(_body, "Scarf", MeshKit.Frustum(0.19f, 0.16f, 0.1f, 20), scarf, new Vector3(0f, 1.63f, 0f), Vector3.one);
        MeshKit.Part(_body, "Scarf Tail", MeshKit.Cube, scarf, new Vector3(0.1f, 1.45f, 0.24f), new Vector3(0.09f, 0.32f, 0.03f), new Vector3(-12f, 0f, 8f));
        MeshKit.Part(_body, "Collar", MeshKit.Frustum(0.17f, 0.21f, 0.16f, 20), coatEdge, new Vector3(0f, 1.66f, 0f), Vector3.one);
        MeshKit.Part(_body, "Neck", MeshKit.Cylinder, iron, new Vector3(0f, 1.82f, 0f), new Vector3(0.07f, 0.06f, 0.07f));

        // The lantern head.
        _head = MeshKit.Pivot(_body, "Head", new Vector3(0f, 1.88f, 0f));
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
        Transform shoulder = MeshKit.Pivot(_body, side < 0 ? "Arm L" : "Arm R", new Vector3(side * 0.31f, 1.56f, 0f), new Vector3(0f, 0f, side * 6f));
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

    // ---------- the counter ----------

    private void BuildCounter()
    {
        Material wood = Art.Lit(new Color(0.24f, 0.14f, 0.08f), 0f, 0.35f);
        Material woodDark = Art.Lit(new Color(0.15f, 0.085f, 0.05f), 0f, 0.3f);
        Material cloth = Art.Lit(new Color(0.36f, 0.05f, 0.05f), 0f, 0.15f);
        Material trim = Art.Lit(new Color(0.85f, 0.65f, 0.3f), 1f, 0.6f, new Color(0.85f, 0.65f, 0.3f) * 0.12f);
        Material wax = Art.Lit(new Color(0.92f, 0.88f, 0.78f), 0f, 0.2f);

        Transform counter = MeshKit.Pivot(transform, "Counter", new Vector3(0f, 0f, 0.95f));
        MeshKit.Part(counter, "Top", MeshKit.Cube, wood, new Vector3(0f, 0.9f, 0f), new Vector3(1.15f, 0.06f, 0.55f));
        MeshKit.Part(counter, "Front", MeshKit.Cube, woodDark, new Vector3(0f, 0.44f, 0.24f), new Vector3(1.08f, 0.86f, 0.04f));
        MeshKit.Part(counter, "Side L", MeshKit.Cube, woodDark, new Vector3(-0.52f, 0.44f, 0f), new Vector3(0.04f, 0.86f, 0.5f));
        MeshKit.Part(counter, "Side R", MeshKit.Cube, woodDark, new Vector3(0.52f, 0.44f, 0f), new Vector3(0.04f, 0.86f, 0.5f));
        MeshKit.Part(counter, "Cloth", MeshKit.Cube, cloth, new Vector3(0f, 0.935f, 0f), new Vector3(0.7f, 0.01f, 0.56f));
        MeshKit.Part(counter, "Cloth Drop", MeshKit.Cube, cloth, new Vector3(0f, 0.8f, 0.282f), new Vector3(0.7f, 0.28f, 0.01f));
        MeshKit.Part(counter, "Cloth Trim", MeshKit.Cube, trim, new Vector3(0f, 0.665f, 0.284f), new Vector3(0.7f, 0.02f, 0.012f));
        // A brass cross emblem on the front panel.
        MeshKit.Part(counter, "Emblem V", MeshKit.Cube, trim, new Vector3(0f, 0.38f, 0.262f), new Vector3(0.04f, 0.26f, 0.01f));
        MeshKit.Part(counter, "Emblem H", MeshKit.Cube, trim, new Vector3(0f, 0.43f, 0.262f), new Vector3(0.16f, 0.04f, 0.01f));

        // A candle on the left corner.
        MeshKit.Part(counter, "Candle Dish", MeshKit.Cylinder, trim, new Vector3(-0.42f, 0.94f, 0.08f), new Vector3(0.12f, 0.01f, 0.12f));
        MeshKit.Part(counter, "Candle", MeshKit.Cylinder, wax, new Vector3(-0.42f, 1.0f, 0.08f), new Vector3(0.045f, 0.06f, 0.045f));
        _candleGlowMat = Art.Glow(FlameColor);
        _candleGlow = MeshKit.Part(counter, "Candle Flame", MeshKit.Quad, _candleGlowMat, new Vector3(-0.42f, 1.09f, 0.08f), Vector3.one * 0.1f, default, false).transform;
        var lightGo = new GameObject("Candle Light");
        lightGo.transform.SetParent(counter, false);
        lightGo.transform.localPosition = new Vector3(-0.42f, 1.12f, 0.08f);
        _candleLight = lightGo.AddComponent<Light>();
        _candleLight.type = LightType.Point;
        _candleLight.color = FlameColor;
        _candleLight.range = 2.5f;
        _candleLight.intensity = 0.8f;
        _candleLight.shadows = LightShadows.None;

        // Solid parts: items can rest on the top, players bump into the counter.
        var top = counter.gameObject.AddComponent<BoxCollider>();
        top.center = new Vector3(0f, 0.47f, 0f);
        top.size = new Vector3(1.15f, 0.94f, 0.55f);
        counter.gameObject.layer = 0;
    }

    /// Where the crucifix goes, in world space.
    internal Vector3 CounterDisplaySpot => transform.TransformPoint(new Vector3(0.12f, 1.12f, 0.95f));

    // ---------- animation ----------

    private void Update()
    {
        float dt = Time.deltaTime;
        _t += dt;

        // Breathing and a slow sway.
        _body.localScale = new Vector3(1f, 1f + 0.01f * Mathf.Sin(_t * 1.5f), 1f);
        _body.localRotation = Quaternion.Euler(1.2f * Mathf.Sin(_t * 0.55f), 0f, 1.4f * Mathf.Sin(_t * 0.7f));

        // Flame flicker.
        _brighten = Mathf.MoveTowards(_brighten, 0f, dt * 0.6f);
        float flick = 0.82f + 0.32f * Mathf.PerlinNoise(_t * 7f, 1.3f);
        _light.intensity = (2.1f + _brighten * 2.5f) * flick;
        _flame.localScale = new Vector3(0.09f, 0.15f * (0.9f + 0.2f * Mathf.PerlinNoise(_t * 11f, 4f)), 0.09f) * (1f + _brighten * 0.3f);
        Art.SetEmission(_flameMat, FlameColor * (3.5f + _brighten * 3f) * flick);
        Art.SetTint(_glassMat, new Color(1f, 0.62f, 0.25f) * (0.14f + 0.06f * flick + _brighten * 0.1f));
        _candleLight.intensity = 0.7f + 0.25f * Mathf.PerlinNoise(_t * 9f, 8f);
        _candleGlow.localScale = Vector3.one * (0.09f + 0.02f * Mathf.PerlinNoise(_t * 12f, 2f));
        Camera cam = Camera.main;
        if (cam)
        {
            _flameGlow.rotation = cam.transform.rotation;
            _candleGlow.rotation = cam.transform.rotation;
        }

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

        // Look at the nearest player, greet them when they come close.
        PlayerAvatar near = NearestPlayer(out float dist);
        Vector3 lookTarget;
        if (near && dist < 10f)
        {
            lookTarget = near.transform.position + Vector3.up * 1.3f;
            bool isNear = dist < 4.5f;
            if (isNear && !_playerWasNear && _waveCooldown <= 0f) Greet();
            _playerWasNear = isNear;
        }
        else
        {
            _playerWasNear = false;
            _nextIdleLook -= dt;
            if (_nextIdleLook <= 0f)
            {
                _nextIdleLook = Random.Range(2f, 5f);
                _idleLook = transform.TransformPoint(new Vector3(Random.Range(-2f, 2f), Random.Range(0.8f, 2.2f), 3f));
            }
            lookTarget = _idleLook;
        }
        Vector3 local = transform.InverseTransformPoint(lookTarget) - _head.localPosition;
        float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -70f, 70f);
        float pitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -25f, 25f);
        float tilt = 6f * Mathf.Sin(_t * 0.4f);
        _headRot = Quaternion.Slerp(_headRot, Quaternion.Euler(pitch, yaw, tilt), 1f - Mathf.Exp(-dt * 3f));
        _head.localRotation = _headRot;

        // Arms: idle, a wave, or offering the counter.
        _waveCooldown -= dt;
        _nextOffer -= dt;
        if (_nextOffer <= 0f && _waveT < 0f && _offerT < 0f)
        {
            _offerT = 0f;
            _nextOffer = Random.Range(14f, 24f);
        }
        float idleL = 4f * Mathf.Sin(_t * 0.9f);
        float idleR = 4f * Mathf.Sin(_t * 0.9f + 1.4f);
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
        _armR.localRotation = Quaternion.Slerp(_armR.localRotation, armR, 1f - Mathf.Exp(-dt * 8f));
        _foreR.localRotation = Quaternion.Slerp(_foreR.localRotation, foreR, 1f - Mathf.Exp(-dt * 8f));
        _armL.localRotation = Quaternion.Slerp(_armL.localRotation, armL, 1f - Mathf.Exp(-dt * 8f));
        _foreL.localRotation = Quaternion.Slerp(_foreL.localRotation, foreL, 1f - Mathf.Exp(-dt * 8f));
    }

    private void Greet()
    {
        _waveT = 0f;
        _offerT = -1f;
        _waveCooldown = 14f;
        _brighten = 1f;
        Sfx.Play(Sfx.Hum, _head.position, 0.7f, Random.Range(0.95f, 1.05f), 18f);
    }

    /// 0 -> 1 -> 0 over the length, with quick ramps.
    private static float Bell(float t, float length)
    {
        float a = Mathf.Clamp01(t / 0.35f);
        float b = Mathf.Clamp01((length - t) / 0.45f);
        return Mathf.SmoothStep(0f, 1f, Mathf.Min(a, b));
    }

    private PlayerAvatar NearestPlayer(out float distance)
    {
        distance = float.MaxValue;
        PlayerAvatar best = null;
        if (!GameDirector.instance) return null;
        foreach (PlayerAvatar p in GameDirector.instance.PlayerList)
        {
            if (!p || p.isDisabled) continue;
            float d = Vector3.Distance(p.transform.position, transform.position);
            if (d < distance)
            {
                distance = d;
                best = p;
            }
        }
        return best;
    }
}
