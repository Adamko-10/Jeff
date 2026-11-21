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
    public const string Guid = "Adamko10.Billy";
    public const string Name = "Billy";
    public const string Version = "1.1.0";

    internal static ManualLogSource Log;

    internal static ConfigEntry<int> PriceK;
    internal static ConfigEntry<int> MaxOwned;
    internal static ConfigEntry<float> BillySize;
    internal static ConfigEntry<float> RadioVolume;
    internal static ConfigEntry<float> StunSeconds;
    internal static ConfigEntry<float> CastRange;

    private void Awake()
    {
        Log = Logger;

        PriceK = Config.Bind("Shop", "CrucifixPrice", 10,
            new ConfigDescription("Price of the crucifix in the shop, in thousands ($K).", new AcceptableValueRange<int>(1, 100)));
        MaxOwned = Config.Bind("Shop", "MaxOwned", 2,
            new ConfigDescription("Billy only puts a crucifix on his counter while the team owns fewer than this many.", new AcceptableValueRange<int>(1, 10)));
        BillySize = Config.Bind("Billy", "Size", 1f,
            new ConfigDescription("How big Billy is (1 = his head is 0.8 m wide). Only for his billy.glb model.", new AcceptableValueRange<float>(0.6f, 1.6f)));
        RadioVolume = Config.Bind("Billy", "RadioVolume", 0.5f,
            new ConfigDescription("Volume of the music from Billy's radio (0 = off). Only plays with a radio.wav in the mod's sounds folder.", new AcceptableValueRange<float>(0f, 1f)));
        StunSeconds = Config.Bind("Crucifix", "StunSeconds", 12f,
            new ConfigDescription("How long level 3 monsters stay stunned.", new AcceptableValueRange<float>(2f, 60f)));
        CastRange = Config.Bind("Crucifix", "Range", 14f,
            new ConfigDescription("How far away (in metres) a monster can be held off.", new AcceptableValueRange<float>(4f, 40f)));

        new Harmony(Guid).PatchAll(typeof(Plugin).Assembly);

        Sfx.Build();
        BillyFactory.Build();
        CrucifixFactory.TryBuild("plugin start");
        BillyCommands.Register();

        var runner = new GameObject("Billy Runner");
        DontDestroyOnLoad(runner);
        runner.AddComponent<ShopSpawner>();
#if LK_AUTOTEST
        runner.AddComponent<AutoTest>();
        Log.LogWarning("SELF-TEST BUILD: the game will play itself and quit. Not for players.");
#endif

        Log.LogInfo($"{Name} {Version} loaded.");
    }
}
