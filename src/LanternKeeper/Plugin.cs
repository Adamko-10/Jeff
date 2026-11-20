using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace LanternKeeper;

[BepInPlugin(Guid, Name, Version)]
[BepInDependency("REPOLib", BepInDependency.DependencyFlags.HardDependency)]
public class Plugin : BaseUnityPlugin
{
    public const string Guid = "Adamko10.LanternKeeper";
    public const string Name = "Lantern Keeper";
    public const string Version = "1.0.0";

    internal static ManualLogSource Log;

    internal static ConfigEntry<int> PriceK;
    internal static ConfigEntry<int> MaxOwned;
    internal static ConfigEntry<float> StunSeconds;
    internal static ConfigEntry<float> CastRange;

    private void Awake()
    {
        Log = Logger;

        PriceK = Config.Bind("Shop", "CrucifixPrice", 10,
            new ConfigDescription("Price of the crucifix in the shop, in thousands ($K).", new AcceptableValueRange<int>(1, 100)));
        MaxOwned = Config.Bind("Shop", "MaxOwned", 2,
            new ConfigDescription("The keeper only puts a crucifix on his counter while the team owns fewer than this many.", new AcceptableValueRange<int>(1, 10)));
        StunSeconds = Config.Bind("Crucifix", "StunSeconds", 12f,
            new ConfigDescription("How long level 3 monsters stay stunned.", new AcceptableValueRange<float>(2f, 60f)));
        CastRange = Config.Bind("Crucifix", "Range", 14f,
            new ConfigDescription("How far away (in metres) a monster can be held off.", new AcceptableValueRange<float>(4f, 40f)));

        new Harmony(Guid).PatchAll(typeof(Plugin).Assembly);

        Sfx.Build();
        KeeperFactory.Build();
        CrucifixFactory.TryBuild("plugin start");
        KeeperCommands.Register();

        var runner = new GameObject("Lantern Keeper Runner");
        DontDestroyOnLoad(runner);
        runner.AddComponent<ShopSpawner>();
#if LK_AUTOTEST
        runner.AddComponent<AutoTest>();
        Log.LogWarning("SELF-TEST BUILD: the game will play itself and quit. Not for players.");
#endif

        Log.LogInfo($"{Name} {Version} loaded.");
    }
}
