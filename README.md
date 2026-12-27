# RuneUO Client

RuneUO is the Ultima Online client distributed through the **Rune UO** portal. The Rune UO launcher downloads it and keeps it up to date, so any shard listed in the portal can offer it to its players.

RuneUO is a fork of [ClassicUO](https://github.com/ClassicUO/ClassicUO), an open source implementation of the Ultima Online Classic Client. This project would not exist without the work of the ClassicUO team and its contributors. Please consider supporting them:

* [ClassicUO on GitHub](https://github.com/ClassicUO/ClassicUO)
* [ClassicUO Patreon](http://www.patreon.com/classicuo)
* [ClassicUO Discord](https://discord.gg/VdyCpjQ)

> [!NOTE]
> Please report RuneUO issues in this repository, not in ClassicUO's. Bugs that also reproduce on upstream ClassicUO are best reported there.

# Introduction
RuneUO keeps ClassicUO's goals: emulate the standard client versions, run natively on every major platform and stay compatible with free shard emulators (ServUO, ModernUO, RunUO, POL, Sphere...). On top of that it adds features aimed at shard owners, so they can customise their content without shipping full replacement archives.

The client is built on [FNA](https://fna-xna.github.io/) and C#, and supports:
* Windows [DirectX 11, OpenGL, Vulkan]
* Linux   [OpenGL, Vulkan]
* macOS   [Metal, OpenGL, MoltenVK]

# Download & Play
Install the **Rune UO launcher** from the Rune UO portal. It downloads RuneUO, keeps it updated and lets you pick any shard that supports it.

# Shard customisation
RuneUO can load shard-specific assets as loose files placed in the Ultima Online data folder. These are read before the original archives, so they can both add new entries and replace existing ones.

| Asset | Path (inside the UO folder) | Format |
| --- | --- | --- |
| Sounds | `Sounds/<id>.wav` | WAV, 22050 Hz, mono, 16-bit |
| Strings (cliloc) | `Clilocs.txt` | Plain text, one `<number> <text>` per line, `#` for comments. Numbers above 3,100,000 are free |
| Tooltip layout | `Tooltips.txt` | Plain text, one `<number> <section>` per line. See [Tooltip layout](#tooltip-layout) |
| Gumps | `Gumps/<id>.gump` | Width, height and run-length rows, same as the gump archive entries |
| Item art | `Art/Statics/<itemId>.art` | Same run-length data as the art archive |
| Land art | `Art/Land/<landId>.art` | 1012 raw pixels of a land tile |

Folder and file names are matched ignoring case on every platform. Invalid files are logged and the original asset is used instead. Custom assets can be reloaded in-game from the Options menu without restarting the client.

Other changes over ClassicUO include animations stored only in `verdata.mul`, additional mount mappings and fixes to tiled buttons and map patches. See the commit history for details.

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

# Packed files (.rpk)
RuneUO also reads its own pack format, which keeps the same data in less space. A pack replaces one family of files: `art.rpk`, `gumpart.rpk`, `texmaps.rpk`, `light.rpk`, `sound.rpk` and `anim.rpk`…`anim10.rpk`. When a pack is present it is read instead of the MUL/UOP files; without it, or if it can't be read, the client uses the original files. Loose shard assets still come first.

Each entry is compressed on its own (LZ4 by default, zstd optional) and identical entries are stored once, so the client still reads any single sprite without touching the rest. `tools/RuneUO.Pack` builds the packs and proves they decode exactly like the originals:

```
dotnet run -c Release --project tools/RuneUO.Pack -- pack   <uo dir> [--out <dir>] [--codec lz4|zstd]
dotnet run -c Release --project tools/RuneUO.Pack -- verify <uo dir> [--packs <dir>]
dotnet run -c Release --project tools/RuneUO.Pack -- bench  <uo dir> [--packs <dir>] [--cold yes]
```

The format is described in [tools/RuneUO.Pack/README.md](tools/RuneUO.Pack/README.md).

# Build
```
git clone --recursive https://github.com/RuneUO/runeuo-client.git
bash runeuo-client/scripts/build-naot.sh
```
Binaries are placed in the `bin/dist` folder. The executable is `RuneUO.exe` (`RuneUO` launcher script on Linux and macOS).
> [!WARNING]
> To execute .sh scripts on Windows, use Git Bash, which is installed with Git: https://git-scm.com/download/win

Requirements: [.NET 10 SDK](https://dotnet.microsoft.com/download). Builds are x64 only, because the launcher hosts are x64.

# Publish to the Rune UO portal
RuneUO is the portal's official client. The launcher installs it once and starts it with the game files of each server set to use it. Each publish replaces that platform's whole client on the portal: files the new build dropped stop reaching players too.

To publish, open Actions → **Publish to portal** → Run workflow on `main`, pick the platforms (all three by default) and optionally a version (four numbers; empty means `1.1.1.<run number>`). The workflow builds each platform and uploads its release zip to the portal. Only collaborators with write access can run it.

The workflow authenticates with the portal's client publish token, which publishes the client and nothing else. An admin makes it in the portal, in Admin → Launcher → RuneUO client → Publish token; it is shown once. It lives in the `portal` environment (Settings → Environments → portal):

| Name | Kind | Value |
|---|---|---|
| `RUNE_PORTAL_URL` | variable | the portal, e.g. `https://play.example.com` |
| `RUNE_PORTAL_TOKEN` | secret | the client publish token |

The workflow only publishes `main`, and the environment only admits `main`, so a workflow edited on another branch never sees the token. Regenerating or revoking the token in the portal stops the old one at once. An admin can also upload a release zip by hand from the portal, in Admin → Launcher → RuneUO client.

# Contribute
Contributions are welcome. Open an issue or a pull request in this repository.

Projects, namespaces and binaries use the `RuneUO` name: `RuneUO.sln`, `src/RuneUO.*` and `tests/RuneUO.UnitTests`. The launcher starts `RuneUO.exe`, which loads the client library `RuneUO.Client`.

Plugin compatibility keeps a few `ClassicUO` names on purpose:
* The plugin host assembly is still named `ClassicUO`, although its file is `RuneUO.exe`, because assistants such as ClassicAssist look it up by that name.
* The types in `src/RuneUO.Bootstrap/src/ClassicUOCompat.cs` keep their `ClassicUO` namespace for the same reason.
* The plugin API (`cuoapi`) is unchanged.

Upstream ClassicUO changes can still be merged, but files touched on both sides need their `ClassicUO` namespaces switched to `RuneUO`.

# Credits
* [ClassicUO](https://github.com/ClassicUO/ClassicUO) by andreakarasho and contributors, the base of this client.

ClassicUO itself was written using these projects as reference:
* [OrionUO](https://github.com/hotride/orionuo)
* [Razor](https://github.com/msturgill/razor)
* [UltimaXNA](https://github.com/ZaneDubya/UltimaXNA)
* [ServUO](https://github.com/servuo/servuo)

Backend:
* [FNA](https://github.com/FNA-XNA/FNA)

Packed files:
* [K4os.Compression.LZ4](https://github.com/MiloszKrajewski/K4os.Compression.LZ4)
* [ZstdSharp](https://github.com/oleg-st/ZstdSharp)

# Legal
This work is released under the BSD 2-Clause license, see [LICENSE.md](LICENSE.md). The original ClassicUO copyright notice is retained as required by the license, in the source files and in every release package, which ships `LICENSE.md` next to the binaries.

This project does not distribute any copyrighted game assets. In order to run this client you need to legally obtain a copy of the Ultima Online Classic Client.
Using a custom client to connect to official UO servers is strictly forbidden. We do not assume any responsibility for the usage of this client.

Ultima Online(R) © 2024 Electronic Arts Inc. All Rights Reserved.

This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.
