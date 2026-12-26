"""GTK 3 status, offline correction and portable updates."""
from pathlib import Path
from threading import Thread
import os
import json
import stat
import subprocess
import sys
import updates

from gi.repository import Gtk, Gdk, GLib, Gio
from keyflip_core import Layout, span, page_result
from editor import capture, Unavailable, MAX_EDIT

VERT = Gtk.Orientation.VERTICAL


def message(text, parent=None):
    dialog = Gtk.MessageDialog(transient_for=parent, modal=True,
                               buttons=Gtk.ButtonsType.OK, text="KeyFlip")
    dialog.format_secondary_text(text)
    dialog.set_title("KeyFlip")
    dialog.run()
    dialog.destroy()


def button(title, fn, primary=False):
    item = Gtk.Button.new_with_label(title)
    if primary:
        item.get_style_context().add_class("suggested-action")
    item.connect("clicked", lambda *_: fn())
    return item


def area(view, height):
    scroll = Gtk.ScrolledWindow()
    scroll.set_policy(Gtk.PolicyType.AUTOMATIC, Gtk.PolicyType.AUTOMATIC)
    scroll.set_shadow_type(Gtk.ShadowType.IN)
    scroll.set_min_content_height(height)
    scroll.add(view)
    return scroll


def textbox(editable=True):
    view = Gtk.TextView(wrap_mode=Gtk.WrapMode.WORD_CHAR, editable=editable,
                        left_margin=12, right_margin=12, top_margin=12, bottom_margin=12)
    view.set_pixels_below_lines(4)
    return view


def copy_text(text):
    board = Gtk.Clipboard.get(Gdk.SELECTION_CLIPBOARD)
    board.set_text(text, -1)
    board.store()


def mapping(keyboard, args):
    fa, winkeys = keyboard.info() if keyboard else (False, False)
    return Layout(winkeys or args.winkeys), fa or args.from_fa


def caps_lock():
    keymap = Gdk.Keymap.get_for_display(Gdk.Display.get_default())
    return bool(keymap and keymap.get_caps_lock_state())


def action(keyboard, args, report=None):
    try:
        focus = keyboard.focus() if keyboard else None
        draft = capture(target_pid=args.target_pid, allow_empty_line=True)
        layout, fa = mapping(keyboard, args)
        if keyboard and (not focus or keyboard.focus() != focus):
            return 1
        fallback = None
        if keyboard:
            from x11paste import Paste
            fallback = Paste(keyboard, focus)
            if not fallback.wait_release():
                return 1
        caps = caps_lock()
        page = None
        if not draft.selected and len(draft.text) <= MAX_EDIT and "\ufffc" not in draft.text:
            page = page_result(draft.text, layout, fa, caps)
        if page is not None:
            draft.start, draft.end = 0, len(draft.text)
            result, target = page
        elif len(draft.text) > MAX_EDIT and not draft.part.strip():
            raise Unavailable("برای متن بلندتر، بخش مورد نظر را انتخاب کن.", "large")
        elif draft.part.strip():
            result, target = layout.flip(draft.part, fa, caps)
        else:
            raise Unavailable("خط یا کادر خالی است.", "empty")
        if keyboard and (keyboard.focus() != focus or fallback.pressed()):
            return 1
        # Only the GNOME extension requests a private reply pipe for browser
        # selections. Ordinary CLI invocations must never print field contents.
        if (args.shell_flip and args.target_pid and getattr(args, "shell_selection", False)
                and stat.S_ISFIFO(os.fstat(sys.stdout.fileno()).st_mode)):
            def shell_paste(selection, value):
                selection.verify_selected()
                if len(value) > 16000 or len(selection.part) > 16000:
                    raise Unavailable("بخش کوتاه‌تری را انتخاب کن.", "large")
                print("paste:" + json.dumps([selection.part, value, target]), flush=True)
                return False
            fallback = shell_paste
        if draft.replace(result, paste=fallback):
            if args.shell_flip:
                print(target, flush=True)
            elif keyboard and keyboard.focus() == focus:
                keyboard.switch(target)
        return 0
    except (Unavailable, GLib.Error, ValueError, RuntimeError, TypeError) as exc:
        if args.shell_flip:
            code = exc.code if isinstance(exc, Unavailable) else "bus" if isinstance(exc, GLib.Error) else "runtime"
            print("error:" + code, flush=True)
        else:
            text = str(exc) if isinstance(exc, Unavailable) else "سرویس دسترس‌پذیری و نصب KeyFlip را بررسی کن."
            (report or message)(text)
        return 1


class App(Gtk.Application):
    def __init__(self, x11, args):
        super().__init__(application_id="io.github.kasra_hmt.KeyFlip",
                         flags=Gio.ApplicationFlags.FLAGS_NONE)
        self.x11 = x11
        self.args = args
        self.window = None
        self.keyboard = None
        self.busy = False
        self.icon = None
        self.restart = False
        self.updating = False

    def do_activate(self):
        if self.window:
            self.window.present()
            return
        self.window = Gtk.ApplicationWindow(application=self, title="KeyFlip")
        self.window.set_default_size(450, -1)
        self.window.set_icon_name("input-keyboard")
        failed = []
        if self.x11:
            from x11keys import Keyboard
            self.keyboard = Keyboard()
            failed = self.keyboard.grab(self.handle)
            self.icon = Gtk.StatusIcon.new_from_icon_name("input-keyboard")
            self.icon.connect("activate", lambda *_: self.window.present())
            self.icon.set_visible(True)
            self.window.connect("delete-event", self.hide)
        box = Gtk.Box(orientation=VERT, spacing=12, border_width=18)
        self.window.add(box)
        heading = Gtk.Label(xalign=1)
        heading.set_markup(f"<big><b>KeyFlip</b></big>  {updates.VERSION}")
        header = Gtk.Box(spacing=8)
        self.update_button = button("بررسی به‌روزرسانی", self.check_update)
        header.pack_start(self.update_button, False, False, 0)
        header.pack_end(heading, False, False, 0)
        box.pack_start(header, False, False, 0)
        self.window.connect("delete-event", lambda *_: self.updating)
        self.shortcuts = Gtk.Label()
        box.pack_start(self.shortcuts, False, False, 0)
        hint = "اصلاح خودکار متن انتخاب‌شده یا خط جاری"
        if not self.x11:
            hint += "\nبرای میان‌برهای سراسری در گنوم، افزونه را فعال کن."
        box.pack_start(Gtk.Label(label=hint, justify=Gtk.Justification.CENTER), False, False, 0)
        tools = Gtk.Box(spacing=8, homogeneous=True)
        for tool, label in (("doctor", "عیب‌یابی"), ("setup", "راه‌اندازی میان‌برها")):
            path = "/usr/bin/keyflip-" + tool
            if os.access(path, os.X_OK):
                tools.pack_start(button(label, lambda p=path: self.diagnostics(p)), True, True, 0)
        if tools.get_children():
            box.pack_start(tools, False, False, 0)
        self.status = Gtk.Label(xalign=1, wrap=True)
        self.status.set_no_show_all(True)
        box.pack_start(self.status, False, False, 0)
        # Keep an optional local text box for apps that lack AT-SPI editing.
        editor = Gtk.Expander(label="کادر متن برای برنامه‌های ناسازگار")
        editor.set_direction(Gtk.TextDirection.RTL)
        panel = Gtk.Box(orientation=VERT, spacing=8, margin_top=8)
        editor.add(panel)
        self.view = textbox()
        panel.pack_start(area(self.view, 140), True, True, 0)
        row = Gtk.Box(spacing=8)
        row.pack_start(button("کپی نتیجه", self.copy), False, False, 0)
        row.pack_end(button("اصلاح خودکار", self.manual, True), False, False, 0)
        panel.pack_start(row, False, False, 0)
        box.pack_start(editor, True, True, 0)
        box.pack_start(Gtk.Separator(), False, False, 0)
        controls = Gtk.Box(spacing=10)
        controls.pack_start(button("خروج", self.quit), False, False, 0)
        if self.x11:
            self.startfile = Path(GLib.get_user_config_dir()) / "autostart" / "io.github.kasra_hmt.KeyFlip.desktop"
            auto = Gtk.CheckButton.new_with_label("اجرا هنگام ورود")
            auto.set_active(self.startfile.exists())
            auto.connect("toggled", self.autostart)
            controls.pack_end(auto, False, False, 0)
        box.pack_start(controls, False, False, 0)
        box.show_all()
        self.show_shortcuts(failed)
        self.retry_timer = GLib.timeout_add_seconds(15, self.retry) if failed else None
        if not (self.args.background and self.x11):
            self.window.present()

    def diagnostics(self, path):
        try:
            subprocess.Popen([path, "--gui"])
        except OSError:
            self.update_status("اجرای ابزار راه‌اندازی ممکن نشد. نصب بسته را بررسی کن.")

    def show_shortcuts(self, failed):
        active = [name for name in ("F10", "Ctrl+Alt+K") if name not in failed]
        label = "    /    ".join(active) or "میان‌بر آزاد نیست"
        self.shortcuts.set_markup(f"<big><b>{label}</b></big>")
        if self.icon:
            self.icon.set_tooltip_text("KeyFlip  •  " + label)

    def retry(self):
        failed = self.keyboard.retry()
        self.show_shortcuts(failed)
        if not failed:
            self.retry_timer = None
        return bool(failed)

    def hide(self, *args):
        if not self.updating:
            self.window.hide()
        return True

    def update_status(self, text):
        self.status.set_text(text)
        self.status.show()

    def check_update(self):
        if self.busy or self.updating:
            return
        if self.view.get_buffer().get_char_count():
            self.update_status("برای حفظ نوشته‌ها، ابتدا متن را ذخیره و کادر را خالی کن.")
            return
        self.updating = self.busy = True
        self.window.set_sensitive(False)
        self.update_status("در حال بررسی نسخه‌های GitHub…")
        Thread(target=self.update_worker, daemon=True).start()

    def update_worker(self):
        try:
            release = updates.latest()
            if not release:
                GLib.idle_add(self.update_done, "نسخهٔ فعلی به‌روز است.", False)
                return
            GLib.idle_add(self.update_status, f"در حال دریافت و بررسی نسخهٔ {release.version}…")
            data = release.download()
            if updates.DEBIAN:
                GLib.idle_add(self.update_status, "نصب را در پنجرهٔ مدیر بستهٔ سیستم تأیید کن.")
                updates.debian(release, data)
            else:
                GLib.idle_add(self.update_status, "در حال نصب نسخهٔ قابل‌حمل…")
                updates.portable(updates.ROOT, release, data)
            GLib.idle_add(self.update_done, "نسخهٔ تازه نصب شد.", True)
        except updates.UpdateError as exc:
            GLib.idle_add(self.update_done, str(exc), False)
        except PermissionError:
            GLib.idle_add(self.update_done, "اجازهٔ نوشتن در پوشهٔ نصب وجود ندارد.", False)
        except Exception:
            GLib.idle_add(self.update_done, "به‌روزرسانی کامل نشد. اتصال به GitHub و پوشهٔ نصب را بررسی کن.", False)

    def update_done(self, text, restart):
        self.update_status(text)
        self.restart = restart
        if restart:
            self.quit()
        else:
            self.window.set_sensitive(True)
            self.updating = self.busy = False

    def autostart(self, check):
        try:
            if check.get_active():
                self.startfile.parent.mkdir(parents=True, exist_ok=True)
                launcher = Path(__file__).resolve().with_name("keyflip")
                path = str(launcher) if launcher.exists() else "/usr/bin/keyflip"
                path = path.replace("\\", "\\\\").replace('"', '\\"').replace("%", "%%")
                self.startfile.write_text("[Desktop Entry]\nType=Application\nName=KeyFlip\n"
                                          + f'Exec="{path}" --background\n', encoding="utf-8")
            else:
                self.startfile.unlink(missing_ok=True)
        except OSError as exc:
            message(str(exc), self.window)

    def handle(self):
        if self.busy:
            return
        if self.window.is_active():
            if self.view.has_focus():
                self.manual()
            return
        self.busy = True
        try:
            if action(self.keyboard, self.args, self.update_status) == 0:
                self.status.hide()
        finally:
            self.busy = False

    def copy(self):
        buf = self.view.get_buffer()
        copy_text(buf.get_text(*buf.get_bounds(), False))
        self.update_status("نتیجه کپی شد.")

    def manual(self):
        if self.busy:
            return
        self.busy = True
        try:
            buf = self.view.get_buffer()
            full = buf.get_text(*buf.get_bounds(), False)
            idx = buf.get_iter_at_mark(buf.get_insert()).get_offset()
            selected = tuple(pos.get_offset() for pos in buf.get_selection_bounds())
            a, b = span(full, idx, selected)
            if a == b:
                self.update_status("یک خط بنویس یا بخشی از متن را انتخاب کن.")
                return
            layout, fa = mapping(self.keyboard, self.args)
            result, target = layout.flip(full[a:b], fa, caps_lock())
            if result != full[a:b]:
                buf.set_text(full[:a] + result + full[b:])
                buf.place_cursor(buf.get_iter_at_offset(a + len(result) if selected else min(a + len(result), idx)))
                self.view.grab_focus()
                self.update_status("متن اصلاح شد.")
                if self.keyboard:
                    self.keyboard.switch(target)
            else:
                self.update_status("نیازی به اصلاح پیدا نشد.")
        finally:
            self.busy = False

    def do_shutdown(self):
        if getattr(self, "retry_timer", None):
            GLib.source_remove(self.retry_timer)
        if self.keyboard:
            self.icon.set_visible(False)
            self.keyboard.close()
        Gtk.Application.do_shutdown(self)
