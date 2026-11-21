using System.Collections;
using System.Linq;
using Photon.Pun;
using UnityEngine;

namespace LanternKeeper;

internal enum CrucifixOutcome
{
    Banish = 0,
    Stun = 1
}

/// The crucifix's behaviour. The holder aims and presses Use (the item toggle);
/// the host checks the target, runs the effect for everyone, then the crucifix crumbles.
public class CrucifixItem : MonoBehaviour
{
    // DOORS' crucifix takes about 8 s (its sound is 8 s of chains and choir), so the banish binds that long.
    // On a level 3 monster the cross cracks and shatters at 8 s, where DOORS' fail sound shatters (8.05 s).
    internal const float BanishBindTime = 7.9f;
    internal const float StunBindTime = 8f;
    private const float ConeAngle = 40f;

    private ItemToggle _toggle;
    private PhysGrabObject _grab;
    private ItemAttributes _attrs;
    private PhotonView _view;
    private PhysGrabObjectImpactDetector _impact;
    private NotValuableObject _notValuable;
    private bool _lastToggle;
    private bool _used;      // host: the one use has been spent
    private bool _casting;   // everyone: the effect is playing
    private float _fizzleCooldown;

    internal Transform Model;
    private Material[] _glowMats;
    private Light _stoneLight;
    private float _glow;     // 0 = idle, 1 = blazing
    private float _failFlash;

    private void Awake()
    {
        _toggle = GetComponent<ItemToggle>();
        _grab = GetComponent<PhysGrabObject>();
        _attrs = GetComponent<ItemAttributes>();
        _view = GetComponent<PhotonView>();
        _impact = GetComponent<PhysGrabObjectImpactDetector>();
        _notValuable = GetComponent<NotValuableObject>();
        Model = transform.Find("Crucifix Model");
        if (Model)
        {
            _glowMats = Model.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r => r.name.StartsWith("Cap") || r.name.StartsWith("Inlay") || r.name == "Medallion" || r.name == "Stone")
                .Select(r => r.material).ToArray();
            _stoneLight = Model.GetComponentInChildren<Light>(true);
        }
    }

    private void Start()
    {
        if (_notValuable) _notValuable.hasHealth = false;
    }

    private static bool InShop => SemiFunc.RunIsShop() || (RunManager.instance && RunManager.instance.levelIsShop);

    private void Update()
    {
        if (_fizzleCooldown > 0f) _fizzleCooldown -= Time.deltaTime;

        if (_toggle && _toggle.toggleState != _lastToggle)
        {
            _lastToggle = _toggle.toggleState;
            bool mine = _toggle.playerTogglePhotonID == SemiFunc.PhotonViewIDPlayerAvatarLocal();
            if (_toggle.toggleState && mine && _grab && _grab.heldByLocalPlayer) LocalUse();
        }

        // Idle shimmer, ramping up while casting.
        float target = _casting ? 1f : 0f;
        _glow = Mathf.MoveTowards(_glow, target, Time.deltaTime * (_casting ? 1.6f : 0.8f));
        // Kept moderate: it's held right in front of the camera (the first test washed the screen out to white).
        float pulse = 0.12f + 0.06f * Mathf.Sin(Time.time * 2.2f) + _glow * (0.9f + 0.25f * Mathf.Sin(Time.time * 23f));
        // Gold at rest, blue-white while casting, a red flash when it fails.
        if (_failFlash > 0f) _failFlash = Mathf.Max(0f, _failFlash - Time.deltaTime);
        float fail = Mathf.Clamp01(_failFlash / 0.25f);
        // On a level 3 monster it turns red along with the cast.
        if (_casting && _castOutcome == CrucifixOutcome.Stun) fail = Mathf.Max(fail, Mathf.Clamp01((Time.time - _castTime - 1.8f) / 1.4f));
        Color tint = Color.Lerp(Color.Lerp(CrucifixFactory.Gold, CrucifixFx.Holy, _glow), CrucifixFx.FailRed, fail);
        pulse = Mathf.Max(pulse, fail * 0.9f);
        if (_glowMats != null)
            foreach (var m in _glowMats) Art.SetEmission(m, tint * pulse);
        if (_stoneLight)
        {
            _stoneLight.intensity = 0.25f + _glow * 1.4f;
            _stoneLight.range = 1.2f + _glow * 2f;
        }
        if (_crumble > 0f) _crumble = Mathf.Max(0f, _crumble - Time.deltaTime * 2f);
        if (Model)
        {
            // Trembles with power while casting, then shrinks away into dust.
            float crumbleScale = _crumbling ? _crumble : 1f;
            Model.localScale = Vector3.one * ((1f + _glow * 0.12f) * crumbleScale);
            Model.localRotation = _glow > 0.01f
                ? Quaternion.Euler(Random.insideUnitSphere * (2.5f * _glow))
                : Quaternion.identity;
        }
    }

    // ---------- the holder's side ----------

    private string LocalUse()
    {
        if (InShop || _casting || _used)
        {
            LocalFizzle();
            return "fizzle";
        }
        EnemyParent target = FindTarget();
        if (!target)
        {
            LocalFizzle();
            return "fizzle";
        }
        if (!SemiFunc.IsMultiplayer() || PhotonNetwork.IsMasterClient) HostCast(target);
        else _view.RPC(nameof(LK_CastRequestRPC), RpcTarget.MasterClient, target.photonView.ViewID);
        return "cast";
    }

    /// For the self-test: the same as pressing Use while holding it.
    internal string TestUse() => LocalUse();

    internal bool HeldForTest => _grab && _grab.heldByLocalPlayer;

    private void LocalFizzle()
    {
        if (_fizzleCooldown <= 0f)
        {
            _fizzleCooldown = 1.2f;
            _failFlash = 0.5f;
            Sfx.Play(Sfx.Fizzle, transform.position, 0.6f);
            Camera cam = Camera.main;
            CrucifixFx.Fail(transform.position, cam ? cam.transform.forward : transform.forward);
        }
        _toggle.ToggleItem(false);
    }

    /// The monster closest to where the holder is looking, in range and in sight.
    /// If none is found, the log says why each nearby monster was skipped.
    private EnemyParent FindTarget()
    {
        Camera cam = GameDirector.instance && GameDirector.instance.MainCamera ? GameDirector.instance.MainCamera : Camera.main;
        Vector3 origin = cam ? cam.transform.position : transform.position;
        Vector3 forward = cam ? cam.transform.forward : transform.forward;
        float range = Plugin.CastRange.Value;

        EnemyParent best = null;
        float bestScore = float.MaxValue;
        var why = new System.Text.StringBuilder();
        foreach (EnemyParent ep in AllEnemies())
        {
            if (!ep) continue;
            string name = ep.enemyName;
            Vector3 c = Center(ep);
            Vector3 d = c - origin;
            float dist = d.magnitude;
            if (dist > 30f) continue;
            if (!IsTargetable(ep))
            {
                why.Append($" {name}: not targetable (spawned {ep.Spawned}, active {(ep.EnableObject && ep.EnableObject.activeInHierarchy)});");
                continue;
            }
            if (dist > range)
            {
                why.Append($" {name}: too far ({dist:0.0} m);");
                continue;
            }
            float angle = Vector3.Angle(forward, d);
            if (angle > ConeAngle && dist > 2.5f)
            {
                why.Append($" {name}: not looked at ({angle:0} deg);");
                continue;
            }
            if (!InSight(origin, ep, out string blocker))
            {
                why.Append($" {name}: blocked by {blocker};");
                continue;
            }
            float score = angle + dist * 1.5f;
            if (score < bestScore)
            {
                bestScore = score;
                best = ep;
            }
        }
        if (!best)
            Plugin.Log.LogInfo($"Crucifix found no target (camera {(cam ? cam.name : "none")} at {origin}).{(why.Length > 0 ? why.ToString() : " No monsters within 30 m.")}");
        return best;
    }

    // Looked up on first use: Unity doesn't allow layer lookups in a MonoBehaviour's field initializers.
    private static int _sightMask = -1;
    private static int SightMask => _sightMask != -1 ? _sightMask : _sightMask = LayerMask.GetMask("Default", "StaticGrabObject", "PhysGrabObjectHinge");

    /// Clear view to any of a few points on the monster. Hits on the monster itself don't count as blocking.
    private static bool InSight(Vector3 origin, EnemyParent ep, out string blocker)
    {
        blocker = "";
        Vector3 c = Center(ep);
        Vector3 root = ep.Enemy ? ep.Enemy.transform.position : c;
        foreach (Vector3 p in new[] { c, c + Vector3.up * 0.5f, root + Vector3.up * 0.3f })
        {
            Vector3 d = p - origin;
            float len = d.magnitude;
            if (len < 0.05f) return true;
            RaycastHit[] hits = Physics.RaycastAll(origin, d / len, len, SightMask, QueryTriggerInteraction.Ignore);
            RaycastHit? first = null;
            foreach (RaycastHit h in hits)
            {
                if (h.collider.GetComponentInParent<EnemyParent>() == ep) continue;
                if (h.collider.GetComponentInParent<PlayerAvatar>()) continue;
                if (first == null || h.distance < first.Value.distance) first = h;
            }
            if (first == null) return true;
            blocker = $"{first.Value.collider.name} (layer {LayerMask.LayerToName(first.Value.collider.gameObject.layer)}, {first.Value.distance:0.0} m)";
        }
        return false;
    }

    /// Every monster in the level (the director's list, plus any spawned some other way, e.g. by admin tools).
    private static System.Collections.Generic.IEnumerable<EnemyParent> AllEnemies()
    {
        var seen = new System.Collections.Generic.HashSet<EnemyParent>();
        if (EnemyDirector.instance)
            foreach (EnemyParent ep in EnemyDirector.instance.enemiesSpawned)
                if (ep && seen.Add(ep)) yield return ep;
        foreach (EnemyParent ep in FindObjectsByType<EnemyParent>(FindObjectsSortMode.None))
            if (ep && seen.Add(ep)) yield return ep;
    }

    internal static bool IsTargetable(EnemyParent ep)
    {
        if (!ep || !ep.Spawned || !ep.Enemy || !ep.EnableObject || !ep.EnableObject.activeInHierarchy) return false;
        if (ep.Enemy.HasHealth && (ep.Enemy.Health.dead || ep.Enemy.Health.deadImpulse)) return false;
        return true;
    }

    internal static Vector3 Center(EnemyParent ep)
    {
        if (ep && ep.Enemy && ep.Enemy.CenterTransform) return ep.Enemy.CenterTransform.position;
        return ep && ep.Enemy ? ep.Enemy.transform.position : Vector3.zero;
    }

    // ---------- the host's side ----------

    [PunRPC]
    private void LK_CastRequestRPC(int enemyViewId, PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient) return;
        PhotonView pv = PhotonView.Find(enemyViewId);
        EnemyParent ep = pv ? pv.GetComponent<EnemyParent>() : null;
        // A little slack over the holder's range, for lag.
        if (!ep || Vector3.Distance(Center(ep), transform.position) > Plugin.CastRange.Value + 6f)
        {
            _toggle.ToggleItem(false);
            return;
        }
        HostCast(ep);
    }

    private void HostCast(EnemyParent ep)
    {
        if (_used || !IsTargetable(ep))
        {
            _toggle.ToggleItem(false);
            return;
        }
        _used = true;
        var outcome = ep.difficulty == EnemyParent.Difficulty.Difficulty3 ? CrucifixOutcome.Stun : CrucifixOutcome.Banish;
        float bind = outcome == CrucifixOutcome.Banish ? BanishBindTime : StunBindTime;

        // Hold the monster still and harmless while the effect plays.
        ep.Enemy.Freeze(bind + 0.3f);
        if (ep.Enemy.HasStateStunned) ep.Enemy.StateStunned.Set(bind + 0.3f);
        ep.Enemy.DisableChase(bind + 1f);
        _toggle.ToggleDisable(true);

        Plugin.Log.LogInfo($"Crucifix used on {ep.enemyName} (level {(int)ep.difficulty + 1}): {outcome}.");
        if (SemiFunc.IsMultiplayer()) _view.RPC(nameof(LK_CastStartRPC), RpcTarget.All, ep.photonView.ViewID, (int)outcome);
        else CastStart(ep, outcome);
        StartCoroutine(HostResolve(ep, outcome, bind));
    }

    private IEnumerator HostResolve(EnemyParent ep, CrucifixOutcome outcome, float bind)
    {
        yield return new WaitForSeconds(bind);
        float stun = Plugin.StunSeconds.Value;

        if (SemiFunc.IsMultiplayer()) _view.RPC(nameof(LK_CastEndRPC), RpcTarget.All, (int)outcome, stun);
        else CastEnd(outcome, stun);

        if (ep && ep.Enemy)
        {
            if (outcome == CrucifixOutcome.Banish)
            {
                if (ep.Enemy.HasHealth)
                {
                    // The game's own death, so the orb drops as usual.
                    ep.Enemy.Health.OverrideDamageResistance(0f, 1f);
                    ep.Enemy.Health.Hurt(ep.Enemy.Health.healthCurrent + 100000, Vector3.up);
                }
                else ep.Despawn();
            }
            else
            {
                if (ep.Enemy.HasStateStunned) ep.Enemy.StateStunned.Set(stun);
                else ep.Enemy.Freeze(stun);
                ep.Enemy.DisableChase(stun + 1f);
            }
        }

        // Spent: off the team's item list, then crumble to dust.
        if (_attrs) StatsManager.instance.ItemRemove(_attrs.instanceName);
        yield return new WaitForSeconds(0.55f);
        if (_impact) _impact.DestroyObject(false);
        else if (_grab) _grab.DestroyPhysGrabObject();

        if (outcome == CrucifixOutcome.Banish && ep && ep.Enemy && ep.Enemy.HasHealth)
        {
            yield return new WaitForSeconds(2f);
            if (ep && ep.Spawned && ep.Enemy && !ep.Enemy.Health.dead && !ep.Enemy.Health.deadImpulse)
            {
                Plugin.Log.LogWarning($"{ep.enemyName} didn't die from the banish; sending it away instead.");
                ep.Despawn();
            }
        }
    }

    // ---------- everyone ----------

    [PunRPC]
    private void LK_CastStartRPC(int enemyViewId, int outcome, PhotonMessageInfo info)
    {
        if (!SemiFunc.MasterOnlyRPC(info)) return;
        PhotonView pv = PhotonView.Find(enemyViewId);
        EnemyParent ep = pv ? pv.GetComponent<EnemyParent>() : null;
        CastStart(ep, (CrucifixOutcome)outcome);
    }

    [PunRPC]
    private void LK_CastEndRPC(int outcome, float stunSeconds, PhotonMessageInfo info)
    {
        if (!SemiFunc.MasterOnlyRPC(info)) return;
        CastEnd((CrucifixOutcome)outcome, stunSeconds);
    }

    private CrucifixFx _fx;
    private bool _crumbling;
    private float _crumble = 1f;

    internal void Crumble()
    {
        _crumbling = true;
        _casting = false;
    }

    private CrucifixOutcome _castOutcome;
    private float _castTime;

    private void CastStart(EnemyParent ep, CrucifixOutcome outcome)
    {
        _casting = true;
        _castOutcome = outcome;
        _castTime = Time.time;
        _fx = CrucifixFx.Begin(this, ep, outcome);
    }

    private void CastEnd(CrucifixOutcome outcome, float stunSeconds)
    {
        bool quiet = _fx && _fx.QuietEnd;
        if (_fx) _fx.Finale(stunSeconds);
        CrucifixFx.CrumbleAt(this, quiet);
    }
}
