import Foundation

private struct CheckFailure: Error, CustomStringConvertible {
    let description: String
}

/// Run against the same dictionaries and HTML fixture used for Windows and Linux.
func coreTests(data: URL, fixture: URL) throws {
    var count = 0
    func check(_ passed: Bool, _ label: String, line: Int = #line) throws {
        if !passed { throw CheckFailure(description: "CoreTests.swift \(line) — \(label)") }
        count += 1
    }
    let layout = FlipLayout()
    let originals = [
        ("sghl o,f isjd", "سلام خوب هستی"),
        ("hello", "اثممخ"),
        ("world", "صخقمی"),
        ("🙂 sghl\r\nnkdh", "🙂 سلام\r\nدنیا"),
        (";ghs", "کلاس"),
        ("123", "۱۲۳"),
        ("m", "پ"),
        ("👩‍💻 sghl", "👩‍💻 سلام")
    ]
    for (us, fa) in originals {
        let toPersian = layout.flip(us, activePersian: true)
        try check(toPersian.0 == fa && toPersian.1, "US to Persian \(us)")
        let toUS = layout.flip(fa)
        try check(toUS.0 == us && !toUS.1, "Persian to US \(fa)")
    }
    let alternate = FlipLayout(overrides: ["m": "ئ", "\\": "پ", "$": "ریال"])
    try check(alternate.flip("m\\").0 == "ئپ", "layout overrides")
    try check(alternate.flip("ئپ").0 == "m\\", "unshifted reverse keys")
    try check(alternate.flip("ریال").0 == "$", "multi-scalar output")
    try check(layout.flip("سلام").0 == "sghl", "reverse layout")
    try check(layout.flip(".", activePersian: true).1 == false, "ambiguous symbol")
    try check(layout.flip("eQ").0 == "ث\u{652}", "combining mark from Shift")
    try check(layout.flip("ث\u{652}").0 == "eQ", "reverse combining mark")

    let draft = "🙂\r\nsghl\r\nخوب"
    func span(_ start: Int, _ length: Int = 0, smart: Bool = false) -> NSRange? {
        flipRange(draft, NSRange(location: start, length: length), smart: smart)
    }
    for caret in [4, 6, 8, 9] {
        try check(span(caret) == NSRange(location: 4, length: 4), "line at UTF-16 offset \(caret)")
    }
    try check(span(13) == NSRange(location: 10, length: 3), "final line")
    try check(span(0, 6, smart: true) == NSRange(location: 0, length: 6), "selected text wins")
    try check(span(7, smart: true) == NSRange(location: 0, length: 13), "whole draft")
    try check(span(1) == nil && span(0, 1) == nil, "no split surrogate")
    try check(span(NSNotFound) == nil && span(2, Int.max) == nil && span(-1) == nil, "invalid ranges")
    try check(flipRange("\n", NSRange(location: 1, length: 0), smart: false)?.length == 0, "blank line")
    try check(flipRange("a\u{2028}b\u{2029}c", NSRange(location: 2, length: 0), smart: false)
              == NSRange(location: 2, length: 1), "Unicode line breaks")

    let reviewer = try Reviewer(data: data)
    func direct(_ text: String, _ expected: String, _ label: String,
                caps: Bool = false, map: FlipLayout = FlipLayout()) throws {
        let output = reviewer.direct(text, layout: map, activePersian: true, capsLock: caps).0
        try check(output.utf16.elementsEqual(expected.utf16), label + " got " + String(output.prefix(100)))
    }
    let pages = try String(contentsOf: fixture.deletingLastPathComponent().appendingPathComponent("pages.tsv"), encoding: .utf8)
    for row in pages.split(whereSeparator: \.isNewline) {
        let cells = row.components(separatedBy: "\t")
        guard cells.count == 3, let repetitions = Int(cells[0]), (2...1000).contains(repetitions)
            else { throw CheckFailure(description: "Invalid page fixture") }
        let input = String(repeating: cells[1] + "\n", count: repetitions)
        let expected = String(repeating: cells[2] + "\n", count: repetitions)
        for start in [0, input.utf16.count] {
            let item = try Correction(text: input, selection: NSRange(location: start, length: 0),
                                      layout: layout, reviewer: reviewer)
            try check(item.wholePage && item.output.utf16.elementsEqual(expected.utf16), "shared whole page \(row)")
        }
        let selection = try Correction(text: input, selection: NSRange(location: 0, length: cells[1].utf16.count),
                                       layout: layout, reviewer: reviewer)
        try check(!selection.wholePage && selection.output == cells[2], "selection overrides page")
    }
    let long = String(repeating: "sghl nkdh\r\n", count: 10)
    let variants = long + "\n  \rsghl\u{0085}sghl\u{2028}sghl\u{2029}"
    let desired = variants.replacingOccurrences(of: "sghl", with: "سلام").replacingOccurrences(of: "nkdh", with: "دنیا")
    let converted = reviewer.page(variants, layout: layout)
    try check(converted?.0.utf16.elementsEqual(desired.utf16) == true && converted?.1 == true, "mixed separators")
    let limit = String(repeating: "sghl\n", count: 50_000)
    try check(reviewer.page(limit, layout: layout)?.0 == String(repeating: "سلام\n", count: 50_000), "250k input")
    try check(reviewer.page(limit + " ", layout: layout) == nil, "250k input bound")
    try check(reviewer.page(long, layout: layout) != nil, "80 letters qualifies")
    try check(reviewer.page(String(long.dropLast(6)), layout: layout) == nil, "under 80 letters")
    for guardLine in ["سلام دنیا", "hello world", "اثممخ صخقمی", "sghl systemctl status", "123", "…",
                      "\u{fffc} sghl", "\u{fffd} sghl", "~~~sghl"] {
        let mixed = long + guardLine
        let scope = try Correction(text: mixed, selection: NSRange(location: 2, length: 0),
                                   layout: layout, reviewer: reviewer)
        try check(!scope.wholePage && scope.output == "سلام دنیا", "current line only with \(guardLine)")
    }
    print("PASS page selection priority, 30 and 300 lines, mixed directions, blank last line, 250k limit")
    let samples = try String(contentsOf: fixture.deletingLastPathComponent().appendingPathComponent("automatic.tsv"), encoding: .utf8)
    let pairs = samples.split(whereSeparator: { $0.isNewline })
    try check(!pairs.isEmpty, "shared automatic examples")
    for row in pairs {
        let values = row.components(separatedBy: "\t")
        try check(values.count == 2, "input and expected output")
        try direct(values[0], values[1], "shared automatic example \(values[0])")
        try direct(values[1], values[1], "preserve second press \(values[1])")
    }
    try direct("سلام؟", "سلام؟", "Persian word with punctuation")
    try direct("I've just arrived.", "I've just arrived.", "contraction")
    let typo = "برو برام اطلاعتشو رو درار و دخفثس رو هم پیدا کن"
    let fixed = typo.replacingOccurrences(of: "دخفثس", with: "notes")
    try direct(typo, fixed, "correct only the English word in Persian prose")
    try direct(fixed, fixed, "second press preserves the result and unknown spellings")
    try direct("سلام دخفثس، خوبی؟", "سلام notes، خوبی؟", "attached punctuation")
    try direct("سلام،دخفثس،خوبی؟", "سلام،notes،خوبی؟", "no spaces around punctuation")
    try direct("و دخفثس", "و notes", "one-letter Persian anchor")
    try direct("بعد دخفثس", "بعد notes", "common Persian word also maps to English")
    try direct("بعد notes", "بعد notes", "common Persian collision on repeated press")
    try direct("sghl VMware vCenter OS CIDR", "سلام VMware vCenter OS CIDR", "inventory terms preserved")
    try direct("اطلاعتشو درار دخفثس", "اطلاعتشو درار notes", "unlisted Persian spellings")
    try direct("فایل دخفثس‌ رو پیدا کن", "فایل notes‌ رو پیدا کن", "preserve trailing ZWNJ")
    try direct("فایل اثممخ و دخفثس رو پیدا کن", "فایل hello و notes رو پیدا کن", "two repairs")
    try direct("سلام دنیا", "سلام دنیا", "already correct Persian sentence")
    try direct("اثممخ صخقمی", "hello world", "wrong layout across a whole line")
    try direct("فاهس هس ش فثسف", "this is a test", "short collision in English sentence")
    try direct("صاشف هس فاهس", "what is this", "another short collision")
    try direct("ه شپ هد ش اعققغ", "i am in a hurry", "one-letter English collisions")
    let headings = "VMware vCenter Cluster\nگیت‌هاب:\nسرورهای من\n192.0.2.18\nhost\tip\tos\tnotes\n"
    try direct(headings + typo, headings + fixed, "preserve unrelated multiline headings")
    try direct("sghl '/usr/share/keyflip data/sghl' 192.0.2.1",
               "سلام '/usr/share/keyflip data/sghl' 192.0.2.1", "single-quoted path")
    try direct("دخفثس", "notes", "single selection")
    try direct("sghl systemctl status o,f isjd", "سلام systemctl status خوب هستی", "mixed command")
    try direct("ms ]vh lk systemctl status ldckl kldhvi ][,vd ]; ;kl",
               "پس چرا من systemctl status میزنم نمیاره چجوری چک کنم", "short words with punctuation")
    try direct(#"\s ]vh lk systemctl status ldckl kldhvi ][,vd ]; ;kl"#,
               "پس چرا من systemctl status میزنم نمیاره چجوری چک کنم", "custom Persian keyboard", map: alternate)
    try direct("sghl sudo journalctl -u nginx.service --no-pager o,f",
               "سلام sudo journalctl -u nginx.service --no-pager خوب", "flags and service names")
    try direct("SGHL systemctl status", "سلام systemctl status", "Caps Lock off after typing")
    try direct("سلام O,F ISJD و API", "سلام خوب هستی و API", "Caps Lock in Persian", caps: true)
    try direct("systemctl status اثممخ", "systemctl status hello", "ignore commands for direction")
    try direct("sghl I need a new backup nkdh", "سلام I need a new backup دنیا", "English in prose")
    try direct("SGHL hF", "سلام آب", "Caps Lock with intentional shift", caps: true)
    try direct("sghl /opt/sghl https://example.org/a nkdh", "سلام /opt/sghl https://example.org/a دنیا", "paths")
    try direct("sghl \"C:\\Program Files\\Foo\\bar.exe\" 192.0.2.1:8080", "سلام \"C:\\Program Files\\Foo\\bar.exe\" 192.0.2.1:8080", "quoted paths and IP")
    try direct("```txt\nsghl دخفثس\n```\nسلام دخفثس", "```txt\nsghl دخفثس\n```\nسلام notes", "code fences")
    try direct("🙂\t" + typo + "\r\nاثممخ صخقمی\u{2028}sghl",
               "🙂\t" + fixed + "\r\nhello world\u{2028}سلام", "line-local directions and separators")
    try direct(String(repeating: typo + "\n", count: 60), String(repeating: fixed + "\n", count: 60), "60 lines")
    try direct("👩‍💻 " + fixed, "👩‍💻 " + fixed, "emoji sequence intact")
    try direct(layout.flip(typo).0, fixed, "recover incorrectly flipped phrase")
    let mixed = reviewer.scan(typo, layout: layout)
    try check(Reviewer.apply(typo, mixed) == fixed, "smart mode preserves the same surrounding text")
    try check(reviewer.direct(typo, layout: layout).1, "Persian sentence keeps Persian input")
    try check(!reviewer.direct("اثممخ صخقمی", layout: layout).1, "English destination for English sentence")
    print("PASS mixed Persian and English, Caps Lock, protected commands and repeated F10")
    let html = try String(contentsOf: fixture, encoding: .utf8)
    let prefix = "const source="
    guard let line = html.split(whereSeparator: { $0.isNewline }).first(where: { $0.hasPrefix(prefix) }),
          line.last == ";" else { throw CheckFailure(description: "Missing 30-line fixture") }
    let source = try JSONDecoder().decode(String.self, from: Data(line.dropFirst(prefix.count).dropLast().utf8))
    var lines = source.components(separatedBy: "\n")
    try check(lines.count == 30, "fixture line count")
    let expected = [(4, "اثممخ", "hello"), (9, "sghl", "سلام"), (13, ";ghs", "کلاس"),
                    (18, "صخقمی", "world"), (23, "nkdh", "دنیا"), (27, "o,f", "خوب")]
    let edits = reviewer.scan(source, layout: layout)
    try check(edits.count == expected.count, "expected six suggestions, got \(edits.count)")
    for (item, (line, old, new)) in zip(edits, expected) {
        try check(item.line == line && item.original == old && item.replacement == new && item.checked,
                  "expected correction on line \(line)")
        lines[line - 1] = lines[line - 1].replacingOccurrences(of: old, with: new)
    }
    let corrected = lines.joined(separator: "\n")
    try check(Reviewer.apply(source, edits) == corrected, "only the six wrong words changed")
    try check(Reviewer.apply(corrected, reviewer.scan(corrected, layout: layout)) == corrected, "idempotence")

    let twice = "sghl 👩‍💻\r\nsghl"
    var separate = reviewer.scan(twice, layout: layout)
    try check(separate.count == 2 && separate[1].line == 2, "independent repeated words")
    separate[0].checked = false
    try check(Reviewer.apply(twice, separate) == "sghl 👩‍💻\r\nسلام", "toggle one occurrence")
    try check(Reviewer.apply("changed", separate) == nil, "stale range")
    try check(Reviewer.apply(twice, [separate[1], separate[1]]) == nil, "overlap")
    let safe = """
    https://example.org/sghl user+sghl@example.org @sghl #sghl /opt/sghl sghl_123 hello سلام #سلام
    `sghl`
    ```
    sghl
    ```
    ~~~
    اثممخ
    ~~~
    """
    try check(reviewer.scan(safe, layout: layout).isEmpty, "skip URLs, paths, identifiers and code")
    print("PASS \(count) converter, UTF-16 range and smart review checks")
}
