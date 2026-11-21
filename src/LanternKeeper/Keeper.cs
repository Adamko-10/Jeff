using Photon.Pun;
using REPOLib.Modules;
using UnityEngine;

namespace LanternKeeper;

/// Billy is a network object (so every player sees him in the same spot);
/// his body is loaded from a GLB model on each player's machine.
internal static class BillyFactory
{
    internal const string PrefabId = "LanternKeeper/Billy";
    internal static PrefabRef Ref;

    internal static void Build()
    {
        var template = new GameObject("Billy");
        template.transform.SetParent(PrefabHolder.Root, false);
        var view = template.AddComponent<PhotonView>();
        view.Synchronization = ViewSynchronization.Off;
        view.OwnershipTransfer = OwnershipOption.Fixed;
        template.AddComponent<BillyNpc>();
        Ref = NetworkPrefabs.RegisterNetworkPrefab(PrefabId, template);
    }
}

/// Billy, the shopkeeper. Sells crucifixes from his counter, looks at whoever comes close, waves, and
/// points at his counter now and then. His body is billy.glb from the mod folder (BillyBody), or the
/// built-in lantern look if that file is missing (LanternBody).
public class BillyNpc : MonoBehaviour
{
    private static readonly Color FlameColor = new Color(1f, 0.7f, 0.32f);

    private KeeperBody _body;
    private Transform _candleGlow;
    private Light _candleLight;
    private Material _candleGlowMat;

    private float _t;
    private float _waveCooldown, _nextOffer = 12f;
    private bool _playerWasNear;
    private Vector3 _idleLook;
    private float _nextIdleLook;

    /// Billy in the current level, if any (every player has one once he spawns).
    internal static BillyNpc Current;

    /// Which look he has (for the self-test and /billy).
    internal bool HasModel => _body is BillyBody;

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
        BuildCounter();
        _body = BillyBody.TryCreate(transform);
        if (!_body) _body = LanternBody.Create(transform);
        // With his model he keeps shop in a dark booth where only his eyes show.
        if (_body is BillyBody billy)
        {
            Booth.Build(transform);
            billy.GlowEyes();
        }
        // Music from the radio on the back right of his counter (only if a radio.wav was added).
        Sfx.PlayRadio(transform, new Vector3(0.37f, 1.05f, 0.8f), Plugin.RadioVolume.Value);
        var col = gameObject.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, 1.05f, 0f);
        col.radius = 0.34f;
        col.height = 2.1f;
        gameObject.layer = 0;
        _t = Random.value * 10f;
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

        // Candle flicker.
        _candleLight.intensity = 0.7f + 0.25f * Mathf.PerlinNoise(_t * 9f, 8f);
        _candleGlow.localScale = Vector3.one * (0.09f + 0.02f * Mathf.PerlinNoise(_t * 12f, 2f));
        Camera cam = Camera.main;
        if (cam) _candleGlow.rotation = cam.transform.rotation;

        // Look at the nearest player, greet them when they come close; otherwise look around.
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

        // Now and then he points at his counter.
        _waveCooldown -= dt;
        _nextOffer -= dt;
        if (_nextOffer <= 0f)
        {
            _nextOffer = Random.Range(14f, 24f);
            _body.Offer(CounterDisplaySpot);
        }
        _body.Tick(dt, _t, lookTarget);
    }

    private void Greet()
    {
        _waveCooldown = 14f;
        _body.Greet();
        Sfx.Play(Sfx.Hum, _body.HeadPosition, 0.7f, Random.Range(0.95f, 1.05f), 18f);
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
