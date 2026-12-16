"""Exercise the built packages and a GTK update on an isolated X11 display."""
import hashlib
import json
import os
from pathlib import Path
import runpy
import subprocess
import sys
import tempfile
import time

LINUX = Path(__file__).resolve().parents[1]


def fixture(root, archive, version):
    sys.path.insert(0, str(root))
    import gi
    gi.require_version("Gtk", "3.0")
    from gi.repository import Gio, GLib
    import updates

    calls = []

    def fetch(url, limit):
        calls.append(url)
        if "api.github.com" in url:
            asset = dict(name=archive.name, state="uploaded", size=archive.stat().st_size,
                         digest="sha256:" + hashlib.sha256(archive.read_bytes()).hexdigest())
            return json.dumps([] if len(calls) == 1 else [
                dict(tag_name="v"+version, assets=[asset], draft=False, prerelease=False)
            ]).encode()
        assert url.endswith("/v"+version+"/"+archive.name+"?download=1")
        return archive.read_bytes()

    def click():
        app = Gio.Application.get_default()
        if app.updating:
            return True
        if not calls:
            buffer = app.view.get_buffer()
            buffer.set_text("unsaved")
            app.update_button.clicked()
            assert buffer.get_char_count() == 7 and not calls and not app.updating
            buffer.set_text("")
            app.update_button.clicked()
            return True
        assert app.window.get_sensitive() and "به‌روز است" in app.status.get_text()
        app.update_button.clicked()
        return False

    updates.fetch = fetch
    sys.argv = [str(root/"keyflip.py"), "--winkeys"]
    GLib.timeout_add(200, click)
    runpy.run_path(sys.argv[0], run_name="__main__")


def test(work):
    sys.path.insert(0, str(LINUX))
    import updates
    version = updates.VERSION
    deb = LINUX/"dist"/f"keyflip_{version}-1_all.deb"
    archive = LINUX/"dist"/f"KeyFlip-Linux-{version}.tar.gz"
    updates.check_package(deb, version)
    subprocess.run(["dpkg-deb", "-x", deb, work/"deb"], check=True)
    updates.check_app(work/"deb/usr/bin", version)
    print("PASS Debian metadata, extracted launcher and self-check", flush=True)

    root = work/"portable app"
    root.mkdir()
    updates.unpack(archive.read_bytes(), version, root)
    module = root/"updates.py"
    module.write_text(module.read_text().replace(f'VERSION = "{version}"', 'VERSION = "0.0.1"'))
    updates.check_app(root, "0.0.1")
    (root/"mine.txt").write_text("keep")
    proc = subprocess.Popen([sys.executable, "-B", __file__, root, archive, version])
    try:
        for _ in range(160):
            time.sleep(.15)
            assert proc.poll() is None, "GTK process exited"
            args = Path(f"/proc/{proc.pid}/cmdline").read_bytes().split(b"\0")
            if os.fsencode(root/"keyflip.py") in args and b"--winkeys" in args:
                if subprocess.run(["xdotool", "search", "--onlyvisible", "--all", "--pid", str(proc.pid),
                                   "--name", "^KeyFlip$"], stdout=subprocess.DEVNULL).returncode == 0:
                    break
        else:
            raise AssertionError("GTK did not restart")
        updates.check_app(root, version)
        assert (root/"mine.txt").read_text() == "keep"
        print("PASS GTK draft guard, no update, portable upgrade, relaunch and preserved files")
    finally:
        if proc.poll() is None:
            proc.terminate()
        proc.wait(timeout=5)


if __name__ == "__main__":
    if os.environ.get("KEYFLIP_TEST_XVFB") != "1":
        sys.exit("Run this test in an isolated Xvfb and session bus.")
    if len(sys.argv) > 1:
        fixture(Path(sys.argv[1]), Path(sys.argv[2]), sys.argv[3])
    else:
        with tempfile.TemporaryDirectory() as work:
            test(Path(work))
