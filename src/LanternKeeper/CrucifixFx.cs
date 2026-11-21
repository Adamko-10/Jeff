using System.Collections.Generic;
using UnityEngine;

namespace LanternKeeper;

/// The crucifix's show, played on every player's screen, in the style of DOORS' crucifix (Adam, 2026-11-21:
/// "remake the vfx to be like this", two YouTube remakes of the DOORS crucifix animation). Blue-white holy light:
/// a glowing cross rises out of the holder's hand and hangs in the air, a rune circle burns into the floor under the
/// monster, chains of light shoot from the cross and rise out of the circle to wrap the monster inside a column of
/// light with dark ash swirling around it. Then a burst banishes it (levels 1-2), or the chains lock tight and hold it
/// until the stun ends and they snap (level 3). Made in code: our own meshes, textures and particles.
public class CrucifixFx : MonoBehaviour
{
    internal static readonly Color Holy = new Color(0.22f, 0.52f, 1f);
    internal static readonly Color Core = new Color(0.62f, 0.82f, 1f);
    internal static readonly Color FailRed = new Color(1f, 0.2f, 0.24f);
    private static readonly int OverlayColor = Shader.PropertyToID("_ColorOverlay");
    private static readonly int OverlayAmount = Shader.PropertyToID("_ColorOverlayAmount");

    // Timeline, in seconds from the cast (the same start for both outcomes).
    private const float RiseTime = 0.8f;
    private const float CircleAt = 0.25f, CircleDur = 0.75f;
    private const float CrossChainsAt = 0.7f, CrossChainsDur = 0.7f;
    private const float WrapChainsAt = 1.1f, WrapStagger = 0.25f, WrapDur = 1.3f;
    private const float ColumnAt = 0.9f, ColumnDur = 0.9f;
    private const float ShatterTime = 0.8f;
    private const int CurvePoints = 48;

    private class Chain
    {
        public bool FromCross;
        public int Index;
        public float Start, Duration;
        public Transform[] Links;
        public LineRenderer Glow;
        public Material LinkMat;
        public readonly Vector3[] Curve = new Vector3[CurvePoints];
        public readonly float[] Along = new float[CurvePoints];
        public bool Shattered;
        public float ShatterT;
        public Vector3[] Vel, Spin;
    }

    private Transform _item;
    private EnemyParent _enemy;
    private CrucifixOutcome _outcome;
    private float _bind, _t;
    private bool _finale, _broken;
    private float _finaleT, _stunSeconds, _lifeAfterFinale;
    private bool _rumbled;

    private Vector3 _center, _ground, _itemStart, _hover;
    private float _radius = 0.9f, _wrapTop = 1.5f, _size = 1f;
    private float _linkL, _linkW, _spacing;

    private readonly List<Material> _mats = new();
    private Transform _cross, _crossHalo;
    private Material _crossMat, _crossHaloMat;
    private Light _crossLight;
    private Transform _circle, _circleRing, _circlePool;
    private Material _circleMat, _circleRingMat, _circlePoolMat;
    private Transform _pillarInner, _pillarOuter;
    private Material _pillarInnerMat, _pillarOuterMat;
    private ParticleSystem _motes, _ash;
    private Light _light;
    private Material _wrapLinkMat, _crossLinkMat, _chainGlowMat, _crossGlowMat;
    private readonly List<Chain> _chains = new();
    private Transform _shock, _flash;
    private Material _shockMat, _flashMat;
    private List<Material> _overlay;
    private AudioSource _castSound;

    private static Mesh _linkMesh;
    private static Mesh LinkMesh => _linkMesh ? _linkMesh : _linkMesh = MeshKit.Torus(0.5f, 0.13f, 14, 6);

    internal static CrucifixFx Begin(CrucifixItem item, EnemyParent enemy, CrucifixOutcome outcome)
    {
        var go = new GameObject("LK Crucifix FX");
        var fx = go.AddComponent<CrucifixFx>();
        fx.Init(item ? item.transform : null, enemy, outcome);
        return fx;
    }

    private void Init(Transform item, EnemyParent enemy, CrucifixOutcome outcome)
    {
        _item = item;
        _enemy = enemy;
        _outcome = outcome;
        _bind = outcome == CrucifixOutcome.Banish ? CrucifixItem.BanishBindTime : CrucifixItem.StunBindTime;
        _center = enemy ? CrucifixItem.Center(enemy) : (item ? item.position + item.forward * 3f : Vector3.zero);
        _itemStart = item ? item.position : _center;

        // Size the effect to the monster.
        float height = 1.6f;
        if (enemy && enemy.EnableObject)
        {
            bool any = false;
            Bounds b = default;
            foreach (Renderer r in enemy.EnableObject.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            if (any)
            {
                _radius = Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z) * 1.15f, 0.6f, 2.6f);
                height = Mathf.Clamp(b.size.y, 0.8f, 4f);
            }
        }
        _ground = Physics.Raycast(_center + Vector3.up * 0.2f, Vector3.down, out RaycastHit hit, 6f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore)
            ? hit.point
            : _center - Vector3.up * 1f;
        transform.position = _ground;
        _wrapTop = Mathf.Clamp(Mathf.Max(height * 0.85f, (_center.y - _ground.y) * 1.5f), 0.7f, 3.6f);
        _size = Mathf.Clamp(_radius / 0.9f, 0.8f, 1.7f);
        _linkL = 0.15f * _size;
        _linkW = 0.095f * _size;
        _spacing = _linkL * 0.74f;
        _hover = HoverPoint();

        BuildCross();
        BuildCircle();
        BuildPillar();
        BuildParticles();
        BuildChains();

        var lightGo = new GameObject("FX Light");
        lightGo.transform.SetParent(transform, false);
        _light = lightGo.AddComponent<Light>();
        _light.type = LightType.Point;
        _light.color = Holy;
        _light.range = 6f + _radius * 2f;
        _light.intensity = 0f;
        _light.shadows = LightShadows.None;

        if (enemy && enemy.Enemy && enemy.Enemy.HasHealth) _overlay = enemy.Enemy.Health.instancedMaterials;
        if (_overlay != null)
            foreach (Material m in _overlay)
                if (m) m.SetColor(OverlayColor, Core);

        // Sounds: the whole cast from a file (DOORS' crucifix sound on Adam's PC), else our chime and choir.
        if (Sfx.Cast) _castSound = Sfx.Play(Sfx.Cast, _center, 0.75f, 1f, 45f);
        else
        {
            Sfx.Play(Sfx.Chime, _itemStart, 0.75f);
            _castSound = Sfx.Play(Sfx.Choir, _center, 0.8f, _outcome == CrucifixOutcome.Banish ? 1f : 0.94f, 35f);
        }
        if (Sfx.Charge) Sfx.Play(Sfx.Charge, _itemStart, 0.45f);
        Shake(2.5f, 2f, 12f, _itemStart, 0.4f);
    }

    /// Where the cross hangs: a third of the way from the holder to the monster, above both.
    private Vector3 HoverPoint()
    {
        Vector3 toward = _center - _itemStart;
        toward.y = 0f;
        Vector3 p = _itemStart + toward * 0.35f;
        p.y = Mathf.Max(_itemStart.y, _center.y) + 0.65f + _radius * 0.2f;
        // Stay under the ceiling.
        if (Physics.Raycast(p + Vector3.down * 0.6f, Vector3.up, out RaycastHit hit, 1.6f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore))
            p.y = Mathf.Min(p.y, hit.point.y - 0.75f);
        return p;
    }

    // ---------- building the pieces ----------

    private Material Mat(Color c, Texture2D tex)
    {
        Material m = Art.Glow(c, tex);
        _mats.Add(m);
        return m;
    }

    private void BuildCross()
    {
        _crossHaloMat = Mat(Color.clear, Art.GlowTex);
        _crossMat = Mat(Color.clear, Art.CrossTex);
        _crossHalo = MeshKit.Part(transform, "Cross Halo", MeshKit.Quad, _crossHaloMat, Vector3.zero, Vector3.one * 0.01f, default, false).transform;
        _cross = MeshKit.Part(transform, "Cross", MeshKit.Quad, _crossMat, Vector3.zero, Vector3.one * 0.01f, default, false).transform;
        var lightGo = new GameObject("Cross Light");
        lightGo.transform.SetParent(_cross, false);
        _crossLight = lightGo.AddComponent<Light>();
        _crossLight.type = LightType.Point;
        _crossLight.color = Core;
        _crossLight.range = 4f;
        _crossLight.intensity = 0f;
        _crossLight.shadows = LightShadows.None;
    }

    private void BuildCircle()
    {
        _circlePoolMat = Mat(Color.clear, Art.GlowTex);
        _circleMat = Mat(Color.clear, Art.SigilTex);
        _circleRingMat = Mat(Color.clear, Art.RingTex);
        _circlePool = MeshKit.Part(transform, "Light Pool", MeshKit.Quad, _circlePoolMat, new Vector3(0f, 0.03f, 0f), Vector3.one * (_radius * 3.4f), new Vector3(90f, 0f, 0f), false).transform;
        _circle = MeshKit.Part(transform, "Rune Circle", MeshKit.Quad, _circleMat, new Vector3(0f, 0.045f, 0f), Vector3.one * (_radius * 3.1f), new Vector3(90f, 0f, 0f), false).transform;
        _circleRing = MeshKit.Part(transform, "Rune Ring", MeshKit.Quad, _circleRingMat, new Vector3(0f, 0.05f, 0f), Vector3.one * (_radius * 3.5f), new Vector3(90f, 0f, 0f), false).transform;
    }

    /// Soft shafts of light that always turn to face the camera (a tube looked like glass in the first test).
    private void BuildPillar()
    {
        _pillarInnerMat = Mat(Color.clear, Art.ShaftTex);
        _pillarOuterMat = Mat(Color.clear, Art.ShaftTex);
        _pillarInner = MeshKit.Part(transform, "Shaft Inner", MeshKit.Quad, _pillarInnerMat, Vector3.zero, Vector3.one * 0.01f, default, false).transform;
        _pillarOuter = MeshKit.Part(transform, "Shaft Outer", MeshKit.Quad, _pillarOuterMat, Vector3.zero, Vector3.one * 0.01f, default, false).transform;
    }

    private void BuildParticles()
    {
        // Bright motes rising through the column.
        _motes = Particles(transform, "Motes", 400, true);
        var main = _motes.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.12f);
        main.startColor = new ParticleSystem.MinMaxGradient(Holy, Core);
        var em = _motes.emission;
        em.rateOverTime = 0f;
        var shape = _motes.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = _radius * 1.3f;
        shape.rotation = new Vector3(90f, 0f, 0f);
        var vel = _motes.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(0.9f, 2.4f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        _motes.gameObject.SetActive(true);
        _motes.Play();

        // Dark ash swirling around the monster (alpha-blended, so it can be darker than the light behind it).
        _ash = Particles(null, "Ash", 300, true, _center);
        _ash.transform.SetParent(transform, true);
        var r = _ash.GetComponent<ParticleSystemRenderer>();
        Material ashMat = Art.Smoke(new Color(0.01f, 0.012f, 0.02f, 1f));
        ashMat.renderQueue = 3150; // after the additive light, so the ash shows dark against it
        _mats.Add(ashMat);
        r.sharedMaterial = ashMat;
        var am = _ash.main;
        am.startLifetime = new ParticleSystem.MinMaxCurve(1.3f, 2.4f);
        am.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.1f);
        am.startSize = new ParticleSystem.MinMaxCurve(0.14f * _size, 0.42f * _size);
        am.startColor = Color.white;
        var aem = _ash.emission;
        aem.rateOverTime = 0f;
        var ashape = _ash.shape;
        ashape.enabled = true;
        ashape.shapeType = ParticleSystemShapeType.Box;
        ashape.scale = new Vector3(_radius * 2.4f, _wrapTop, _radius * 2.4f);
        ashape.position = new Vector3(0f, _ground.y + _wrapTop * 0.5f - _center.y, 0f);
        var avel = _ash.velocityOverLifetime;
        avel.enabled = true;
        avel.space = ParticleSystemSimulationSpace.Local;
        avel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        avel.y = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
        avel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        avel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
        avel.orbitalY = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
        avel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
        avel.radial = new ParticleSystem.MinMaxCurve(-0.35f, -0.1f);
        _ash.gameObject.SetActive(true);
        _ash.Play();
    }

    private void BuildChains()
    {
        _wrapLinkMat = Art.Lit(Core, 0f, 0.6f, Holy);
        _crossLinkMat = Art.Lit(Core, 0f, 0.6f, Holy);
        _mats.Add(_wrapLinkMat);
        _mats.Add(_crossLinkMat);
        _chainGlowMat = Mat(Color.clear, Art.LineTex);
        _crossGlowMat = Mat(Color.clear, Art.LineTex);
        float crossDist = Vector3.Distance(_hover, _center);
        for (int i = 0; i < 2; i++) AddChain(true, i, CrossChainsAt + i * 0.12f, CrossChainsDur, crossDist * 1.3f + 0.6f);
        float wrapLength = Mathf.Sqrt(Mathf.Pow(2f * Mathf.PI * _radius * 1.35f * 1.3f, 2f) + _wrapTop * _wrapTop) * 1.15f + 0.4f;
        for (int i = 0; i < 3; i++) AddChain(false, i, WrapChainsAt + i * WrapStagger, WrapDur, wrapLength);
    }

    private void AddChain(bool fromCross, int index, float start, float duration, float maxLength)
    {
        var c = new Chain { FromCross = fromCross, Index = index, Start = start, Duration = duration, LinkMat = fromCross ? _crossLinkMat : _wrapLinkMat };
        int n = Mathf.Clamp(Mathf.CeilToInt(maxLength / _spacing), 4, 160);
        c.Links = new Transform[n];
        c.Vel = new Vector3[n];
        c.Spin = new Vector3[n];
        Transform parent = MeshKit.Pivot(transform, fromCross ? "Cross Chain" : "Wrap Chain", Vector3.zero);
        for (int k = 0; k < n; k++)
        {
            GameObject link = MeshKit.Part(parent, "Link", LinkMesh, c.LinkMat, Vector3.zero, Vector3.one * 0.001f, default, false);
            link.SetActive(false);
            c.Links[k] = link.transform;
        }
        c.Glow = Line(parent, "Glow", fromCross ? _crossGlowMat : _chainGlowMat, 0.16f * _size, true, CurvePoints);
        _chains.Add(c);
    }

    private static void FaceCameraUpright(Transform t, Vector3 basePos, float width, float height, Camera cam)
    {
        t.position = basePos + Vector3.up * (height * 0.5f);
        t.localScale = new Vector3(Mathf.Max(0.01f, width), height, 1f);
        if (!cam) return;
        Vector3 away = t.position - cam.transform.position;
        away.y = 0f;
        if (away.sqrMagnitude > 0.0001f) t.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
    }

    private static LineRenderer Line(Transform parent, string name, Material mat, float width, bool world, int points)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = mat;
        lr.useWorldSpace = world;
        lr.positionCount = points;
        lr.widthMultiplier = width;
        lr.numCapVertices = 2;
        lr.numCornerVertices = 2;
        lr.textureMode = LineTextureMode.Stretch;
        lr.alignment = LineAlignment.View;
        lr.startColor = lr.endColor = Color.white;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        return lr;
    }

    /// A particle system with a soft glow look. Created inactive; call SetActive(true) + Play().
    internal static ParticleSystem Particles(Transform parent, string name, int max, bool loop, Vector3? worldPos = null)
    {
        var go = new GameObject(name);
        go.SetActive(false);
        if (parent) go.transform.SetParent(parent, false);
        if (worldPos.HasValue) go.transform.position = worldPos.Value;
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = loop;
        main.duration = loop ? 5f : 1f;
        main.maxParticles = max;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.35f;
        noise.frequency = 0.7f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = Art.Glow(Color.white);
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    /// A one-off burst of sparks somewhere (blue-white unless colours are given).
    internal static void Sparks(Vector3 pos, int count, float speed = 2.2f, float gravity = 0.4f, float size = 0.06f, float life = 0.8f, Color? a = null, Color? b = null)
    {
        ParticleSystem ps = Particles(null, "LK Sparks", count + 10, false, pos);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.5f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
        main.startColor = new ParticleSystem.MinMaxGradient(a ?? Holy, b ?? Core);
        main.gravityModifier = gravity;
        main.stopAction = ParticleSystemStopAction.Destroy;
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.05f;
        ps.gameObject.SetActive(true);
        ps.Play();
    }

    private static void Shake(float strength, float time, float distance, Vector3 at, float fade)
    {
        if (GameDirector.instance && GameDirector.instance.CameraShake)
            GameDirector.instance.CameraShake.ShakeDistance(strength, time, distance, at, fade);
    }

    // ---------- the finale ----------

    internal void Finale(float stunSeconds)
    {
        if (_finale) return;
        _finale = true;
        _finaleT = 0f;
        _stunSeconds = stunSeconds;
        _lifeAfterFinale = _outcome == CrucifixOutcome.Banish ? 2.6f : stunSeconds + 1f;

        if (_outcome == CrucifixOutcome.Banish)
        {
            Sfx.Play(Sfx.Banish, _center, Sfx.Cast ? 0.7f : 1f, 1f, 45f);
            Sparks(_center, 180, 8f, -0.15f, 0.14f, 1.4f);
            foreach (Chain c in _chains) Shatter(c);
            // An upward rush of light.
            ParticleSystem up = Particles(null, "LK Ascend", 140, false, _ground);
            var main = up.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.18f);
            main.startColor = new ParticleSystem.MinMaxGradient(Holy, Core);
            main.stopAction = ParticleSystemStopAction.Destroy;
            var em = up.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)120) });
            var shape = up.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = _radius;
            shape.rotation = new Vector3(90f, 0f, 0f);
            var vel = up.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(5f, 11f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            up.gameObject.SetActive(true);
            up.Play();
            Shake(7f, 3f, 18f, _center, 0.6f);
        }
        else
        {
            // The chains lock tight; the cross lets go.
            Sfx.Play(Sfx.Bind, _center, 0.9f, 1f, 35f);
            Sfx.FadeOut(_castSound, 1.2f);
            Sparks(_center, 60, 4.5f, 0.2f, 0.1f, 1f);
            foreach (Chain c in _chains)
                if (c.FromCross) Shatter(c);
            Shake(4f, 3f, 14f, _center, 0.4f);
        }

        // A flat shockwave ring and a flash.
        _shockMat = Mat(Color.clear, Art.RingTex);
        _shock = MeshKit.Part(transform, "Shockwave", MeshKit.Quad, _shockMat, new Vector3(0f, 0.12f, 0f), Vector3.one * _radius, new Vector3(90f, 0f, 0f), false).transform;
        _flashMat = Mat(Color.clear, Art.GlowTex);
        _flash = MeshKit.Part(null, "Flash", MeshKit.Quad, _flashMat, _center, Vector3.one * (_radius * 5f), default, false).transform;
        _flash.SetParent(transform, true);
    }

    /// The links fly apart, spinning, and shrink away.
    private void Shatter(Chain c)
    {
        if (c.Shattered) return;
        c.Shattered = true;
        c.ShatterT = 0f;
        for (int k = 0; k < c.Links.Length; k++)
        {
            Transform l = c.Links[k];
            Vector3 away = l.position - _center;
            away.y = 0f;
            away = away.sqrMagnitude > 0.001f ? away.normalized : Random.onUnitSphere;
            c.Vel[k] = away * Random.Range(1.5f, 5.5f) * _size + Vector3.up * Random.Range(0.5f, 3f) + Random.insideUnitSphere;
            c.Spin[k] = Random.insideUnitSphere * 900f;
        }
        if (c.Glow) c.Glow.enabled = false;
    }

    // ---------- every frame ----------

    private void Update()
    {
        float dt = Time.deltaTime;
        _t += dt;
        if (_finale) _finaleT += dt;
        if (_enemy && _enemy.Enemy) _center = CrucifixItem.Center(_enemy);
        Camera cam = Camera.main;
        bool banish = _outcome == CrucifixOutcome.Banish;
        float progress = Mathf.Clamp01(_t / _bind);
        float flicker = 0.85f + 0.3f * Mathf.PerlinNoise(_t * 9f, 0.5f);

        // A rumble as the banish builds to its end.
        if (banish && !_rumbled && _t > _bind - 1.6f)
        {
            _rumbled = true;
            Shake(3f, 1.6f, 14f, _center, 0.3f);
        }

        // Fades after the finale.
        float columnOut = 1f, circleOut = 1f, crossOut = 1f;
        if (_finale)
        {
            if (banish)
            {
                columnOut = 1f - Mathf.Clamp01((_finaleT - 0.4f) / 1.2f);
                circleOut = 1f - Mathf.Clamp01((_finaleT - 0.6f) / 1.4f);
                crossOut = 1f - Mathf.Clamp01((_finaleT - 0.1f) / 0.5f);
            }
            else
            {
                columnOut = 1f - Mathf.Clamp01(_finaleT / 1f);
                crossOut = 1f - Mathf.Clamp01(_finaleT / 0.8f);
                circleOut = Mathf.Lerp(1f, 0.4f, Mathf.Clamp01(_finaleT / 1f)) * (1f - Mathf.Clamp01((_finaleT - (_stunSeconds - 0.3f)) / 0.7f));
                if (!_broken && _finaleT > _stunSeconds - 0.3f)
                {
                    // The stun is over: the chains snap.
                    _broken = true;
                    Sfx.Play(Sfx.ChainBreak, _center, 0.9f, 1f, 35f);
                    Sparks(_center, 70, 5f, 0.6f, 0.09f, 1f);
                    foreach (Chain c in _chains) Shatter(c);
                }
            }
        }

        UpdateCross(cam, flicker, crossOut);
        UpdateCircle(circleOut, flicker);

        // The column of light.
        float columnIn = Ease((_t - ColumnAt) / ColumnDur);
        float flare = _finale && banish ? 1f + 1.4f * Mathf.Exp(-_finaleT * 3f) : 1f;
        float build = 0.75f + 0.45f * progress;
        FaceCameraUpright(_pillarInner, _ground, _radius * 1.15f * columnIn * flare, 6f, cam);
        FaceCameraUpright(_pillarOuter, _ground, _radius * 3.3f * columnIn * flare, 7.5f, cam);
        float shimmer = 0.85f + 0.15f * Mathf.PerlinNoise(_t * 3f, 0.7f);
        Art.SetTint(_pillarInnerMat, Holy * (0.5f * columnIn * columnOut * flare * shimmer * build));
        Art.SetTint(_pillarOuterMat, Holy * (0.22f * columnIn * columnOut * shimmer * build));

        // Motes and ash.
        var mem = _motes.emission;
        mem.rateOverTime = 80f * columnIn * columnOut;
        var aem = _ash.emission;
        aem.rateOverTime = _finale ? 0f : 90f * Ease((_t - 1.2f) / 0.8f) * _size;
        _ash.transform.position = _center;

        // Chains.
        foreach (Chain c in _chains) UpdateChain(c, dt, progress, flicker);
        float glowPulse = 0.85f + 0.15f * Mathf.Sin(_t * 11f);
        float wrapBright = _finale && !banish ? (_broken ? 0f : 0.8f + 0.25f * Mathf.Sin(_t * 6f)) : (0.9f + 0.6f * progress) * glowPulse;
        Art.SetEmission(_wrapLinkMat, Holy * (1.15f * wrapBright * flicker * ShatterFade(false)));
        Art.SetEmission(_crossLinkMat, Holy * (1.15f * (0.9f + 0.6f * progress) * glowPulse * flicker * ShatterFade(true)));
        Art.SetTint(_chainGlowMat, Holy * (0.55f * wrapBright));
        Art.SetTint(_crossGlowMat, Holy * (0.55f * glowPulse));

        // Light.
        float level = Mathf.Lerp(1.5f, 7f, progress) * Ease((_t - 0.3f) / 0.8f) * flicker;
        if (_finale)
        {
            level = banish ? 18f * Mathf.Exp(-_finaleT * 3.5f) : Mathf.Lerp(6f, (_broken ? 0f : 1.6f) * flicker, Mathf.Clamp01(_finaleT * 2f));
            _light.range = (6f + _radius * 2f) * (banish ? 1.8f : 1f);
        }
        _light.intensity = level;
        _light.transform.position = _center + Vector3.up * 0.3f;

        // The monster turns to light.
        if (_overlay != null && !(_finale && _finaleT > 1.3f && banish))
        {
            float amount;
            if (!_finale) amount = (banish ? 0.85f : 0.6f) * Ease(progress);
            else if (banish) amount = 1f;
            else amount = _broken ? 0f : (0.2f + 0.15f * Mathf.Sin(_finaleT * 5f)) + 0.4f * Mathf.Exp(-_finaleT * 3f);
            foreach (Material m in _overlay)
                if (m) m.SetFloat(OverlayAmount, amount);
        }

        // Finale shockwave and flash.
        if (_shock)
        {
            float s = Ease(_finaleT / 0.7f);
            _shock.localScale = Vector3.one * Mathf.Lerp(_radius * 1.5f, _radius * (banish ? 10f : 6f), s);
            Art.SetTint(_shockMat, Holy * (1.2f * (1f - s)));
        }
        if (_flash)
        {
            _flash.position = _center;
            if (cam) _flash.rotation = cam.transform.rotation;
            float f = Mathf.Exp(-_finaleT * (banish ? 4f : 6f));
            Art.SetTint(_flashMat, Core * ((banish ? 1.4f : 0.8f) * f));
        }

        // Safety: never outlive the effect.
        if ((_finale && _finaleT > _lifeAfterFinale) || (!_finale && _t > _bind + 6f)) Destroy(gameObject);
    }

    private float ShatterFade(bool cross)
    {
        foreach (Chain c in _chains)
            if (c.FromCross == cross && c.Shattered) return 1f - Mathf.Clamp01(c.ShatterT / ShatterTime);
        return 1f;
    }

    private void UpdateCross(Camera cam, float flicker, float fade)
    {
        // Rises out of the hand to where it hangs, then bobs gently.
        float rise = Mathf.Clamp01(_t / RiseTime);
        float e = 1f - (1f - rise) * (1f - rise) * (1f - rise);
        Vector3 from = _item ? _item.position : _itemStart;
        Vector3 pos = Vector3.Lerp(from, _hover, e) + Vector3.up * (0.05f * Mathf.Sin(_t * 2.2f) * rise);
        float burst = _finale && _outcome == CrucifixOutcome.Banish ? 1f + 0.8f * Ease(_finaleT / 0.35f) : 1f;
        float h = (0.55f + 0.2f * _size) * Mathf.Lerp(0.25f, 1f, e) * burst * (1f + 0.04f * Mathf.Sin(_t * 7f));
        _cross.position = pos;
        _crossHalo.position = pos;
        _cross.localScale = new Vector3(h, h, 1f);
        _crossHalo.localScale = Vector3.one * (h * 1.7f);
        if (cam)
        {
            Vector3 away = pos - cam.transform.position;
            Vector3 flat = new Vector3(away.x, 0f, away.z);
            if (flat.sqrMagnitude > 0.0001f) _cross.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
            _crossHalo.rotation = cam.transform.rotation;
        }
        float bright = (0.6f + 0.4f * e) * fade * flicker * (1f + 0.3f * Mathf.Clamp01(_t / _bind));
        Art.SetTint(_crossMat, Core * (0.95f * bright * burst));
        Art.SetTint(_crossHaloMat, Holy * (0.32f * bright * burst));
        _crossLight.intensity = 2f * bright;
    }

    private void UpdateCircle(float fade, float flicker)
    {
        float circleIn = Ease((_t - CircleAt) / CircleDur);
        float pulse = 0.8f + 0.2f * Mathf.Sin(_t * 5f);
        float grow = Mathf.Lerp(0.6f, 1f, circleIn);
        _circle.localRotation = Quaternion.Euler(90f, _t * 22f, 0f);
        _circleRing.localRotation = Quaternion.Euler(90f, -_t * 35f, 0f);
        _circle.localScale = Vector3.one * (_radius * 3.1f * grow);
        _circleRing.localScale = Vector3.one * (_radius * 3.5f * grow * (1f + 0.03f * Mathf.Sin(_t * 3f)));
        Art.SetTint(_circleMat, Holy * (1f * circleIn * fade * pulse));
        Art.SetTint(_circleRingMat, Holy * (0.9f * circleIn * fade * flicker));
        Art.SetTint(_circlePoolMat, Holy * (0.3f * circleIn * fade));
    }

    // ---------- chains ----------

    private void UpdateChain(Chain c, float dt, float progress, float flicker)
    {
        if (c.Shattered)
        {
            c.ShatterT += dt;
            float s = 1f - Mathf.Clamp01(c.ShatterT / ShatterTime);
            for (int k = 0; k < c.Links.Length; k++)
            {
                Transform l = c.Links[k];
                if (!l.gameObject.activeSelf) continue;
                c.Vel[k] += Vector3.down * (5f * dt);
                l.position += c.Vel[k] * dt;
                l.rotation = Quaternion.Euler(c.Spin[k] * dt) * l.rotation;
                l.localScale = new Vector3(_linkW, _linkW, _linkL) * s;
                if (s <= 0f) l.gameObject.SetActive(false);
            }
            return;
        }

        float appear = Ease((_t - c.Start) / c.Duration);
        if (appear <= 0f)
        {
            if (c.Glow) c.Glow.enabled = false;
            return;
        }
        BuildCurve(c, progress);

        float total = c.Along[CurvePoints - 1];
        float visible = total * appear;
        int seg = 0;
        for (int k = 0; k < c.Links.Length; k++)
        {
            Transform l = c.Links[k];
            float s = k * _spacing;
            if (s > visible)
            {
                if (l.gameObject.activeSelf) l.gameObject.SetActive(false);
                continue;
            }
            while (seg < CurvePoints - 2 && c.Along[seg + 1] < s) seg++;
            float segLen = c.Along[seg + 1] - c.Along[seg];
            float f = segLen > 0.0001f ? (s - c.Along[seg]) / segLen : 0f;
            Vector3 pos = Vector3.Lerp(c.Curve[seg], c.Curve[seg + 1], f);
            Vector3 dir = c.Curve[seg + 1] - c.Curve[seg];
            if (dir.sqrMagnitude < 0.000001f) dir = Vector3.forward;
            Vector3 up = Mathf.Abs(Vector3.Dot(dir.normalized, Vector3.up)) > 0.95f ? Vector3.forward : Vector3.up;
            Quaternion rot = Quaternion.LookRotation(dir, up);
            if (k % 2 == 1) rot *= Quaternion.Euler(0f, 0f, 90f);
            if (!l.gameObject.activeSelf) l.gameObject.SetActive(true);
            l.position = pos;
            l.rotation = rot;
            // The newest links at the tip pop in.
            float pop = Mathf.Clamp01((visible - s) / (_spacing * 2f));
            l.localScale = new Vector3(_linkW, _linkW, _linkL) * Mathf.Lerp(0.4f, 1f, pop);
        }

        // The soft glow along the chain, up to its tip.
        c.Glow.enabled = true;
        for (int j = 0; j < CurvePoints; j++)
        {
            float a = c.Along[j];
            if (a <= visible) c.Glow.SetPosition(j, c.Curve[j]);
            else
            {
                int i = Mathf.Max(0, j - 1);
                while (i > 0 && c.Along[i] > visible) i--;
                float sl = c.Along[Mathf.Min(i + 1, CurvePoints - 1)] - c.Along[i];
                float t = sl > 0.0001f ? Mathf.Clamp01((visible - c.Along[i]) / sl) : 0f;
                c.Glow.SetPosition(j, Vector3.Lerp(c.Curve[i], c.Curve[Mathf.Min(i + 1, CurvePoints - 1)], t));
            }
        }
        c.Glow.widthMultiplier = 0.16f * _size * (0.8f + 0.3f * flicker);
    }

    private void BuildCurve(Chain c, float progress)
    {
        if (c.FromCross)
        {
            // From one arm of the cross to the monster, sagging a little and swaying.
            Vector3 right = _cross.right * (c.Index == 0 ? -1f : 1f);
            Vector3 from = _cross.position + right * (_cross.localScale.x * 0.25f) + Vector3.up * (_cross.localScale.y * 0.15f);
            Vector3 to = _center + right * (_radius * 0.25f);
            float dist = Vector3.Distance(from, to);
            for (int j = 0; j < CurvePoints; j++)
            {
                float f = j / (float)(CurvePoints - 1);
                float arch = Mathf.Sin(f * Mathf.PI);
                c.Curve[j] = Vector3.Lerp(from, to, f)
                             + Vector3.down * (arch * dist * 0.08f)
                             + right * (arch * 0.2f * _size)
                             + Vector3.up * (Mathf.Sin(f * 9f - _t * 4f + c.Index) * 0.04f * arch * _size);
            }
        }
        else
        {
            // Rising out of the rune circle's edge, spiralling up around the monster, tightening as the bind goes on.
            float wrap;
            if (!_finale) wrap = Mathf.Lerp(_radius * 1.2f, _radius * 0.95f, Ease((_t - 2.5f) / Mathf.Max(0.5f, _bind - 2.5f)));
            else if (_outcome == CrucifixOutcome.Stun) wrap = Mathf.Lerp(_radius * 0.95f, _radius * 0.78f, Ease(_finaleT / 0.25f));
            else wrap = _radius * 0.95f;
            float a0 = c.Index * Mathf.PI * 2f / 3f + _t * (_finale ? 0.12f : 0.25f);
            Vector3 axis = new Vector3(_center.x, _ground.y, _center.z);
            for (int j = 0; j < CurvePoints; j++)
            {
                float f = j / (float)(CurvePoints - 1);
                float ang = a0 + f * Mathf.PI * 2f * 1.3f;
                float r = Mathf.Lerp(_radius * 1.45f, wrap, Ease(f * 4f));
                c.Curve[j] = axis + new Vector3(Mathf.Cos(ang) * r, 0.05f + f * _wrapTop, Mathf.Sin(ang) * r);
            }
        }
        c.Along[0] = 0f;
        for (int j = 1; j < CurvePoints; j++) c.Along[j] = c.Along[j - 1] + Vector3.Distance(c.Curve[j - 1], c.Curve[j]);
    }

    private static float Ease(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * (3f - 2f * x);
    }

    private void OnDestroy()
    {
        if (_overlay != null)
            foreach (Material m in _overlay)
                if (m) m.SetFloat(OverlayAmount, 0f);
        foreach (Material m in _mats)
            if (m) Destroy(m);
    }

    // ---------- the crucifix itself ----------

    /// The spent crucifix crumbles into golden dust.
    internal static void CrumbleAt(CrucifixItem item)
    {
        if (!item) return;
        Vector3 pos = item.transform.position;
        Sfx.Play(Sfx.Crumble, pos, 0.8f);
        Sparks(pos, 70, 1.2f, 1.1f, 0.05f, 1.4f, CrucifixFactory.Gold, Core);
        item.Crumble();
    }

    /// Nothing to aim at: a small red cross flickers up in front of the crucifix and shatters (DOORS' failed crucifix).
    internal static void Fail(Vector3 itemPos, Vector3 forward)
    {
        var go = new GameObject("LK Crucifix Fail");
        Vector3 flat = new Vector3(forward.x, 0f, forward.z);
        if (flat.sqrMagnitude < 0.001f) flat = Vector3.forward;
        go.transform.position = itemPos + flat.normalized * 0.6f + Vector3.up * 0.25f;
        go.AddComponent<FailFx>();
    }
}

/// The red cross of a failed cast: pops up, shakes, shatters into red sparks.
internal class FailFx : MonoBehaviour
{
    private const float BreakAt = 0.45f;
    private Transform _cross, _halo;
    private Material _crossMat, _haloMat;
    private Light _light;
    private Vector3 _home;
    private float _t;
    private bool _broke;

    private void Awake()
    {
        _home = transform.position;
        _haloMat = Art.Glow(Color.clear);
        _crossMat = Art.Glow(Color.clear, Art.CrossTex);
        _halo = MeshKit.Part(transform, "Halo", MeshKit.Quad, _haloMat, Vector3.zero, Vector3.one * 0.01f, default, false).transform;
        _cross = MeshKit.Part(transform, "Cross", MeshKit.Quad, _crossMat, Vector3.zero, Vector3.one * 0.01f, default, false).transform;
        _light = gameObject.AddComponent<Light>();
        _light.type = LightType.Point;
        _light.color = CrucifixFx.FailRed;
        _light.range = 3f;
        _light.intensity = 0f;
        _light.shadows = LightShadows.None;
    }

    private void Update()
    {
        _t += Time.deltaTime;
        float pop = Mathf.Clamp01(_t / 0.1f);
        float fade = _broke ? 1f - Mathf.Clamp01((_t - BreakAt) / 0.3f) : 1f;
        float shake = _t < BreakAt ? 0.02f * (_t / BreakAt) : 0f;
        transform.position = _home + Random.insideUnitSphere * shake;
        float h = 0.42f * pop * (_broke ? 1f + (_t - BreakAt) * 2f : 1f);
        _cross.localScale = new Vector3(h, h, 1f);
        _halo.localScale = Vector3.one * (h * 2.2f);
        Camera cam = Camera.main;
        if (cam)
        {
            _cross.rotation = cam.transform.rotation;
            _halo.rotation = cam.transform.rotation;
        }
        float flick = 0.8f + 0.2f * Mathf.Sin(_t * 60f);
        Art.SetTint(_crossMat, CrucifixFx.FailRed * (1.6f * pop * fade * flick));
        Art.SetTint(_haloMat, CrucifixFx.FailRed * (0.6f * pop * fade));
        _light.intensity = 2.5f * pop * fade;

        if (!_broke && _t >= BreakAt)
        {
            _broke = true;
            CrucifixFx.Sparks(transform.position, 40, 3.5f, 1f, 0.07f, 0.8f, CrucifixFx.FailRed, new Color(1f, 0.55f, 0.5f));
        }
        if (_t > BreakAt + 0.6f)
        {
            Destroy(_crossMat);
            Destroy(_haloMat);
            Destroy(gameObject);
        }
    }
}
