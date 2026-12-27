# RuneUO features

What RuneUO adds on top of [ClassicUO](https://github.com/ClassicUO/ClassicUO). Back to the [README](../README.md).

- **For players:** [visual effects](#visual-effects) · [item tooltips](#item-tooltips) · [other improvements](#other-improvements)
- **For shard owners:** [loose assets](#loose-assets) · [tooltip layout](#tooltip-layout) · [packed files](#packed-files-rpk)

# For players

## Visual effects

All in **Options → Experimental → Visual effects**. They are off by default, so the client looks like the original until you turn them on. They are saved per character, and the page's *Default* button turns them all off again.

| Option | What it does |
| --- | --- |
| Animated water effect | Makes water look like open sea, with swell and broken foam lines. Shorelines, stone and sand stay as they are |
| Fire smoke and sparks | Adds smoke and sparks to ground fires, campfires and lit torches, also when a character holds the torch |
| Smooth world textures | Softens the noise and jagged edges of the world art and keeps outlines sharp |
| World look | Changes the colors and mood of the world, see below |

| World look | Style |
| --- | --- |
| Original | No changes |
| Cinematic | Cold shadows, warm highlights, soft glow and darker corners |
| Dark fantasy | Muted colors where only warm tones stand out, with film grain and darker corners |
| Crisp HD | Sharper, brighter and more vivid |

Smoothing and world looks only touch the world: gumps and text keep their colors. The black and white death effect replaces the look while the character is dead.

## Item tooltips

Turn on **Options → Experimental → Modern item tooltips**. The original tooltip is still the default.

- **Sections:** the icon and name go first, then stats, attributes, set bonuses, requirements and durability. Labels are on the left and values on the right.
- **Rarity:** the name and the frame take the color of the item's rarity.
- **Comparison:** hold **Shift** over an item you can wear to see what you have equipped in that slot, and what you would gain or lose by swapping them.

Properties are recognized by their number and not by their text, so it works in any language.

## Other improvements

- **Dragging gumps:** a gump you are moving stays in your hand when the server refreshes it. It only closes if the server closes it for good.
- **Longer logins:** the login screen takes accounts of up to 20 characters and passwords of up to 30.

# For shard owners

## Loose assets

RuneUO loads a shard's own assets as loose files placed in the Ultima Online folder. They are read before the original archives, so they can add new entries or replace existing ones without shipping full archives.

| Asset | Path (inside the UO folder) | Format |
| --- | --- | --- |
| Sounds | `Sounds/<id>.wav` | WAV, 22050 Hz, mono, 16-bit |
| Strings (cliloc) | `Clilocs.txt` | Plain text, one `<number> <text>` per line, `#` for comments. Numbers above 3,100,000 are free |
| Tooltip layout | `Tooltips.txt` | Plain text, one `<number> <section>` per line. See [Tooltip layout](#tooltip-layout) |
| Gumps | `Gumps/<id>.gump` | Width, height and run-length rows, same as the gump archive entries |
| Item art | `Art/Statics/<itemId>.art` | Same run-length data as the art archive |
| Land art | `Art/Land/<landId>.art` | 1012 raw pixels of a land tile |

- Folder and file names are matched ignoring case on every platform.
- Invalid files are logged and the original asset is used instead.
- **Options → Experimental → Reload our art, gumps, sounds, strings and tooltips** applies changes without restarting the client.

## Tooltip layout

With *Modern item tooltips* on (Options → Experimental), item properties are grouped in sections. `Tooltips.txt` tells the client where a shard's own properties go, by their number in the client's cliloc files (`Cliloc.enu` and the other languages). It is the only file needed:

```
# number or range   section       options
3100001             attributes                          # Critical strike ~1_val~%
3100002             stats         color=fire label=fire # Holy damage ~1_val~%
3100003             attributes    compare=lower         # Cooldown ~1_val~s
3100004             rarity        color=#FF2060         # Mythic
3100010-3100019     requirements
```

| Section | What goes there |
| --- | --- |
| `header` | Lines under the name, such as blessed or insured |
| `rarity` | Also under the name; its color paints the name and the frame |
| `stats` | Damage, speed and resistances |
| `attributes` | Magic bonuses |
| `details` | Free text. Properties without a rule go here |
| `set` | Lines about an item set |
| `set-bonuses` | Same, and the stats and attributes sent after it count as set bonuses |
| `requirements` | What the player needs to use the item |
| `footer` | Durability, weight and the like |

| Option | Values |
| --- | --- |
| `color` | Color of the value: `#RRGGBB` or `text`, `muted`, `positive`, `negative`, `gold`, `info`, `common`, `uncommon`, `rare`, `epic`, `legendary`, `physical`, `fire`, `cold`, `poison`, `energy` |
| `label` | Color of the label, same values |
| `compare` | Which value is better when comparing `stats` and `attributes` with the equipped item: `higher` (default), `lower`, `neutral` (shown without judging it) or `none` (not shown) |

The label and the value are split at the first placeholder of the string, so `Critical strike ~1_val~%` shows the number on the right. In `details` that only happens when the label ends in a colon; `header` and `set` lines are always shown whole.

Rules also replace the built-in ones. In `header`, `stats` and `footer` the lines follow the order of the file, after the built-in ones; the other sections keep the order the server sends. Each property needs a cliloc number of its own: generic ones such as `1042971` (`~1_NOTHING~`) are shared by many lines.

## Packed files (.rpk)

RuneUO also reads its own pack format, which keeps the same data in less space. A pack replaces one family of files: `art.rpk`, `gumpart.rpk`, `texmaps.rpk`, `light.rpk`, `sound.rpk` and `anim.rpk`…`anim10.rpk`.

- A pack is read instead of the MUL/UOP files. Without it, or if it can't be read, the client uses the original files.
- Loose assets still come first.

`tools/RuneUO.Pack` builds the packs and checks that they decode exactly like the originals:

```
dotnet run -c Release --project tools/RuneUO.Pack -- pack   <uo dir> [--out <dir>] [--codec lz4|zstd]
dotnet run -c Release --project tools/RuneUO.Pack -- verify <uo dir> [--packs <dir>]
dotnet run -c Release --project tools/RuneUO.Pack -- bench  <uo dir> [--packs <dir>] [--cold yes]
```

The format is described in [tools/RuneUO.Pack/README.md](../tools/RuneUO.Pack/README.md).
