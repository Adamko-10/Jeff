# Jeff

**Formerly Billy.** Older releases and references may still use the original name.

Jeff, a quiet shopkeeper, now runs a counter in the shop. He sells one thing: a **crucifix**.

## The crucifix

- Buy it from Jeff's counter like any other shop item (carry it to the checkout).
- In a level, hold it, look at a monster and press **Use** (the item use key).
- A glowing cross rises out of your hand, a rune circle burns into the floor, and chains of light wrap the monster in a column of light.
  - **Small and medium monsters (levels 1 and 2)** are banished in a flash of light. They still drop their orb.
  - **Big monsters (level 3)** are too strong: the light turns red, the cross cracks and shatters, and the chains hold them stunned (12 seconds by default).
- One use: the crucifix crumbles to golden dust afterwards.
- Range is 14 m by default, and the monster must be in sight. With nothing in sight, a small red cross shatters and you keep the crucifix.

## Jeff

He stands with his back to a wall near the checkout, looks at whoever comes close, waves, and gestures at his counter now and then. While the team owns fewer than 2 crucifixes, there is a new one on his counter at every shop visit.

His look comes from a model file, `jeff.glb`, in the mod's folder. With it, he keeps shop in a small dark booth where only his glowing eyes show. Without it he has the built-in look: tall, in a long coat, with an old lantern for a head. In multiplayer, players without the file see the built-in look.

## Chat commands

- `/jeff` tells you if Jeff is in this level, how far away he is, and if there's a crucifix on his counter.
- `/jeff tp` takes you straight to his counter.

## Config

`BepInEx/config/Adamko10.Jeff.cfg`

| Setting | Default | What it does |
| --- | --- | --- |
| Shop / CrucifixPrice | 10 | Price in $K |
| Jeff / Size | 1 | How big Jeff is with his model (1 = his head is 0.8 m wide) |
| Jeff / RadioVolume | 0.5 | Music from his radio, if a `radio.wav` was added (0 = off) |
| Shop / MaxOwned | 2 | No new crucifix on the counter while the team owns this many |
| Crucifix / StunSeconds | 12 | How long level 3 monsters stay stunned |
| Crucifix / Range | 14 | How far away (m) a monster can be |

## Your own sounds

A 16-bit WAV file in the mod's `sounds` folder replaces the built-in sound with the same name: `cast` (the whole cast), `castfail` (the whole cast on a level 3 monster, ending as the cross shatters), `fizzle`, `bind` (chains lock on a level 3 monster), `chainbreak` (its stun ends), `charge` (the cross rises), `banish`, `crumble`, `hum`. A `radio.wav` plays as music from Jeff's radio. They play only for the players who have them.

## Multiplayer

Everyone in the lobby needs the mod. The host decides what happens; everyone sees the same effect.

## Credits

- Jeff and the shopkeeper concept come from [DOORS on Roblox](https://www.roblox.com/games/6516141723/DOORS) by **LSPLASH**.
- Optional 3D model: [Jeff New Model textured and rigged (Roblox Doors)](https://sketchfab.com/3d-models/jeff-new-model-textured-and-riggedroblox-doors-8ae06e654faf44008ee91faaa594b64b) by **alessio.fnf.bf**, licensed under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).
- The counter, built-in look, crucifix, effects, and built-in sounds were made for this mod.

Needs [REPOLib](https://thunderstore.io/c/repo/p/Zehs/REPOLib/).
