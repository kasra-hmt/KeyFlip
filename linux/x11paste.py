"""X11 fallback for focused text fields that support selection but reject direct edits."""
from time import monotonic, sleep

from gi.repository import Gdk, Gtk, GLib
from Xlib import X, XK
from Xlib.ext import xtest

from editor import Atspi, contents, cursor, selection, Unavailable

PLAIN = {"TARGETS", "TIMESTAMP", "MULTIPLE", "SAVE_TARGETS", "UTF8_STRING", "STRING",
         "COMPOUND_TEXT", "TEXT", "text/plain", "text/plain;charset=utf-8",
         "text/plain;charset=UTF-8", "text/plain;charset=US-ASCII"}
CHANGED = "کادر یا انتخاب عوض شد. دوباره F10 را بزن."
CLIP = "برای حفظ محتوای کلیپ‌بورد، تبدیل متوقف شد. از کادر متن در KeyFlip استفاده کن."


def tick():
    loop = GLib.MainContext.default()
    for _ in range(12):
        if not loop.pending():
            break
        loop.iteration(False)
    sleep(0.012)


class Paste:
    def __init__(self, keyboard, focus=None):
        self.keyboard = keyboard
        self.conn = keyboard.conn
        self.focus = keyboard.focus() if focus is None else focus
        self.atom = self.conn.intern_atom("CLIPBOARD")

    def owner(self):
        return self.conn.get_selection_owner(self.atom)

    def pressed(self):
        mask = self.conn.screen().root.query_pointer().mask
        if mask & (X.ControlMask | X.Mod1Mask | X.ShiftMask | X.Mod4Mask | X.Button1Mask):
            return True
        held = self.conn.query_keymap()
        for sym in (XK.XK_F10, XK.XK_k, XK.XK_F11):
            code = self.conn.keysym_to_keycode(sym)
            if code and held[code // 8] & (1 << (code % 8)):
                return True
        return False

    def wait_release(self):
        deadline = monotonic() + 1.4
        while self.pressed() and monotonic() < deadline:
            tick()
        return not self.pressed() and self.keyboard.focus() == self.focus

    def verify(self, draft):
        node = draft.node
        node.clear_cache()
        flags = node.get_state_set()
        if (self.keyboard.focus() != self.focus or not self.focus
                or node.get_role() in (Atspi.Role.TERMINAL, Atspi.Role.PASSWORD_TEXT)
                or not flags.contains(Atspi.StateType.FOCUSED)
                or not flags.contains(Atspi.StateType.EDITABLE) or contents(node) != draft.text):
            raise Unavailable(CHANGED)

    def chord(self, *names):
        codes = [self.conn.keysym_to_keycode(XK.string_to_keysym(n)) for n in names]
        if (not all(codes) or self.pressed() or self.keyboard.focus() != self.focus):
            raise Unavailable(CHANGED)
        for code in codes:
            xtest.fake_input(self.conn, X.KeyPress, code)
        for code in reversed(codes):
            xtest.fake_input(self.conn, X.KeyRelease, code)
        self.conn.sync()

    def select(self, draft):
        node = draft.node
        self.verify(draft)
        if selection(node) == (draft.start, draft.end):
            return
        if draft.selected or selection(node) or Atspi.Text.get_caret_offset(node) != draft.caret:
            raise Unavailable(CHANGED)
        try:
            Atspi.Text.add_selection(node, draft.start, draft.end)
        except GLib.Error:
            pass
        tick()
        self.verify(draft)
        if selection(node) is None:
            self.chord("Home")
            tick()
            self.verify(draft)
            self.chord("Shift_L", "End")
            tick()
        self.verify(draft)
        if selection(node) != (draft.start, draft.end):
            cursor(node, draft.caret)
            raise Unavailable("محدودهٔ خط تأیید نشد. متن مورد نظر را انتخاب کن و F10 بزن.")

    def __call__(self, draft, result):
        if not self.conn.has_extension("XTEST"):
            raise Unavailable("این محیط اجازهٔ چسباندن متن را نمی‌دهد.")
        if not self.wait_release():
            raise Unavailable(CHANGED)
        board = Gtk.Clipboard.get(Gdk.SELECTION_CLIPBOARD)
        owner = self.owner()
        previous = None
        if owner:
            ok, targets = board.wait_for_targets()
            if not ok or not targets or any(t.name() not in PLAIN for t in targets):
                raise Unavailable(CLIP)
            previous = board.wait_for_text()
            if previous is None or len(previous) > 500000:
                raise Unavailable(CLIP)
        self.select(draft)
        if self.owner() != owner or (owner and board.wait_for_text() != previous):
            raise Unavailable(CLIP)
        self.verify(draft)
        if selection(draft.node) != (draft.start, draft.end):
            raise Unavailable(CHANGED)
        board.set_text(result, -1)
        Gdk.Display.get_default().sync()
        mine = self.owner()
        try:
            self.verify(draft)
            if (not mine or self.owner() != mine or board.wait_for_text() != result
                    or selection(draft.node) != (draft.start, draft.end)):
                raise Unavailable(CHANGED)
            self.chord("Control_L", "v")
            expected = draft.text[:draft.start] + result + draft.text[draft.end:]
            deadline = monotonic() + 1.35
            while monotonic() < deadline:
                tick()
                if contents(draft.node) == expected:
                    return True
            raise Unavailable("چسباندن متن تأیید نشد. پیش از تلاش دوباره نتیجه را بررسی کن.")
        finally:
            # Do not replace newer clipboard content from another application.
            if mine and self.owner() == mine and board.wait_for_text() == result and self.owner() == mine:
                if previous is None:
                    board.clear()
                else:
                    board.set_text(previous, -1)
                    board.store()
