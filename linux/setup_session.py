#!/usr/bin/python3 -I
"""User-session setup and diagnostics for the Debian package. Never read a text field."""
import argparse
import os
from pathlib import Path
import shutil
import subprocess
import sys

from gi.repository import Gio, GLib

UUID = "keyflip@kasra-hmt.github.io"
APP = "/usr/bin/keyflip"
INTERFACE = "org.gnome.desktop.interface"
SHELL = "org.gnome.shell"
EXT_PATH = Path("/usr/share/gnome-shell/extensions") / UUID


def settings(schema):
    src = Gio.SettingsSchemaSource.get_default()
    item = src.lookup(schema, True) if src else None
    return Gio.Settings.new_full(item, None, None) if item else None


def configure(interface, shell):
    """Preserve all other extensions. Never change the global extensions switch."""
    if interface and not interface.get_boolean("toolkit-accessibility"):
        if not interface.set_boolean("toolkit-accessibility", True):
            raise RuntimeError("دسترسی‌پذیری در تنظیمات سیستم قفل است.")
    if shell:
        for name, add in (("disabled-extensions", False), ("enabled-extensions", True)):
            items = shell.get_strv(name)
            if (UUID in items) != add:
                new = items + [UUID] if add else [x for x in items if x != UUID]
                if not shell.set_strv(name, new):
                    raise RuntimeError("تنظیم افزونه در این حساب قفل است.")
    Gio.Settings.sync()


def call(service, path, interface, method, args=None):
    bus = Gio.bus_get_sync(Gio.BusType.SESSION, None)
    return bus.call_sync(service, path, interface, method, args, None,
                         Gio.DBusCallFlags.NONE, 2500, None).unpack()[0]


def accessibility():
    try:
        return bool(call("org.a11y.Bus", "/org/a11y/bus", "org.a11y.Bus", "GetAddress"))
    except GLib.Error:
        return False


def extension():
    try:
        return call("org.gnome.Shell.Extensions", "/org/gnome/Shell/Extensions", "org.gnome.Shell.Extensions",
                    "GetExtensionInfo", GLib.Variant("(s)", (UUID,)))
    except GLib.Error:
        try:
            enabled = subprocess.check_output(["/usr/bin/gnome-extensions", "list", "--active"],
                                              timeout=4, stderr=subprocess.DEVNULL, text=True)
            if UUID in enabled.splitlines():
                return {"state": 1}
        except (OSError, subprocess.SubprocessError):
            pass
        return {}


def diagnose(session, gnome, apply, report):
    interface = settings(INTERFACE)
    shell = settings(SHELL) if session == "wayland" and gnome else None
    if apply:
        if session not in ("wayland", "x11") or not os.environ.get("DBUS_SESSION_BUS_ADDRESS"):
            raise RuntimeError("این دستور را در ترمینال داخل دسکتاپ اوبونتو اجرا کن.")
        if session == "wayland" and (not gnome or not shell):
            raise RuntimeError("برای این دسکتاپ، میان‌بر را دستی به keyflip --flip وصل کن.")
        if shell and not (EXT_PATH / "metadata.json").is_file():
            raise RuntimeError("افزونه پیدا نشد. بستهٔ دبیان را دوباره نصب کن.")
        configure(interface, shell)

    report("Session", session in ("wayland", "x11"), session + (" / GNOME" if gnome else ""))
    try:
        ok = subprocess.run([APP, "--self-check"], timeout=12, stdout=subprocess.DEVNULL,
                            stderr=subprocess.DEVNULL).returncode == 0
    except (OSError, subprocess.TimeoutExpired):
        ok = False
    report("KeyFlip", ok, "" if ok else "وابستگی‌ها را با نصب دوبارهٔ بسته بررسی کن.")
    path = shutil.which("keyflip")
    report("PATH", bool(path) and Path(path).resolve() == Path(APP),
           "نسخهٔ دیگری جلوتر از /usr/bin/keyflip است." if path else "دستور keyflip پیدا نشد.")
    if interface:
        report("Accessibility", interface.get_boolean("toolkit-accessibility"),
               "دسترسی‌پذیری را با keyflip-setup فعال کن.")
    report("AT-SPI bus", accessibility(), "از حساب خارج شو و دوباره وارد شو. بستهٔ at-spi2-core را بررسی کن.")
    if os.environ.get("GTK_A11Y") == "none" or os.environ.get("NO_AT_BRIDGE") == "1":
        report("Accessibility environment", False, "GTK_A11Y=none یا NO_AT_BRIDGE=1 فعال است.")
    if session == "x11":
        report("X11", True, "برنامهٔ KeyFlip را باز کن.")
        return
    if not shell:
        report("GNOME", False, "در Wayland غیر گنوم، میان‌بر را دستی به keyflip --flip وصل کن.")
        return
    info = extension()
    report("Extensions switch", not shell.get_boolean("disable-user-extensions"),
           "افزونه‌ها غیرفعال‌اند. کلید اصلی برنامهٔ Extensions را بررسی کن.")
    report("KeyFlip enabled", UUID in shell.get_strv("enabled-extensions") and
           UUID not in shell.get_strv("disabled-extensions"), "keyflip-setup را اجرا کن.")
    user_ext = Path(GLib.get_user_data_dir()) / "gnome-shell/extensions" / UUID
    if user_ext.exists():
        report("User extension", False, "افزونهٔ شخصی ممکن است نسخهٔ بسته را بپوشاند. راهنمای لینوکس را ببین.")
    report("KeyFlip active", info.get("state") == 1, "پس از خروج و ورود دوباره، افزونهٔ KeyFlip را بررسی کن.")
    if info.get("version"):
        import json
        expected = json.loads((EXT_PATH / "metadata.json").read_text())["version"]
        report("Extension version", info["version"] == expected, "نسخهٔ قبلی افزونه فعال است. خروج و ورود دوباره لازم است.")

def dialog(text, ask=False):
    import gi
    gi.require_version("Gtk", "3.0")
    from gi.repository import Gtk
    if not Gtk.init_check()[0]:
        print(text)
        return False
    win = Gtk.MessageDialog(text="KeyFlip", buttons=Gtk.ButtonsType.OK_CANCEL if ask else Gtk.ButtonsType.CLOSE)
    win.set_title("KeyFlip")
    win.format_secondary_text(text)
    result = win.run()
    win.destroy()
    while Gtk.events_pending():
        Gtk.main_iteration()
    return result == Gtk.ResponseType.OK


def main():
    apply = Path(sys.argv[0]).name == "keyflip-setup"
    parser = argparse.ArgumentParser(description="Configure KeyFlip" if apply else "Check KeyFlip")
    parser.add_argument("--gui", action="store_true")
    args = parser.parse_args()
    session = os.environ.get("XDG_SESSION_TYPE", "").lower()
    gnome = "gnome" in os.environ.get("XDG_CURRENT_DESKTOP", "").lower().split(":")
    if os.geteuid() == 0:
        sys.exit("Run this in your desktop session without sudo.")
    if args.gui and apply and not dialog("دسترسی‌پذیری برنامه‌ها را برای این حساب فعال می‌کند. در گنوم روی Wayland افزونهٔ KeyFlip را نیز فعال می‌کند. ادامه می‌دهی؟", True):
        return 1
    lines, problems = [], []

    def report(label, ok, detail):
        lines.append(("[OK] " if ok else "[!] ") + label)
        if not ok:
            problems.append(label)
        if detail and (not ok or label in ("Session", "X11")):
            lines.append(detail)

    try:
        diagnose(session, gnome, apply, report)
    except (RuntimeError, GLib.Error, OSError, ValueError) as exc:
        report("Setup", False, str(exc) if isinstance(exc, RuntimeError) else "وضعیت نشست قابل بررسی نبود.")
    if apply and session == "wayland" and gnome:
        lines.append("برای بارگذاری نسخهٔ جدید افزونه یک بار از حساب خارج شو و دوباره وارد شو.")
    if not problems:
        lines.append("در ویرایشگر متن sghl بنویس، آن را انتخاب کن و F10 بزن. نتیجه باید سلام باشد.")
    text = "\n".join(lines)
    if args.gui:
        dialog(text)
    else:
        print(text)
    return 0 if not problems or (apply and set(problems) <= {"KeyFlip active", "Extension version"}) else 1


if __name__ == "__main__":
    sys.exit(main())
