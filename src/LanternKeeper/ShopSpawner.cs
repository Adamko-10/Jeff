using System.Collections.Generic;
using System.Linq;
using Photon.Pun;
using REPOLib.Modules;
using UnityEngine;

namespace LanternKeeper;

/// Host only: when the shop has loaded, finds a spot against a wall near the checkout,
/// spawns Billy there, and puts a crucifix on his counter.
public class ShopSpawner : MonoBehaviour
{
    private LevelGenerator _doneFor;
    private float _wait;

    /// What happened at the last shop, for /billy (host only; empty until the shop has loaded).
    internal static string LastResult = "";

    private void Update()
    {
        if (!SemiFunc.RunIsShop() || !LevelGenerator.Instance || !LevelGenerator.Instance.Generated)
        {
            _wait = 0f;
            if (_doneFor != LevelGenerator.Instance) LastResult = "";
            return;
        }
        if (_doneFor == LevelGenerator.Instance) return;
        if (!SemiFunc.IsMasterClientOrSingleplayer())
        {
            LastResult = "The host's game decides where he goes; he hasn't arrived on yours yet.";
            return;
        }
        if (!GameDirector.instance || GameDirector.instance.currentState != GameDirector.gameState.Main) return;

        _wait += Time.deltaTime;
        if (_wait < 1f) return;
        _doneFor = LevelGenerator.Instance;

        try
        {
            Spawn();
        }
        catch (System.Exception e)
        {
            LastResult = "Something went wrong setting up Billy's shop (see the log).";
            Plugin.Log.LogError("Couldn't set up Billy's shop: " + e);
        }
    }

    private static void Spawn()
    {
        if (BillyFactory.Ref == null)
        {
            Plugin.Log.LogError("Billy's prefab wasn't registered.");
            return;
        }

        Vector3 checkout = FindCheckout();
        if (!FindSpot(checkout, out Vector3 pos, out Quaternion rot))
        {
            Plugin.Log.LogWarning("No good wall spot found for Billy; standing him near the checkout.");
            Vector3 p = checkout + Vector3.forward * 4f;
            if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out RaycastHit h, 5f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore)) p = h.point;
            pos = p;
            Vector3 face = checkout - p;
            face.y = 0f;
            rot = face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face) : Quaternion.identity;
        }

        GameObject billy = NetworkPrefabs.SpawnNetworkPrefab(BillyFactory.Ref, pos, rot);
        if (!billy)
        {
            LastResult = "Spawning Billy failed (see the log).";
            Plugin.Log.LogError("Spawning Billy failed.");
            return;
        }
        LastResult = "He spawned, but isn't here any more.";
        Plugin.Log.LogInfo($"Billy opened shop at {pos} (checkout at {checkout}).");

        CrucifixFactory.TryBuild("shop");
        Item item = CrucifixFactory.Item;
        if (!item)
        {
            LastResult = "Billy's here, but the crucifix item couldn't be made (see the log).";
            Plugin.Log.LogWarning("No crucifix item to put on the counter.");
            return;
        }
        int owned = StatsManager.instance ? StatsManager.instance.itemsPurchased.GetValueOrDefault(item.name, 0) : 0;
        if (owned >= Plugin.MaxOwned.Value)
        {
            Plugin.Log.LogInfo($"The team already owns {owned} crucifix(es); the counter stays empty.");
            return;
        }
        Vector3 spot = rot * new Vector3(0.12f, 1.12f, 0.95f) + pos;
        // Lying flat on the cloth, pointing at the customer.
        Quaternion lie = rot * Quaternion.Euler(-90f, 0f, 0f);
        Items.SpawnItem(item, spot, lie);
    }

    private static Vector3 FindCheckout()
    {
        if (ShopManager.instance && ShopManager.instance.extractionPoint) return ShopManager.instance.extractionPoint.position;
        var ep = Object.FindObjectsByType<ExtractionPoint>(FindObjectsSortMode.None).FirstOrDefault();
        if (ep) return ep.transform.position;
        return LevelGenerator.Instance.LevelPathPoints.Count > 0 ? LevelGenerator.Instance.LevelPathPoints[0].transform.position : Vector3.zero;
    }

    /// Tries level points a few metres from the checkout, looking for a wall to put his back to
    /// with room for the counter and a customer in front.
    private static bool FindSpot(Vector3 checkout, out Vector3 pos, out Quaternion rot)
        => FindSpot(checkout, true, out pos, out rot) || FindSpot(checkout, false, out pos, out rot);

    /// booth: also needs room for Billy's booth (1.8 m wide, 2.5 m tall); tried first, then without.
    private static bool FindSpot(Vector3 checkout, bool booth, out Vector3 pos, out Quaternion rot)
    {
        pos = default;
        rot = Quaternion.identity;
        int walls = LayerMask.GetMask("Default");
        int solid = LayerMask.GetMask("Default", "StaticGrabObject", "PhysGrabObject", "PhysGrabObjectCart", "PhysGrabObjectHinge");

        List<Vector3> origins = LevelGenerator.Instance.LevelPathPoints
            .Where(p => p && !p.Truck)
            .Select(p => p.transform.position)
            .Where(p =>
            {
                float d = Vector3.Distance(p, checkout);
                return d > 3.5f && d < 18f;
            })
            .OrderBy(p => Mathf.Abs(Vector3.Distance(p, checkout) - 7f))
            .Take(40)
            .ToList();
        // Also try spots in rings around the checkout, in case the shop has few level points.
        foreach (float radius in new[] { 5f, 7f, 9f })
        for (int i = 0; i < 12; i++)
        {
            Vector3 p = checkout + Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * radius;
            if (Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out RaycastHit h, 4f, walls, QueryTriggerInteraction.Ignore)
                && !Physics.CheckSphere(h.point + Vector3.up * 1f, 0.3f, solid, QueryTriggerInteraction.Ignore))
                origins.Add(h.point);
        }
        Plugin.Log.LogInfo($"Looking for Billy's spot among {origins.Count} places{(booth ? " (with room for his booth)" : "")}.");

        foreach (Vector3 start in origins)
        {
            Vector3 origin = start + Vector3.up * 1f;
            for (int i = 0; i < 16; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward;
                if (!Physics.Raycast(origin, dir, out RaycastHit hit, 3.5f, walls, QueryTriggerInteraction.Ignore)) continue;
                if (hit.distance < 0.6f || Mathf.Abs(hit.normal.y) > 0.3f) continue;

                Vector3 face = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
                Vector3 p = hit.point + face * 0.48f;
                if (!Physics.Raycast(p + Vector3.up * 1f, Vector3.down, out RaycastHit floor, 2.5f, walls, QueryTriggerInteraction.Ignore)) continue;
                p = floor.point;
                Quaternion r = Quaternion.LookRotation(face);

                // Room for Billy, the counter, and someone standing at it, away from the checkout.
                if (Physics.CheckBox(p + Vector3.up * 1.15f, new Vector3(0.36f, 0.9f, 0.36f), r, solid, QueryTriggerInteraction.Ignore)) continue;
                if (booth && Physics.CheckBox(p + Vector3.up * 1.33f + face * 0.09f, new Vector3(Booth.HalfWidth + 0.02f, 1.15f, 0.54f), r, solid, QueryTriggerInteraction.Ignore)) continue;
                Vector3 counter = p + face * 0.95f;
                if (Physics.CheckBox(counter + Vector3.up * 0.55f, new Vector3(0.6f, 0.42f, 0.3f), r, solid, QueryTriggerInteraction.Ignore)) continue;
                Vector3 customer = p + face * 1.9f;
                if (Physics.CheckBox(customer + Vector3.up * 1f, new Vector3(0.45f, 0.75f, 0.35f), r, solid, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Raycast(customer + Vector3.up * 0.5f, Vector3.down, 1.2f, walls, QueryTriggerInteraction.Ignore)) continue;
                if (Vector3.Distance(counter, checkout) < 4f) continue;

                pos = p;
                rot = r;
                return true;
            }
        }
        return false;
    }
}
