# Changelog

## 1.1.1

- Renamed the mod, plugin (`Jeff.dll`, `Adamko10.Jeff`), commands (`/jeff`, `/jeff tp`), config, model file (`jeff.glb`), and booth sign to **Jeff**, and updated the mod icon.

## 1.1.0

- The shopkeeper is now **Billy**. Chat commands: `/billy` (is he here?) and `/billy tp` (go to his counter).
- Billy can wear a 3D model: with `billy.glb` in the mod's folder he stands on his tentacles behind the counter,
  follows you with his eyes, blinks, waves a tentacle when you come close and points at his counter now and then.
  Without the file he keeps the built-in lantern look.
- New setting: Billy / Size.
- With his model, Billy keeps shop in a small wooden booth with a sign and two lamps; inside it's pitch dark and
  only his glowing eyes show. His tentacles still reach out over the counter.
- The crucifix's light show is remade, in blue-white: a glowing cross rises out of your hand and hangs in the air,
  a rune circle burns into the floor, chains of light shoot from the cross and spiral up out of the circle to wrap
  the monster in a column of light with dark ash swirling around it, then everything bursts apart.
  - Banishing now takes 8 seconds (the monster is held still the whole time).
  - Level 3 monsters: the light turns red, the cross spins, slows down, cracks and shatters after 8 seconds;
    the chains then hold the monster through the stun and snap when it ends.
  - Nothing in sight: a small red cross flickers up and shatters.
- Sound files: a WAV in the mod's `sounds` folder replaces the sound with the same name (`cast`, `castfail` (a level 3 cast), `fizzle`,
  `bind`, `chainbreak`, `charge`, `banish`, `crumble`, `hum`), and `radio.wav` plays as music from
  Billy's radio. New setting: Billy / RadioVolume.

## 1.0.0

- The Lantern Keeper: a tall shopkeeper with a lantern for a head now stands behind a counter in the shop.
- He sells a crucifix ($10K). Hold it up to a monster and press Use:
  - small and medium monsters are banished in a flash of light (they still drop their orb),
  - big monsters are bound in light and stunned for 12 seconds.
- One use; it crumbles to golden dust afterwards. With no monster in sight it just fizzles and you keep it.
- Chat commands: `/keeper` (is he here?) and `/keeper tp` (go to his counter).
- Settings for price, how many the team can own, stun time and range.
