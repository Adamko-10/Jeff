using System.Collections.Generic;
using UnityEngine;

namespace LanternKeeper;

/// The crucifix's light show, played on every player's screen.
/// Bind: a sigil burns into the floor, a pillar of light pours down, three rings close in on the
/// monster and a beam joins it to the crucifix. Then either a banishing flash (levels 1-2)
/// or the rings lock tight and hold it (level 3).
public class CrucifixFx : MonoBehaviour
{
    private static readonly Color Gold = new Color(1f, 0.78f, 0.38f);
    private static readonly Color WarmWhite = new Color(1f, 0.95f, 0.82f);
    private static readonly int OverlayColor = Shader.PropertyToID("_ColorOverlay");
    private static readonly int OverlayAmount = Shader.PropertyToID("_ColorOverlayAmount");

    private Transform _item;
    private EnemyParent _enemy;
    private CrucifixOutcome _outcome;
    private float _bind;
    private float _t;

    private bool _finale;
    private float _finaleT;
    private float _stunSeconds;
    private float _lifeAfterFinale;

    private Vector3 _center;
    private Vector3 _ground;
    private float _radius = 0.9f;

    private readonly List<Material> _mats = new();
    private readonly Transform[] _rings = new Transform[3];
    private readonly LineRenderer[] _ringLines = new LineRenderer[3];
    private readonly Material[] _ringMats = new Material[3];
    private readonly Transform[] _glints = new Transform[6];
    private LineRenderer _beam, _beamWide;
    private Material _beamMat, _beamWideMat;
    private Transform _pillarInner, _pillarOuter;
    private Material _pillarInnerMat, _pillarOuterMat;
    private Transform _sigil;
    private Material _sigilMat;
    private ParticleSystem _motes;
    private Light _light;
    private LineRenderer[] _tethers;
    private Material _tetherMat;
    private Transform _shock;
    private Material _shockMat;
    private Transform _flash;
    private Material _flashMat;
    private List<Material> _overlay;

    private const int RingPoints = 56;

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

        // Size the effect to the monster.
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
            if (any) _radius = Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z) * 1.15f, 0.6f, 2.6f);
        }
        _ground = Physics.Raycast(_center + Vector3.up * 0.2f, Vector3.down, out RaycastHit hit, 6f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore)
            ? hit.point
            : _center - Vector3.up * 1f;
        transform.position = _ground;

        BuildSigil();
        BuildPillar();
        BuildRings();
        BuildBeam();
        BuildMotes();

        var lightGo = new GameObject("FX Light");
        lightGo.transform.SetParent(transform, false);
        _light = lightGo.AddComponent<Light>();
        _light.type = LightType.Point;
        _light.color = Gold;
        _light.range = 6f + _radius * 2f;
        _light.intensity = 0f;
        _light.shadows = LightShadows.None;

        if (enemy && enemy.Enemy && enemy.Enemy.HasHealth) _overlay = enemy.Enemy.Health.instancedMaterials;
        if (_overlay != null)
            foreach (Material m in _overlay)
                if (m) m.SetColor(OverlayColor, WarmWhite);

        Vector3 itemPos = item ? item.position : _center;
        Sfx.Play(Sfx.Chime, itemPos, 0.75f);
        Sfx.Play(Sfx.Choir, _center, 0.8f, _outcome == CrucifixOutcome.Banish ? 1f : 0.94f, 35f);
        if (GameDirector.instance && GameDirector.instance.CameraShake)
            GameDirector.instance.CameraShake.ShakeDistance(2.5f, 2f, 12f, itemPos, 0.4f);
    }

    // ---------- building the pieces ----------

    private Material Mat(Color c, Texture2D tex)
    {
        Material m = Art.Glow(c, tex);
        _mats.Add(m);
        return m;
    }

    private void BuildSigil()
    {
        _sigilMat = Mat(Gold * 0f, Art.SigilTex);
        _sigil = MeshKit.Part(transform, "Sigil", MeshKit.Quad, _sigilMat, new Vector3(0f, 0.04f, 0f),
            Vector3.one * (_radius * 2.9f), new Vector3(90f, 0f, 0f), false).transform;
    }

    /// Soft shafts of light that always turn to face the camera (a tube looked like glass in the first test).
    private void BuildPillar()
    {
        _pillarInnerMat = Mat(Color.clear, Art.ShaftTex);
        _pillarOuterMat = Mat(Color.clear, Art.ShaftTex);
        _pillarInner = MeshKit.Part(transform, "Shaft Inner", MeshKit.Quad, _pillarInnerMat, Vector3.zero, Vector3.one * 0.01f, default, false).transform;
        _pillarOuter = MeshKit.Part(transform, "Shaft Outer", MeshKit.Quad, _pillarOuterMat, Vector3.zero, Vector3.one * 0.01f, default, false).transform;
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

    private void BuildRings()
    {
        Vector3[] tilts = { new Vector3(78f, 0f, 12f), new Vector3(100f, 62f, -14f), new Vector3(90f, 128f, 24f) };
        for (int i = 0; i < 3; i++)
        {
            Transform ring = MeshKit.Pivot(transform, "Ring " + i, Vector3.zero, tilts[i]);
            _rings[i] = ring;
            _ringMats[i] = Mat(Color.clear, Art.LineTex);
            LineRenderer lr = Line(ring, "Line", _ringMats[i], 0.05f, false, RingPoints);
            lr.loop = true;
            for (int p = 0; p < RingPoints; p++)
            {
                float a = p * Mathf.PI * 2f / RingPoints;
                lr.SetPosition(p, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f));
            }
            _ringLines[i] = lr;
            for (int g = 0; g < 2; g++)
            {
                Material gm = Mat(Color.clear, Art.GlowTex);
                _glints[i * 2 + g] = MeshKit.Part(transform, "Glint", MeshKit.Quad, gm, Vector3.zero, Vector3.one * 0.3f, default, false).transform;
            }
        }
    }

    private void BuildBeam()
    {
        _beamMat = Mat(Color.clear, Art.LineTex);
        _beamWideMat = Mat(Color.clear, Art.LineTex);
        _beam = Line(transform, "Beam", _beamMat, 0.06f, true, 18);
        _beamWide = Line(transform, "Beam Glow", _beamWideMat, 0.28f, true, 18);
    }

    private void BuildMotes()
    {
        _motes = Particles(transform, "Motes", 400, true);
        var main = _motes.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.13f);
        main.startColor = new ParticleSystem.MinMaxGradient(Gold, WarmWhite);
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

    /// A one-off burst of sparks somewhere (also used for a fizzle when there's nothing to aim at).
    internal static void Sparks(Vector3 pos, int count, float speed = 2.2f, float gravity = 0.4f, float size = 0.06f, float life = 0.8f)
    {
        ParticleSystem ps = Particles(null, "LK Sparks", count + 10, false, pos);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.5f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
        main.startColor = new ParticleSystem.MinMaxGradient(Gold, WarmWhite);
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

    // ---------- the show ----------

    internal void Finale(float stunSeconds)
    {
        if (_finale) return;
        _finale = true;
        _finaleT = 0f;
        _stunSeconds = stunSeconds;
        _lifeAfterFinale = _outcome == CrucifixOutcome.Banish ? 2.6f : stunSeconds + 0.6f;

        if (_outcome == CrucifixOutcome.Banish)
        {
            Sfx.Play(Sfx.Banish, _center, 1f, 1f, 45f);
            Sparks(_center, 160, 8f, -0.15f, 0.14f, 1.4f);
            // An upward rush of light.
            ParticleSystem up = Particles(null, "LK Ascend", 120, false, _ground);
            var main = up.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.18f);
            main.startColor = new ParticleSystem.MinMaxGradient(Gold, WarmWhite);
            main.stopAction = ParticleSystemStopAction.Destroy;
            var em = up.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)100) });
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
            if (GameDirector.instance && GameDirector.instance.CameraShake)
                GameDirector.instance.CameraShake.ShakeDistance(7f, 3f, 18f, _center, 0.6f);
        }
        else
        {
            Sfx.Play(Sfx.StunHit, _center, 0.9f, 1f, 35f);
            Sparks(_center, 60, 4.5f, 0.2f, 0.1f, 1f);
            if (GameDirector.instance && GameDirector.instance.CameraShake)
                GameDirector.instance.CameraShake.ShakeDistance(4f, 3f, 14f, _center, 0.4f);
            BuildTethers();
        }

        // A flat shockwave ring and a flash.
        _shockMat = Mat(Color.clear, Art.RingTex);
        _shock = MeshKit.Part(transform, "Shockwave", MeshKit.Quad, _shockMat, new Vector3(0f, 0.12f, 0f), Vector3.one * _radius, new Vector3(90f, 0f, 0f), false).transform;
        _flashMat = Mat(Color.clear, Art.GlowTex);
        _flash = MeshKit.Part(null, "Flash", MeshKit.Quad, _flashMat, _center, Vector3.one * (_radius * 5f), default, false).transform;
        _flash.SetParent(transform, true);
    }

    private void BuildTethers()
    {
        _tetherMat = Mat(Color.clear, Art.LineTex);
        _tethers = new LineRenderer[4];
        for (int i = 0; i < 4; i++) _tethers[i] = Line(transform, "Tether " + i, _tetherMat, 0.05f, true, 12);
    }

    private void Update()
    {
        _t += Time.deltaTime;
        if (_finale) _finaleT += Time.deltaTime;
        float dt = Time.deltaTime;

        if (_enemy && _enemy.Enemy) _center = CrucifixItem.Center(_enemy);
        Camera cam = Camera.main;

        float k = _bind / CrucifixItem.BanishBindTime; // stun binds are quicker
        float sigilIn = Ease((_t - 0.2f * k) / (0.5f * k));
        float pillarIn = Ease((_t - 0.3f * k) / (0.6f * k));
        float ringsIn = Ease((_t - 0.35f * k) / (0.4f * k));
        float bindProgress = Mathf.Clamp01(_t / _bind);

        // Fade-outs after the finale.
        float pillarOut = 1f, ringsOut = 1f, sigilOut = 1f;
        if (_finale)
        {
            if (_outcome == CrucifixOutcome.Banish)
            {
                pillarOut = 1f - Mathf.Clamp01((_finaleT - 0.4f) / 1.2f);
                ringsOut = 1f - Mathf.Clamp01(_finaleT / 0.3f);
                sigilOut = 1f - Mathf.Clamp01((_finaleT - 0.6f) / 1.4f);
            }
            else
            {
                float end = _stunSeconds;
                pillarOut = 1f - Mathf.Clamp01(_finaleT / 1f);
                ringsOut = 1f - Mathf.Clamp01((_finaleT - (end - 1.5f)) / 1.5f);
                sigilOut = ringsOut;
            }
        }

        // Sigil on the floor.
        _sigil.localRotation = Quaternion.Euler(90f, _t * 25f, 0f);
        float sigilPulse = 0.75f + 0.25f * Mathf.Sin(_t * 6f);
        Art.SetTint(_sigilMat, Gold * (sigilIn * sigilOut * sigilPulse * 1.2f));

        // Pillar of light pouring down.
        float flare = _finale && _outcome == CrucifixOutcome.Banish ? 1f + 1.2f * Mathf.Exp(-_finaleT * 3f) : 1f;
        float inner = _radius * 1.1f * pillarIn * flare;
        float outer = _radius * 3.2f * pillarIn * flare;
        FaceCameraUpright(_pillarInner, _ground, inner, 6f, cam);
        FaceCameraUpright(_pillarOuter, _ground, outer, 7.5f, cam);
        float shimmer = 0.85f + 0.15f * Mathf.PerlinNoise(_t * 3f, 0.7f);
        Art.SetTint(_pillarInnerMat, WarmWhite * (0.8f * pillarIn * pillarOut * flare * shimmer));
        Art.SetTint(_pillarOuterMat, Gold * (0.35f * pillarIn * pillarOut * shimmer));

        // Rings closing in.
        float radius;
        if (!_finale) radius = Mathf.Lerp(_radius * 1.9f, _radius * 0.85f, Ease(bindProgress));
        else if (_outcome == CrucifixOutcome.Banish) radius = _radius * 0.85f * (1f - Ease(_finaleT / 0.25f));
        else radius = _radius * 0.8f;
        float spin = _finale && _outcome == CrucifixOutcome.Stun ? 40f : 90f + 260f * bindProgress;
        for (int i = 0; i < 3; i++)
        {
            Transform ring = _rings[i];
            ring.position = _center + Vector3.up * ((i - 1) * 0.25f * _radius * (1f - bindProgress * 0.6f));
            ring.Rotate(Vector3.forward, spin * dt * (i % 2 == 0 ? 1f : -1.3f), Space.Self);
            ring.localScale = Vector3.one * Mathf.Max(0.001f, radius);
            _ringLines[i].widthMultiplier = 0.05f * (1f + (_finale ? 1.5f : bindProgress)) * ringsIn;
            Art.SetTint(_ringMats[i], Gold * (1.4f * ringsIn * ringsOut));
            for (int g = 0; g < 2; g++)
            {
                Transform glint = _glints[i * 2 + g];
                float a = _t * (2f + i) + g * Mathf.PI;
                glint.position = ring.TransformPoint(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f));
                if (cam) glint.rotation = cam.transform.rotation;
                glint.localScale = Vector3.one * (0.22f + 0.08f * Mathf.Sin(_t * 9f + i));
                Art.SetTint(glint.GetComponent<MeshRenderer>().sharedMaterial, WarmWhite * (ringsIn * ringsOut));
            }
        }

        // Beam from the crucifix to the monster (only while binding).
        float beamIn = Ease((_t - 0.15f * k) / (0.3f * k));
        float beamOut = _finale ? 1f - Mathf.Clamp01(_finaleT / 0.2f) : 1f;
        if (_item && beamIn * beamOut > 0.001f)
        {
            Vector3 from = _item.position;
            Vector3 to = Vector3.Lerp(from, _center, beamIn);
            Vector3 dir = to - from;
            Vector3 side = Vector3.Cross(dir.normalized, Vector3.up);
            if (side.sqrMagnitude < 0.01f) side = Vector3.right;
            Vector3 up = Vector3.Cross(side, dir.normalized);
            for (int p = 0; p < 18; p++)
            {
                float f = p / 17f;
                float wob = Mathf.Sin(f * Mathf.PI) * 0.08f;
                Vector3 off = side * (Mathf.PerlinNoise(f * 4f, _t * 6f) - 0.5f) * wob * 3f + up * (Mathf.PerlinNoise(f * 4f + 7f, _t * 6f) - 0.5f) * wob * 3f;
                Vector3 pt = from + dir * f + off;
                _beam.SetPosition(p, pt);
                _beamWide.SetPosition(p, from + dir * f + off * 0.5f);
            }
            _beam.enabled = _beamWide.enabled = true;
            Art.SetTint(_beamMat, WarmWhite * (1.5f * beamIn * beamOut));
            Art.SetTint(_beamWideMat, Gold * (0.5f * beamIn * beamOut));
        }
        else if (_beam)
        {
            _beam.enabled = _beamWide.enabled = false;
        }

        // Rising motes.
        var em = _motes.emission;
        em.rateOverTime = 90f * pillarIn * pillarOut * (_finale && _outcome == CrucifixOutcome.Stun ? 0.3f : 1f);

        // Light.
        float flicker = 0.85f + 0.3f * Mathf.PerlinNoise(_t * 9f, 0.5f);
        float lightLevel = 5f * pillarIn * flicker;
        if (_finale)
        {
            lightLevel = _outcome == CrucifixOutcome.Banish
                ? 16f * Mathf.Exp(-_finaleT * 3.5f)
                : Mathf.Lerp(6f, 1.4f * flicker * ringsOut, Mathf.Clamp01(_finaleT * 2f));
            _light.range = (6f + _radius * 2f) * (_outcome == CrucifixOutcome.Banish ? 1.8f : 1f);
        }
        _light.intensity = lightLevel;
        _light.transform.position = _center + Vector3.up * 0.3f;

        // The monster turns to light.
        if (_overlay != null && !(_finale && _finaleT > 1.3f && _outcome == CrucifixOutcome.Banish))
        {
            float amount;
            if (!_finale) amount = (_outcome == CrucifixOutcome.Banish ? 0.8f : 0.5f) * Ease(bindProgress);
            else if (_outcome == CrucifixOutcome.Banish) amount = 1f;
            else amount = (0.2f + 0.2f * Mathf.Sin(_finaleT * 5f)) * ringsOut + 0.4f * Mathf.Exp(-_finaleT * 3f);
            foreach (Material m in _overlay)
                if (m) m.SetFloat(OverlayAmount, amount);
        }

        // Stun: tethers of light from the sigil's edge to the monster.
        if (_tethers != null)
        {
            for (int i = 0; i < _tethers.Length; i++)
            {
                float a = i * Mathf.PI * 0.5f + _t * 0.4f;
                Vector3 start = _ground + new Vector3(Mathf.Cos(a), 0.05f, Mathf.Sin(a)) * (_radius * 1.3f);
                for (int p = 0; p < 12; p++)
                {
                    float f = p / 11f;
                    Vector3 pt = Vector3.Lerp(start, _center, f) + Vector3.up * Mathf.Sin(f * Mathf.PI) * 0.25f
                                 + Random.insideUnitSphere * (0.02f * Mathf.Sin(f * Mathf.PI));
                    _tethers[i].SetPosition(p, pt);
                }
            }
            Art.SetTint(_tetherMat, Gold * (1.2f * ringsOut * (0.8f + 0.2f * Mathf.Sin(_t * 14f))));
        }

        // Finale shockwave and flash.
        if (_shock)
        {
            float s = Ease(_finaleT / 0.7f);
            _shock.localScale = Vector3.one * Mathf.Lerp(_radius * 1.5f, _radius * (_outcome == CrucifixOutcome.Banish ? 10f : 6f), s);
            Art.SetTint(_shockMat, Gold * (1.4f * (1f - s)));
        }
        if (_flash)
        {
            _flash.position = _center;
            if (cam) _flash.rotation = cam.transform.rotation;
            float f = Mathf.Exp(-_finaleT * (_outcome == CrucifixOutcome.Banish ? 4f : 6f));
            Art.SetTint(_flashMat, WarmWhite * ((_outcome == CrucifixOutcome.Banish ? 2.2f : 1.2f) * f));
        }

        // Safety: never outlive the effect.
        if ((_finale && _finaleT > _lifeAfterFinale) || (!_finale && _t > _bind + 6f)) Destroy(gameObject);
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

    /// The spent crucifix crumbles into golden dust.
    internal static void CrumbleAt(CrucifixItem item)
    {
        if (!item) return;
        Vector3 pos = item.transform.position;
        Sfx.Play(Sfx.Crumble, pos, 0.8f);
        Sparks(pos, 70, 1.2f, 1.1f, 0.05f, 1.4f);
        item.Crumble();
    }
}
