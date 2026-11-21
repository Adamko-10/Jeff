#if LK_AUTOTEST
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace LanternKeeper;

/// TEST BUILDS ONLY (built with -p:AutoTest=true). Plays through the mod on its own in singleplayer:
/// starts a run, jumps to the shop, checks the keeper and his crucifix, buys it, goes into a level and uses it
/// on a level 1 and a level 3 monster, saving screenshots and a report, then quits the game.
public class AutoTest : MonoBehaviour
{
    private string _dir;
    private readonly List<string> _lines = new();
    private int _pass, _fail;

    private void Log(string s)
    {
        string line = $"[{Time.realtimeSinceStartup:0.0}s] {s}";
        _lines.Add(line);
        Plugin.Log.LogInfo("AUTOTEST " + s);
        File.WriteAllLines(Path.Combine(_dir, "report.txt"), _lines);
    }

    private void Check(bool ok, string what)
    {
        if (ok) _pass++; else _fail++;
        Log((ok ? "PASS " : "FAIL ") + what);
    }

    private void Shot(string name)
    {
        string path = Path.Combine(_dir, name + ".png");
        ScreenCapture.CaptureScreenshot(path);
        Log("screenshot " + name);
    }

    private IEnumerator ShotAndWait(string name)
    {
        Shot(name);
        yield return new WaitForSecondsRealtime(0.5f);
    }

    private static IEnumerator WaitFor(System.Func<bool> cond, float timeout)
    {
        float t = 0f;
        while (t < timeout)
        {
            bool ok = false;
            try { ok = cond(); } catch { }
            if (ok) yield break;
            t += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private static bool LevelReady() =>
        LevelGenerator.Instance && LevelGenerator.Instance.Generated && GameDirector.instance
        && GameDirector.instance.currentState == GameDirector.gameState.Main && PlayerAvatar.instance;

    private IEnumerator Start()
    {
        _dir = Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "autotest");
        Directory.CreateDirectory(_dir);
        foreach (string f in Directory.GetFiles(_dir)) File.Delete(f);
        Log("Billy self-test started.");

        yield return WaitFor(() => RunManager.instance && SemiFunc.IsMainMenu() && GameDirector.instance && GameDirector.instance.currentState == GameDirector.gameState.Main, 180f);
        yield return new WaitForSecondsRealtime(4f);
        Check(CrucifixFactory.Built, "crucifix item built by the main menu");
        Log("Starting a singleplayer run.");
        GameManager.instance.SetGameMode(0);
        SemiFunc.MenuActionSingleplayerGame();

        yield return WaitFor(() => LevelReady() && !SemiFunc.IsMainMenu(), 180f);
        yield return new WaitForSecondsRealtime(3f);
        Log("In the first level: " + RunManager.instance.levelCurrent.name + ". Going to the shop.");
        GodMode();
        RunManager.instance.ChangeLevel(true, false, RunManager.ChangeLevelType.Shop);

        yield return WaitFor(() => SemiFunc.RunIsShop() && LevelReady(), 180f);
        yield return new WaitForSecondsRealtime(5f);
        GodMode();
        yield return ShopPhase();

        Log("Leaving the shop for a level.");
        RunManager.instance.ChangeLevel(true, false, RunManager.ChangeLevelType.RunLevel);
        yield return WaitFor(() => LevelReady() && SemiFunc.RunIsLevel(), 180f);
        yield return new WaitForSecondsRealtime(6f);
        GodMode();
        yield return LevelPhase();

        Log($"DONE: {_pass} passed, {_fail} failed.");
        yield return new WaitForSecondsRealtime(2f);
        Application.Quit();
    }

    private static void GodMode()
    {
        if (PlayerAvatar.instance && PlayerAvatar.instance.playerHealth) PlayerAvatar.instance.playerHealth.godMode = true;
    }

    // ---------- shop ----------

    private IEnumerator ShopPhase()
    {
        BillyNpc keeper = BillyNpc.Current;
        Check(keeper, "keeper spawned in the shop" + (keeper ? $" at {keeper.transform.position}" : $" ({ShopSpawner.LastResult})"));
        if (!keeper) yield break;

        CrucifixItem onCounter = FindObjectsByType<CrucifixItem>(FindObjectsSortMode.None)
            .OrderBy(c => Vector3.Distance(c.transform.position, keeper.CounterDisplaySpot)).FirstOrDefault();
        Check(keeper.HasCrucifixOnCounter(), "crucifix on the counter" + (onCounter ? $" ({Vector3.Distance(onCounter.transform.position, keeper.CounterDisplaySpot):0.00} m from the spot)" : " (none in the level)"));
        if (onCounter)
        {
            var attrs = onCounter.GetComponent<ItemAttributes>();
            Check(attrs && attrs.value == Plugin.PriceK.Value, $"price shows ${(attrs ? attrs.value : -1)}K (expected ${Plugin.PriceK.Value}K)");
            Check(attrs && attrs.shopItem, "crucifix is a shop item (can be bought)");
        }

        // Look at him from the customer spot, then from further back.
        Transform k = keeper.transform;
        BillyCommands.MovePlayer(k.position + k.forward * 1.9f, Quaternion.LookRotation(-k.forward));
        yield return new WaitForSecondsRealtime(0.6f);
        Aim(onCounter ? onCounter.transform.position : keeper.CounterDisplaySpot);
        yield return new WaitForSecondsRealtime(1.5f);
        Shot("01_shop_counter");
        BillyCommands.MovePlayer(k.position + k.forward * 3.8f, Quaternion.LookRotation(-k.forward));
        yield return new WaitForSecondsRealtime(0.6f);
        Aim(k.position + Vector3.up * 1.4f);
        yield return new WaitForSecondsRealtime(2.5f);
        Shot("02_shop_billy_front");
        Check(keeper.HasModel || BillyModel.FindFile() == null, "Billy has his billy.glb model" + (BillyModel.FindFile() == null ? " (no billy.glb installed: built-in look)" : ""));
        // From the front at an angle (whichever side has room; checked from in front of his booth, not inside it).
        int walls = LayerMask.GetMask("Default");
        foreach (float side in new[] { 1f, -1f })
        {
            Vector3 from = k.position + k.forward * 1.6f + Vector3.up * 1.2f;
            if (Physics.Raycast(from, k.right * side, 2.4f, walls, QueryTriggerInteraction.Ignore)) continue;
            Vector3 at = k.position + k.forward * 1.6f + k.right * (side * 2f);
            BillyCommands.MovePlayer(at, Quaternion.LookRotation(Flat(k.position - at)));
            yield return new WaitForSecondsRealtime(0.6f);
            Aim(k.position + Vector3.up * 1.0f);
            yield return new WaitForSecondsRealtime(1.5f);
            Shot("02b_shop_billy_side");
            break;
        }
        BillyCommands.Status();
        yield return new WaitForSecondsRealtime(0.8f);
        yield return ShotAndWait("03_billy_command");

        // The checkout: the same purchase call the game makes for any bought item.
        StatsManager.instance.ItemPurchase(CrucifixFactory.Item.name);
        Check(StatsManager.instance.itemsPurchased.GetValueOrDefault(CrucifixFactory.Item.name, 0) >= 1, "crucifix purchased");
    }

    // ---------- level ----------

    private IEnumerator LevelPhase()
    {
        CrucifixItem fromTruck = FindObjectsByType<CrucifixItem>(FindObjectsSortMode.None).FirstOrDefault();
        Check(fromTruck, "bought crucifix arrived in the truck");

        // Make sure no monster is close, then test the fizzle.
        if (!FindArena(out Vector3 standAt, out Vector3 enemyAt))
        {
            Check(false, "found an open spot in the level to test in");
            yield break;
        }
        Log($"Testing at {standAt}, monsters at {enemyAt}.");
        foreach (EnemyParent e in EnemyDirector.instance.enemiesSpawned.ToList())
            if (e && e.Spawned && Vector3.Distance(CrucifixItem.Center(e), standAt) < 25f) e.Despawn();
        NoAggro();

        CrucifixItem cross = fromTruck ? fromTruck : SpawnCrucifixNear(standAt);
        yield return new WaitForSecondsRealtime(1f);
        BillyCommands.MovePlayer(standAt, Quaternion.LookRotation(Flat(enemyAt - standAt)));
        yield return Hold(cross);
        Aim(standAt + Vector3.up * 5f + Flat(enemyAt - standAt) * 2f);
        yield return new WaitForSecondsRealtime(0.5f);
        Check(cross.TestUse() == "fizzle", "using it with no monster in sight fizzles and keeps the crucifix");
        yield return new WaitForSecondsRealtime(1.2f);
        Check(cross, "crucifix still there after the fizzle");

        // Level 1: banish, the orb drops.
        yield return MonsterTest(cross, EnemyParent.Difficulty.Difficulty1, standAt, enemyAt);

        // Level 3: stun.
        CrucifixItem second = SpawnCrucifixNear(standAt);
        yield return new WaitForSecondsRealtime(1f);
        BillyCommands.MovePlayer(standAt, Quaternion.LookRotation(Flat(enemyAt - standAt)));
        yield return MonsterTest(second, EnemyParent.Difficulty.Difficulty3, standAt, enemyAt);
    }

    private IEnumerator MonsterTest(CrucifixItem cross, EnemyParent.Difficulty level, Vector3 standAt, Vector3 enemyAt)
    {
        string tag = level == EnemyParent.Difficulty.Difficulty1 ? "L1" : "L3";
        EnemyParent enemy = SpawnEnemy(level, enemyAt);
        Check(enemy, $"{tag}: spawned a level {(int)level + 1} monster" + (enemy ? $" ({enemy.enemyName})" : ""));
        if (!enemy || !cross) yield break;
        // A new monster starts hidden until its spawn timer runs out; hurry it along and wait until it's really there.
        yield return new WaitForSecondsRealtime(0.7f);
        enemy.DespawnedTimerSet(0.1f);
        yield return WaitFor(() => enemy && enemy.Spawned && enemy.EnableObject && enemy.EnableObject.activeInHierarchy, 15f);
        Check(enemy && enemy.Spawned, $"{tag}: monster appeared in the level");
        yield return new WaitForSecondsRealtime(2.5f);
        // The game puts a new monster at one of its own spawn points, so go to where it really is.
        if (enemy) enemy.Enemy.Freeze(3f);
        standAt = SpotFacing(CrucifixItem.Center(enemy), standAt);
        BillyCommands.MovePlayer(standAt, Quaternion.LookRotation(Flat(CrucifixItem.Center(enemy) - standAt)));
        yield return new WaitForSecondsRealtime(0.8f);
        yield return Hold(cross);
        Aim(CrucifixItem.Center(enemy));
        yield return new WaitForSecondsRealtime(0.4f);
        Aim(CrucifixItem.Center(enemy));

        int orbsBefore = FindObjectsByType<EnemyValuable>(FindObjectsSortMode.None).Length;
        Camera cam = Camera.main;
        Log($"{tag}: {enemy.enemyName} centre {CrucifixItem.Center(enemy)}, player camera {(cam ? cam.transform.position.ToString() : "none")}, distance {(cam ? Vector3.Distance(cam.transform.position, CrucifixItem.Center(enemy)) : -1f):0.0} m");
        yield return ShotAndWait($"{(level == EnemyParent.Difficulty.Difficulty1 ? "1" : "2")}0_{tag}_before");
        Aim(CrucifixItem.Center(enemy));
        string how = cross.TestUse();
        Check(how == "cast", $"{tag}: crucifix used on it ({how}, held by player: {cross.HeldForTest})");
        float t0 = Time.time;
        float[] shots = level == EnemyParent.Difficulty.Difficulty1
            ? new[] { 0.5f, 1.2f, 2.2f, 3.5f, 5.5f, 7.0f, 7.6f, 8.05f, 9.5f }
            : new[] { 0.6f, 2.5f, 3f, 5.5f, 6.8f, 7.6f, 8f, 8.3f, 19.8f };
        int i = 1;
        foreach (float at in shots)
        {
            while (Time.time - t0 < at)
            {
                if (enemy && enemy.Enemy) Aim(CrucifixItem.Center(enemy));
                yield return null;
            }
            Shot($"{(level == EnemyParent.Difficulty.Difficulty1 ? "1" : "2")}{i++}_{tag}_{at:0.0}s");
            if (level == EnemyParent.Difficulty.Difficulty3 && Mathf.Approximately(at, 3f))
                Check(enemy && enemy.Enemy && enemy.Enemy.IsStunned(), $"{tag}: monster is stunned 3 s in");
            if (level == EnemyParent.Difficulty.Difficulty3 && Mathf.Approximately(at, 8f))
                Check(enemy && enemy.Enemy && enemy.Enemy.IsStunned(), $"{tag}: monster still stunned 8 s in");
        }
        Check(!cross, $"{tag}: crucifix used up (crumbled)");

        if (level == EnemyParent.Difficulty.Difficulty1)
        {
            yield return new WaitForSecondsRealtime(3f);
            bool gone = !enemy || !enemy.Spawned || (enemy.Enemy.HasHealth && (enemy.Enemy.Health.dead || enemy.Enemy.Health.healthCurrent <= 0));
            Check(gone, $"{tag}: monster banished");
            int orbsAfter = FindObjectsByType<EnemyValuable>(FindObjectsSortMode.None).Length;
            Check(orbsAfter > orbsBefore, $"{tag}: orb dropped ({orbsBefore} -> {orbsAfter})");
            Shot("19_L1_orb");
        }
        else
        {
            float until = Plugin.StunSeconds.Value + CrucifixItem.StunBindTime + 3f;
            while (Time.time - t0 < until) yield return null;
            Check(enemy && enemy.Enemy && !enemy.Enemy.IsStunned(), $"{tag}: stun wore off after about {Plugin.StunSeconds.Value:0} s");
            if (enemy) enemy.Despawn();
        }
    }

    // ---------- helpers ----------

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude < 0.001f ? Vector3.forward : v.normalized;
    }

    private static void Aim(Vector3 target)
    {
        Camera cam = Camera.main;
        if (!cam || !CameraAim.Instance) return;
        Vector3 d = target - cam.transform.position;
        if (d.sqrMagnitude > 0.01f) CameraAim.Instance.SetPlayerAim(Quaternion.LookRotation(d), true);
    }

    private static IEnumerator Hold(CrucifixItem cross)
    {
        if (!cross) yield break;
        var grab = cross.GetComponent<PhysGrabObject>();
        Transform me = PlayerAvatar.instance.transform;
        grab.Teleport(me.position + Vector3.up * 1.2f + me.forward * 0.6f, me.rotation);
        float t = 0f;
        while (t < 2f && !grab.heldByLocalPlayer)
        {
            PlayerAvatar.instance.physGrabber.OverrideGrab(grab, 0.5f);
            t += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private static void NoAggro()
    {
        string id = PlayerController.instance ? PlayerController.instance.playerSteamID : null;
        if (!string.IsNullOrEmpty(id) && PunManager.instance) PunManager.instance.TesterNoAggroCommandRPC(id, true);
    }

    private static CrucifixItem SpawnCrucifixNear(Vector3 pos)
    {
        GameObject go = REPOLib.Modules.Items.SpawnItem(CrucifixFactory.Item, pos + Vector3.up * 1.2f, Quaternion.identity);
        return go ? go.GetComponent<CrucifixItem>() : null;
    }

    private static EnemyParent SpawnEnemy(EnemyParent.Difficulty level, Vector3 at)
    {
        List<EnemySetup> list = level switch
        {
            EnemyParent.Difficulty.Difficulty1 => EnemyDirector.instance.enemiesDifficulty1,
            EnemyParent.Difficulty.Difficulty2 => EnemyDirector.instance.enemiesDifficulty2,
            _ => EnemyDirector.instance.enemiesDifficulty3
        };
        string[] prefer = level == EnemyParent.Difficulty.Difficulty1 ? new[] { "duck", "gnome", "bang" } : new[] { "robe", "trudge", "huntsman" };
        IEnumerable<EnemySetup> singles = list.Where(s => s && s.spawnObjects != null && s.spawnObjects.Count == 1);
        EnemySetup setup = prefer.Select(p => singles.FirstOrDefault(s => s.name.ToLower().Contains(p))).FirstOrDefault(s => s) ?? singles.FirstOrDefault();
        if (!setup) return null;
        GameObject go = Object.Instantiate(setup.spawnObjects[0].Prefab, at, Quaternion.identity);
        var ep = go.GetComponent<EnemyParent>();
        if (ep)
        {
            ep.SetupDone = true;
            go.GetComponentInChildren<Enemy>()?.EnemyTeleported(at);
            ep.firstSpawnPointUsed = true;
        }
        return ep;
    }

    /// A floor spot 5-10 m from the monster with a clear view of it (a level point if possible).
    private static Vector3 SpotFacing(Vector3 enemy, Vector3 fallback)
    {
        int walls = LayerMask.GetMask("Default", "StaticGrabObject", "PhysGrabObjectHinge");
        IEnumerable<Vector3> candidates = LevelGenerator.Instance.LevelPathPoints.Where(p => p).Select(p => p.transform.position)
            .Concat(Enumerable.Range(0, 16).Select(i => enemy + Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward * 7f));
        foreach (Vector3 c in candidates.OrderBy(c => Mathf.Abs(Vector3.Distance(c, enemy) - 7f)))
        {
            float d = Vector3.Distance(c, enemy);
            if (d < 4f || d > 11f) continue;
            if (!Physics.Raycast(c + Vector3.up * 1.5f, Vector3.down, out RaycastHit floor, 3f, walls, QueryTriggerInteraction.Ignore)) continue;
            Vector3 eye = floor.point + Vector3.up * 1.5f;
            // In sight: nothing in the way until the last metre or so (that's the monster's own body).
            Vector3 toward = enemy - eye;
            if (Physics.Raycast(eye, toward.normalized, toward.magnitude - 1.2f, walls, QueryTriggerInteraction.Ignore)) continue;
            if (Physics.CheckCapsule(floor.point + Vector3.up * 0.5f, floor.point + Vector3.up * 1.5f, 0.3f, walls, QueryTriggerInteraction.Ignore)) continue;
            return floor.point;
        }
        return fallback;
    }

    /// Two level points 6-10 m apart with a clear view between them, away from the truck.
    private static bool FindArena(out Vector3 stand, out Vector3 enemy)
    {
        stand = enemy = default;
        int walls = LayerMask.GetMask("Default", "StaticGrabObject", "PhysGrabObjectHinge");
        List<Vector3> pts = LevelGenerator.Instance.LevelPathPoints.Where(p => p && !p.Truck && !p.inStartRoom).Select(p => p.transform.position).ToList();
        foreach (Vector3 a in pts)
        foreach (Vector3 b in pts)
        {
            float d = Vector3.Distance(a, b);
            if (d < 6f || d > 10f || Mathf.Abs(a.y - b.y) > 0.5f) continue;
            if (Physics.Linecast(a + Vector3.up * 1.5f, b + Vector3.up * 1f, walls, QueryTriggerInteraction.Ignore)) continue;
            stand = a;
            enemy = b;
            return true;
        }
        return false;
    }
}
#endif
