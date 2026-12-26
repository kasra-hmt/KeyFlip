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
    modes.add_argument("--doctor", action="store_true", help="run the installed Linux diagnostics")
    modes.add_argument("--stdin", action="store_true", help="convert standard input to standard output")
    modes.add_argument("--shell-flip", action="store_true", help=argparse.SUPPRESS)
    modes.add_argument("--self-check", action="store_true", help=argparse.SUPPRESS)
    parser.add_argument("--shell-selection", action="store_true", help=argparse.SUPPRESS)
    parser.add_argument("--target-pid", type=int, help=argparse.SUPPRESS)
    parser.add_argument("--from-fa", action="store_true", help="prefer Persian input for ties")
    parser.add_argument("--winkeys", action="store_true", help="use Persian (Windows) instead of Persian")
    parser.add_argument("--version", action="version", version=f"KeyFlip {VERSION} • Linux")
    args = parser.parse_args()
    if args.doctor:
        doctor = "/usr/bin/keyflip-doctor"
        if os.access(doctor, os.X_OK):
            os.execv(doctor, [doctor])
        sys.exit("Install the Debian package for keyflip-doctor. Check AT-SPI and the GNOME extension.")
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
        from keyflip_core import scan
        ok = Layout().flip("sghl")[0] == "سلام" and scan("sghl", Layout())
        return 0 if ok else 1
    GLib.set_prgname("keyflip")
    if not Gtk.init_check()[0]:
        if args.shell_flip:
            print("error:display", flush=True)
            return 1
        sys.exit("Open KeyFlip in your Linux desktop session or use --stdin.")
    from window import App, action, message
    x11 = (os.environ.get("XDG_SESSION_TYPE", "").lower() != "wayland"
           and "X11" in type(Gdk.Display.get_default()).__name__)
    if args.flip or args.shell_flip:
        keyboard = None
        try:
            if x11 and not args.shell_flip:
                from x11keys import Keyboard
                keyboard = Keyboard()
            return action(keyboard, args)
        except Exception:
            if args.shell_flip:
                print('error:runtime', flush=True)
            else:
                message('سرویس دسترس‌پذیری و نصب KeyFlip را بررسی کن.')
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
