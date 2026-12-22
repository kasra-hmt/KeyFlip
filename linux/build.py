#!/usr/bin/env python3
"""Build a noarch Debian package and portable archive from this checkout."""
import argparse
import hashlib
from pathlib import Path
import shutil
import subprocess
import tarfile
import tempfile
import zipfile
from updates import VERSION

HERE = Path(__file__).resolve().parent
APP = f"KeyFlip-Linux-{VERSION}"
EXT = "keyflip@kasra-hmt.github.io"
DESKTOP = "io.github.kasra_hmt.KeyFlip.desktop"
MODULES = ("keyflip.py", "updates.py", "editor.py", "window.py", "keyflip_core.py", "x11keys.py", "x11paste.py",
           "extra-fa.txt", "extra-en.txt")
CONTROL = """Package: keyflip
Version: {version}-1
Architecture: all
Section: utils
Priority: optional
Maintainer: KeyFlip <keyflip@localhost>
Homepage: https://github.com/kasra-hmt/KeyFlip
Depends: python3 (>= 3.9), python3-gi, gir1.2-gtk-3.0, gir1.2-atspi-2.0, at-spi2-core, python3-xlib, libx11-6, libxkbcommon0, xkb-data, ca-certificates, pkexec | policykit-1
Description: Fix text typed with the wrong Persian or English keyboard layout
 Correct a selection or current line offline with F10 or Ctrl+Alt+K.
 Preview offline Persian and English writing suggestions with F11.
 Includes X11 shortcuts and an optional GNOME Shell extension for Wayland.
"""


def copy(src, dest, mode=0o644):
    dest.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(src, dest)
    dest.chmod(mode)


def files(dst, launcher):
    for name in MODULES:
        copy(HERE / name, dst / name)
    # Keep the portable file list compatible with earlier updaters.
    rules = (HERE.parent / "data/writing.tsv").read_text(encoding="utf-8-sig")
    core = dst / "keyflip_core.py"
    source = core.read_text(encoding="utf-8")
    marker = "_WRITING_RULES = None"
    if source.count(marker) != 1:
        raise ValueError("Missing writing rules marker")
    core.write_text(source.replace(marker, "_WRITING_RULES = " + repr(rules)), encoding="utf-8")
    for name in ("en.txt", "fa.txt", "ATTRIBUTION.txt"):
        copy(HERE.parent / "data" / name, dst / "data" / name)
    copy(HERE / "keyflip", launcher, 0o755)
    copy(HERE / "README.md", dst / "README.md")
    copy(HERE.parent / "KeyFlip-Sample.txt", dst / "KeyFlip-Sample.txt")


def extension(dst, portable):
    for file in ("extension.js", "metadata.json", "schemas/org.gnome.shell.extensions.keyflip.gschema.xml"):
        copy(HERE / "gnome" / file, dst / file)
    subprocess.run(["glib-compile-schemas", "--strict", dst / "schemas"], check=True)
    with zipfile.ZipFile(portable / "KeyFlip-GNOME.zip", "w", zipfile.ZIP_DEFLATED) as z:
        for item in sorted(dst.rglob("*")):
            if item.is_file():
                z.write(item, item.relative_to(dst))


def archive_info(info):
    info.uid = info.gid = 0
    info.uname = info.gname = "root"
    return info


def build(base, output):
    output.mkdir(parents=True, exist_ok=True)
    deb, portable = base / "deb", base / APP
    files(deb / "usr/share/keyflip", deb / "usr/bin/keyflip")
    files(portable, portable / "keyflip")
    copy(HERE / DESKTOP, deb / "usr/share/applications" / DESKTOP)
    copy(HERE.parent / "data/ATTRIBUTION.txt", deb / "usr/share/doc/keyflip/copyright")
    extension(deb / "usr/share/gnome-shell/extensions" / EXT, portable)
    (deb / "DEBIAN").mkdir()
    (deb / "DEBIAN/control").write_text(CONTROL.format(version=VERSION), encoding="utf-8")
    for path in base.rglob("*"):
        if path.is_dir():
            path.chmod(0o755)
        elif path.name != "keyflip":
            path.chmod(0o644)
    package = output / f"keyflip_{VERSION}-1_all.deb"
    archive = output / (APP + ".tar.gz")
    subprocess.run(["dpkg-deb", "--root-owner-group", "-Zxz", "--build", deb, package], check=True)
    with tarfile.open(archive, "w:gz") as tar:
        tar.add(portable, arcname=APP, filter=archive_info)
    hashes = "".join(hashlib.sha256(file.read_bytes()).hexdigest() + "  " + file.name + "\n"
                     for file in (package, archive))
    (output / "SHA256SUMS").write_text(hashes, encoding="ascii")
    print(hashes, end="")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", type=Path, default=HERE / "dist")
    args = parser.parse_args()
    with tempfile.TemporaryDirectory(prefix="keyflip-") as directory:
        build(Path(directory), args.out.resolve())
