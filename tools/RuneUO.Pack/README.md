# RuneUO packs (.rpk)

A pack holds one family of client data (art, gumps, texture maps, lights, sounds, one
animation file) indexed by id exactly like the MUL it replaces. Each entry is
compressed on its own, so the client keeps reading one sprite at a time, and entries
with identical bytes are stored once.

The client reads a pack in place of the original files when it finds one
(`UOFileManager.TryOpenPack`); a missing or unreadable pack means the originals are
read as before.

## Layout

Little-endian throughout.

| Offset | Size | Field |
|---|---|---|
| 0 | 4 | Magic `RPK1` (`0x314B5052`) |
| 4 | 2 | Version, `1` |
| 6 | 2 | Flags: bit 0 = the source was a UOP (the status gump layout follows it) |
| 8 | 4 | Entry count |
| 12 | 4 | Dictionary length (0 = none) |
| 16 | 8 | Index offset |
| 24 | 8 | Dictionary offset |
| 32 | 8 | Data offset |
| 40 | 16 | Family name, ASCII, zero padded |
| 56 | 8 | Reserved, zero |

The index has one 24-byte record per id:

| Offset | Size | Field |
|---|---|---|
| 0 | 8 | Offset of the stored bytes (0 = no entry) |
| 8 | 4 | Stored length |
| 12 | 4 | Uncompressed length |
| 16 | 4 | Extra: the idx file's third word (`width << 16 \| height` for gumps) |
| 20 | 2 | Codec: `0` none, `1` zstd (with the pack's dictionary), `2` LZ4 block |
| 22 | 2 | Reserved, zero |

An entry's uncompressed bytes are what the client's loader reads from the original:
the MUL entry as it is, or a UOP entry decompressed. A UOP gump's leading width and
height move to the extra word, as in a MUL. Animation packs keep `anim.idx`'s record
numbering, so record *n* of the index is record *n* of the pack.

## Codecs

LZ4 is the default: it decodes at least as fast as reading the original files, so the
client loses no time. zstd packs smaller but its managed decoder (ZstdSharp) is slower;
use it where size matters more than first-load time. The packer stores an entry raw
when compressing saves less than 5%, and skips a family whose pack would save less
than that.

## Commands

```
rpk pack   <uo dir> [--out <dir>] [--codec lz4|zstd] [--level <1-22> for zstd] [--only art,gumps,...]
rpk verify <uo dir> [--packs <dir>]
rpk bench  <uo dir> [--packs <dir>] [--cold yes]
rpk stats  <uo dir> [--packs <dir>]
```

`verify` compares every entry byte for byte with the originals and then decodes every
asset through the client's own loaders, once from each, and compares the results.
`bench` times those loaders; `--cold yes` drops the page cache before each pass
(Linux, root).
