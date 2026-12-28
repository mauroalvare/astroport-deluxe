# A copy of the game in a .zar file

A `.zar` file (ZArchive) keeps the whole game compressed in one piece, and the game reads it without unpacking it. It has to be made from your
own decrypted copy.

In the launcher, choose the `.zar` file instead of a folder. It can have any name and needs nothing beside it. The launcher:

1. reads its index and checks that the program of the game, its modules and its `sce_sys` folder are there and can be decompressed;
2. takes only those files out, to `Build/ZarSource`, because preparing the game needs them loose;
3. leaves a link to the archive (or a copy, if it is on another drive) beside the prepared game.

It never writes in your file. The check does not read all the levels: a file damaged in that part shows up later, while playing.

## A folder with app0.zar

The archive can also be next to the loose startup files, with everything else inside it:

```text
copy/
  eboot.bin
  sce_module/
  sce_sys/
  app0.zar
```

Choose the folder. A loose file wins over the one of the same name in the archive.

## Paths inside the archive

Pack the **contents of the app0/dump root**, not its parent directory:

```text
Correct archive entries                 Incorrect extra wrapper
-----------------------                 -----------------------
data/prein/...                          app0/data/prein/...
sce_sys/...                             app0/sce_sys/...
param.sfx                               app0/param.sfx
```

The runtime mounts this archive at `/app0`: `/app0/data/example.bin` looks up `data/example.bin`. There must not be an extra `app0/` prefix inside the archive. An archive made from the `data` directory alone is also wrong if it omits the `data/` component from its entries.

ZArchive's tool takes the input directory and output archive as positional arguments. For a staging directory containing the wanted root-relative entries:

```bat
zarchive.exe "D:\ArchiveInput" "D:\Dump\app0.zar"
```

Put the output outside the input directory so that it is not included in its own archive. Keep the original external executable/modules/metadata available to setup. For an existing incorrectly wrapped archive, extract it to a separate staging directory and pack the contents of its inner `app0` directory; do not rename resource files.

## `.odx`, `.odxb`, and binary mode

The retail dump contains binary `.odxb` resources. The standard startup arguments include `-odxBinary`. Existing dump arguments are preserved rather than edited in place.

The compatibility patch resolves an archive request for `data/.../example.odx` as follows:

1. Use an exact `.odx` entry if one exists.
2. Otherwise try the same path ending in `.odxb`, accepting only a regular file.
3. If neither exists, return the ordinary missing-file result.

This is a **filename fallback**, not a text-to-binary conversion. It does not rename archived entries or modify their bytes. It is limited to read-only archive lookup under `/app0`; unrelated extensions and write destinations are not rewritten. Directory listings retain the actual names.

A message such as `odx not found [...]` alone does not prove which filename the engine passed to the filesystem. Check the archive contents and the runtime's file-open behavior when diagnosing another missing resource.

## Optional indexed asset pools

If you have a loose dump, you can build a separate dump folder with seven indexed ODX pools under `data/prein`. The `observed-odx` profile selects `bg`, `characters`, `common`, `effects`, `proto`, `text` and `ui`. The smaller `background` profile selects only `bg`. The script rejects case-insensitive name collisions and reserved DOS filenames in the selected pools. It preserves the accepted guest paths and file bytes, then unpacks the new archive to verify them before reporting a usable folder. [Windows filename rules](https://learn.microsoft.com/en-us/windows/win32/fileio/naming-a-file)

Build the ZArchive CLI from the revision used by the runtime. On Linux, the following commands require Git, CMake, a C++20 compiler and the zstd development package. [Pinned ZArchive source](https://github.com/Exzap/ZArchive/tree/965b66c8d67b6b7e30fd63b3b75aa91a99ff303b)

```sh
git clone https://github.com/Exzap/ZArchive.git
git -C ZArchive checkout 965b66c8d67b6b7e30fd63b3b75aa91a99ff303b
cmake -S ZArchive -B ZArchive/build -DCMAKE_BUILD_TYPE=Release
cmake --build ZArchive/build --config Release --target zarchiveTool
```

With Python 3.11 or newer, preview the required free space before staging. Use an existing writable output directory outside your dump. The commands below use symbolic links to keep the generated folder small.

```sh
python3 Tools/hybrid/stage_zar_dump.py "/path/to/original-dump" "/path/to/stages" --profile observed-odx --reference-original --plan
python3 Tools/hybrid/stage_zar_dump.py "/path/to/original-dump" "/path/to/stages" --profile observed-odx --reference-original --zarchive ZArchive/build/zarchive
```

In the launcher, choose the new `dump` folder printed by the script. It has the normal loose startup files and the partial archive.

For command-line Proton setups, start with a working relinked runtime for the same game build. Set `RELINKED_APP0` to its `app0`, `NEW_DUMP` to the folder printed by the script and `RUNTIME` to the prepared runtime directory you want to launch. Allow space for the generated guest modules in addition to the staging estimate. Copy those modules into the new dump’s private `sce_module` and apply the mixed layout.

```sh
cp --remove-destination -- "$RELINKED_APP0/sce_module/"*.guest.prx "$NEW_DUMP/sce_module/"
python3 Tools/hybrid/zar_layout.py --game "$NEW_DUMP" --output "$RUNTIME"
```

The **reference** layout keeps private copies of `sce_module` and any `args.txt`. It links unrelated loose assets back to the original dump. Writes through those links also reach the original. Keep the source in place, use the usual mods overlay for edits, and generate a fresh folder after a game update or source edit. Loose files in the new stage still override matching archived entries. Omit `--reference-original` for an **independent** copy where loose edits stay in the generated folder. That mode requires space for a full copy during staging, plus temporary archive verification. It can use copy-on-write filesystem clones on Linux when available. The plan reports the copy and reference estimates before writing files.

To roll back, choose the original copy in the launcher and prepare it again before deleting the generated stage. Each run creates a separate stage. Keep any mods you added directly to that stage before deleting it.

## Remaining libc limits

Not every file operation of the C library works on an archive:

- Native-only libc path consumers such as `stat`, `access` and `opendir` still refuse archive-only entries; `opendir` also refuses directories containing archive entries rather than returning an incomplete merged listing. The archive-aware libkernel file APIs are separate.
- Archive streams provide one byte of pushback and are genuinely unbuffered. `setvbuf(..., _IONBF, ...)` and `setbuf(stream, nullptr)` are supported; requesting full or line buffering remains an explicit unsupported-operation error.
- Byte-oriented scanning supports common integer/float, character/string, scanset, width, suppression and `%n` conversions. Formatted wide-character, positional, allocation and unknown scan directives remain explicit errors. Windows long-double scan conversions are also refused because the host and guest ABIs differ.
- Floating scans require a dot-decimal numeric locale. A non-dot host `LC_NUMERIC` is refused before input is consumed, rather than assigning an incorrectly parsed value.
- Numeric scan tokens are bounded to 4096 bytes; larger tokens are rejected explicitly after that bounded prefix has been consumed. String and scanset fields are consumed incrementally, rather than extracting the entire file.

These limits are separate from archive path layout and ZArchive format compatibility. The regression tests cover the reported failures, but a game build using another unsupported operation may still require a further runtime patch.
