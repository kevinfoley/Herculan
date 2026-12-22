r"""Builds an Earthsiege Battleset 1 (expansion pack) install from the two ES1 discs.

  <out>/   what the base disc's full install leaves, then what the expansion disc's Maximum install copies over it

1. ESCD_SO.iso's INSTALL\INSTALL.SCR, its maxInst branch: every file of CAR, DATA, SOS, SSET and TAPES, the .VOL files of
   VOL, the files of INSTALL and INSTALL\HDSTUFF into INSTALL, those of STUFF into the root, the four programs, ES.BAT
   and the :exit label's DATA\ADDR.BAT. See Herculan/docs/es1/shell/launcher.md, "The installer's ES.BAT".
2. ESMD.iso's INSTALL\ENGLISH\INSTALL.SCR, its :maxInst branch. The script refuses an install without VOL\SIMSOUND.VOL
   and picks Maximum when VOL\SIMVOL0.VOL and VOL\ZONES.VOL are there, which step 1 leaves; DATA\ADDR.BAT being there
   skips the floppy-upgrade lines. It copies BAR, DATA, SOS\DRUM32.DIG, TAPES\DEMO?.TAP, eight archives (SIMVOICE and
   SPEECH only when missing), INSTALL\ENGLISH into INSTALL, STUFF into the root and the four programs, and rewrites
   ES.BAT with the same lines. See Herculan/docs/es1/formats/bst-battle-sets.md, "The expansion".
3. RESOURCE.CFG (from the base disc's STUFF, untouched by the expansion) as SOUNDSET and ADDRES leave it, with the
   values Herculan.Es1's Es1Installer.SoundSettings and ResourceCfg choose: a Sound Blaster 16 at 220, IRQ 7, DMA 1,
   FM music at 388, and [FlicPlayer] pathFlic=D:\flic\. The CD drive (the scripts' %2) is D. Nothing on either disc is
   run: SOUNDSET, ADDRES and SETPREF are not reproduced beyond that.

Usage: es1_build_expansion_install.py [BASE_ISO] [EXPANSION_ISO] [OUT]
  defaults: ISOs/Metaltech Earthsiege & Expansion Pack/ESCD_SO.iso and ESMD.iso, and ES1Expansion, at the repo root.
  Deletes OUT and builds it again. Refuses OUT when it is the user's ES1 folder, or when a folder anywhere in it holds
  a career's files (CAR_<n>.CAR or .MEC): move those out first, or give another OUT.
"""
import fnmatch
import os
import re
import shutil
import sys

sys.path.insert(0, os.path.dirname(__file__))
from iso9660 import Iso  # noqa: E402

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
DISCS = os.path.join(REPO_ROOT, "ISOs", "Metaltech Earthsiege & Expansion Pack")
DEFAULT_BASE = os.path.join(DISCS, "ESCD_SO.iso")
DEFAULT_EXPANSION = os.path.join(DISCS, "ESMD.iso")
DEFAULT_OUT = os.path.join(REPO_ROOT, "ES1Expansion")
PROTECTED = os.path.join(REPO_ROOT, "ES1")

CD = "D"
PROGRAMS = ["GO.EXE", "DBSIM.EXE", "DETECT.EXE", "ESCD.EXE"]

# (folder on the disc, pattern, folder under the install), in the script's order; a later copy replaces an earlier one.
BASE_COPIES = [
    ("CAR", "*.*", "CAR"), ("DATA", "*.*", "DATA"), ("SOS", "*.*", "SOS"), ("SSET", "*.*", "SSET"),
    ("TAPES", "*.*", "TAPES"), ("VOL", "*.VOL", "VOL"), ("INSTALL", "*.*", "INSTALL"),
    ("INSTALL/HDSTUFF", "*.*", "INSTALL"), ("STUFF", "*.*", ""),
] + [("", name, "") for name in PROGRAMS]

EXPANSION_ARCHIVES = ["SIMLANG.VOL", "SIMPATCH.VOL", "PSHELL0.VOL", "PSHELL1.VOL", "PSHELL2.VOL", "PZONES.VOL",
                      "PZONES1.VOL", "PSPEECH.VOL"]
EXPANSION_COPIES = [
    ("BAR", "*.*", "BAR"), ("DATA", "*.*", "DATA"), ("SOS", "DRUM32.DIG", "SOS"), ("TAPES", "DEMO?.TAP", "TAPES"),
] + [("VOL", name, "VOL") for name in EXPANSION_ARCHIVES] + [
    ("INSTALL/ENGLISH", "*.*", "INSTALL"), ("STUFF", "*.*", ""),
] + [("", name, "") for name in PROGRAMS]
EXPANSION_IF_MISSING = ["SIMVOICE.VOL", "SPEECH.VOL"]

ES_BAT = f"@echo off\r\nmode co80\r\nset ALT_DRIVE={CD}:\r\nset PREFER_ALT=\r\nescd\r\n"
ADDR_BAT = f"@echo off \r\ninstall\\addres FlicPlayer pathFlic \\flic\\ {CD} resource.cfg \r\n"

SOUND_SETTINGS = [("SoundFX", "Driver#", "E015"), ("SoundFX", "DMA", "1"), ("SoundFX", "IRQ", "7"),
                  ("SoundFX", "PortAddress", "220"), ("Music", "Driver#", "A002"), ("Music", "PortAddress", "388")]


def files_in(iso, folder):
    """The files directly in a disc folder, by name, as COPY lists them."""
    entry = iso.lookup(folder) if folder else iso.root
    return sorted((e for e in iso.listdir(entry) if not e["dir"]), key=lambda e: e["name"].upper())


def write(path, data):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as out:
        out.write(data)


def dos_match(name, pattern):
    """DOS wildcards: name and extension matched apart, so *.* takes a file with no extension (STUFF\\M1)."""
    stem, _, ext = name.upper().partition(".")
    pattern_stem, _, pattern_ext = pattern.upper().partition(".")
    return fnmatch.fnmatchcase(stem, pattern_stem) and fnmatch.fnmatchcase(ext, pattern_ext)


def copy(iso, folder, pattern, into, out_root):
    matched = [e for e in files_in(iso, folder) if dos_match(e["name"], pattern)]
    if not matched:
        raise FileNotFoundError(f"{folder or '(root)'}\\{pattern} matches nothing on the disc")
    for e in matched:
        write(os.path.join(out_root, into, e["name"]), iso.read(e))
    return len(matched)


def resource_cfg(text):
    """Es1Installer.ResourceCfg: EOF marks and trailing blank lines dropped, the sound values set, pathFlic appended."""
    lines = text.replace("\x1a", "").replace("\r\n", "\n").split("\n")
    while lines and not lines[-1].strip():
        lines.pop()
    section = ""
    for i, raw in enumerate(lines):
        line = raw.strip()
        if line.startswith("[") and line.endswith("]"):
            section = line[1:-1]
            continue
        equals = line.find("=")
        if equals <= 0:
            continue
        key = line[:equals].strip()
        for s, k, value in SOUND_SETTINGS:
            if s.lower() == section.lower() and k.lower() == key.lower():
                lines[i] = f"{key}={value}"
    lines += ["", "[FlicPlayer]", f"pathFlic={CD}:\\flic\\"]
    return "\r\n".join(lines) + "\r\n"


def career_files(root):
    """The careers' files at any depth under a folder. A folder that cannot be listed raises rather than being passed over."""
    def fail(error):
        raise error

    return sorted(os.path.join(folder, name) for folder, _, names in os.walk(root, onerror=fail) for name in names
                  if re.fullmatch(r"CAR_\d+\.(CAR|MEC)", name, re.IGNORECASE))


def main():
    base_path = sys.argv[1] if len(sys.argv) > 1 else DEFAULT_BASE
    expansion_path = sys.argv[2] if len(sys.argv) > 2 else DEFAULT_EXPANSION
    out_root = os.path.abspath(sys.argv[3] if len(sys.argv) > 3 else DEFAULT_OUT)
    if os.path.normcase(out_root) == os.path.normcase(PROTECTED):
        sys.exit(f"Refusing to write into {PROTECTED}.")

    if os.path.exists(out_root):
        careers = career_files(out_root)
        if careers:
            sys.exit("\n  ".join([f"Refusing to delete {out_root}: it holds careers.", *careers]))
        shutil.rmtree(out_root)

    base = Iso(base_path)
    count = sum(copy(base, folder, pattern, into, out_root) for folder, pattern, into in BASE_COPIES)
    write(os.path.join(out_root, "ES.BAT"), ES_BAT.encode("latin-1"))
    write(os.path.join(out_root, "DATA", "ADDR.BAT"), ADDR_BAT.encode("latin-1"))
    print(f"base: {count} files from {os.path.basename(base_path)}")

    vol = os.path.join(out_root, "VOL")
    for required in ["SIMSOUND.VOL", "SIMVOL0.VOL", "ZONES.VOL"]:
        if not os.path.exists(os.path.join(vol, required)):
            sys.exit(f"The base install has no VOL\\{required}: the expansion's script would not take its Maximum branch.")

    expansion = Iso(expansion_path)
    write(os.path.join(out_root, "ES.BAT"), ES_BAT.encode("latin-1"))
    count = sum(copy(expansion, folder, pattern, into, out_root) for folder, pattern, into in EXPANSION_COPIES)
    for name in EXPANSION_IF_MISSING:
        if not os.path.exists(os.path.join(vol, name)):
            count += copy(expansion, "VOL", name, "VOL", out_root)
    print(f"expansion: {count} files from {os.path.basename(expansion_path)}")

    resource = os.path.join(out_root, "RESOURCE.CFG")
    with open(resource, "rb") as f:
        text = f.read().decode("latin-1")
    write(resource, resource_cfg(text).encode("latin-1"))
    print(f"{out_root}: done")


if __name__ == "__main__":
    main()
