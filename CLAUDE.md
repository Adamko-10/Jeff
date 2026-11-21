# Lantern Keeper (R.E.P.O. mod) — project notes

Started 2026-11-18 at Adam's request ("a mod for REPO, for Gale / BepInEx, that adds Jeff from DOORS who sells a
crucifix that banishes level 1-2 enemies and stuns level 3 ones, with a really cool animation and VFX").
Adam's global rules (`~/.claude/CLAUDE.md`) apply; this file holds what's specific to this mod.

**New session? Start here**: 1.0.0 is done (self-tested 22/22, not published). **1.1.0 = the keeper became Billy**
(the mod renamed, his look from a 3D model file), on branch `billy-model`; see Status. Read Status and Open below,
then ask Adam what's next. Work only on this PC (REPO and Gale live here).

## Decisions (Adam, 2026-11-18)
- **No Jeff**: Jeff is DOORS' character (LSPLASH). We use our **own** shopkeeper instead; Adam picked the
  **lantern-head keeper** (tall, thin, long dark coat, a glowing old lantern for a head). No DOORS names, art, sounds
  or look, anywhere. The crucifix is a generic cross with our own design and our own light effect.
- **Start fresh**: an older "JeffsShop" mod (v0.1.x, source not on this PC, maybe the VM) was in the Gale profile
  "Jeff Shop Test"; its dlls are renamed `.disabled` there. We don't use any of it.
- **Levels 1-2**: banished with an animation, **the orb still drops** (we kill them with the game's own death).
- **Level 3**: stunned (12 s, configurable).
- Project folder: `C:\Users\adam_\Documents\Lantern Keeper`.
- **2026-11-21: the keeper is now "Billy"** (Adam: "change anything that mentions lantern keeper and change it to
  billy, then replace it with this model", the GLB in `Downloads\Billy_New_Model_textured_and_rigged\`). An Opus 4.6
  session started it, ran out of usage; this session finished it (Adam: "continue it's work"). The model is a DOORS
  shopkeeper (its materials are named "Jeff...") taken from Sketchfab, so it's **someone else's art: on this PC only**.
  It lives in `models\billy.glb` (git-ignored), the build copies it next to the dll in Gale, and it's **never** in git
  or the Thunderstore zip (`tools\package.ps1` doesn't take it). Without the file (e.g. a friend in multiplayer, or a
  published copy) Billy has the built-in lantern look from 1.0.0. If Adam wants to publish Billy with a model, it must
  be his own or licensed for mods.
- Names: mod "Billy" (GUID `Adamko10.Billy`, `Billy.dll`, Gale folder `plugins\Billy\`, config `Adamko10.Billy.cfg`),
  chat `/billy`, `/billy tp`. Kept internally: the project/folder/namespace `LanternKeeper` and the network prefab id
  `LanternKeeper/Billy` (renaming them changes nothing for players).

## How it works
- BepInEx 5 plugin (`src/LanternKeeper`, netstandard2.1), needs **REPOLib** (4.4.0 tested). No Unity editor or
  asset bundle: every model, texture, effect and sound is made in code at start-up.
- `CrucifixFactory.cs`: copies the game's smallest health pack prefab (for the grab/inventory/network parts), strips
  its behaviour/model/colliders, adds our cross model + colliders + `CrucifixItem`, registers it with REPOLib.
  A Harmony patch keeps it off the normal shelves (only the keeper sells it).
- `CrucifixItem.cs`: Use = the item toggle. The holder picks the monster nearest the crosshair (cone 40°, range 14 m,
  line of sight); the host checks it, freezes/stuns it during the bind, then banishes (`EnemyHealth.Hurt`, so the orb
  drops; `Despawn` fallback) or stuns (`StateStunned.Set`), removes the item from the team's items and destroys it.
- `CrucifixFx.cs`: the light show on every client (sigil, pillar, rings, beam, motes, light, the monster turning
  gold-white via the game's `_ColorOverlay`, then a banish flash/shockwave or binding tethers for a stun).
- `Keeper.cs` (`BillyNpc`): Billy is a REPOLib network prefab (so everyone sees him in the same spot); his counter and
  body are built per client. It picks where he looks (nearest player within 10 m, else idly around), greets (wave +
  hum) when someone comes within 4.5 m, points at the counter every 14-24 s, and hands that to his body.
- `Bodies.cs`: `KeeperBody` (what a body does: Tick/look, Greet, Offer) and `LanternBody` (the 1.0.0 lantern look,
  the fallback).
- `BillyBody.cs`: loads `billy.glb` once (any `*.glb` next to the dll if that name is missing) into a hidden template,
  copies it per spawn. The file's own pose has the 6 tentacles in a row in front of the face pointing up (a rig
  layout), so it re-poses them: a ring under the head, each leaning out just enough to reach the floor (solved), ends
  curled out like feet. Head 0.8 m wide (config Billy/Size), bottom at 1.05 m; head turns to the look point around
  its middle; eyes (glowing whites, dark pupils, own bones) follow further and blink (squashed); tentacles ripple;
  the front-left one waves on greet, the front-right one reaches over the counter on offer. The radio prop is put on
  the counter (back right); the coin and price tag props are hidden. Bones found by the file's names
  (`Head_`, `EyeLeft_`, `EyeRight_`, `TentacleBase{i}_`, `T{i}_P{k}_`, `RadioBase_`); not Billy's rig = fallback.
- `GlbLoader.cs`: small runtime glTF 2.0 .glb loader (meshes, skins, base colour/normal/emission textures, alpha
  modes). Mirrors X (and flips V) for Unity; decodes only textures in use and compresses them; clears the viewer
  transform Sketchfab exports leave above the skeleton (else he's tilted and off to one side).
- `ShopSpawner.cs` (host): when the shop has loaded, finds a wall spot 4-18 m from the checkout with room for the
  counter and a customer, spawns the keeper and puts a crucifix on the counter (if the team owns < MaxOwned).
- `BillyCommands.cs` (Adam asked 2026-11-18 for a way to check if the keeper spawned and teleport to him): chat
  commands in normal chat (REPOLib, not debug-only): `/billy` = is he here, how far, crucifix on the counter (the
  log also says which look he has); `/billy tp` = puts you at his counter facing him.
- `Sfx.cs`: synthesized sounds (chime, choir swell, banish boom, stun hit, fizzle, crumble, the keeper's hum).
- Icon: `icon.png` from `tools/icon/make_icon.js` (pixel art, Adam's style; 64x64 x4).

## Build and test
- Build: `dotnet build src/LanternKeeper -c Release` (references the game in `D:\SteamLibrary\steamapps\common\REPO`
  and BepInEx/REPOLib from the Gale profile; nothing of theirs is in the repo).
- **Every build installs itself into Gale** (Adam, 2026-11-18: "put it into gale from now on ... so i dont have to
  move a file every time"): the csproj's `InstallToGale` target copies the dll + icon/manifest/README/CHANGELOG (and
  `models\billy.glb` if it's there) to `%APPDATA%\com.kesomannen.gale\repo\profiles\Jeff Shop Test\BepInEx\plugins\Billy\`
  after each build (the 1.0.0 `LanternKeeper.dll` there is renamed `.disabled`).
  If REPO is running it skips the copy with a warning (close the game, build again). Off: `-p:InstallToGale=false`.
  That profile also has REPOLib, MenuLib and RepoAdminMenu (handy: spawn monsters, add cash).
- Game log: `...\Jeff Shop Test\BepInEx\LogOutput.log` (look for `[Billy]` lines; `[Lantern Keeper]` before 1.1.0).
- **Self-test** (Adam, 2026-11-20: "mind testing those for me, i wanna let u take over and just give me a ready
  mod"): `dotnet build src/LanternKeeper -c Release -p:AutoTest=true` compiles `AutoTest.cs` in (`LK_AUTOTEST`);
  launch like Gale does: `steam.exe -applaunch 3241660 --doorstop-enabled true --doorstop-target-assembly
  "<profile>\BepInEx\core\BepInEx.Preloader.dll"`. The game then plays itself in singleplayer: new run -> shop
  (keeper, crucifix on the counter, price, screenshots, buys it) -> a level (truck delivery, fizzle, a level 1 monster
  banished + orb, a level 3 monster stunned, screenshots) -> quits. Report + screenshots land in
  `...\plugins\LanternKeeper\autotest\`. **Always rebuild without `-p:AutoTest=true` afterwards** (the self-test
  build plays the game by itself; never ship it). Afterwards move `autotest\` into the project's `selftest\`
  (git-ignored) so the mod folder stays clean. It didn't leave saves in his REPO save list.
  - Gotchas learned: a monster made by code starts hidden until its spawn timer runs out (`DespawnedTimerSet(0.1f)`
    and wait for `Spawned`), and the game then moves it to one of its own spawn points, so walk the player to it
    afterwards; move/delete the old `report.txt` before watching a new run (it's only rewritten when the test starts);
    each run takes about 2 minutes; check REPO isn't running before building or launching.
- Reading the game's code: decompile into the session's scratchpad (never the repo):
  `ilspycmd -p -o <scratch>\game -r "D:\SteamLibrary\steamapps\common\REPO\REPO_Data\Managed" "...\Managed\Assembly-CSharp.dll"`
  (ilspycmd is installed as a dotnet global tool). Game version tested: REPO 0.5.1, Unity 6000.3.17.
- Harmless log error, not ours: `MissingMethodException: Method not found: void .MetaManager.DeleteSaveFile(string)`
  comes from REPOLib 4.4.0 vs this game version.

## Status
- 0.1.0: first test build, built 2026-11-18, installed in "Jeff Shop Test".
- **Test 1 (Adam, 2026-11-18)**: the keeper spawned in the shop at a good spot ("sensible enough"), but his
  counter was **empty**: the crucifix item was never built ("No health pack found"). Cause: REPO 0.5 item prefabs
  don't load with a plain `Resources.Load` (likely asset bundles). Fix: use the game's own item list
  (`StatsManager.itemDictionary` / its `folderPath`) and loader (`PrefabRef.Prefab`), retried at the main menu, at
  run start (before and after the game loads its items) and in the shop; the log now says what it saw if it fails.
  Also from the screenshot: brass/gold looked near-black (no reflections in REPO's rooms), so metallic is capped at
  0.3 and gold/brass got a faint glow.
- **Self-tested by Claude (2026-11-20, 5 runs; Adam: "i wanna let u take over and just give me a ready mod")**:
  run 5 = **22 passed, 0 failed** (keeper spawns and gets a wall spot in two shop layouts, crucifix on the counter
  at $10K and buyable, arrives in the truck, fizzle keeps it, level 1 Apex Predator banished + orb dropped, level 3
  Robe stunned 12 s then free, crucifix crumbles). Fixed on the way: targeting now also finds monsters spawned by
  admin tools and ignores the monster's own body in the line-of-sight check (and logs why a monster was skipped);
  the held crucifix's cast glow was toned down (it washed the screen white); the light pillar is now soft
  camera-facing shafts (the tube looked like glass). Screenshots and reports: `selftest\run1..run5` (git-ignored).
  Self-test runs didn't leave saves in his REPO save list.
- **1.0.0 = the ready mod** (2026-11-20): release dll installed in "Jeff Shop Test"; Thunderstore/Gale zip
  `dist\Lantern_Keeper-1.0.0.zip` from `tools\package.ps1`. Not tested in multiplayer (needs a second player).
  Not published (Thunderstore only when Adam says so).
- Still unchecked: **multiplayer** (needs a second player: keeper in the same spot for everyone, a non-host using
  the crucifix, the effect showing for all), and Adam's own playthrough with the real E key.
- **1.1.0 = Billy (2026-11-21, branch `billy-model`)**: self-test run 6 = **23 passed, 0 failed** (new check: Billy has
  his model). Model loads in ~0.76 s at the first shop; all 6 tentacles reach the floor (17° out); head 0.8 m wide at
  1.05-1.85 m; radio on the counter. Side screenshot looked right (black head, two glowing eyes, tentacle legs behind
  the counter; the thin lines above his head are the shop's hanging cables). Screenshots: `selftest\run6-billy`.
  Normal build installed in Gale (`plugins\Billy\` with `billy.glb`). Not checked yet: the wave/point gestures and
  the blink up close (the front screenshots were motion-blurred), and how he looks to Adam in game.

## Packaging
- `powershell -File tools\package.ps1`: release build (no self-test) + `dist\<name>-<version>.zip` with
  Billy.dll (LanternKeeper.dll before 1.1.0), manifest.json, icon.png, README.md, CHANGELOG.md (what Thunderstore
  and Gale expect). Never `billy.glb` (not ours to ship).

## Open / ideas
- Publishing: Thunderstore (REPO mods live there; Gale installs from it). Only after Adam's tests, when he says so.
  **2026-11-20, asked after 1.0.0: "Not yet"**. The zip is ready in `dist\` for when he does.
- Maybe later: a sign over the counter, a voice line or two, the keeper reacting when the crucifix is bought.
- 2026-11-21, earlier the same day: a session first declined the Billy model (a DOORS character from Sketchfab) and
  Adam said "alr i'll check what else we can use"; he then had another session start it and asked this one to finish
  it. Done as a this-PC-only model (see Decisions): the published mod can't carry it.
