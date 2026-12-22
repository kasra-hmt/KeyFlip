"""KeyFlip for Linux. Command line can also run without a display."""
import argparse
import os
import sys
from keyflip_core import Layout
from updates import VERSION


def main():
    parser = argparse.ArgumentParser(description="KeyFlip • Persian ↔ English")
    modes = parser.add_mutually_exclusive_group()
    modes.add_argument("--background", action="store_true", help="start hidden on X11")
    modes.add_argument("--flip", action="store_true", help="convert selection or current line once")
    modes.add_argument("--compose", action="store_true", help="preview offline writing suggestions")
    modes.add_argument("--stdin", action="store_true", help="convert standard input to standard output")
    modes.add_argument("--shell-flip", action="store_true", help=argparse.SUPPRESS)
    modes.add_argument("--self-check", action="store_true", help=argparse.SUPPRESS)
    parser.add_argument("--target-pid", type=int, help=argparse.SUPPRESS)
    parser.add_argument("--from-fa", action="store_true", help="prefer Persian input for ties")
    parser.add_argument("--winkeys", action="store_true", help="use Persian (Windows) instead of Persian")
    parser.add_argument("--version", action="version", version=f"KeyFlip {VERSION} • Linux")
    args = parser.parse_args()
    if args.stdin:
        sys.stdout.write(Layout(args.winkeys).flip(sys.stdin.read(), args.from_fa)[0])
        return 0
    import gi
    gi.require_version("Gtk", "3.0")
    gi.require_version("Gdk", "3.0")
    from gi.repository import Gtk, Gdk, GLib
    if args.self_check:
        import window
        import x11keys
        from keyflip_core import scan, write_suggestion
        ok = Layout().flip("sghl")[0] == "سلام" and scan("sghl", Layout())
        return 0 if ok and write_suggestion("Please check teh file.")[0] == "Please check the file." else 1
    GLib.set_prgname("keyflip")
    if not Gtk.init_check()[0]:
        sys.exit("Open KeyFlip in your Linux desktop session or use --stdin.")
    from window import App, action, compose, message
    x11 = (os.environ.get("XDG_SESSION_TYPE", "").lower() != "wayland"
           and "X11" in type(Gdk.Display.get_default()).__name__)
    if args.flip or args.shell_flip or args.compose:
        keyboard = None
        try:
            if x11 and not args.shell_flip:
                from x11keys import Keyboard
                keyboard = Keyboard()
            if args.compose:
                compose(keyboard, args)
                return 0
            return action(keyboard, args)
        except Exception as exc:
            message(str(exc))
            return 1
        finally:
            if keyboard:
                keyboard.close()
    app = App(x11, args)
    status = app.run([])
    if app.restart:
        # Release the old GTK application and X11 grabs before re-entering the launcher.
        os.execv(sys.executable, [sys.executable, "-B", os.path.realpath(__file__),
                                 *(a for a in sys.argv[1:] if a != "--background")])
    return status


if __name__ == "__main__":
    sys.exit(main())
