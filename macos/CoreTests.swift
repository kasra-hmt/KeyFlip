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
    let writer = try Writer()
    let examples = try String(contentsOf: fixture.deletingLastPathComponent().appendingPathComponent("writing.tsv"),
                              encoding: .utf8)
    for row in examples.split(whereSeparator: \.isNewline) {
        let cells = row.split(separator: "\t").map(String.init)
        guard cells.count == 3, let style = WritingStyle(rawValue: cells[0]) else {
            throw CheckFailure(description: "Invalid writing fixture")
        }
        let actual = writer.suggest(cells[1], style: style, email: false).body
        try check(actual == cells[2], "Writing fixture \(row) yielded \(actual)")
    }
    let phrases = try String(contentsOf: fixture.deletingLastPathComponent().deletingLastPathComponent()
        .appendingPathComponent("data/writing.tsv"), encoding: .utf8)
    for row in phrases.split(whereSeparator: \.isNewline) {
        let cells = row.split(separator: "\t").map(String.init)
        guard cells.count == 4, let style = WritingStyle(rawValue: cells[1]) else {
            throw CheckFailure(description: "Invalid phrase")
        }
        let source = cells[0] == "fa" ? "پیش \(cells[2]) بعد" : "Before \(cells[2]) after"
        let actual = writer.suggest(source, style: style, email: false).body
        let valid = cells[3] == "~" ? !actual.localizedCaseInsensitiveContains(cells[2]) :
            actual.localizedCaseInsensitiveContains(cells[3])
        try check(valid, "Phrase \(row) yielded \(actual)")
    }
    let sample = "لطفاً فایل رو بفرست."
    let polished = writer.suggest(sample, style: .formal, email: true)
    try check(polished.body == "با سلام و احترام\n\nلطفاً فایل را ارسال کنید.\n\nبا احترام", "Persian frame")
    try check(polished.subject == "لطفاً فایل را ارسال کنید.", "subject separate")
    let letter = "Hi Ana,\n\nPlease check teh file.\n\nBest regards,\nSam"
    let follow = writer.suggest(letter, style: .followup, email: true).body
    try check(follow.contains("Following up on my previous message,") && follow.hasPrefix("Hi Ana,") &&
              follow.hasSuffix("Best regards,\nSam"), "greeting, follow-up and signature")
    try check(writer.suggest(follow, style: .followup, email: true).body == follow, "duplicate follow-up")
    let inline = writer.suggest("سلام لطفا گزارش رو بفرست\nبا احترام", style: .followup, email: true).body
    try check(inline == "سلام\nپیرو پیام قبلی،\nلطفاً گزارش را ارسال کنید\nبا احترام", "inline greeting")
    try check(writer.suggest(inline, style: .followup, email: true).body == inline, "repeat inline follow-up")
    try check(writer.suggest("Hi Ali, check teh file.", style: .followup, email: true).body
              .hasPrefix("Hi Ali,\nFollowing up on my previous message,"), "recipient preserved")
    try check(writer.suggest(" \r\n teh ", style: .polish, email: false).body == " \r\n the ", "selection boundaries")
    let untouched = "teh@example.org ID_teh-83 12.50 ۱۴۰۳/۱۲/۲۹ \u{60}teh\u{60}\n> teh quote\nsystemctl status teh\nABC-TEH-23 txn=pls hi+qa@example.com?subject=teh&body=pls"
    try check(writer.suggest(untouched, style: .polish, email: false).body == untouched, "protected tokens")
    try check(writer.suggest("  ", style: .friendly, email: true).body.isEmpty, "empty")
    try check(writer.suggest(String(repeating: "🙂", count: 6001), style: .formal, email: true).body.isEmpty, "oversized")
    print("PASS writing fixtures, frames, follow-up, preserved tokens, blank and oversized drafts")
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
    func span(_ start: Int, _ length: Int = 0, selectionOnly: Bool = false) -> NSRange? {
        flipRange(draft, NSRange(location: start, length: length), selectionOnly: selectionOnly)
    }
    for caret in [4, 6, 8, 9] {
        try check(span(caret) == NSRange(location: 4, length: 4), "line at UTF-16 offset \(caret)")
    }
    try check(span(13) == NSRange(location: 10, length: 3), "final line")
    try check(span(0, 6, selectionOnly: true) == NSRange(location: 0, length: 6), "selected text wins")
    try check(span(7, selectionOnly: true) == nil, "no selection must not capture the draft")
    try check(span(1) == nil && span(0, 1) == nil, "no split surrogate")
    try check(span(NSNotFound) == nil && span(2, Int.max) == nil && span(-1) == nil, "invalid ranges")
    try check(flipRange("\n", NSRange(location: 1, length: 0), selectionOnly: false)?.length == 0, "blank line")
    try check(flipRange("a\u{2028}b\u{2029}c", NSRange(location: 2, length: 0), selectionOnly: false)
              == NSRange(location: 2, length: 1), "Unicode line breaks")

    let reviewer = try Reviewer(data: data)
    func direct(_ text: String, _ expected: String, _ label: String,
                caps: Bool = false, map: FlipLayout = FlipLayout()) throws {
        let output = reviewer.direct(text, layout: map, activePersian: true, capsLock: caps).0
        try check(output.utf16.elementsEqual(expected.utf16), label + " got " + String(output.prefix(100)))
    }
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
