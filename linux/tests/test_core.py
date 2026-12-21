import ast
import json
from pathlib import Path
import sys
import unittest

LINUX = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(LINUX))
from keyflip_core import Layout, apply, scan, span


def sample():
    html = (LINUX.parent / "tests/KeyFlip-Test-30.html").read_text(encoding="utf-8-sig")
    value = json.loads(html.split("const source=")[1].splitlines()[0].rstrip(";"))
    changes = ast.literal_eval(html.split("const corrections=")[1].splitlines()[0].rstrip(";"))
    expected = value.split("\n")
    for line, old, new in changes:
        expected[line-1] = expected[line-1].replace(old, new)
    return value, changes, "\n".join(expected)


class Core(unittest.TestCase):
    def test_roundtrip(self):
        for winkeys in [False, True]:
            layout = Layout(winkeys)
            self.assertEqual(layout.flip("sghl o,f isjd"), ("سلام خوب هستی", "ir"))
            self.assertEqual(layout.convert("سلام خوب هستی", True), "sghl o,f isjd")
            self.assertEqual(layout.flip("اثممخ"), ("hello", "us"))
            self.assertEqual(layout.flip("☀ sghl\nnkdh"), ("☀ سلام\nدنیا", "ir"))
            self.assertEqual(layout.convert("m", False), "ئ" if winkeys else "پ")

    def test_automatic(self):
        rows = (LINUX.parent / "tests/automatic.tsv").read_text(encoding="utf-8").splitlines()
        self.assertTrue(rows)
        for layout in (Layout(), Layout(True)):
            for row in rows:
                source, expected = row.split("\t")
                with self.subTest(source=source):
                    self.assertEqual(layout.flip(source)[0], expected)
                    self.assertEqual(layout.flip(expected)[0], expected)

    def test_context(self):
        source = "برو برام اطلاعتشو رو درار و دخفثس رو هم پیدا کن"
        result = source.replace("دخفثس", "notes")
        for keyboard in (Layout(), Layout(True)):
            self.assertEqual(keyboard.flip(source, True), (result, "ir"))
            self.assertEqual(keyboard.flip(result)[0], result)
            self.assertEqual(keyboard.flip(keyboard.convert(source, True))[0], result)
            self.assertEqual(keyboard.flip("دخفثس"), ("notes", "us"))
            self.assertEqual(keyboard.flip("سلام دخفثس، خوبی؟")[0], "سلام notes، خوبی؟")
            self.assertEqual(keyboard.flip("فایل اثممخ و دخفثس")[0], "فایل hello و notes")
            self.assertEqual(keyboard.flip("این متن درست است")[0], "این متن درست است")
            self.assertEqual(keyboard.flip("اثممخ صخقمی"), ("hello world", "us"))
            for sentence in ("this is a test", "what is this"):
                self.assertEqual(keyboard.flip(keyboard.convert(sentence, False)), (sentence, "us"))
            for sentence in ("و دخفثس", "اطلاعتشو درار دخفثس", "سلام،دخفثس،خوبی؟", "فایل دخفثس‌ رو پیدا کن"):
                self.assertEqual(keyboard.flip(sentence)[0], sentence.replace("دخفثس", "notes"))
            code = chr(96)*3+"txt\nsghl دخفثس\n"+chr(96)*3+"\n"
            self.assertEqual(keyboard.flip(code+source)[0], code+result)
            headings = ("چک‌لیست 👨‍💻\nVMware vCenter Cluster\nhost\tip\tos\tnotes\n"
                        "IPv4 / CIDR\n۱۹۲.۰.۲.۳۱\n192.0.2.1:8080\nآی‌پی‌ها\n")
            self.assertEqual(keyboard.flip(headings+source)[0], headings+result)
            self.assertEqual(keyboard.flip(headings+keyboard.convert(source, True))[0], headings+result)
            lines = "این متن درست است\r\nاثممخ صخقمی\n"+source+"\u2028"
            self.assertEqual(keyboard.flip(lines*50)[0], ("این متن درست است\r\nhello world\n"+result+"\u2028")*50)
            self.assertEqual(keyboard.flip("سلام /tmp/دخفثس و "+chr(96)+"دخفثس"+chr(96)+" و دخفثس")[0],
                             "سلام /tmp/دخفثس و "+chr(96)+"دخفثس"+chr(96)+" و notes")

    def test_commands(self):
        for windows in (False, True):
            layout = Layout(windows)
            question = ("\\s" if windows else "ms")+" ]vh lk systemctl status ldckl kldhvi ][,vd ]; ;kl"
            answer = "پس چرا من systemctl status میزنم نمیاره چجوری چک کنم"
            self.assertEqual(layout.flip(question), (answer, "ir"))
            self.assertEqual(apply(question, scan(question, layout)), answer)
            self.assertEqual(layout.flip("systemctl status اثممخ"), ("systemctl status hello", "us"))
            for term in ("systemctl", "systemctl status", "sudo journalctl -u nginx.service --no-pager",
                         "mytoolctl status", "(systemctl status),", "I need a backup", "git status\tDocker API",
                         "ssh user@192.0.2.17 -p 2222", "198.51.100.123/24", '"C:\\Program Files\\Foo\\bar.exe"',
                         "https://example.org/a /opt/example C:\\folder\\name", chr(96)+"customtool --foo"+chr(96)):
                self.assertEqual(layout.flip("sghl "+term+" o,f")[0], "سلام "+term+" خوب")
            self.assertEqual(layout.flip("systemctl status")[0], "systemctl status")

    def test_caps_lock(self):
        for layout in (Layout(), Layout(True)):
            self.assertEqual(layout.flip("SGHL O,F ISJD")[0], "سلام خوب هستی")
            self.assertEqual(layout.flip("SGHL systemctl status")[0], "سلام systemctl status")
            self.assertEqual(layout.flip("سلام O,F ISJD و API")[0], "سلام خوب هستی و API")
            self.assertEqual(layout.flip("SGHL hF", caps_lock=True)[0], "سلام آب")
            self.assertEqual(layout.convert("HC?", False), "آژ؟")
            self.assertEqual(layout.flip("HC?")[0], "HC?")
            self.assertEqual(layout.flip(";I", caps_lock=True)[0], "که")

    def test_spans(self):
        text = "🙂\r\nsghl\r\nخوب"
        self.assertEqual(span(text, 3), (3, 7))
        self.assertEqual(span(text, 7), (3, 7))
        self.assertEqual(span(text, 8), (3, 7))
        self.assertEqual(span(text, len(text)), (9, len(text)))
        self.assertEqual(span(text, 1, (5, 0)), (0, 5))
        self.assertEqual(span("", 0), (0, 0))
        with self.assertRaises(ValueError):
            span(text, 0, (0, 99))

    def test_draft(self):
        value, changes, expected = sample()
        self.assertEqual(len(value.splitlines()), 30)
        for layout in (Layout(), Layout(True)):
            matches = scan(value, layout)
            self.assertEqual([[m.line, m.original, m.replacement] for m in matches], changes)
            self.assertEqual(apply(value, matches), expected)
            self.assertEqual(apply(expected, scan(expected, layout)), expected)

    def test_independent_occurrences(self):
        text = "sghl 🙂 sghl"
        items = scan(text, Layout())
        self.assertEqual(len(items), 2)
        items[0].checked = False
        self.assertEqual(apply(text, items), "sghl 🙂 سلام")
        with self.assertRaises(ValueError):
            apply("changed", items)

    def test_protected(self):
        text = ("https://example.org/sghl user+sghl@host.com @sghl #sghl /opt/sghl "
                "sghl_123 hello سلام #سلام " + chr(96) + "sghl" + chr(96))
        self.assertEqual(scan(text, Layout()), [])


if __name__ == "__main__":
    unittest.main()
