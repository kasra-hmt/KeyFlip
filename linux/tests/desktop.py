"""Run only with xvfb-run -a ... dbus-run-session -- python3 tests/desktop.py."""
import os
import subprocess as sp
import sys
from contextlib import contextmanager
from time import sleep, monotonic

from test_core import LINUX, sample
from editor import Atspi, GLib, Unavailable, capture, children, contents
from x11keys import Keyboard, X, XK, display
from Xlib.ext import xtest


def wait(fn, timeout=5):
    deadline = monotonic()+timeout
    error = None
    while monotonic() < deadline:
        try:
            value = fn()
            if value:
                return value
        except (Unavailable, GLib.Error) as exc:
            error = exc
        sleep(0.06)
    raise AssertionError(f"Timeout waiting for {fn}: {error}")


@contextmanager
def process(command, value=None):
    child = sp.Popen(command, stdin=sp.PIPE if value else sp.DEVNULL)
    try:
        if value:
            child.stdin.write(value.encode())
            child.stdin.close()
        yield child
    finally:
        child.terminate()
        child.wait(timeout=4)


@contextmanager
def field(*args, value=None):
    with process([sys.executable, str(LINUX / "tests/field.py"), *args], value):
        sp.run(["xdotool", "search", "--sync", "--onlyvisible", "--name", "^KeyFlip fixture$",
                "windowfocus"], check=True, timeout=6)
        sleep(0.32)
        yield


def key(*names):
    codes = [server.keysym_to_keycode(XK.string_to_keysym(n)) for n in names]
    for code in codes:
        xtest.fake_input(server, X.KeyPress, code)
    for code in reversed(codes):
        xtest.fake_input(server, X.KeyRelease, code)
    server.sync()
    sleep(0.38)


def conflict():
    root = server.screen().root
    for sym, mods, name in [(XK.XK_F10, 0, "F10"), (XK.XK_k, X.ControlMask | X.Mod1Mask, "Ctrl+Alt+K")]:
        code = server.keysym_to_keycode(sym)
        root.grab_key(code, mods, False, X.GrabModeAsync, X.GrabModeAsync)
        server.sync()
        tracker = Keyboard()
        try:
            assert tracker.grab(lambda: None) == [name]
            assert len(tracker.bindings) == 1
            root.ungrab_key(code, mods)
            server.sync()
            assert not tracker.retry() and not tracker.retry()
            assert len(tracker.bindings) == 2
        finally:
            tracker.close()
    print("PASS X11 simultaneous shortcuts, independent conflicts and recovery")


def focus_change():
    # Dispatch the keypress now, switch windows before the delayed callback,
    # then run the main loop. No scheduler timing guesses are needed.
    tracker = Keyboard()
    root = server.screen().root
    windows = [root.create_window(0, 0, 10, 10, 0, X.CopyFromParent) for _ in range(2)]
    calls = []
    try:
        for window in windows:
            window.map()
        assert not tracker.grab(lambda: calls.append(False))
        assert set(tracker.bindings.values()) == {"F10", "Ctrl+Alt+K"}
        assert all(code != server.keysym_to_keycode(XK.XK_F11) for code, _ in tracker.bindings)
        code = server.keysym_to_keycode(XK.XK_F10)
        assert (code, X.ShiftMask) not in tracker.bindings
        for change in (True, False):
            windows[0].set_input_focus(X.RevertToParent, X.CurrentTime)
            for event in (X.KeyPress, X.KeyRelease):
                xtest.fake_input(server, event, code)
            server.sync()
            tracker.conn.sync()
            tracker.events()
            if change:
                windows[1].set_input_focus(X.RevertToParent, X.CurrentTime)
                server.sync()
            loop = GLib.MainLoop()
            GLib.timeout_add(350, loop.quit)
            loop.run()
            assert calls == ([] if change else [False])
    finally:
        tracker.close()
        for window in windows:
            window.destroy()
        server.sync()
    print("PASS F10 cancelled on window change and delivered on stable focus")


def tests(program):
    conflict()
    focus_change()
    with process([*program, "--background"]) as app:
        sleep(0.75)
        assert app.poll() is None
        with field():
            before = wait(capture)
            assert before.part == "sghl o,f isjd"
            key("F10")
            wait(lambda: capture().part == "سلام خوب هستی")
            assert keyboard.group() == 1
            key("s")
            assert capture().part == "سلام خوب هستیس"
        with field("draft", value="اثممخ صخقمی"):
            assert wait(capture).text == "اثممخ صخقمی"
            key("F10")
            wait(lambda: keyboard.group() == 0)
            key("s")
            assert capture().text == "hello worlds"
            print("PASS line, XKB group changes, physical S in both directions")
        for source, expected in (
            ("برو برام اطلاعتشو رو درار و دخفثس رو هم پیدا کن", "برو برام اطلاعتشو رو درار و notes رو هم پیدا کن"),
            ("sghl systemctl status o,f", "سلام systemctl status خوب"),
        ):
            with field("draft", value=source):
                assert wait(capture).text == source
                key("F10")
                wait(lambda: capture().text == expected)
                assert keyboard.group() == 1
                key("F10")
                assert capture().text == expected
                assert keyboard.switch("us")
        print("PASS mixed Persian and commands, repeated F10 unchanged")
        with field("draft", value="SGHL hF"):
            assert wait(capture).text == "SGHL hF"
            key("Caps_Lock")
            try:
                key("F10")
                wait(lambda: capture().text == "سلام آب")
                assert keyboard.root.query_pointer().mask & X.LockMask
            finally:
                key("Caps_Lock")
            assert keyboard.switch("us")
            print("PASS Caps Lock and intentional Shift")
        with field("entry"):
            assert wait(capture).part == "sghl"
            key("F10")
            wait(lambda: capture().text == "hi سلام and more")
            assert keyboard.group() == 1
            assert keyboard.switch("us")
            print("PASS selection, original prefix and suffix")
        for chord in [("F10",), ("Control_L", "Alt_L", "k")]:
            with field("entry"):
                assert wait(capture).part == "sghl"
                key(*chord)
                wait(lambda: capture().text == "hi سلام and more")
                assert keyboard.group() == 1
            with field("draft", value="اثممخ صخقمی"):
                assert wait(capture).part == "اثممخ صخقمی"
                key(*chord)
                wait(lambda: capture().text == "hello world")
                assert keyboard.group() == 0
            with field("draft", value=sample()[0]):
                original, _, expected = sample()
                d = wait(capture)
                assert d.text == original
                key("Control_L", "a")
                wait(lambda: capture().selected)
                key(*chord)
                wait(lambda: contents(d.node) == expected)
                assert keyboard.switch("us")
            print("PASS", chord, "selection, line, XKB switch and 30-line automatic correction")
        # A page with a final blank line must not require Select All.
        for vector in (LINUX.parent / "tests/pages.tsv").read_text(encoding="utf-8-sig").splitlines():
            count, row, output = vector.split("\t")
            source, expected = (row+"\n") * int(count), (output+"\n") * int(count)
            with field("draft", value=source):
                draft = wait(lambda: capture(allow_empty_line=True))
                assert not draft.selected and draft.text == source
                key("F10")
                wait(lambda: contents(draft.node) == expected, timeout=12)
                assert keyboard.switch("us")
        page = "sghl nkdh\n" * 50
        with field("draft", value=page):
            draft = wait(lambda: capture(allow_empty_line=True))
            Atspi.Text.add_selection(draft.node, 0, 4)
            wait(lambda: capture().selected)
            key("F10")
            wait(lambda: contents(draft.node) == "سلام" + page[4:])
            assert keyboard.switch("us")
        with field("draft", value="Hello world\n" + page + "sghl"):
            draft = wait(capture)
            key("F10")
            wait(lambda: contents(draft.node) == "Hello world\n" + page + "سلام")
            assert keyboard.switch("us")
        print("PASS one F10 full pages 30-300 lines, blank ending, explicit selection and mixed page")
        with field("password"):
            try:
                capture()
            except Unavailable:
                print("PASS password field skipped")
            else:
                raise AssertionError("Password field was not skipped")
        with field("limited"):
            d = wait(capture)
            try:
                d.replace("سلام")
            except Unavailable:
                assert contents(d.node) == d.text
                print("PASS partial insertion rolled back")
            else:
                raise AssertionError("Expected length limit")
        with field("entry"):
            d = wait(capture)
            key("x")
            try:
                d.replace("سلام")
            except Unavailable:
                assert contents(d.node) == "hi x and more"
                print("PASS stale edit rejected")
            else:
                raise AssertionError("Expected stale draft rejection")
    with field("entry"):
        draft = wait(capture)
        try:
            capture(target_pid=os.getpid())
        except Unavailable:
            assert contents(draft.node) == draft.text
        else:
            raise AssertionError("Wrong GNOME target accepted")
        result = sp.run([*program, "--shell-flip", "--target-pid", str(draft.node.get_process_id())],
                        timeout=5, capture_output=True, check=True)
        assert result.stdout.strip() == b"ir"
        assert capture().text == "hi سلام and more"
        print("PASS one-shot command and GNOME destination reply")
    import gi
    gi.require_version("Gdk", "3.0")
    gi.require_version("Gtk", "3.0")
    from gi.repository import Gdk, Gtk
    from unittest.mock import patch
    # Synthetic browser-like field with Text but no EditableText.
    from x11paste import Paste
    from types import SimpleNamespace
    import io
    import json
    from window import action
    with field("entry"):
        d = wait(capture)
        args = SimpleNamespace(shell_flip=True, shell_selection=True, target_pid=d.node.get_process_id(),
                               winkeys=False, from_fa=False)
        out = io.StringIO()
        out.fileno = lambda: 1
        with patch("window.capture", return_value=d), patch("window.sys.stdout", out), \
                patch("window.stat.S_ISFIFO", return_value=True), \
                patch.object(Atspi.Accessible, "get_interfaces", return_value=["Text"]):
            assert action(None, args) == 0
            assert json.loads(out.getvalue().split(":", 1)[1]) == ["sghl", "سلام", "ir"]
        assert contents(d.node) == d.text
    for name in ("password", "entry"):
        with field(name) as _:
            pid = os.getpid() if name == "entry" else None
            argv = [*program, "--shell-flip"]
            if pid:
                argv.extend(["--target-pid", str(pid)])
            result = sp.run(argv, capture_output=True, timeout=7)
            expected = b"error:no-app" if pid else b"error:protected"
            assert result.returncode == 1 and result.stdout.strip() == expected, result
            assert not result.stderr
    print("PASS GNOME guarded browser handoff, protected input and wrong PID diagnostics")
    paste = Paste(keyboard)
    for sym in (XK.XK_F10, XK.XK_k):
        code = server.keysym_to_keycode(sym)
        xtest.fake_input(server, X.KeyPress, code)
        server.sync()
        try:
            assert paste.pressed()
            try:
                paste.chord("Shift_L", "End")
            except Unavailable:
                pass
            else:
                raise AssertionError("Shift+End while trigger held")
        finally:
            xtest.fake_input(server, X.KeyRelease, code)
            server.sync()
    print("PASS no synthetic Shift while F10 or K held")
    board = Gtk.Clipboard.get(Gdk.SELECTION_CLIPBOARD)
    board.set_text("keep this", -1)
    Gdk.Display.get_default().sync()
    for fields, replacement, expected in [
        ((), "سلام خوب هستی", "اول\nسلام خوب هستی\nlast\nاثممخ"),
        (("entry",), "سلام", "hi سلام and more"),
    ]:
        with field(*fields):
            d = wait(capture)
            with patch.object(Atspi.EditableText, "insert_text", return_value=False):
                assert d.replace(replacement, paste=Paste(keyboard))
            assert contents(d.node) == expected
            assert board.wait_for_text() == "keep this"
    print("PASS rejected direct edit, X11 paste for line and selection, clipboard restored")


if __name__ == "__main__":
    if os.environ.get("KEYFLIP_TEST_XVFB") != "1":
        sys.exit("Run in a private virtual X display. See README.")
    Atspi.init()
    sp.run(["setxkbmap", "-layout", "us,ir"], check=True)
    keyboard = Keyboard()
    assert keyboard.switch("us")
    server = display.Display()
    tests(sys.argv[1:] or [sys.executable, str(LINUX / "keyflip.py")])
    keyboard.close()
    server.close()
