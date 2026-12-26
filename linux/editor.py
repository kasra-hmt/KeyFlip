"""Edit only an explicitly focused, accessible text field. Never capture typed keys."""
import os
from collections import deque
from dataclasses import dataclass
from time import monotonic, sleep

import gi
gi.require_version("Atspi", "2.0")
from gi.repository import Atspi, GLib

from keyflip_core import span

# Verify the full field, including the temporary insert-before-delete state.
MAX_DOCUMENT = 1_000_000
MAX_EDIT = 250_000


class Unavailable(Exception):
    def __init__(self, message, code="changed"):
        super().__init__(message)
        self.code = code


def children(node):
    for i in range(min(node.get_child_count(), 400)):
        child = node.get_child_at_index(i)
        if child:
            yield child


def focused_field(target_pid=None):
    Atspi.init()
    Atspi.set_timeout(650, 1400)
    # A new one-shot helper can see an incomplete AT-SPI cache at first.
    # Retry only for the PID captured by the shell, never follow focus to a new app.
    for attempt in range(3 if target_pid else 1):
        try:
            return locate_field(target_pid)
        except Unavailable as exc:
            if not target_pid or attempt == 2 or exc.code not in ("no-app", "no-field"):
                raise
            sleep(0.08)


def locate_field(target_pid):
    state = Atspi.StateType
    roots = []
    desktop = Atspi.get_desktop(0)
    if desktop is None:
        raise Unavailable("سرویس دسترس‌پذیری در دسترس نیست.", "bus")
    seen = False
    for app in children(desktop):
        try:
            pid = app.get_process_id()
            if pid == os.getpid() or (target_pid is not None and pid != target_pid):
                continue
            seen = True
            for window in children(app):
                flags = window.get_state_set()
                if (flags.contains(state.ACTIVE) or flags.contains(state.FOCUSED) or
                        (target_pid and app.get_child_count() == 1 and flags.contains(state.SHOWING))):
                    roots.append(window)
        except GLib.Error:
            continue
    if not seen:
        raise Unavailable("برنامه در AT-SPI دیده نمی‌شود. دسترس‌پذیری را فعال کن و برنامهٔ مقصد را دوباره باز کن.", "no-app")
    queue = deque(roots)
    deadline = monotonic() + 2.5
    for _ in range(3500):
        if not queue or monotonic() > deadline:
            break
        node = queue.popleft()
        try:
            flags = node.get_state_set()
            if flags.contains(state.DEFUNCT):
                continue
            if flags.contains(state.FOCUSED):
                role = node.get_role()
                if role in (Atspi.Role.PASSWORD_TEXT, Atspi.Role.TERMINAL):
                    raise Unavailable("تبدیل داخل فیلد رمز یا ترمینال غیرفعال است.", "protected")
                if flags.contains(state.EDITABLE):
                    if "Text" in node.get_interfaces():
                        return node
            if not flags.contains(state.MANAGES_DESCENDANTS):
                queue.extend(children(node))
        except GLib.Error:
            continue
    raise Unavailable("به کادر نوشتن دسترسی ندارم. از کادر متن برای برنامه‌های ناسازگار KeyFlip استفاده کن.", "no-field")


def contents(node):
    n = Atspi.Text.get_character_count(node)
    if n < 0 or n > MAX_DOCUMENT + MAX_EDIT:
        raise Unavailable("بخش کوتاه‌تری را در کادر متن برای برنامه‌های ناسازگار وارد کن.", "large")
    value = Atspi.Text.get_text(node, 0, n)
    if value is None or len(value) != n:
        raise Unavailable("این ویرایشگر محدودهٔ متن را دقیق گزارش نمی‌کند.")
    return value


def cursor(node, offset):
    if Atspi.Text.get_n_selections(node):
        Atspi.Text.remove_selection(node, 0)
    Atspi.Text.set_caret_offset(node, offset)


@dataclass
class Draft:
    node: object
    text: str
    start: int
    end: int
    caret: int
    selected: bool

    @property
    def part(self):
        return self.text[self.start:self.end]

    def verify_selected(self):
        if not self.selected:
            raise Unavailable("برای این کادر متن را انتخاب کن و دوباره F10 را بزن.", "select")
        obj = self.node
        obj.clear_cache()
        flags = obj.get_state_set()
        if (obj.get_role() in (Atspi.Role.PASSWORD_TEXT, Atspi.Role.TERMINAL)
                or not flags.contains(Atspi.StateType.FOCUSED) or not flags.contains(Atspi.StateType.EDITABLE)
                or flags.contains(Atspi.StateType.DEFUNCT) or contents(obj) != self.text
                or selection(obj) != (self.start, self.end)):
            raise Unavailable("کادر یا انتخاب عوض شد.")

    def replace(self, result, paste=None):
        if result == self.part:
            return False
        if len(result) > MAX_EDIT:
            raise Unavailable("بخش کوتاه‌تری را انتخاب کن.", "large")
        obj = self.node
        obj.clear_cache()
        flags = obj.get_state_set()
        if (obj.get_role() in (Atspi.Role.PASSWORD_TEXT, Atspi.Role.TERMINAL)
                or not flags.contains(Atspi.StateType.EDITABLE)
                or not flags.contains(Atspi.StateType.FOCUSED)
                or contents(obj) != self.text):
            raise Unavailable("کادر یا نوشته تغییر کرده است. دوباره امتحان کن.")
        if (Atspi.Text.get_caret_offset(obj) != self.caret
                or selection(obj) != ((self.start, self.end) if self.selected else None)):
            raise Unavailable("انتخاب متن تغییر کرد. دوباره امتحان کن.")
        start, end = self.start, self.end
        if "EditableText" not in obj.get_interfaces():
            if paste:
                return paste(self, result)
            raise Unavailable("این ویرایشگر اجازهٔ جایگزینی متن را نمی‌دهد.", "readonly")
        before, tail = self.text[:start], self.text[end:]
        combined = self.text[:end] + result + tail
        expected = before + result + tail
        # Insert first. A rejected or truncated insertion must never cost the original.
        cursor(obj, end)
        if contents(obj) != self.text or Atspi.Text.get_n_selections(obj):
            raise Unavailable("ویرایشگر اجازهٔ جایگزینی متن را نداد.")
        try:
            Atspi.EditableText.insert_text(obj, end, result, len(result.encode("utf-8")))
        except GLib.Error:
            pass
        current = contents(obj)
        if current == combined:
            try:
                Atspi.EditableText.delete_text(obj, start, end)
            except GLib.Error:
                pass
            current = contents(obj)
        if current != expected:
            # Undo only a verified prefix of our own insertion, never other edits.
            n = len(current) - len(self.text)
            if (0 < n <= len(result) and current == self.text[:end] + result[:n] + tail
                    and contents(obj) == current):
                Atspi.EditableText.delete_text(obj, end, end+n)
            if contents(obj) == self.text:
                cursor(obj, self.caret)
                if self.selected:
                    Atspi.Text.add_selection(obj, start, end)
                if n == 0 and paste:
                    return paste(self, result)
                raise Unavailable("ویرایشگر جایگزینی را قبول نکرد. متن اصلی حفظ شد.", "rejected")
            raise Unavailable("ویرایشگر هم‌زمان متن را تغییر داد. نتیجه را پیش از ادامه بررسی کن.")
        cursor(obj, start + len(result) if self.selected else min(start + len(result), self.caret))
        return True


def selection(node):
    n = Atspi.Text.get_n_selections(node)
    if n > 1:
        raise Unavailable("فقط یک محدودهٔ متن را انتخاب کن.")
    if n == 1:
        sel = Atspi.Text.get_selection(node, 0)
        if sel.start_offset != sel.end_offset:
            return tuple(sorted((sel.start_offset, sel.end_offset)))
    return None


def capture(target_pid=None, allow_empty_line=False):
    node = focused_field(target_pid)
    value = contents(node)
    if len(value) > MAX_DOCUMENT:
        raise Unavailable("سند بسیار بزرگ است. بخش مورد نظر را در کادر KeyFlip وارد کن.", "large")
    # GTK4 may expose a masked entry as ordinary TEXT.
    if value and set(value) <= set("•●*◦"):
        raise Unavailable("تبدیل داخل فیلد رمز غیرفعال است.", "protected")
    caret = Atspi.Text.get_caret_offset(node)
    selected = selection(node)
    if not 0 <= caret <= len(value):
        raise Unavailable("مکان نشانگر مشخص نشد.")
    a, b = span(value, caret, selected)
    if not (allow_empty_line and not selected) and (a == b or not value[a:b].strip()):
        raise Unavailable("خط یا کادر خالی است.", "empty")
    if "\ufffc" in value[a:b] or b-a > MAX_EDIT:
        raise Unavailable("بخش کوتاه‌تری از متن ساده را انتخاب کن.", "large")
    return Draft(node, value, a, b, caret, bool(selected))
