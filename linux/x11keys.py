"""X11 passive grabs and XKB group switching."""
import ctypes as C
from time import monotonic

from gi.repository import GLib
from Xlib import X, XK, display, error


class Keyboard:
    def __init__(self):
        self.conn = display.Display()
        self.root = self.conn.screen().root
        self.x = C.CDLL("libX11.so.6")
        ptr, uint = C.c_void_p, C.c_uint
        for name, result, *args in [
            ("XOpenDisplay", ptr, C.c_char_p), ("XCloseDisplay", C.c_int, ptr),
            ("XkbGetState", C.c_int, ptr, uint, ptr),
            ("XkbLockGroup", C.c_int, ptr, uint, uint),
            ("XSync", C.c_int, ptr, C.c_int),
        ]:
            fn = getattr(self.x, name)
            fn.restype = result
            fn.argtypes = args
        self.handle = self.x.XOpenDisplay(None)
        if not self.handle:
            raise RuntimeError("Cannot connect to X11")
        self.bindings = {}
        self.watch = None

    def layouts(self):
        atom = self.conn.intern_atom("_XKB_RULES_NAMES")
        prop = self.root.get_full_property(atom, X.AnyPropertyType)
        fields = prop.value.decode("utf-8", "replace").split("\0") if prop else []
        if len(fields) < 4:
            return []
        variants = fields[3].split(",")
        return [(name, variants[i] if i < len(variants) else "")
                for i, name in enumerate(fields[2].split(",")[:4])]

    def group(self):
        state = (C.c_ubyte * 64)()
        if self.x.XkbGetState(self.handle, 0x100, state) == 0:
            return state[0]
        return -1

    def focus(self):
        window = self.conn.get_input_focus().focus
        if window == X.PointerRoot:
            return self.root.query_pointer().child
        return window

    def info(self):
        items = self.layouts()
        group = self.group()
        current = items[group] if 0 <= group < len(items) else ("", "")
        persian = current if current[0] == "ir" else next((i for i in items if i[0] == "ir"), None)
        return current[0] == "ir", persian == ("ir", "winkeys")

    def switch(self, target):
        items = self.layouts()
        active = self.group()
        if 0 <= active < len(items) and items[active][0] == target:
            return True
        for index, (name, variant) in enumerate(items):
            if name == target and (not variant or (name == "ir" and variant == "winkeys")):
                if self.x.XkbLockGroup(self.handle, 0x100, index):
                    self.x.XSync(self.handle, 0)
                    return self.group() == index
        return False

    def grab(self, callback, compose):
        self.callback = callback
        self.compose = compose
        self.last = 0.0
        self.held = set()
        self.releasing = {}
        self.watch = GLib.io_add_watch(self.conn.fileno(), GLib.PRIORITY_DEFAULT, GLib.IO_IN, self.events)
        return self.retry()

    def retry(self):
        failed = []
        locks = {0, X.LockMask}
        modifiers = self.conn.get_modifier_mapping()
        for name in ("Num_Lock", "Scroll_Lock"):
            code = self.conn.keysym_to_keycode(XK.string_to_keysym(name))
            for slot, codes in enumerate(modifiers):
                if code and code in codes and slot >= 4:
                    locks.update({m | (1 << slot) for m in locks})
        self.ignore = 0
        for mask in locks:
            self.ignore |= mask
        for key, mods, label in [
            ("F10", 0, "F10"), ("k", X.ControlMask | X.Mod1Mask, "Ctrl+Alt+K"),
            ("F11", 0, "F11")
        ]:
            code = self.conn.keysym_to_keycode(XK.string_to_keysym(key))
            if (code, mods) in self.bindings:
                continue
            if not code:
                failed.append(label)
                continue
            requests = {}
            for mask in locks:
                err = error.CatchError(error.BadAccess)
                self.root.grab_key(code, mods | mask, False, X.GrabModeAsync, X.GrabModeAsync,
                                   onerror=err)
                requests[mask] = err
            self.conn.sync()
            if any(err.get_error() for err in requests.values()):
                failed.append(label)
                for mask, err in requests.items():
                    if not err.get_error():
                        self.root.ungrab_key(code, mods | mask)
            else:
                self.bindings[code, mods] = label
        self.conn.flush()
        return failed

    def events(self, *unused):
        while self.conn.pending_events():
            ev = self.conn.next_event()
            if ev.type == X.KeyPress:
                # X11 auto-repeat emits rapid release/press pairs for one held key.
                pending = self.releasing.pop(ev.detail, None)
                if pending:
                    GLib.source_remove(pending)
                key = ev.detail, (ev.state & 255) & ~self.ignore
                if key in self.bindings and ev.detail not in self.held:
                    self.held.add(ev.detail)
                    if monotonic() - self.last > 0.3:
                        self.last = monotonic()
                        # Do not let a quick window switch redirect the delayed hotkey.
                        command = self.compose if self.bindings[key] == "F11" else self.callback
                        GLib.timeout_add(45, self.invoke, self.focus(), command)
            elif ev.type == X.KeyRelease and ev.detail in self.held and ev.detail not in self.releasing:
                self.releasing[ev.detail] = GLib.timeout_add(25, self.release, ev.detail)
        return True

    def release(self, code):
        self.releasing.pop(code, None)
        self.held.discard(code)
        return False

    def invoke(self, focus, command):
        if focus and focus == self.focus():
            command()
        return False

    def close(self):
        if self.watch:
            GLib.source_remove(self.watch)
        self.conn.close()
        self.x.XCloseDisplay(self.handle)
