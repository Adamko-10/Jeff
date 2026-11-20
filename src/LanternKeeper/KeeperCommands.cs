using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LanternKeeper;

/// Chat commands for testing (work in normal chat, no debug mode needed):
///   /keeper      says whether the keeper is in this level, how far away, and if his counter has a crucifix
///   /keeper tp   puts you in front of his counter, facing him
internal static class KeeperCommands
{
    private static readonly Color Gold = new Color(1f, 0.8f, 0.4f);
    private static readonly Color Red = new Color(1f, 0.45f, 0.35f);

    internal static void Register()
    {
        REPOLib.Modules.Commands.RegisterCommand(new DebugCommandHandler.ChatCommand(
            "keeper",
            "Lantern Keeper: '/keeper' says if he spawned, '/keeper tp' takes you to his counter",
            Execute,
            (isDebugConsole, partial, args) => args.Length > 1
                ? new List<string>()
                : new List<string> { "tp" }.Where(s => args.Length == 0 || s.StartsWith(args[0])).ToList(),
            () => !SemiFunc.IsMainMenu() && !SemiFunc.IsSplashScreen(),
            false));
    }

    private static void Execute(bool isDebugConsole, string[] args)
    {
        string sub = args.Length > 0 ? args[0].ToLowerInvariant() : "";
        if (sub == "tp" || sub == "teleport") Teleport();
        else Status();
    }

    internal static void Status()
    {
        LanternKeeperNpc keeper = LanternKeeperNpc.Current;
        if (keeper)
        {
            float dist = PlayerAvatar.instance ? Vector3.Distance(PlayerAvatar.instance.transform.position, keeper.transform.position) : -1f;
            bool crucifix = keeper.HasCrucifixOnCounter();
            Say($"The Lantern Keeper is here, {dist:0} m away. Crucifix on the counter: {(crucifix ? "yes" : "no")}. Type /keeper tp to go to him.", Gold, true);
            Plugin.Log.LogInfo($"/keeper: spawned at {keeper.transform.position}, {dist:0.0} m away, crucifix on counter: {crucifix}.");
            return;
        }
        string why = SemiFunc.RunIsShop()
            ? (string.IsNullOrEmpty(ShopSpawner.LastResult) ? "He hasn't spawned yet (the shop may still be loading)." : ShopSpawner.LastResult)
            : "He only opens shop in the shop between levels.";
        Say("The Lantern Keeper isn't in this level. " + why, Red, false);
        Plugin.Log.LogInfo("/keeper: not spawned. " + why);
    }

    private static void Teleport()
    {
        LanternKeeperNpc keeper = LanternKeeperNpc.Current;
        PlayerAvatar me = PlayerAvatar.instance;
        if (!keeper || !me || !PlayerController.instance)
        {
            Status();
            return;
        }
        // The customer's spot in front of the counter, facing him.
        Transform k = keeper.transform;
        Vector3 pos = k.position + k.forward * 1.9f + Vector3.up * 0.15f;
        if (Physics.Raycast(pos + Vector3.up * 1f, Vector3.down, out RaycastHit floor, 2.5f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore))
            pos = floor.point + Vector3.up * 0.1f;
        Quaternion face = Quaternion.LookRotation(-k.forward);
        MovePlayer(pos, face);
        Say("Teleported to the Lantern Keeper's counter.", Gold, true);
        Plugin.Log.LogInfo($"/keeper tp: moved to {pos}.");
    }

    /// Moves the local player (standing or tumbling) and turns their view.
    internal static void MovePlayer(Vector3 pos, Quaternion face)
    {
        PlayerAvatar me = PlayerAvatar.instance;
        PlayerController pc = PlayerController.instance;
        if (!me || !pc) return;
        if (me.isTumbling && me.tumble && me.tumble.physGrabObject) me.tumble.physGrabObject.Teleport(pos, face);
        else
        {
            pc.transform.position = pos;
            pc.transform.rotation = face;
            if (pc.rb)
            {
                pc.rb.position = pos;
                pc.rb.linearVelocity = Vector3.zero;
            }
        }
        if (CameraAim.Instance) CameraAim.Instance.SetPlayerAim(face, true);
    }

    private static void Say(string text, Color color, bool ok)
    {
        if (MissionUI.instance) SemiFunc.UIFocusText(text, color, Color.white, 4f);
        if (DebugCommandHandler.instance)
        {
            if (ok) DebugCommandHandler.instance.CommandSuccessEffect();
            else DebugCommandHandler.instance.CommandFailedEffect();
        }
    }
}
