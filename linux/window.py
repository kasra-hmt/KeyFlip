"""GTK 3 desktop controls, manual editor and per-word review."""
from pathlib import Path
from threading import Thread
import updates

from gi.repository import Gtk, Gdk, GLib, Gio
from keyflip_core import Layout, apply, scan, span
from editor import capture, Unavailable

VERT = Gtk.Orientation.VERTICAL
COPY = 7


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


class Review(Gtk.Dialog):
    def __init__(self, value, changes, parent):
        super().__init__(title="KeyFlip  •  بررسی واژه‌ها", transient_for=parent, modal=True)
        self.set_default_size(620, 480)
        self.set_icon_name("input-keyboard")
        self.add_button("انصراف", Gtk.ResponseType.CANCEL)
        self.add_button("کپی نتیجه", COPY)
        self.confirm = self.add_button("اعمال تغییرها", Gtk.ResponseType.APPLY)
        self.confirm.get_style_context().add_class("suggested-action")
        self.value = value
        self.changes = changes
        self.rows = Gtk.ListStore(bool, int, str, str)
        for c in changes:
            self.rows.append([c.checked, c.line, c.original, c.replacement])
        tree = Gtk.TreeView(model=self.rows)
        toggle = Gtk.CellRendererToggle()
        toggle.connect("toggled", self.toggle)
        tree.append_column(Gtk.TreeViewColumn("اصلاح", toggle, active=0))
        for index, title in enumerate(("خط", "متن فعلی", "پیشنهاد"), 1):
            col = Gtk.TreeViewColumn(title, Gtk.CellRendererText(), text=index)
            col.set_expand(index != 1)
            tree.append_column(col)
        box = self.get_content_area()
        box.set_border_width(15)
        box.set_spacing(10)
        box.pack_start(Gtk.Label(label="پیشنهادها را تیک بزن و نتیجه را پایین صفحه ببین.", xalign=1),
                       False, False, 0)
        box.pack_start(area(tree, 125), True, True, 0)
        self.stats = Gtk.Label(xalign=1)
        box.pack_start(self.stats, False, False, 0)
        self.preview = textbox(False)
        box.pack_start(area(self.preview, 110), True, True, 0)
        self.update()
        self.show_all()

    def toggle(self, renderer, path):
        idx = int(path)
        self.changes[idx].checked = not self.changes[idx].checked
        self.rows[idx][0] = self.changes[idx].checked
        self.update()

    def update(self):
        count = sum(c.checked for c in self.changes)
        self.stats.set_text(f"پیش‌نمایش    •    {count} از {len(self.changes)} پیشنهاد انتخاب شده")
        self.confirm.set_sensitive(count > 0)
        self.result = apply(self.value, self.changes)
        self.preview.get_buffer().set_text(self.result)


def review(value, layout, parent=None):
    changes = scan(value, layout)
    if not changes:
        message("واژه‌ای برای اصلاح پیدا نشد. برای تبدیل مستقیم، متن را انتخاب کن و F10 بزن.", parent)
        return
    dialog = Review(value, changes, parent)
    try:
        while True:
            result = dialog.run()
            if result == COPY:
                copy_text(dialog.result)
                dialog.stats.set_text("نتیجه کپی شد. برای جای‌گذاری از Ctrl+V استفاده کن.")
            elif result == Gtk.ResponseType.APPLY:
                return dialog.result
            else:
                return
    finally:
        dialog.destroy()


def mapping(keyboard, args):
    fa, winkeys = keyboard.info() if keyboard else (False, False)
    return Layout(winkeys or args.winkeys), fa or args.from_fa


def caps_lock():
    keymap = Gdk.Keymap.get_for_display(Gdk.Display.get_default())
    return bool(keymap and keymap.get_caps_lock_state())


def action(smart, keyboard, args):
    try:
        focus = keyboard.focus() if keyboard else None
        draft = capture(smart, args.target_pid)
        layout, fa = mapping(keyboard, args)
        if keyboard and (not focus or keyboard.focus() != focus):
            return 1
        if smart:
            result = review(draft.part, layout)
            if result is not None:
                draft.replace(result, after_review=True)
        else:
            result, target = layout.flip(draft.part, fa, caps_lock())
            fallback = None
            if keyboard:
                from x11paste import Paste
                fallback = Paste(keyboard, focus)
            if draft.replace(result, paste=fallback):
                if args.shell_flip:
                    print(target, flush=True)
                elif keyboard and keyboard.focus() == focus and not keyboard.switch(target):
                    message("متن تبدیل شد. برای تغییر زبان، هر دو چیدمان English (US) و Persian را فعال کن.")
        return 0
    except (Unavailable, GLib.Error, ValueError, RuntimeError) as exc:
        message(str(exc))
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
        self.window.set_default_size(600, 410)
        self.window.set_icon_name("input-keyboard")
        failed = []
        if self.x11:
            from x11keys import Keyboard
            self.keyboard = Keyboard()
            failed = self.keyboard.grab(self.handle)
            self.icon = Gtk.StatusIcon.new_from_icon_name("input-keyboard")
            self.icon.set_tooltip_text("KeyFlip  •  F10 / Ctrl+F10")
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
        hint = ("F10 برای تبدیل انتخاب یا خط جاری     •     Ctrl+F10 برای بررسی واژه‌ها"
                if self.x11 else "برای میان‌برهای سراسری در GNOME افزونهٔ KeyFlip را فعال کن.")
        label = Gtk.Label(label=hint, xalign=1, wrap=True)
        box.pack_start(label, False, False, 0)
        self.view = textbox()
        box.pack_start(area(self.view, 150), True, True, 0)
        row = Gtk.Box(spacing=8)
        row.pack_start(button("کپی نتیجه", self.copy), False, False, 0)
        row.pack_end(button("تبدیل خط یا انتخاب", lambda: self.manual(False), True), False, False, 0)
        row.pack_end(button("بررسی واژه‌ها", lambda: self.manual(True)), False, False, 0)
        box.pack_start(row, False, False, 0)
        self.status = Gtk.Label(label="برای تبدیل دستی، نوشته را در کادر بالا وارد کن.", xalign=1, wrap=True)
        box.pack_start(self.status, False, False, 0)
        controls = Gtk.Box(spacing=10)
        controls.pack_start(button("خروج", self.quit), False, False, 0)
        if self.x11:
            controls.pack_start(button("ادامه در پس‌زمینه", self.window.hide), False, False, 0)
            self.startfile = Path(GLib.get_user_config_dir()) / "autostart" / "io.github.kasra_hmt.KeyFlip.desktop"
            auto = Gtk.CheckButton.new_with_label("اجرا هنگام ورود")
            auto.set_active(self.startfile.exists())
            auto.connect("toggled", self.autostart)
            controls.pack_end(auto, False, False, 0)
        box.pack_start(controls, False, False, 0)
        box.show_all()
        if not (self.args.background and self.x11 and not failed):
            self.window.present()
        if failed:
            message("این میان‌برها در دسترس نیستند\n" + ", ".join(failed), self.window)

    def hide(self, *args):
        if not self.updating:
            self.window.hide()
        return True

    def update_status(self, text):
        self.status.set_text(text)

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

    def handle(self, smart):
        if self.busy:
            return
        if self.window.is_active():
            self.manual(smart)
            return
        self.busy = True
        try:
            action(smart, self.keyboard, self.args)
        finally:
            self.busy = False

    def copy(self):
        buf = self.view.get_buffer()
        copy_text(buf.get_text(*buf.get_bounds(), False))
        self.status.set_text("نتیجه کپی شد.")

    def manual(self, smart):
        if self.busy:
            return
        self.busy = True
        try:
            buf = self.view.get_buffer()
            full = buf.get_text(*buf.get_bounds(), False)
            idx = buf.get_iter_at_mark(buf.get_insert()).get_offset()
            selected = tuple(pos.get_offset() for pos in buf.get_selection_bounds())
            a, b = span(full, idx, selected, smart)
            if a == b:
                self.status.set_text("یک خط بنویس یا بخشی از متن را انتخاب کن.")
                return
            layout, fa = mapping(self.keyboard, self.args)
            if smart:
                result = review(full[a:b], layout, self.window)
            else:
                result, target = layout.flip(full[a:b], fa, caps_lock())
            if result is not None and result != full[a:b]:
                buf.set_text(full[:a] + result + full[b:])
                buf.place_cursor(buf.get_iter_at_offset(a + len(result) if selected else idx))
                self.view.grab_focus()
                self.status.set_text("متن اصلاح شد.")
                if not smart and self.keyboard:
                    self.keyboard.switch(target)
        finally:
            self.busy = False

    def do_shutdown(self):
        if self.keyboard:
            self.icon.set_visible(False)
            self.keyboard.close()
        Gtk.Application.do_shutdown(self)
