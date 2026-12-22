import Gio from 'gi://Gio';
import GLib from 'gi://GLib';
import Meta from 'gi://Meta';
import Shell from 'gi://Shell';
import {Extension} from 'resource:///org/gnome/shell/extensions/extension.js';
import * as Main from 'resource:///org/gnome/shell/ui/main.js';
import {getInputSourceManager} from 'resource:///org/gnome/shell/ui/status/keyboard.js';

export default class KeyFlipExtension extends Extension {
    enable() {
        this._settings = this.getSettings();
        this._bindings = [];
        for (const name of ['keyflip-convert', 'keyflip-backup', 'keyflip-compose']) {
            const action = Main.wm.addKeybinding(name, this._settings,
                Meta.KeyBindingFlags.IGNORE_AUTOREPEAT ?? Meta.KeyBindingFlags.NONE,
                Shell.ActionMode.NORMAL, () => this._invoke(name === 'keyflip-compose'));
            if (action)
                this._bindings.push(name);
            else
                Main.notify('KeyFlip', 'Shortcut unavailable: ' + name);
        }
    }

    _invoke(compose) {
        const window = global.display.focus_window;
        if (this._child || !window)
            return;
        const program = GLib.find_program_in_path('keyflip');
        if (!program) {
            Main.notify('KeyFlip', 'Install the KeyFlip app first.');
            return;
        }
        const manager = getInputSourceManager();
        const active = manager.currentSource;
        const persian = source => ['ir', 'ir+winkeys'].includes(source?.id);
        const fa = persian(active) ? active : Object.values(manager.inputSources).find(persian);
        const args = [program, compose ? '--compose' : '--shell-flip'];
        // The helper may start after the user has switched to another app.
        const pid = window.get_pid?.();
        if (Number.isInteger(pid) && pid > 0)
            args.push('--target-pid', String(pid));
        if (fa?.id === 'ir+winkeys')
            args.push('--winkeys');
        if (persian(active))
            args.push('--from-fa');
        try {
            this._child = Gio.Subprocess.new(args, Gio.SubprocessFlags.STDOUT_PIPE);
            this._child.communicate_utf8_async(null, null, (child, res) => {
                try {
                    const [, stdout] = child.communicate_utf8_finish(res);
                    if (child !== this._child ||
                        global.display.focus_window !== window || Main.sessionMode.isLocked)
                        return;
                    if (!child.get_successful()) {
                        Main.notify('KeyFlip', 'اصلاح متن در این کادر انجام نشد.');
                        return;
                    }
                    if (compose)
                        return;
                    const lang = stdout.trim();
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
                        Main.notify('KeyFlip', error.message);
                } finally {
                    if (child === this._child)
                        this._child = null;
                }
            });
        } catch (error) {
            this._child = null;
            Main.notify('KeyFlip', error.message);
        }
    }

    disable() {
        for (const name of this._bindings)
            Main.wm.removeKeybinding(name);
        this._bindings = null;
        this._settings = null;
        this._child = null;
    }
}
