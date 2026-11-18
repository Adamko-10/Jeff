# Lantern Keeper

A tall, quiet shopkeeper with an old lantern for a head now runs a counter in the shop. He sells one thing: a **crucifix**.

## The crucifix

- Buy it from the keeper's counter like any other shop item (carry it to the checkout).
- In a level, hold it, look at a monster and press **Use** (the item use key).
- A sigil burns into the floor, a pillar of light pours down, and rings of light close in on the monster.
  - **Small and medium monsters (levels 1 and 2)** are banished in a flash of light. They still drop their orb.
  - **Big monsters (level 3)** are bound and stunned (12 seconds by default).
- One use: the crucifix crumbles to golden dust afterwards.
- Range is 14 m by default, and the monster must be in sight.

## The keeper

He stands with his back to a wall near the checkout, looks at whoever comes close, waves, and gestures at his counter now and then. While the team owns fewer than 2 crucifixes, there is a new one on his counter at every shop visit.

## Chat commands

- `/keeper` tells you if the keeper is in this level, how far away he is, and if there's a crucifix on his counter.
- `/keeper tp` takes you straight to his counter.

## Config

`BepInEx/config/Adamko10.LanternKeeper.cfg`

| Setting | Default | What it does |
| --- | --- | --- |
| Shop / CrucifixPrice | 10 | Price in $K |
| Shop / MaxOwned | 2 | No new crucifix on the counter while the team owns this many |
| Crucifix / StunSeconds | 12 | How long level 3 monsters stay stunned |
| Crucifix / Range | 14 | How far away (m) a monster can be |

## Multiplayer

Everyone in the lobby needs the mod. The host decides what happens; everyone sees the same effect.

## Credits

Everything here (the keeper, the crucifix, the effects, the sounds) is made in code for this mod. Needs [REPOLib](https://thunderstore.io/c/repo/p/Zehs/REPOLib/).
