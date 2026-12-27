# RuneUO Client

RuneUO is the Ultima Online client of the **Rune UO** portal: a fork of [ClassicUO](https://github.com/ClassicUO/ClassicUO) with new visual options for players and easier customisation for shard owners. It runs natively on every major platform and stays compatible with free shard emulators (ServUO, ModernUO, RunUO, POL, Sphere...).

**[See everything RuneUO adds →](docs/features.md)**

## Download and play

Install the **Rune UO launcher** from the Rune UO portal. It downloads RuneUO, keeps it updated and lets you pick any shard that supports it.

| Platform | Graphics |
| --- | --- |
| Windows | DirectX 11, OpenGL, Vulkan |
| Linux | OpenGL, Vulkan |
| macOS | Metal, OpenGL, MoltenVK |

## What's new

| For players | |
| --- | --- |
| [Visual effects](docs/features.md#visual-effects) | Sea water, fire smoke and sparks, smoother textures and three world looks |
| [Item tooltips](docs/features.md#item-tooltips) | Clear sections, rarity colors and comparison with your equipment |
| [Other improvements](docs/features.md#other-improvements) | Gumps stay in your hand when the server refreshes them, longer logins |

| For shard owners | |
| --- | --- |
| [Loose assets](docs/features.md#loose-assets) | Your own art, gumps, sounds and strings as single files, reloaded in game |
| [Tooltip layout](docs/features.md#tooltip-layout) | Your own item properties in the new tooltips, with `Tooltips.txt` |
| [Packed files](docs/features.md#packed-files-rpk) | The same client data in less space |

The visual effects and the new tooltips are off by default. Turn them on in **Options → Experimental**.

## Build

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download). On Windows, run the script with [Git Bash](https://git-scm.com/download/win).

```
git clone --recursive https://github.com/RuneUO/runeuo-client.git
bash runeuo-client/scripts/build-naot.sh
```

The result is in `bin/dist`: `RuneUO.exe`, or the `RuneUO` launcher script on Linux and macOS. Builds are x64 only, because the launcher hosts are x64.

Releases reach the players through the portal, see [docs/publishing.md](docs/publishing.md).

## Contribute

Issues and pull requests are welcome here. Please don't report RuneUO issues to ClassicUO, unless the bug also happens in ClassicUO.

A few names stay as `ClassicUO` on purpose, so plugins keep working:

* The plugin host assembly, although its file is `RuneUO.exe`: assistants such as ClassicAssist look it up by that name.
* The namespace of the types in `src/RuneUO.Bootstrap/src/ClassicUOCompat.cs`, for the same reason.
* The plugin API (`cuoapi`), which is unchanged.

Upstream ClassicUO changes can still be merged, but files touched on both sides need their `ClassicUO` namespaces switched to `RuneUO`.

## Credits

This project would not exist without [ClassicUO](https://github.com/ClassicUO/ClassicUO), by andreakarasho and contributors. Please consider supporting them on [Patreon](http://www.patreon.com/classicuo) or joining their [Discord](https://discord.gg/VdyCpjQ).

* ClassicUO was written using [OrionUO](https://github.com/hotride/orionuo), [Razor](https://github.com/msturgill/razor), [UltimaXNA](https://github.com/ZaneDubya/UltimaXNA) and [ServUO](https://github.com/servuo/servuo) as reference.
* The client is built on [FNA](https://github.com/FNA-XNA/FNA).
* Packed files use [K4os.Compression.LZ4](https://github.com/MiloszKrajewski/K4os.Compression.LZ4) and [ZstdSharp](https://github.com/oleg-st/ZstdSharp).

## Legal
This work is released under the BSD 2-Clause license, see [LICENSE.md](LICENSE.md). The original ClassicUO copyright notice is retained as required by the license, in the source files and in every release package, which ships `LICENSE.md` next to the binaries.

This project does not distribute any copyrighted game assets. In order to run this client you need to legally obtain a copy of the Ultima Online Classic Client.
Using a custom client to connect to official UO servers is strictly forbidden. We do not assume any responsibility for the usage of this client.

Ultima Online(R) © 2024 Electronic Arts Inc. All Rights Reserved.

This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.
