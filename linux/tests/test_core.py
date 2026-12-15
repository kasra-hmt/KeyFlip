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
            self.assertEqual(layout.flip("سلام خوب هستی"), ("sghl o,f isjd", "us"))
            self.assertEqual(layout.flip("اثممخ"), ("hello", "us"))
            self.assertEqual(layout.flip("☀ sghl\nnkdh"), ("☀ سلام\nدنیا", "ir"))
            self.assertEqual(layout.flip("m")[0], "ئ" if winkeys else "پ")

    def test_spans(self):
        text = "🙂\r\nsghl\r\nخوب"
        self.assertEqual(span(text, 3), (3, 7))
        self.assertEqual(span(text, 7), (3, 7))
        self.assertEqual(span(text, 8), (3, 7))
        self.assertEqual(span(text, len(text)), (9, len(text)))
        self.assertEqual(span(text, 1, (5, 0), True), (0, 5))
        self.assertEqual(span(text, 3, smart=True), (0, len(text)))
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
