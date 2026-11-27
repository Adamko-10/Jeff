using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Jeff;

[BepInPlugin(Guid, Name, Version)]
[BepInDependency("REPOLib", BepInDependency.DependencyFlags.HardDependency)]
public class Plugin : BaseUnityPlugin
{
    public const string Guid = "Adamko10.Jeff";
    public const string Name = "Jeff";
    public const string Version = "1.1.1";

    internal static ManualLogSource Log;

    internal static ConfigEntry<int> PriceK;
    internal static ConfigEntry<int> MaxOwned;
    internal static ConfigEntry<float> JeffSize;
    internal static ConfigEntry<float> RadioVolume;
    internal static ConfigEntry<float> StunSeconds;
    internal static ConfigEntry<float> CastRange;

    private void Awake()
    {
        Log = Logger;

        PriceK = Config.Bind("Shop", "CrucifixPrice", 10,
            new ConfigDescription("Price of the crucifix in the shop, in thousands ($K).", new AcceptableValueRange<int>(1, 100)));
        MaxOwned = Config.Bind("Shop", "MaxOwned", 2,
            new ConfigDescription("Jeff only puts a crucifix on his counter while the team owns fewer than this many.", new AcceptableValueRange<int>(1, 10)));
        JeffSize = Config.Bind("Jeff", "Size", 1f,
            new ConfigDescription("How big Jeff is (1 = his head is 0.8 m wide). Only for his jeff.glb model.", new AcceptableValueRange<float>(0.6f, 1.6f)));
        RadioVolume = Config.Bind("Jeff", "RadioVolume", 0.5f,
            new ConfigDescription("Volume of the music from Jeff's radio (0 = off). Only plays with a radio.wav in the mod's sounds folder.", new AcceptableValueRange<float>(0f, 1f)));
        StunSeconds = Config.Bind("Crucifix", "StunSeconds", 12f,
            new ConfigDescription("How long level 3 monsters stay stunned.", new AcceptableValueRange<float>(2f, 60f)));
        CastRange = Config.Bind("Crucifix", "Range", 14f,
            new ConfigDescription("How far away (in metres) a monster can be held off.", new AcceptableValueRange<float>(4f, 40f)));

        new Harmony(Guid).PatchAll(typeof(Plugin).Assembly);

        Sfx.Build();
        JeffFactory.Build();
        CrucifixFactory.TryBuild("plugin start");
        JeffCommands.Register();

        var runner = new GameObject("Jeff Runner");
        DontDestroyOnLoad(runner);
        runner.AddComponent<ShopSpawner>();
#if LK_AUTOTEST
        runner.AddComponent<AutoTest>();
        Log.LogWarning("SELF-TEST BUILD: the game will play itself and quit. Not for players.");
#endif

        Log.LogInfo($"{Name} {Version} loaded.");
    }
}
