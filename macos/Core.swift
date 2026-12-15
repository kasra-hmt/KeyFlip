import Foundation

private func persianLetter(_ scalar: Unicode.Scalar) -> Bool {
    (0x600...0x6ff).contains(scalar.value) &&
        (CharacterSet.letters.contains(scalar) || CharacterSet.nonBaseCharacters.contains(scalar))
}

private func latinLetter(_ scalar: Unicode.Scalar) -> Bool {
    (65...90).contains(scalar.value) || (97...122).contains(scalar.value)
}

struct FlipLayout {
    private var forward = [Unicode.Scalar: String]()
    private var reverse = [Unicode.Scalar: String]()
    private var sequences = [(value: [Unicode.Scalar], key: String)]()

    init(overrides: [String: String] = [:]) {
        // Use the physical Persian Standard keys as a fallback. Iterate scalars
        // because several adjacent Shift keys each emit a combining mark.
        let rows = [
            ("`1234567890-=", "\u{200d}۱۲۳۴۵۶۷۸۹۰-="),
            ("qwertyuiop[]", "ضصثقفغعهخحجچ"),
            ("asdfghjkl;'\\", "شسیبلاتنمکگ\\"),
            ("zxcvbnm,./", "ظطزرذدپو./"),
            ("~!@#$%^&*()_+", "\u{200d}!٬٫﷼٪×،*)(ـ+"),
            ("QWERTYUIOP{}", "\u{652}\u{64c}\u{64d}\u{64b}\u{64f}\u{650}\u{64e}\u{651}][}{"),
            ("ASDFGHJKL:\"|", "ؤئيإأآة»«:؛|"),
            ("ZXCVBNM<>?", "كطژ\u{670}\u{200c}\u{654}ء><؟")
        ]
        let pairs = rows.flatMap { zip($0.0.unicodeScalars, $0.1.unicodeScalars) }
        // Prefer an actual macOS output to a fallback with the same symbol.
        // Within each group prefer unshifted keys.
        for explicit in [true, false] {
            for (key, fallback) in pairs {
                let name = String(key)
                let override = overrides[name]
                guard (override != nil) == explicit else { continue }
                let output = override ?? String(fallback)
                guard !output.isEmpty else { continue }
                forward[key] = output
                let scalars = Array(output.unicodeScalars)
                if scalars.count == 1 {
                    if reverse[scalars[0]] == nil { reverse[scalars[0]] = name }
                } else if !sequences.contains(where: { $0.value == scalars }) {
                    sequences.append((scalars, name))
                }
            }
        }
        sequences.sort { $0.value.count > $1.value.count }
    }

    fileprivate func convert(_ value: String, fromPersian: Bool) -> String {
        let map = fromPersian ? reverse : forward
        let chars = Array(value.unicodeScalars)
        var result = ""
        result.reserveCapacity(value.utf8.count)
        var index = 0
        while index < chars.count {
            let scalar = chars[index]
            // Never break an emoji sequence such as a family or profession.
            if scalar.value == 0x200d && index + 1 < chars.count &&
                chars[index + 1].properties.isEmoji {
                result.unicodeScalars.append(scalar)
            } else if fromPersian, let match = sequences.first(where: {
                $0.value[0] == scalar && chars[index...].starts(with: $0.value)
            }) {
                result += match.key
                index += match.value.count
                continue
            } else if let replacement = map[scalar] {
                result += replacement
            } else {
                result.unicodeScalars.append(scalar)
            }
            index += 1
        }
        return result
    }

    /// The second return value indicates the destination input source.
    func flip(_ value: String, activePersian: Bool = false) -> (String, Bool) {
        var letters = 0
        var symbols = 0
        for scalar in value.unicodeScalars {
            if persianLetter(scalar) {
                letters += 1
            } else if latinLetter(scalar) {
                letters -= 1
            }
            if reverse[scalar] != nil { symbols += 1 }
            if forward[scalar] != nil { symbols -= 1 }
        }
        let score = letters != 0 ? letters : symbols
        let fromPersian = score == 0 ? activePersian : score > 0
        return (convert(value, fromPersian: fromPersian), !fromPersian)
    }
}

private func valid(_ range: NSRange, in text: NSString) -> Bool {
    let count = text.length
    guard range.location >= 0, range.location <= count,
          range.length >= 0, range.length <= count - range.location else { return false }
    for offset in [range.location, NSMaxRange(range)] where offset < count {
        if (0xdc00...0xdfff).contains(text.character(at: offset)) { return false }
    }
    return true
}

private func lineBreak(_ unit: unichar) -> Bool {
    unit == 10 || unit == 13 || unit == 0x2028 || unit == 0x2029 || unit == 0x85
}

/// Accessibility and Cocoa use UTF-16 offsets. Preserve every line separator.
func flipRange(_ text: String, _ selection: NSRange, smart: Bool) -> NSRange? {
    let source = text as NSString
    guard valid(selection, in: source) else { return nil }
    if selection.length > 0 { return selection }
    if smart { return NSRange(location: 0, length: source.length) }
    var start = selection.location
    if start > 0 && start < source.length && source.character(at: start - 1) == 13 &&
        source.character(at: start) == 10 { start -= 1 }
    var end = start
    while start > 0 && !lineBreak(source.character(at: start - 1)) { start -= 1 }
    while end < source.length && !lineBreak(source.character(at: end)) { end += 1 }
    return NSRange(location: start, length: end - start)
}

struct Suggestion {
    let range: NSRange
    let original: String
    let replacement: String
    let line: Int
    var checked: Bool
}

final class Reviewer {
    private let english: [String: Int]
    private let persian: [String: Int]
    private let chunks: NSRegularExpression
    private let protected: NSRegularExpression
    private let tokens: NSRegularExpression
    private let names = """
    Python JavaScript TypeScript ChatGPT OpenAI GitHub GitLab Windows PowerPoint Excel
    Word Chrome Firefox Outlook Microsoft Linux Android Telegram WhatsApp YouTube Photoshop
    VSCode API HTTP HTTPS USB SQL JSON HTML CSS PDF UTF VPN WiFi Bluetooth Docker Google Ubuntu
    """.split(whereSeparator: { $0.isWhitespace }).map { String($0) }

    init(data: URL) throws {
        english = try Self.load(data, language: "en")
        persian = try Self.load(data, language: "fa")
        // The only capture is a plain token. Skip fenced and inline code,
        // keeping all offsets in the original document.
        chunks = try NSRegularExpression(
            pattern: #"```[\s\S]*?(?:```|\z)|~~~[\s\S]*?(?:~~~|\z)|`[^`\r\n]*(?:`|(?=[\r\n])|\z)|([^\s`~]+)"#)
        protected = try NSRegularExpression(
            pattern: #"(?:https?|ftp)://|www\.|[@#_/\d]|[a-z]:\\|(?:[a-z0-9-]+\.)+[a-z]{2,}"#,
            options: [.caseInsensitive])
        tokens = try NSRegularExpression(
            pattern: #"[a-zA-Z;,.'\[\]\\]+|[\u0620-\u063f\u0641-\u065f\u0670-\u06d3\u200c]+"#)
    }

    private static func normal(_ raw: String, fa: Bool) -> String {
        if !fa { return raw.lowercased().replacingOccurrences(of: "’", with: "'") }
        var result = ""
        for scalar in raw.unicodeScalars {
            switch scalar.value {
            case 0x643: result += "ک"
            case 0x64a, 0x649: result += "ی"
            case 0x640, 0x200c: continue
            default:
                if !CharacterSet.nonBaseCharacters.contains(scalar) {
                    result.unicodeScalars.append(scalar)
                }
            }
        }
        return result
    }

    private static func load(_ folder: URL, language: String) throws -> [String: Int] {
        let fa = language == "fa"
        let list = try String(contentsOf: folder.appendingPathComponent(language + ".txt"), encoding: .utf8)
        let extra = try String(contentsOf: folder.appendingPathComponent("extra-" + language + ".txt"), encoding: .utf8)
        var ranks = [String: Int]()
        ranks.reserveCapacity(50000)
        for (index, line) in list.split(whereSeparator: { $0.isNewline }).enumerated() {
            let raw = String(line.prefix(while: { !$0.isWhitespace }))
            let word = normal(raw, fa: fa)
            if !word.isEmpty && ranks[word] == nil && word.unicodeScalars.allSatisfy({
                fa ? persianLetter($0) : (latinLetter($0) || $0.value == 39)
            }) {
                ranks[word] = index + 1
            }
        }
        for word in extra.split(whereSeparator: { $0.isWhitespace }) {
            ranks[normal(String(word), fa: fa)] = 1
        }
        return ranks
    }

    private func known(_ raw: String, fa: Bool) -> Bool {
        let word = Self.normal(raw, fa: fa)
        let book = fa ? persian : english
        if book[word] != nil { return true }
        if fa {
            for prefix in ["می", "نمی"] where word.hasPrefix(prefix) && word.count >= prefix.count + 3 {
                if book[String(word.dropFirst(prefix.count))] != nil { return true }
            }
        }
        let suffixes = fa
            ? ["هایمان", "هایتان", "هایشان", "هایی", "ها", "های", "ترین", "تر", "مان", "تان", "شان", "ام", "ات", "اش"]
            : ["ing", "ers", "ed", "es", "ly", "s", "'s"]
        for suffix in suffixes where word.hasSuffix(suffix) && word.count >= suffix.count + 3 {
            let stem = String(word.dropLast(suffix.count))
            if book[stem] != nil { return true }
            if !fa {
                let shorter = String(stem.dropLast())
                if book[stem + "e"] != nil || (stem.last == shorter.last && book[shorter] != nil) {
                    return true
                }
            }
        }
        return false
    }

    private struct Match {
        var item: Suggestion
        let rank: Int
        let fromPersian: Bool
    }

    private func candidate(_ raw: String, start: Int, line: Int, layout: FlipLayout) -> Match? {
        let fa = raw.unicodeScalars.contains { $0.value > 127 }
        let edge = ";,.'[]\\"
        let left = String(raw.drop(while: { edge.contains($0) }))
        let right = String(raw.reversed().drop(while: { edge.contains($0) }).reversed())
        let core = raw.trimmingCharacters(in: CharacterSet(charactersIn: edge))
        guard !core.isEmpty, !known(core, fa: fa) else { return nil }
        if !fa && (core == core.uppercased() || core.dropFirst().contains(where: { $0.isUppercase })) {
            return nil
        }
        var best: Match?
        var visited = Set<String>()
        for part in [raw, left, right, core] where part.count >= 2 && visited.insert(part).inserted {
            let replacement = layout.convert(part, fromPersian: fa)
            let alternative = Self.normal(replacement, fa: !fa)
            guard alternative.count >= 2, replacement != part,
                  let rank = (fa ? english : persian)[alternative],
                  rank < (best?.rank ?? Int.max) else { continue }
            let checked = (part.count >= 4 && rank <= 12000) || (part.count == 3 && rank <= 300)
            let offset = (raw as NSString).range(of: part, options: .literal).location
            guard offset != NSNotFound else { continue }
            let range = NSRange(location: start + offset, length: part.utf16.count)
            let item = Suggestion(range: range, original: part, replacement: replacement, line: line, checked: checked)
            best = Match(item: item, rank: rank, fromPersian: fa)
        }
        return best
    }

    func scan(_ text: String, layout: FlipLayout) -> [Suggestion] {
        var aliases = [String: String]()
        for name in names { aliases[layout.convert(name, fromPersian: false)] = name }
        let source = text as NSString
        let all = NSRange(location: 0, length: source.length)
        var line = 1
        var position = 0
        var found = [Match]()
        for chunk in chunks.matches(in: text, range: all) {
            let range = chunk.range(at: 1)
            guard range.location != NSNotFound, range.length <= 160 else { continue }
            while position < range.location {
                let unit = source.character(at: position)
                if lineBreak(unit) {
                    if unit != 10 || position == 0 || source.character(at: position - 1) != 13 {
                        line += 1
                    }
                }
                position += 1
            }
            let word = source.substring(with: range)
            let local = NSRange(location: 0, length: range.length)
            if protected.firstMatch(in: word, range: local) != nil { continue }
            let name = String(word.reversed().drop(while: { "!?.،؛,؟".contains($0) }).reversed())
            if let alias = aliases[name], !known(name, fa: true) {
                let span = NSRange(location: range.location, length: name.utf16.count)
                let item = Suggestion(range: span, original: name, replacement: alias,
                                      line: line, checked: name.count >= 4)
                found.append(Match(item: item, rank: 1, fromPersian: true))
                continue
            }
            for token in tokens.matches(in: word, range: local) where token.range.length <= 64 {
                let start = range.location + token.range.location
                let raw = (word as NSString).substring(with: token.range)
                if let match = candidate(raw, start: start, line: line, layout: layout) {
                    found.append(match)
                }
            }
        }
        for index in found.indices.dropFirst() {
            let previous = found[index - 1], current = found[index]
            let start = NSMaxRange(previous.item.range)
            let count = current.item.range.location - start
            guard previous.item.line == current.item.line, previous.fromPersian == current.fromPersian,
                  (1...4).contains(count) else { continue }
            let gap = source.substring(with: NSRange(location: start, length: count))
            if gap.allSatisfy({ $0.isWhitespace }) {
                if previous.item.checked && current.rank <= 1500 { found[index].item.checked = true }
                if current.item.checked && previous.rank <= 1500 { found[index - 1].item.checked = true }
            }
        }
        return found.map { $0.item }
    }

    /// Reject stale, overlapping or invalid ranges before returning any result.
    static func apply(_ text: String, _ changes: [Suggestion]) -> String? {
        let source = text as NSString
        let result = NSMutableString(capacity: source.length)
        var cursor = 0
        for change in changes where change.checked {
            let range = change.range
            guard valid(range, in: source), range.location >= cursor, range.length > 0,
                  source.substring(with: range).utf16.elementsEqual(change.original.utf16) else { return nil }
            result.append(source.substring(with: NSRange(location: cursor, length: range.location - cursor)))
            result.append(change.replacement)
            cursor = NSMaxRange(range)
        }
        result.append(source.substring(from: cursor))
        return result as String
    }
}
