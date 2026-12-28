"""Lays out the files of a game copy whose streamed data is in a ZArchive (app0.zar), without extracting anything.

<runtime>/app0 becomes a link to the copy, and app0.zar is placed beside it. The copy is only read.
The launcher does the same during setup; this is for tests and for work without the launcher.

Usage: python -I Tools/hybrid/zar_layout.py --game COPY --output RUNTIME
"""

import argparse
import os
import pathlib
import shutil
import stat
import subprocess


def same_file(source, target):
    try:
        return os.path.samefile(source, target)
    except OSError:
        return False


def remove_generated_path(path):
    """Remove a generated entry, never following symlinks or Windows junctions."""
    path = pathlib.Path(path)
    try:
        info = path.lstat()
    except FileNotFoundError:
        return
    if stat.S_ISLNK(info.st_mode):
        path.unlink()
    elif getattr(info, "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT:
        # lstat also sees broken junctions; removing one must not recurse into the dump.
        if info.st_file_attributes & stat.FILE_ATTRIBUTE_DIRECTORY:
            os.rmdir(path)
        else:
            path.unlink()
    elif stat.S_ISDIR(info.st_mode):
        for child in path.iterdir():
            remove_generated_path(child)
        path.rmdir()
    else:
        path.unlink()


def link(source, target):
    source, target = pathlib.Path(source).resolve(), pathlib.Path(target)
    if not source.is_file():
        raise FileNotFoundError(f"missing file: {source}")
    if same_file(source, target):
        return
    remove_generated_path(target)
    try:
        os.link(source, target)
    except OSError:
        # Cross-volume/network dumps cannot be hard linked. Copy only this file, not the dump.
        shutil.copy2(source, target)


def copy(source, target):
    source, target = pathlib.Path(source).resolve(), pathlib.Path(target)
    if not source.is_file():
        raise FileNotFoundError(f"missing file: {source}")
    if same_file(source, target):
        return
    # Detach old hard links/symlinks before overwriting so Build\\Run and the dump stay unchanged.
    remove_generated_path(target)
    shutil.copy2(source, target)


def link_directory(source, target):
    if same_file(source, target):
        return
    remove_generated_path(target)
    if os.name != "nt":
        target.symlink_to(source, target_is_directory=True)
        return
    # Junctions do not need elevation; directory symlinks also support network drives.
    for flag in ("/J", "/D"):
        result = subprocess.run(["cmd", "/c", "mklink", flag, str(target), str(source)],
                                capture_output=True, text=True)
        if result.returncode == 0:
            return
        remove_generated_path(target)
    raise OSError(f"Cannot link {source}: {result.stdout.strip()} {result.stderr.strip()}. "
                  "For a network dump, enable Windows Developer Mode or run once as administrator.")


def setup_game_layout(game, output):
    """Share the dump as app0 and place its streamed data archive beside it, without extraction."""
    game, output = pathlib.Path(game).resolve(), pathlib.Path(output).resolve()
    app0 = output / "app0"
    if output == game or game in output.parents or app0 == game or app0 in game.parents:
        raise ValueError("The runtime layout must not overwrite or be created inside the source dump")
    if not game.is_dir():
        raise FileNotFoundError(f"missing game dump: {game}")
    source_archive = game / "app0.zar"
    archive = source_archive.resolve()
    has_archive = archive.is_file() and archive.stat().st_size > 0
    if os.path.lexists(source_archive) and not has_archive:
        raise ValueError(f"not a usable archive: {archive}")
    data = game / "data"
    if not has_archive and not data.is_dir():
        raise ValueError(f"{game}: neither data nor app0.zar is available")
    output.mkdir(parents=True, exist_ok=True)
    link_directory(game, app0)
    if has_archive:
        link(archive, output / "app0.zar")
    else:
        # A plain dump must not accidentally mount a previous dump's streamed data.
        remove_generated_path(output / "app0.zar")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--game", type=pathlib.Path, default=os.environ.get("ASTROHYBRID_GAME_DUMP"), help="the game copy (never modified)")
    parser.add_argument("--output", type=pathlib.Path, required=True, help="the runtime folder")
    args = parser.parse_args()
    if not args.game:
        parser.error("--game or ASTROHYBRID_GAME_DUMP is required")
    setup_game_layout(args.game, args.output)
