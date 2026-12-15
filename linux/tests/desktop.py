"""Run only with xvfb-run -a ... dbus-run-session -- python3 tests/desktop.py."""
import os
import subprocess as sp
import sys
from contextlib import contextmanager
from time import sleep, monotonic

from test_core import LINUX, sample
from editor import Atspi, GLib, Unavailable, children, capture, contents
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


def click(label):
    def locate():
        queue = list(children(Atspi.get_desktop(0)))
        while queue:
            node = queue.pop()
            if node.get_role() == Atspi.Role.PUSH_BUTTON and node.get_name() == label:
                return node
            queue.extend(children(node))
    button = wait(locate)
    assert Atspi.Action.do_action(button, 0)
    sleep(0.45)


def tests(program):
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
            key("F10")
            wait(lambda: keyboard.group() == 0)
            key("s")
            assert capture().text == "اول\nsghl o,f isjdss\nlast\nاثممخ"
            print("PASS line, XKB group changes, physical S in both directions")
        with field("entry"):
            assert wait(capture).part == "sghl"
            key("F10")
            wait(lambda: capture().text == "hi سلام and more")
            assert keyboard.group() == 1
            assert keyboard.switch("us")
            print("PASS selection, original prefix and suffix")
        with field("draft", value=sample()[0]):
            original, _, expected = sample()
            d = wait(capture)
            assert d.text == original
            key("Control_L", "F10")
            click("انصراف")
            assert contents(d.node) == original
            key("Control_L", "Alt_L", "space")
            click("اعمال تغییرها")
            wait(lambda: contents(d.node) == expected)
            assert keyboard.group() == 0
            print("PASS 30 lines, cancel Ctrl+F10, apply Ctrl+Alt+Space, 6 corrections")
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
                d.replace("سلام", after_review=True)
            except Unavailable:
                assert contents(d.node) == "hi x and more"
                print("PASS stale review rejected")
            else:
                raise AssertionError("Expected stale draft rejection")
    with field("entry"):
        result = sp.run([*program, "--shell-flip"], timeout=5, capture_output=True, check=True)
        assert result.stdout.strip() == b"ir"
        assert capture().text == "hi سلام and more"
        print("PASS one-shot command and GNOME destination reply")
    import gi
    gi.require_version("Gdk", "3.0")
    gi.require_version("Gtk", "3.0")
    from gi.repository import Gdk, Gtk
    from unittest.mock import patch
    from x11paste import Paste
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
