# Lantern Keeper (R.E.P.O. mod) — project notes

Started 2026-11-18 at Adam's request ("a mod for REPO, for Gale / BepInEx, that adds Jeff from DOORS who sells a
crucifix that banishes level 1-2 enemies and stuns level 3 ones, with a really cool animation and VFX").
Adam's global rules (`~/.claude/CLAUDE.md`) apply; this file holds what's specific to this mod.

**New session? Start here**: 1.0.0 is done (self-tested 22/22, not published). **1.1.0 = Billy** on branch
`billy-model` (not pushed, not merged into `main`): the keeper renamed Billy, his look from a model file, a dark booth
where only his eyes show, DOORS sounds and radio music, the DOORS-style crucifix effect (red crack-and-shatter on
level 3). Last self-test 23/23. **Adam tested it in game (2026-11-26): booth, sounds and the level 3 timing all good.**
Next is the **release** (on hexium.gg + GitHub, not Thunderstore), on hold until he picks it up: see "Release plan" in
Open. The hand-off prompt and screenshots are in `handoff\` (git-ignored). Read Status and Open below, then ask
Adam what's next. Work only on this PC (REPO, Gale and the model/DOORS files live here).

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
- **2026-11-21: DOORS sounds, music and a DOORS-style effect** (Adam: "improving sfx for everything by using doors
  sfx", then "take all crucifix sfx from [the DOORS wiki] ... remake the vfx to be like [two YouTube remakes of the
  DOORS crucifix animation] ... add doors music aswell"; he picked "Yes, all of it" after seeing the file list and
  cost). Downloaded from the DOORS wiki (static.wikia.nocookie.net, ~4.1 MB, his OK): CrucifixInAction.mp3,
  CrucifixFail.mp3, CrucifixGloombatsContaining.ogg, ChainBreak.ogg, 181004943_0.6_Speed.MP3 (charge),
  Jeff's Jingle (in-game).ogg. Originals in `doors-audio\`, converted (ffmpeg, mono 16-bit WAV) to `sounds\`:
  cast (InAction), castfail (the whole Fail, for level 3), fizzle (Fail from 6.9 s), bind (Containing), chainbreak,
  charge, radio (the jingle, 32 kHz). Same rule as the model: **this PC only** (both folders git-ignored, the build copies `sounds\` to
  Gale, never in the zip); without them the built-in synthesized sounds play. The effect itself is our own code
  (no DOORS art): blue-white instead of gold.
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
- `CrucifixFx.cs` (DOORS style since 1.1.0): the show on every client. Start (both outcomes, blue-white): a 3D
  cross in 6 pieces (emissive cubes) rises out of the hand in 0.8 s and hangs a third of the way to the monster,
  facing the holder, with a halo and slowly turning god rays (`Art.RaysTex`); a rune circle (our sigil + ring + light
  pool) under the monster; 2 chains of real links (torus meshes, alternating 90°) hang from the cross's arm tips
  (they swing round with it), 3 rise from the circle and spiral up around the monster, tightening; pulses of light
  run along the chains (links bulge); a light column, rising motes, dark ash (alpha-blended `Art.Smoke`); the monster
  turns white-blue (`_ColorOverlay`).
  - Banish (bind **7.9 s**, DOORS' crucifix sound is 8 s): the cross spins up over the last 1.7 s, then a flash,
    shockwave, light streaks (stretched particles), every link flies apart, the cross bursts and fades.
  - **Level 3 (bind 8 s)** (Adam, 2026-11-21: "make it red when a t3 gets crucified and its like rotating and animated
    and slows down and visibly starts cracking and then shatters"): from 1.8 s everything turns red (cross, chains,
    circle, column, light, the monster's overlay, the held crucifix); from 2.2 s the cross spins fast and slows down
    (stuttering near the end); 6 glowing cracks spread over both faces from 4.6 s; the pieces tremble and split apart
    in the last 1.3 s; at 8 s it shatters (pieces fly, red streaks and sparks), in time with DOORS' fail sound
    (`castfail`, its glass shatter is at 8.05 s). The wrap chains then snap tight and hold the monster (dim red,
    pulsing) through the 12 s stun and snap (ChainBreak) at its end.
  - Fizzle (`FailFx`): a small red cross pops up and shatters into red sparks; the held crucifix flashes red.
  - The ending sound is the cast file's own end (Adam: swap "that high pitch sfx to just the crucifix ending sfx"):
    with a cast file, no built-in Banish burst and no crumble sound play (the built-ins still play without files).
- `Sfx.cs`: built-in sounds are synthesized; any `sounds\<name>.wav` next to the dll replaces one (cast, castfail, fizzle,
  bind, chainbreak, charge, radio, banish, crumble, hum, chime, choir; 16-bit PCM or 32-bit float). The radio
  loops on the counter's back right through the game's **music** volume (config Billy/RadioVolume, 0.5), thin up
  close (high-pass) and muffled further away (low-pass by distance), like DOORS' radio.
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
- `Booth.cs` (Adam, 2026-11-21, with a screenshot of DOORS' Jeff shop: "make a little shop thing like he has in the
  original game like model it and make it dark so u only see his eyes"): with Billy's model he stands in a wooden
  kiosk (our own build from boxes): back and side walls (with colliders), roof and trim, corner posts, a front with a
  window (x ±0.59, y 0.95-1.94) above his counter, frame and sill, a sign "BILLY'S" (TextMeshPro, one of the game's
  fonts), two small lamps either side of the sign lighting the counter, and props on the counter (two books, a note, a
  jar; the candle, radio and crucifix as before). A black veil (`Art.Veil`, 93%) across the window hides him; his
  eyes glow through it (`BillyBody.GlowEyes`: additive glows drawn after the veil, following his eyes and blinks).
  His tentacles still reach out over the counter. `ShopSpawner.FindSpot` first looks for a spot with room for the
  booth (1.8 m wide, 2.5 m tall), then without. The built-in lantern look keeps the plain counter.
- `GlbLoader.cs`: small runtime glTF 2.0 .glb loader (meshes, skins, base colour/normal/emission textures, alpha
  modes). Mirrors X (and flips V) for Unity; decodes only textures in use and compresses them; clears the viewer
  transform Sketchfab exports leave above the skeleton (else he's tilted and off to one side).
- `ShopSpawner.cs` (host): when the shop has loaded, finds a wall spot 4-18 m from the checkout with room for the
  counter and a customer, spawns the keeper and puts a crucifix on the counter (if the team owns < MaxOwned).
- `BillyCommands.cs` (Adam asked 2026-11-18 for a way to check if the keeper spawned and teleport to him): chat
  commands in normal chat (REPOLib, not debug-only): `/billy` = is he here, how far, crucifix on the counter (the
  log also says which look he has); `/billy tp` = puts you at his counter facing him.
- Built-in sounds (`Sfx.cs`, synthesized): chime, choir swell (8.5 s), banish boom, bind hit, chain snap, fizzle,
  crumble, Billy's hum.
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
- **DOORS sounds + effect remake (2026-11-21, same branch)**: run 7 = 23/23, but the effect read washed-out
  yellow-white (too bright: it maxed out to white, and REPO's warm colour grading turned the white cream). Fixed:
  deeper blue (`Holy` 0.22/0.52/1), about half the brightness, smaller cross with a tighter halo, ash drawn after the
  light. Run 8 = **23/23** and it reads right (clean glowing cross, distinct pale-blue links, chains spiralling the
  Robe, rune circle, dark ash). Screenshots: `selftest\run7-doors-fx`, `selftest\run8-doors-fx-blue`. All 6 sound
  files load (cast 13.7 s, radio 120 s). Not checked: how the sounds and radio sound to Adam (volumes are a guess:
  cast 0.75, fizzle 0.6, radio 0.5 via the music volume), the fizzle's red cross (not screenshotted), and a small
  monster's column (thin, hidden behind the held crucifix from the player's view).
- **Red level 3 + effect polish (2026-11-21, same branch)**, after Adam's first play ("so far i like this"): his asks
  above (red, spin, slow, crack, shatter; end on the crucifix sound only; better effects). Runs 9-11 all 23/23.
  Run 9: worked, but the cracks were invisible and the red went orange (too bright under the warm grading). Fixed: red
  dimmed (`RedDim`), dark base colours on the cross and links (the glow carries the colour, scene light can't wash it
  out: chains now read blue even in the yellow-graded mine), cracks rebuilt as thin glowing strips through the cross
  (line renderers didn't show) and the cross darkens as it cracks. Run 11 (`selftest\run11-cracks`, see
  `overview.png` and `cracks.png`): white-hot cracks spreading over the dark red spinning cross, pieces splitting,
  shatter at 8 s. Twice REPO froze at start with its console title "Select BepInEx..." (QuickEdit selection in the
  BepInEx console pauses the game; a click on the console as it opens): killed and relaunched, fine. Not checked by
  ear: the sound timing in game (shatter at 8.05 s in the fail sound vs the effect at 8 s).
- **The booth (2026-11-21, same branch)**: run 12 = 19/23 (the booth was fine; the self-test's side-view room check hit
  the booth's own walls, and in the museum level the L1 monster stood 19.5 m away: the test's walk-to-the-monster
  treated the monster's own body as blocking). Both test fixes in `AutoTest.cs`. Run 13 = **23/23**. Looks as asked:
  `selftest\run13-booth\booth_front.png` (wooden booth, "BILLY'S", two lamps, black window with only his glowing
  eyes, counter with radio, books, jar, candle). The spot finder found a booth spot in that shop.
- **Adam's in-game test (asked 2026-11-26)**: the booth "Looks good", the sounds "Sound fine" (volumes stay: cast 0.75,
  fizzle 0.6, radio 0.5), the level 3 shatter is "In sync" with its sound. Then: "i kinda wanna release it now".

## Packaging
- `powershell -File tools\package.ps1`: release build (no self-test) + `dist\<name>-<version>.zip` with
  Billy.dll (LanternKeeper.dll before 1.1.0), manifest.json, icon.png, README.md, CHANGELOG.md (what Thunderstore
  and Gale expect). Never `billy.glb` (not ours to ship).

## Open / ideas
- **Release plan (Adam, 2026-11-26)**: on **hexium.gg + GitHub, no Thunderstore** (his words: "hexium +github, no
  thunderstpre"; he named the site hexium.gg). **Claude does the hexium.gg upload in his Chrome** (he signs in;
  Claude fills the form and checks with him before Submit). **On hold** until he picks it up; two things first, both
  "later" in his words:
  - **What other players get** ("we will pick this up later leave it for now"). The model and DOORS sounds can't ship,
    so the public mod is the lantern look at a plain counter (the booth only comes with the model), built-in sounds,
    no radio music, the same blue/red crucifix effect. Options he was shown: release as is (README reworded so it
    doesn't point at a `billy.glb` nobody can get; ~1-2% of his week), the booth + sign for the lantern look too
    (small code change + one self-test, ~3-5%), or our own Billy model first (big).
  - **A multiplayer test** with a second player ("later").
  - Then, at release: merge `billy-model` into `main`, check hexium.gg's upload format, make the public GitHub repo
    (check `.gitignore` keeps out `models\`, `sounds\`, `doors-audio\`, `handoff\`, `selftest\`, `dist\`; there's no
    remote yet), tag `v1.1.0` with a players' changelog, package with `tools\package.ps1`. Version stays 1.1.0 (1.0.0
    was never published) unless he says otherwise.
- Older: publishing was going to be Thunderstore; **2026-11-20, asked after 1.0.0: "Not yet"**.
- Maybe later: a sign over the counter, a voice line or two, the keeper reacting when the crucifix is bought.
- 2026-11-21, earlier the same day: a session first declined the Billy model (a DOORS character from Sketchfab) and
  Adam said "alr i'll check what else we can use"; he then had another session start it and asked this one to finish
  it. Done as a this-PC-only model (see Decisions): the published mod can't carry it.

## Adam's website (added 2026-11-23)
His website is `C:\Users\adam_\Documents\Website`: the only one we use; keep its theme and layout on every edit (his words: "i love this design and the layout ... this is the one we will be using"). Its rules and how it works: `C:\Users\adam_\Documents\Website\CLAUDE.md` (also in his personal rules).
