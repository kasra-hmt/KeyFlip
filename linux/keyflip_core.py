"""Offline Persian/US keyboard conversion and per-occurrence suggestions."""
import ctypes as C
from dataclasses import dataclass
from functools import lru_cache
from pathlib import Path
import re
import unicodedata as ud

HERE = Path(__file__).resolve().parent
DATA = HERE / "data" if (HERE / "data").is_dir() else HERE.parent / "data"

# The portable builder embeds the same rules in this module.
_WRITING_RULES = None
WRITING_LIMIT = 12_000
_PROTECTED = re.compile(
    r"(?m:^[ \t]*>[^\r\n]*)|\x60\x60\x60[\s\S]*?(?:\x60\x60\x60|\Z)|\x60[^\x60\n]*\x60"
    r"|(?<!\S)(?:https?://|www\.|[^\s\x60]*[@_/\\=#\d]|[\w.-]+[.-]\w)\S*",
    re.I)
_HELLO = re.compile(r"^(?:سلام|با سلام(?: و احترام)?|درود|وقت بخیر|hi|hello|dear|hey|"
                    r"good (?:morning|afternoon|evening))\b(?: [^\n،,!.?]{1,40}[،,])?[،,! ]*", re.I)
_ENDING = re.compile(r"^(?:با احترام|با تشکر|با سپاس|ارادتمند|سپاسگزارم|ممنونم?|مرسی|"
                     r"(?:(?:best|kind|warm) )?regards|best|sincerely|thank you|thanks|cheers|سپاس)\s*[,،.!]?$", re.I)
_INTRO = re.compile(r"پیرو پیام قبلی|following up on my previous message", re.I)


@lru_cache(maxsize=1)
def _writing_rules():
    rows = _WRITING_RULES or (DATA / "writing.tsv").read_text(encoding="utf-8-sig")
    rules = {}
    for row in rows.splitlines():
        if not row or row.startswith("#"):
            continue
        lang, style, old, new = row.split("\t")
        word = r"[\w\u200c\u064b-\u065f\u0300-\u036f]"
        pattern = re.compile(r"(?<!" + word + ")" + re.escape(old) + r"(?!" + word + ")", re.I)
        rules.setdefault(style, []).append((old.lower(), pattern, "" if new == "~" else new))
    return rules


def _match_case(old, new):
    if new in ("ASAP", "I") or new.startswith(("I ", "I'")):
        return new
    first = new[:1].upper() if old[0].isupper() else new[:1].lower()
    return first + new[1:]


def write_suggestion(source, style="polish", email=False):
    """Return an editable body and separate subject, without any I/O beyond local rules."""
    if style not in ("polish", "formal", "friendly", "concise", "followup"):
        raise ValueError("Unknown writing style")
    if len(source.encode("utf-16-le")) > 2 * WRITING_LIMIT:
        raise ValueError("Draft too long")
    if not source.strip() or "\0" in source:
        return "", ""
    head = source[:len(source) - len(source.lstrip())]
    tail = source[len(source.rstrip()):]
    source = source.strip()
    safe = _PROTECTED.split(source)
    tokens = _PROTECTED.findall(source)
    text = "\0".join(safe)
    fa = sum(map(is_fa, text)) > len(re.findall("[a-zA-Z]", text))
    text = re.sub(r"(?<=\S) {2,}(?=\S)", " ", text)
    text = re.sub(r"(?<=\S) +([!?,.;:،؛؟])", r"\1", text)
    text = re.sub(r"([!?,;:،؛؟])(?=[^\W\d_])", r"\1 ", text)
    passes = ["polish"]
    if style == "followup":
        passes.append("formal")
    if style != "polish":
        passes.append(style)
    lower = text.lower()
    for phase in passes:
        for key, pattern, new in _writing_rules()[phase]:
            if key in lower:
                text = pattern.sub(lambda match: _match_case(match[0], new), text)
                lower = text.lower()
    text = re.sub(r"(?<=\S) {2,}(?=\S)", " ", text)
    if style == "concise":
        text = re.sub(r"(?m)^ (?=\S)", "", text)
    text = re.sub(r"(?m)(^|[.!?] )([a-z])(?=[a-z]+\b)", lambda m: m[0].upper(), text)
    protected = iter(tokens)
    body = re.sub("\0", lambda _: next(protected), text)
    if not body.strip():
        body = source
    lines = [line.strip() for line in body.splitlines() if line.strip()]
    greeting = _HELLO.match(lines[0])
    subject = ""
    for line in lines:
        if _ENDING.match(line) or _INTRO.match(line) or line.startswith(">"):
            continue
        if _HELLO.match(line) and len(lines) > 1:
            continue
        topic = _HELLO.sub("", line)
        if topic:
            subject = topic[:64].rstrip(". ،,") + ("…" if len(topic) > 64 else "")
            break
    nl = "\r\n" if "\r\n" in body else "\n"
    if style == "followup" and not _INTRO.search(body):
        intro = "پیرو پیام قبلی،" if fa else "Following up on my previous message,"
        if greeting:
            idx = len(lines[0]) if len(lines) > 1 else greeting.end()
            rest = body[idx:].lstrip()
            if rest and not _PROTECTED.match(rest):
                rest = re.sub(r"^[a-z](?=[a-z]+\b)", lambda m: m[0].upper(), rest)
            body = body[:idx].rstrip() + nl + intro + (nl + rest if rest else "")
        else:
            body = intro + nl + body
    if email:
        friendly = style == "friendly"
        hello = ("سلام" if friendly else "با سلام و احترام") if fa else ("Hi," if friendly else "Hello,")
        closing = ("با تشکر" if friendly else "با احترام") if fa else ("Best," if friendly else "Best regards,")
        if not greeting:
            body = hello + nl * 2 + body
        if not any(_ENDING.match(line) for line in lines[-3:]):
            body = body + nl * 2 + closing
    return head + body + tail, subject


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


_TOOLS = frozenset((
    "sudo systemctl journalctl systemd service restart reload enable disable status "
    "apt apt-get dpkg dnf yum pacman snap rpm bash zsh ssh sshd scp sftp curl wget "
    "git nginx apache2 httpd ufw iptables nft netstat ip ping dig nslookup traceroute "
    "ls cd pwd chmod chown grep awk sed cat tail head mkdir touch find ps top htop "
    "docker podman compose kubectl helm ansible terraform npm pip python3 node "
    "mysql mariadb postgres postgresql redis openssl powershell winget cmd os cidr vmware vcenter cli dns wsl rsync"
).split())
_PATH = r"(?:[a-z]:[\\/]|\\\\|(?:\.{1,2}|~)?/)"
_LITERAL = re.compile(
    rf"(?:https?://|ftp://|www\.|{_PATH}).+|--?[a-z][\w.-]*(?:=\S+)?"
    r"|[a-z][a-z0-9]*[.@_/-][\w.@+/-]+|[\w.+-]+@[\w.-]+\.[a-z]{2,}|[a-z]+ctl", re.I | re.ASCII)
_EDGES = ".,;:!?(){}[]<>\"'«»،؛؟"
_CODE = chr(96)
_TERMS = re.compile(rf"""{_CODE}[^{_CODE}]*{_CODE}|"{_PATH}[^"]*"|'{_PATH}[^']*'|\S+""", re.I)
_FA_RUN = re.compile(r"[\u0620-\u063f\u0641-\u065f\u0670-\u06d3\u200c]+")
_SWAP_CASE = str.maketrans("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz",
                           "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ")


def literal(token):
    word = token.strip(_EDGES)
    return (token.startswith(_CODE) and token.endswith(_CODE) and len(token) > 1
            or any(c.isdecimal() for c in token)
            or bool(_LITERAL.fullmatch(word)) or word.lower() in _TOOLS)


def english(word, book):
    if word.lower() in _TOOLS:
        return True
    if len(word) == 2:
        # Rare abbreviations such as "lk" can also be common Persian words (من).
        return book.get(word.lower(), 99999) <= 3000
    return 3 <= len(word) <= 80 and known(word, False, book)


class Layout:
    def __init__(self, winkeys=False):
        self.forward, self.reverse = mappings(winkeys)
        self.tables = (str.maketrans(self.forward), str.maketrans(self.reverse))

    def convert(self, text, from_fa):
        return text.translate(self.tables[int(from_fa)])

    def flip(self, text, active_fa=False, caps_lock=False):
        """Correct independent lines and keep the layout of the last changed line."""
        target = "ir" if active_fa else "us"
        result = []
        fence = None
        for row in text.splitlines(keepends=True):
            marker = row.lstrip()[:3]
            if fence or marker in (_CODE*3, "~~~"):
                if fence == marker:
                    fence = None
                elif not fence:
                    fence = marker
                result.append(row)
                continue
            corrected, lang = self._line(row, active_fa, caps_lock)
            result.append(corrected)
            if row != corrected:
                target = lang
        return "".join(result), target

    def _persian_context(self, raw):
        en, fa = dictionaries()
        count = persian = latin = 0
        for token in raw:
            for match in _FA_RUN.finditer(token):
                word = match[0]
                if len(word) > 80:
                    continue
                clean = normal(word, True)
                if not clean:
                    continue
                count += 1
                if (len(clean) >= 2 or clean == "و") and known(clean, True, fa):
                    persian += 1
                alt = self.convert(word, True)
                if alt in ("a", "i", "I") or english(alt, en):
                    latin += 1
        if not count:
            return False
        if count == 1:
            return bool(persian)
        # A wrong-layout English sentence can contain Persian words like هس ("is").
        if latin >= 2 and latin > persian and latin * 4 >= count * 3:
            return False
        return persian > 0 or count >= 2 and (latin > 0 or any(re.search("[a-zA-Z]", t) for t in raw))

    def _line(self, line, active_fa, caps_lock):
        terms = list(_TERMS.finditer(line))
        en, fa = dictionaries()
        protected = [literal(t[0]) for t in terms]
        words = [t[0].strip(_EDGES) for t in terms]
        raw = [t[0] for t, skip in zip(terms, protected) if not skip]
        def correct_words():
            # Unknown spellings in Persian prose are not proof of a layout error.
            # Probe only unprotected text, then splice accepted changes into the original.
            probe = list(line)
            for term, skip in zip(terms, protected):
                part = term[0]
                if skip and literal(part):
                    probe[term.start():term.end()] = " " * len(part)
                elif (3 <= len(part) <= 80 and part.isascii() and part.isupper()
                      and not english(part, en) and self.convert(part.lower(), False) in fa):
                    probe[term.start():term.end()] = part.lower()
            changes = [c for c in scan("".join(probe), self) if c.checked]
            for c in changes:
                c.original = line[c.start:c.start+len(c.original)]
            return apply(line, changes)

        if self._persian_context(raw):
            return correct_words(), "ir"

        for i, word in enumerate(words):
            part = terms[i][0]
            if protected[i]:
                continue
            if english(word, en):
                # Edge punctuation may itself be a Persian letter.
                protected[i] = word == part or self.convert(part.lower(), False) not in fa
            elif part in ("I", "a"):
                protected[i] = any(english(words[j], en) or re.search("['’]", words[j])
                                   for j in (i-1, i+1) if 0 <= j < len(words))
            elif re.fullmatch("[a-zA-Z]+['’](s|ll|re|ve|d|t|m)", word, re.I):
                stem = re.split("['’]", word)[0]
                protected[i] = stem == "I" or english(stem, en)
            elif 4 <= len(word) <= 80 and re.fullmatch("[a-zA-Z\U00010000-\U0010ffff]+", word):
                if re.search("[a-z][A-Z]", word) and not ("B" in word and self.forward.get("B") == "\u200c"):
                    protected[i] = True
                elif not word.isascii():
                    protected[i] = english(re.sub("[\U00010000-\U0010ffff]", "", word), en)
                elif word[0].isupper() or len(word) >= 9:
                    protected[i] = not any(known(self.convert(w, False), True, fa)
                                           for w in (word, word.lower()))
        source = "".join(t[0] for t, skip in zip(terms, protected) if not skip)
        persian = sum(is_fa(c) for c in source)
        latin = sum(c.isascii() and c.isalpha() for c in source)
        if persian == latin:
            persian = sum(c in self.reverse and c not in self.forward for c in source)
            latin = sum(c in self.forward and c not in self.reverse for c in source)
        from_fa = active_fa if persian == latin else persian > latin
        upper = sum("A" <= c <= "Z" for c in source)
        lower = sum("a" <= c <= "z" for c in source)
        fold = not from_fa and ((not lower and upper >= 3) or (caps_lock and upper > lower*2))
        # Apply the same evidence threshold to single words and multiline selections.
        # For incomplete evidence in a short phrase, accept only confident edits.
        evidence = unknown = 0
        standard_space = False
        for term, skip in zip(terms, protected):
            if skip:
                continue
            part = term[0].translate(_SWAP_CASE) if fold else term[0]
            mapped = self.convert(part, from_fa).strip(_EDGES)
            if not from_fa and "\u200c" in mapped[1:]:
                standard_space = True
            if 2 <= len(mapped) <= 80 and known(mapped, not from_fa, en if from_fa else fa):
                evidence += 1
            else:
                unknown += 1
        if not evidence or (not standard_space and not from_fa and evidence <= 3 and unknown):
            return correct_words(), "us" if from_fa else "ir"
        pieces = []
        pos = 0
        for term, skip in zip(terms, protected):
            if skip:
                continue
            part = term[0].translate(_SWAP_CASE) if fold else term[0]
            pieces.extend([line[pos:term.start()], self.convert(part, from_fa)])
            pos = term.end()
        return "".join(pieces)+line[pos:], "us" if from_fa else "ir"


def span(text, caret, selection=None):
    if selection and selection[0] != selection[1]:
        a, b = sorted(selection)
        if not 0 <= a <= b <= len(text):
            raise ValueError("Invalid selection")
        return a, b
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
    books[0].update(dict.fromkeys(_TOOLS, 1))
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
_SKIP = re.compile(
    rf"{_CODE}{{3}}[\s\S]*?(?:{_CODE}{{3}}|\Z)|~{{3}}[\s\S]*?(?:~{{3}}|\Z)|{_CODE}[^{_CODE}\n]*{_CODE}"
    r"|(?:https?://|ftp://|www\.)\S+|(?<![\w.+-])[\w.+-]+@[\w.-]+\.[a-z]{2,}|[@#][\w\u200c]+"
    rf"""|"{_PATH}[^"\n]*"|'{_PATH}[^'\n]*'|{_PATH}\S+|(?<![\w.-])(?:[a-z0-9_-]+\.)+[a-z]{{2,}}(?:/\S*)?"""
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
            raw = match[0].strip("\u200c")
            at = start + match.start() + len(match[0])-len(match[0].lstrip("\u200c"))
            fa = not raw.isascii()
            core = raw if fa else raw.strip(EDGE)
            if len(raw) < 2 or len(raw) > 64 or (known(core, True, books[1]) if fa else english(core, books[0])):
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
