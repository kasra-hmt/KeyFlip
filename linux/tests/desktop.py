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
    for sym, mods, name in [(XK.XK_F10, 0, "F10"), (XK.XK_k, X.ControlMask | X.Mod1Mask, "Ctrl+Alt+K"),
                            (XK.XK_F11, 0, "F11")]:
        code = server.keysym_to_keycode(sym)
        root.grab_key(code, mods, False, X.GrabModeAsync, X.GrabModeAsync)
        server.sync()
        tracker = Keyboard()
        try:
            assert tracker.grab(lambda: None, lambda: None) == [name]
            assert len(tracker.bindings) == 2
            root.ungrab_key(code, mods)
            server.sync()
            assert not tracker.retry() and not tracker.retry()
            assert len(tracker.bindings) == 3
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
        assert not tracker.grab(lambda: calls.append(False), lambda: calls.append(True))
        assert set(tracker.bindings.values()) == {"F10", "Ctrl+Alt+K", "F11"}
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


def writer(app):
    def items(parent):
        for obj in children(parent):
            yield obj
            yield from items(obj)

    def open_writer():
        key("F11")
        sp.run(["xdotool", "search", "--sync", "--onlyvisible", "--name", "KeyFlip · F11",
                "windowfocus"], check=True, timeout=5)
        desktop = Atspi.get_desktop(0)
        client = wait(lambda: next((c for c in children(desktop) if c.get_process_id() == app.pid), None))
        panel = wait(lambda: next((c for c in children(client) if c.get_name() == "KeyFlip · F11"), None))
        return {obj.get_name(): obj for obj in items(panel) if obj.get_name()}

    def apply(fields):
        Atspi.Action.do_action(fields["جایگزینی متن"], 0)
        # Xvfb has no window manager. Emulate normal focus restoration.
        sleep(0.1)
        sp.run(["xdotool", "search", "--onlyvisible", "--name", "^KeyFlip fixture$",
                "windowfocus"], check=True, timeout=5)

    value = "Please check teh report.\nلطفا گزارش رو بفرست."
    with field("draft", value=value):
        before = wait(capture)
        fields = open_writer()
        assert contents(fields["Source"]) == value
        assert contents(fields["Suggestion"]) == "Please check the report.\nلطفاً گزارش رو بفرست."
        assert contents(before.node) == value
        key("Escape")
        assert contents(before.node) == value
    with field("writing"):
        before = wait(capture)
        assert before.part == "teh"
        fields = open_writer()
        assert contents(fields["Source"]) == "teh"
        Atspi.EditableText.set_text_contents(fields["Suggestion"], "the")
        apply(fields)
        wait(lambda: contents(before.node) == "hi the and more")
        assert keyboard.group() == 0
    with field("draft", value=value):
        before = wait(capture)
        fields = open_writer()
        Atspi.Action.do_action(fields["رسمی"], 0)
        expected = "Please check the report.\nلطفاً گزارش را ارسال کنید."
        wait(lambda: contents(fields["Suggestion"]) == expected)
        apply(fields)
        wait(lambda: contents(before.node) == expected)
    with field("draft", value=value):
        before = wait(capture)
        fields = open_writer()
        Atspi.EditableText.set_text_contents(before.node, "new draft")
        apply(fields)
        sleep(0.5)
        assert contents(before.node) == "new draft"
        Atspi.Action.do_action(fields["انصراف"], 0)
    with field("password"):
        fields = open_writer()
        assert not contents(fields["Source"]) and not contents(fields["Suggestion"])
        key("Escape")
    print("PASS F11 preview, cancel, edited selection, formal multiline, stale guard and password isolation")


def tests(program):
    conflict()
    focus_change()
    with process([*program, "--background"]) as app:
        sleep(0.75)
        assert app.poll() is None
        writer(app)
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
    from x11paste import Paste
    paste = Paste(keyboard)
    for sym in (XK.XK_F10, XK.XK_k, XK.XK_F11):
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
