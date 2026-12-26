import Clutter from 'gi://Clutter';
import St from 'gi://St';
import Gio from 'gi://Gio';
import GLib from 'gi://GLib';
import Meta from 'gi://Meta';
import Shell from 'gi://Shell';
import {Extension} from 'resource:///org/gnome/shell/extensions/extension.js';
import * as Main from 'resource:///org/gnome/shell/ui/main.js';
import {getInputSourceManager} from 'resource:///org/gnome/shell/ui/status/keyboard.js';

const issues = {
    'no-app': 'برنامه در AT-SPI دیده نمی‌شود. در KeyFlip راه‌اندازی را بزن و برنامهٔ مقصد را دوباره باز کن.',
    'no-field': 'کادر نوشتن شناسایی نشد. داخل کادر کلیک کن. اگر ادامه داشت، از کادر متن KeyFlip استفاده کن.',
    protected: 'اصلاح متن در کادر رمز و ترمینال غیرفعال است.',
    readonly: 'کادر اجازهٔ ویرایش نمی‌دهد. از کادر متن KeyFlip استفاده کن.',
    select: 'برای این برنامه متن را انتخاب کن و دوباره F10 را بزن.',
    rejected: 'برنامه جایگزینی را نپذیرفت. از کادر متن KeyFlip استفاده کن.',
    changed: 'کادر یا انتخاب تغییر کرد. متن را بررسی کن و دوباره F10 را بزن.',
    empty: 'سطری که نشانگر در آن است خالی است. متن را انتخاب کن.',
    large: 'بخش کوتاه‌تری از متن ساده را انتخاب کن.',
    bus: 'سرویس دسترس‌پذیری پاسخ نداد. در KeyFlip عیب‌یابی را بزن.',
    display: 'اتصال به محیط گرافیکی برقرار نشد. از حساب خارج و دوباره وارد شو.',
    runtime: 'نصب KeyFlip و افزونه را بررسی کن. در ترمینال keyflip-doctor را اجرا کن.',
    clipboard: 'برای حفظ محتوای کلیپ‌بورد، اصلاح متوقف شد. از کادر متن KeyFlip استفاده کن.',
};

export default class KeyFlipExtension extends Extension {
    enable() {
        this._settings = this.getSettings();
        this._bindings = [];
        for (const name of ['keyflip-convert', 'keyflip-backup']) {
            const action = Main.wm.addKeybinding(name, this._settings,
                Meta.KeyBindingFlags.IGNORE_AUTOREPEAT ?? Meta.KeyBindingFlags.NONE,
                Shell.ActionMode.NORMAL, () => this._invoke());
            if (action)
                this._bindings.push(name);
            else
                Main.notify('KeyFlip', 'Shortcut unavailable: ' + name);
        }
    }

    async _paste(win, stamp, reply) {
        const [original, result, target] = JSON.parse(reply);
        if (!original || !result || !['us', 'ir'].includes(target) ||
            original.length > 32000 || result.length > 32000)
            throw new Error();
        // Direct AT-SPI editing was unavailable. Require the exact same
        // PRIMARY selection and the same foreground window before Ctrl+V.
        const selection = global.display.get_selection();
        const clip = Meta.SelectionType.SELECTION_CLIPBOARD ?? Meta.SelectionType.CLIPBOARD;
        const board = St.Clipboard.get_default();
        const read = type => new Promise(resolve => {
            GLib.timeout_add(GLib.PRIORITY_DEFAULT, 900, () => {
                resolve(null);
                return GLib.SOURCE_REMOVE;
            });
            board.get_text(type, (_clipboard, text) => resolve(text));
        });
        const formats = selection.get_mimetypes(clip) ?? [];
        if (formats.some(mime => !/^(?:text\/plain(?:;\s*charset=(?:utf-8|us-ascii))?|UTF8_STRING|STRING|TEXT)$/i.test(mime))) {
            Main.notify('KeyFlip', issues.clipboard);
            return null;
        }
        let changed = false;
        const watch = selection.connect('owner-changed', (_s, type) => {
            if (type === clip)
                changed = true;
        });
        let mine = false;
        let old;
        try {
            old = formats.length ? await read(St.ClipboardType.CLIPBOARD) : '';
            const primary = await read(St.ClipboardType.PRIMARY);
            const mods = Clutter.ModifierType;
            const held = mods.CONTROL_MASK | mods.SHIFT_MASK | mods.MOD1_MASK |
                mods.SUPER_MASK | mods.BUTTON1_MASK;
            if (primary !== original || typeof old !== 'string' || changed || !this._bindings ||
                global.display.get_last_user_time() !== stamp ||
                Main.sessionMode.isLocked || Main.overview.visible ||
                (global.stage.key_focus && global.stage.key_focus !== global.stage) ||
                global.display.focus_window !== win || (global.get_pointer()[2] & held)) {
                if (this._bindings && !Main.sessionMode.isLocked)
                    Main.notify('KeyFlip', issues.changed);
                return null;
            }
            const backend = global.backend ?? Clutter.get_default_backend();
            this._keyboard ??= backend.get_default_seat().create_virtual_device(Clutter.InputDeviceType.KEYBOARD_DEVICE);
            board.set_text(St.ClipboardType.CLIPBOARD, result);
            changed = false;
            mine = true;
            const key = (code, down) => this._keyboard.notify_key(GLib.get_monotonic_time(),
                code, down ? Clutter.KeyState.PRESSED : Clutter.KeyState.RELEASED);
            try {
                key(29, true); // evdev KEY_LEFTCTRL
                key(47, true); // KEY_V, independent of the Persian keyboard layout
            } finally {
                key(47, false);
                key(29, false);
            }
            await new Promise(resolve => GLib.timeout_add(GLib.PRIORITY_DEFAULT, 650, () => {
                resolve();
                return GLib.SOURCE_REMOVE;
            }));
            return target;
        } finally {
            selection.disconnect(watch);
            if (mine && !changed)
                board.set_text(St.ClipboardType.CLIPBOARD, old);
        }
    }

    _invoke() {
        const window = global.display.focus_window;
        if (this._child || !window || Main.sessionMode.isLocked)
            return;
        const program = this.path.startsWith('/usr/share/gnome-shell/extensions/') ?
            '/usr/bin/keyflip' : GLib.find_program_in_path('keyflip');
        if (!program) {
            Main.notify('KeyFlip', 'Install the KeyFlip app first.');
            return;
        }
        const manager = getInputSourceManager();
        const active = manager.currentSource;
        const persian = source => ['ir', 'ir+winkeys'].includes(source?.id);
        const fa = persian(active) ? active : Object.values(manager.inputSources).find(persian);
        const args = [program, '--shell-flip'];
        // The helper may start after the user has switched to another app.
        const pid = window.get_pid?.();
        if (!Number.isInteger(pid) || pid <= 0) {
            Main.notify('KeyFlip', issues['no-app']);
            return;
        }
        const stamp = global.display.get_last_user_time();
        args.push('--target-pid', String(pid), '--shell-selection');
        if (fa?.id === 'ir+winkeys')
            args.push('--winkeys');
        if (persian(active))
            args.push('--from-fa');
        try {
            this._child = Gio.Subprocess.new(args, Gio.SubprocessFlags.STDOUT_PIPE);
            this._child.communicate_utf8_async(null, null, async (child, res) => {
                try {
                    const [, stdout] = child.communicate_utf8_finish(res);
                    if (child !== this._child ||
                        global.display.focus_window !== window || Main.sessionMode.isLocked)
                        return;
                    if (!child.get_successful()) {
                        Main.notify('KeyFlip', issues[stdout.trim().replace(/^error:/, '')] ?? issues.runtime);
                        return;
                    }
                    const lang = stdout.startsWith('paste:') ?
                        await this._paste(window, stamp, stdout.slice(6)) : stdout.trim();
                    if (child !== this._child || global.display.focus_window !== window || Main.sessionMode.isLocked)
                        return;
                    if (lang !== 'us' && lang !== 'ir')
                        return;
                    const target = lang === 'ir' ? fa :
                        Object.values(manager.inputSources).find(s => s.id === 'us');
                    if (target && Object.values(manager.inputSources).includes(target))
                        target.activate(true);
                    else
                        Main.notify('KeyFlip', 'Add Persian and English (US) in Keyboard settings.');
                } catch (error) {
                    if (child === this._child)
                        Main.notify('KeyFlip', issues.runtime);
                } finally {
                    if (child === this._child)
                        this._child = null;
                }
            });
        } catch (error) {
            this._child = null;
            Main.notify('KeyFlip', issues.runtime);
        }
    }

    disable() {
        for (const name of this._bindings)
            Main.wm.removeKeybinding(name);
        this._keyboard = null;
        this._bindings = null;
        this._settings = null;
        this._child = null;
    }
}
