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
