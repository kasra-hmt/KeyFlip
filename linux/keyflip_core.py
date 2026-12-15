"""Offline Persian/US keyboard conversion and per-occurrence suggestions."""
import ctypes as C
from dataclasses import dataclass
from functools import lru_cache
from pathlib import Path
import re
import unicodedata as ud

HERE = Path(__file__).resolve().parent
DATA = HERE / "data" if (HERE / "data").is_dir() else HERE.parent / "data"


class KeymapNames(C.Structure):
    _fields_ = [(name, C.c_char_p) for name in ("rules", "model", "layout", "variant", "options")]


def _xkb():
    lib = C.CDLL("libxkbcommon.so.0")
    ptr, uint = C.c_void_p, C.c_uint32
    signatures = {
        "context_new": (ptr, uint),
        "context_unref": (None, ptr),
        "keymap_new_from_names": (ptr, ptr, C.POINTER(KeymapNames), uint),
        "keymap_unref": (None, ptr),
        "keymap_key_by_name": (uint, ptr, C.c_char_p),
        "keymap_key_get_syms_by_level": (C.c_int, ptr, uint, uint, uint, C.POINTER(C.POINTER(uint))),
        "keysym_to_utf32": (uint, uint),
    }
    for name, (result, *args) in signatures.items():
        fn = getattr(lib, "xkb_" + name)
        fn.restype = result
        fn.argtypes = args
    return lib


@lru_cache(maxsize=2)
def mappings(winkeys=False):
    """Match physical keys at their plain and Shift levels using the system XKB data."""
    xkb = _xkb()
    ctx = xkb.xkb_context_new(0)
    if not ctx:
        raise RuntimeError("XKB context unavailable")
    names = KeymapNames(b"evdev", b"pc105", b"us,ir", b",winkeys" if winkeys else b",", b"")
    keymap = xkb.xkb_keymap_new_from_names(ctx, C.byref(names), 0)
    xkb.xkb_context_unref(ctx)
    if not keymap:
        raise RuntimeError("US/Persian layout missing from xkb-data")

    def character(code, group, level):
        syms = C.POINTER(C.c_uint32)()
        count = xkb.xkb_keymap_key_get_syms_by_level(keymap, code, group, level, C.byref(syms))
        if count == 1:
            val = xkb.xkb_keysym_to_utf32(syms[0])
            return chr(val) if val else None

    forward, reverse = {}, {}
    keys = ["TLDE", "BKSL"] + [
        f"{row}{n:02}" for row, size in (("AE", 12), ("AD", 12), ("AC", 11), ("AB", 10))
        for n in range(1, size + 1)
    ]
    try:
        for level in (0, 1):
            for name in keys:
                code = xkb.xkb_keymap_key_by_name(keymap, name.encode())
                us, ir = (character(code, group, level) for group in (0, 1))
                if us and ir:
                    forward[us] = ir
                    reverse.setdefault(ir, us)
    finally:
        xkb.xkb_keymap_unref(keymap)
    if forward.get("s") != "س" or len(forward) < 90:
        raise RuntimeError("Incomplete Persian XKB map")
    return forward, reverse


def is_fa(c):
    return "\u0600" <= c <= "\u06ff" and ud.category(c)[0] in "LM"


class Layout:
    def __init__(self, winkeys=False):
        self.forward, self.reverse = mappings(winkeys)
        self.tables = (str.maketrans(self.forward), str.maketrans(self.reverse))

    def convert(self, text, from_fa):
        return text.translate(self.tables[int(from_fa)])

    def flip(self, text, active_fa=False):
        persian = sum(is_fa(c) for c in text)
        english = sum(c.isascii() and c.isalpha() for c in text)
        if persian == english:
            persian = sum(c in self.reverse and c not in self.forward for c in text)
            english = sum(c in self.forward and c not in self.reverse for c in text)
        from_fa = active_fa if persian == english else persian > english
        return self.convert(text, from_fa), "us" if from_fa else "ir"


def span(text, caret, selection=None, smart=False):
    if selection and selection[0] != selection[1]:
        a, b = sorted(selection)
        if not 0 <= a <= b <= len(text):
            raise ValueError("Invalid selection")
        return a, b
    if smart:
        return 0, len(text)
    if not 0 <= caret <= len(text):
        raise ValueError("Invalid caret")
    if 0 < caret < len(text) and text[caret-1:caret+1] == "\r\n":
        caret -= 1
    a = b = caret
    while a and text[a-1] not in "\r\n\u2028\u2029":
        a -= 1
    while b < len(text) and text[b] not in "\r\n\u2028\u2029":
        b += 1
    return a, b


_FA_NORMAL = str.maketrans({"ك": "ک", "ي": "ی", "ى": "ی", "ـ": None, "\u200c": None})


def normal(word, fa):
    if not fa:
        return word.lower().replace("’", "'")
    return "".join(c for c in word.translate(_FA_NORMAL) if ud.category(c) != "Mn")


@lru_cache(maxsize=1)
def dictionaries():
    books = ({}, {})
    for fa, lang in enumerate(("en", "fa")):
        with (DATA / (lang + ".txt")).open(encoding="utf-8-sig") as src:
            for rank, line in enumerate(src, 1):
                word = normal(line.rsplit(" ", 1)[0], fa)
                if word and all(is_fa(c) if fa else (c.isascii() and (c.isalpha() or c == "'")) for c in word):
                    books[fa].setdefault(word, rank)
        for word in (HERE / ("extra-" + lang + ".txt")).read_text(encoding="utf-8").split():
            books[fa][normal(word, fa)] = 1
    return books


def known(raw, fa, book):
    word = normal(raw, fa)
    if word in book:
        return True
    if fa:
        for prefix in ("می", "نمی"):
            if word.startswith(prefix) and len(word) >= len(prefix)+3 and word[len(prefix):] in book:
                return True
    endings = ("هایمان", "هایتان", "هایشان", "هایی", "ها", "های", "ترین", "تر", "مان",
               "تان", "شان", "ام", "ات", "اش") if fa else ("ing", "ers", "ed", "es", "ly", "s", "'s")
    for ending in endings:
        if word.endswith(ending) and len(word) >= len(ending)+3:
            stem = word[:-len(ending)]
            if stem in book or (not fa and (stem+"e" in book or
                    (stem[-1] == stem[-2] and stem[:-1] in book))):
                return True
    return False


@dataclass
class Change:
    start: int
    original: str
    replacement: str
    line: int
    checked: bool
    rank: int
    from_fa: bool


def apply(text, changes):
    pieces = []
    pos = 0
    for change in changes:
        if not change.checked:
            continue
        if change.start < pos or not text.startswith(change.original, change.start):
            raise ValueError("Text changed")
        pieces.extend((text[pos:change.start], change.replacement))
        pos = change.start + len(change.original)
    return "".join(pieces) + text[pos:]


EDGE = ";,.'[]\\"
NAMES = ("Python JavaScript TypeScript ChatGPT OpenAI GitHub GitLab Windows PowerPoint Excel "
         "Word Chrome Firefox Outlook Microsoft Linux Android Telegram WhatsApp YouTube Photoshop "
         "VSCode API HTTP HTTPS USB SQL JSON HTML CSS PDF UTF VPN WiFi Bluetooth Docker Google Ubuntu").split()
_CODE = chr(96)
_SKIP = re.compile(
    rf"{_CODE}{{3}}[\s\S]*?(?:{_CODE}{{3}}|\Z)|~{{3}}[\s\S]*?(?:~{{3}}|\Z)|{_CODE}[^{_CODE}\n]*{_CODE}"
    r"|(?:https?://|ftp://|www\.)\S+|(?<![\w.+-])[\w.+-]+@[\w.-]+\.[a-z]{2,}|[@#][\w\u200c]+"
    r"|(?:[a-z]:[\\/]|/|\./|~/)\S+|(?<![\w.-])(?:[a-z0-9_-]+\.)+[a-z]{2,}(?:/\S*)?"
    r"|(?<![\w\u200c])[\w\u200c]*[\d_][\w\u200c]*", re.I)
_TOKEN = re.compile(r"[a-zA-Z;,.'\[\]\\]+|[\u0620-\u063f\u0641-\u065f\u0670-\u06d3\u200c]+")


def scan(text, layout):
    books = dictionaries()
    aliases = {layout.convert(name, False): name for name in NAMES}
    changes = []
    line = 1
    pos = 0
    # Mask protected zones at their original offsets. Limit matches to individual
    # words so long unbroken input cannot cause quadratic searches.
    masked = list(text)
    for match in _SKIP.finditer(text):
        masked[match.start():match.end()] = " " * len(match[0])
    clean = "".join(masked)
    for token in re.finditer(r"\S+", clean):
        start, word = token.start(), token[0]
        if len(word) > 160:
            continue
        line += len(re.findall(r"\r\n|[\n\r\u2028\u2029]", text[pos:start]))
        pos = start
        name = word.rstrip("!?.،؛,؟")
        if name in aliases and not known(name, True, books[1]):
            changes.append(Change(start, name, aliases[name], line, len(name) >= 4, 1, True))
            continue
        for match in _TOKEN.finditer(word):
            raw = match[0]
            at = start + match.start()
            fa = not raw.isascii()
            core = raw if fa else raw.strip(EDGE)
            if not core or len(raw) > 64 or known(core, fa, books[fa]):
                continue
            if not fa and (core.isupper() or any(ch.isupper() for ch in core[1:])):
                continue
            candidates = []
            for part in dict.fromkeys((raw, raw.lstrip(EDGE), raw.rstrip(EDGE), core)):
                if len(part) < 2:
                    continue
                replacement = layout.convert(part, fa)
                alt = normal(replacement, not fa)
                rank = books[not fa].get(alt)
                if rank and len(alt) >= 2 and replacement != part:
                    candidates.append((rank, part, replacement))
            if candidates:
                rank, part, replacement = min(candidates, key=lambda x: x[0])
                strong = (len(part) >= 4 and rank <= 12000) or (len(part) == 3 and rank <= 300)
                changes.append(Change(at + raw.index(part), part, replacement, line, strong, rank, fa))
    for left, right in zip(changes, changes[1:]):
        gap = text[left.start+len(left.original):right.start]
        if left.line == right.line and left.from_fa == right.from_fa and gap.isspace() and len(gap) <= 4:
            if left.checked and right.rank <= 1500:
                right.checked = True
            if right.checked and left.rank <= 1500:
                left.checked = True
    return changes
