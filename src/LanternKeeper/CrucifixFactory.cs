using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace LanternKeeper;

/// Holds the inactive templates the game copies when it spawns our objects.
internal static class PrefabHolder
{
    private static GameObject _holder;

    internal static Transform Root
    {
        get
        {
            if (!_holder)
            {
                _holder = new GameObject("Lantern Keeper Prefabs");
                _holder.SetActive(false);
                Object.DontDestroyOnLoad(_holder);
            }
            return _holder.transform;
        }
    }
}

/// Builds the crucifix item from a copy of the game's small health pack (so it gets all the
/// grab / inventory / network parts), then swaps in our own model and behaviour.
internal static class CrucifixFactory
{
    internal const string ItemAssetName = "Item Crucifix Lantern Keeper";

    internal static Item Item;
    internal static GameObject Prefab;
    internal static bool Built => Item;

    internal static void TryBuild(string when)
    {
        if (Built) return;
        try
        {
            Build();
            if (Built) Plugin.Log.LogInfo($"Crucifix item ready ({when}).");
        }
        catch (System.Exception e)
        {
            Plugin.Log.LogError($"Could not build the crucifix ({when}): {e}");
        }
    }

    private static void Build()
    {
        // Find the smallest health pack in the game's items, using the game's own item list and loader.
        Item baseItem = null;
        GameObject basePrefab = null;
        int bestHeal = int.MaxValue;
        int scanned = 0, resolved = 0;
        var healthNames = new System.Collections.Generic.List<string>();
        foreach (Item it in GameItems())
        {
            if (!it || it.prefab == null || !it.prefab.IsValid()) continue;
            scanned++;
            GameObject go = ResolvePrefab(it);
            if (!go) continue;
            resolved++;
            var hp = go.GetComponent<ItemHealthPack>();
            if (!hp) continue;
            healthNames.Add(it.name);
            if (hp.healAmount < bestHeal && go.GetComponent<ItemToggle>())
            {
                bestHeal = hp.healAmount;
                baseItem = it;
                basePrefab = go;
            }
        }
        if (!baseItem)
        {
            Plugin.Log.LogWarning($"No health pack found to build the crucifix from yet (items seen: {scanned}, prefabs loaded: {resolved}, health packs: {string.Join(", ", healthNames)}); will try again later.");
            return;
        }
        Plugin.Log.LogInfo($"Building the crucifix from \"{baseItem.name}\".");

        // The new shop item.
        Item item = Object.Instantiate(baseItem);
        item.name = ItemAssetName;
        item.itemName = "Crucifix";
        item.itemNameLocalized = null;
        item.description = "Hold it up to a monster. Small and medium monsters are banished (they still drop their orb). Big ones are stunned. One use.";
        item.itemType = SemiFunc.itemType.tool;
        item.disabled = false;
        item.maxAmount = 1;
        item.maxAmountInShop = 1;
        item.maxPurchase = false;
        item.minPlayerCount = 1;
        var value = ScriptableObject.CreateInstance<Value>();
        value.name = "Value - Crucifix";
        value.valueMin = value.valueMax = Plugin.PriceK.Value * 1000f / 4f; // the shop multiplies by 4
        item.value = value;
        Object.DontDestroyOnLoad(item);
        Object.DontDestroyOnLoad(value);

        // The new prefab, under an inactive holder so nothing runs on the template.
        GameObject prefab = Object.Instantiate(basePrefab, PrefabHolder.Root);
        prefab.name = ItemAssetName;
        prefab.transform.localPosition = Vector3.zero;
        prefab.transform.localRotation = Quaternion.identity;

        // Borrow a game particle material and lit material in case our shaders aren't in the build.
        var psr = prefab.GetComponentInChildren<ParticleSystemRenderer>(true);
        var mr = prefab.GetComponentInChildren<MeshRenderer>(true);
        Art.SetFallbacks(mr ? mr.sharedMaterial : null, psr ? psr.sharedMaterial : null);

        // Remove the health pack's own behaviour, lights and particles.
        Object.DestroyImmediate(prefab.GetComponent<ItemHealthPack>());
        foreach (var pl in prefab.GetComponentsInChildren<PropLight>(true)) Object.DestroyImmediate(pl);
        foreach (var l in prefab.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l);
        foreach (var ps in prefab.GetComponentsInChildren<ParticleSystem>(true))
        {
            if (!ps) continue;
            if (ps.gameObject != prefab && !ps.GetComponent<Collider>()) Object.DestroyImmediate(ps.gameObject);
        }

        // Remember where the old colliders were, then replace them with ones that fit the cross.
        Collider first = prefab.GetComponentsInChildren<Collider>(true).FirstOrDefault(c => !c.isTrigger);
        int colliderLayer = first ? first.gameObject.layer : prefab.layer;
        PhysicsMaterial physMat = first ? first.sharedMaterial : null;
        bool hadMarker = prefab.GetComponentInChildren<PhysGrabObjectCollider>(true);
        Vector3 center = Vector3.zero;
        if (first is BoxCollider box) center = prefab.transform.InverseTransformPoint(box.transform.TransformPoint(box.center));
        else if (first) center = prefab.transform.InverseTransformPoint(first.bounds.center);
        foreach (var c in prefab.GetComponentsInChildren<Collider>(true))
        {
            if (c.isTrigger) continue;
            var marker = c.GetComponent<PhysGrabObjectCollider>();
            if (marker) Object.DestroyImmediate(marker);
            Object.DestroyImmediate(c);
        }

        // Hide the old model.
        foreach (var r in prefab.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mf = r.GetComponent<MeshFilter>();
            Object.DestroyImmediate(r);
            if (mf) Object.DestroyImmediate(mf);
        }
        foreach (var r in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true)) Object.DestroyImmediate(r);

        var colGo = new GameObject("Crucifix Colliders") { layer = colliderLayer };
        colGo.transform.SetParent(prefab.transform, false);
        colGo.transform.localPosition = center;
        if (hadMarker) colGo.AddComponent<PhysGrabObjectCollider>();
        var vertical = colGo.AddComponent<BoxCollider>();
        vertical.size = new Vector3(0.075f, 0.36f, 0.07f);
        vertical.sharedMaterial = physMat;
        var cross = colGo.AddComponent<BoxCollider>();
        cross.center = new Vector3(0f, 0.06f, 0f);
        cross.size = new Vector3(0.24f, 0.075f, 0.07f);
        cross.sharedMaterial = physMat;

        // Our model.
        Transform model = MeshKit.Pivot(prefab.transform, "Crucifix Model", center);
        BuildModel(model);

        // Not breakable until used (the health pack set this in its own script).
        var nvo = prefab.GetComponent<NotValuableObject>();
        if (nvo) nvo.hasHealth = false;

        var attrs = prefab.GetComponent<ItemAttributes>();
        attrs.item = item;
        prefab.AddComponent<CrucifixItem>();

        REPOLib.Modules.Items.RegisterItem(attrs);
        Item = item;
        Prefab = prefab;
    }

    /// The game's items: its loaded list if there is one, otherwise straight from its Resources folder.
    private static System.Collections.Generic.IEnumerable<Item> GameItems()
    {
        var stats = StatsManager.instance;
        if (stats && stats.itemDictionary != null && stats.itemDictionary.Count > 0) return stats.itemDictionary.Values.ToList();
        string folder = stats && !string.IsNullOrEmpty(stats.folderPath) ? stats.folderPath : "ScriptableObjects";
        Item[] items = Resources.LoadAll<Item>(folder);
        return items.Length > 0 ? items : Resources.LoadAll<Item>("");
    }

    /// The game's own prefab loader (handles asset bundles), with a plain Resources load as a fallback.
    private static GameObject ResolvePrefab(Item it)
    {
        try
        {
            if (RunManager.instance)
            {
                GameObject p = it.prefab.Prefab;
                if (p) return p;
            }
        }
        catch (System.Exception) { }
        try
        {
            return Resources.Load<GameObject>(it.prefab.ResourcePath);
        }
        catch (System.Exception)
        {
            return null;
        }
    }

    internal static readonly Color Gold = new Color(1f, 0.76f, 0.32f);

    /// The crucifix itself: dark wood, gold caps and inlay, a glowing amber stone. About 34 cm tall.
    private static void BuildModel(Transform root)
    {
        Material wood = Art.Lit(new Color(0.22f, 0.12f, 0.07f), 0f, 0.35f);
        Material gold = Art.Lit(Gold, 1f, 0.72f, Gold * 0.12f);
        Material gem = Art.Lit(new Color(1f, 0.85f, 0.55f), 0f, 0.9f, new Color(1f, 0.6f, 0.2f) * 1.2f);
        Mesh cube = MeshKit.Cube;

        MeshKit.Part(root, "Upright", cube, wood, Vector3.zero, new Vector3(0.05f, 0.34f, 0.035f));
        MeshKit.Part(root, "Crossbar", cube, wood, new Vector3(0f, 0.06f, 0f), new Vector3(0.22f, 0.05f, 0.035f));

        MeshKit.Part(root, "Cap Top", cube, gold, new Vector3(0f, 0.165f, 0f), new Vector3(0.064f, 0.03f, 0.046f));
        MeshKit.Part(root, "Cap Bottom", cube, gold, new Vector3(0f, -0.163f, 0f), new Vector3(0.07f, 0.034f, 0.05f));
        MeshKit.Part(root, "Cap Left", cube, gold, new Vector3(-0.108f, 0.06f, 0f), new Vector3(0.03f, 0.064f, 0.046f));
        MeshKit.Part(root, "Cap Right", cube, gold, new Vector3(0.108f, 0.06f, 0f), new Vector3(0.03f, 0.064f, 0.046f));

        foreach (float z in new[] { 0.0185f, -0.0185f })
        {
            MeshKit.Part(root, "Inlay V", cube, gold, new Vector3(0f, 0f, z), new Vector3(0.012f, 0.29f, 0.004f), default, false);
            MeshKit.Part(root, "Inlay H", cube, gold, new Vector3(0f, 0.06f, z), new Vector3(0.18f, 0.012f, 0.004f), default, false);
        }

        MeshKit.Part(root, "Medallion", cube, gold, new Vector3(0f, 0.06f, 0f), new Vector3(0.05f, 0.05f, 0.044f), new Vector3(0f, 0f, 45f));
        MeshKit.Part(root, "Stone", MeshKit.Sphere, gem, new Vector3(0f, 0.06f, 0f), new Vector3(0.03f, 0.03f, 0.056f));

        var lightGo = new GameObject("Stone Light");
        lightGo.transform.SetParent(root, false);
        lightGo.transform.localPosition = new Vector3(0f, 0.06f, 0f);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.72f, 0.35f);
        light.range = 1.2f;
        light.intensity = 0.25f;
        light.shadows = LightShadows.None;
    }
}

[HarmonyPatch]
internal static class CrucifixPatches
{
    /// Retry building the item at the main menu and when a run starts (after the game has loaded its items).
    [HarmonyPatch(typeof(StatsManager), "Start")]
    [HarmonyPostfix]
    private static void StatsStartPostfix() => CrucifixFactory.TryBuild("main menu");

    [HarmonyPatch(typeof(StatsManager), nameof(StatsManager.RunStartStats))]
    [HarmonyPrefix]
    private static void RunStartStatsPrefix() => CrucifixFactory.TryBuild("run start");

    [HarmonyPatch(typeof(StatsManager), nameof(StatsManager.RunStartStats))]
    [HarmonyPostfix]
    [HarmonyPriority(Priority.First)]
    private static void RunStartStatsPostfix() => CrucifixFactory.TryBuild("run start, items loaded");

    /// The crucifix is only sold by the keeper, so keep it off the normal shop shelves.
    [HarmonyPatch(typeof(ShopManager), nameof(ShopManager.GetAllItemsFromStatsManager))]
    [HarmonyPostfix]
    private static void KeepOffShelves(ShopManager __instance)
    {
        Item item = CrucifixFactory.Item;
        if (!item) return;
        __instance.potentialItems.RemoveAll(i => i == item);
        __instance.potentialItemConsumables.RemoveAll(i => i == item);
        __instance.potentialItemUpgrades.RemoveAll(i => i == item);
        __instance.potentialItemHealthPacks.RemoveAll(i => i == item);
        foreach (var list in __instance.potentialSecretItems.Values) list.RemoveAll(i => i == item);
    }
}
