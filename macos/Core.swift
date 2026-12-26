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
    private static let tools = Set("""
    sudo systemctl journalctl systemd service restart reload enable disable status
    apt apt-get dpkg dnf yum pacman snap rpm bash zsh ssh sshd scp sftp curl wget
    git nginx apache2 httpd ufw iptables nft netstat ip ping dig nslookup traceroute
    ls cd pwd chmod chown grep awk sed cat tail head mkdir touch find ps top htop
    docker podman compose kubectl helm ansible terraform npm pip python3 node
    mysql mariadb postgres postgresql redis openssl powershell winget cmd os cidr vmware vcenter cli dns wsl rsync
    """.split(whereSeparator: { $0.isWhitespace }).map { String($0) })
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
            pattern: #"```[\s\S]*?(?:```|\z)|~~~[\s\S]*?(?:~~~|\z)|`[^`\r\n]*(?:`|(?=[\r\n])|\z)|"(?:[a-zA-Z]:[\\/]|/|~/|\\\\)[^"\r\n]*"|'(?:[a-zA-Z]:[\\/]|/|~/|\\\\)[^'\r\n]*'|([^\s`~]+)"#)
        protected = try NSRegularExpression(
            pattern: #"(?:https?|ftp)://|www\.|[@#_/\d]|[a-z]:\\|^\\\\|^--?[a-z]|(?:[a-z0-9-]+\.)+[a-z]{2,}"#,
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
        if !fa { for tool in Self.tools { ranks[tool] = 1 } }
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

    private static let edges = CharacterSet(charactersIn: ".,;:!?(){}[]<>\"'«»،؛؟")

    private func command(_ word: String) -> Bool {
        let lower = word.lowercased()
        return Self.tools.contains(lower) ||
            (lower.hasSuffix("ctl") && lower.count > 3 && lower.unicodeScalars.allSatisfy(latinLetter))
    }

    private func englishWord(_ word: String) -> Bool {
        if command(word) { return true }
        if word.count == 2 { return (english[word.lowercased()] ?? Int.max) <= 3000 }
        return word.count > 2 && known(word, fa: false)
    }

    /// Automatic correction. Only map a whole line when it is safe to infer a single direction.
    /// Edits use original UTF-16 ranges, leaving spaces, code and separators untouched.
    func direct(_ text: String, layout: FlipLayout, activePersian: Bool = false,
                capsLock: Bool = false) -> (String, Bool) {
        let source = text as NSString
        let all = NSRange(location: 0, length: source.length)
        var changes = [Suggestion]()
        var target = activePersian
        var line = [(range: NSRange, raw: String)]()
        var last = 0

        func finishLine() {
            guard !line.isEmpty else { return }
            defer { line.removeAll(keepingCapacity: true) }
            var persianWords = 0
            var knownPersian = 0, englishReadings = 0
            var commonPersian = false
            var pending = [(range: NSRange, raw: String)]()
            for (range, raw) in line {
                let local = NSRange(location: 0, length: range.length)
                guard range.length <= 160, protected.firstMatch(in: raw, range: local) == nil else { continue }
                let word = raw.trimmingCharacters(in: Self.edges)
                if command(word) { continue }
                for token in tokens.matches(in: raw, range: local) {
                    let part = (raw as NSString).substring(with: token.range)
                    guard part.unicodeScalars.contains(where: persianLetter) else { continue }
                    let normalized = Self.normal(part, fa: true)
                    guard !normalized.isEmpty else { continue }
                    persianWords += 1
                    if (normalized.count >= 2 || part == "و") && known(part, fa: true) { knownPersian += 1 }
                    if normalized.count >= 3 && (persian[normalized] ?? Int.max) <= 3000 { commonPersian = true }
                    let other = layout.convert(part, fromPersian: true)
                    if other == "a" || other == "i" || englishWord(other) { englishReadings += 1 }
                }
                if englishWord(word) || raw == "I" || raw == "a" { continue }
                // Protect contractions and plausible product names even in a
                // long, otherwise mistyped phrase. A real Shift mapping wins.
                if word.range(of: #"^[A-Za-z]+['’](?:s|ll|re|ve|d|t|m)$"#, options: [.regularExpression, .caseInsensitive]) != nil,
                   let stem = word.split(whereSeparator: { $0 == "'" || $0 == "’" }).first,
                   stem == "I" || englishWord(String(stem)) { continue }
                let core = word.trimmingCharacters(in: CharacterSet.letters.inverted)
                if core != word && englishWord(core) { continue }
                if word.count >= 4 && (word.first?.isUppercase == true || word.count >= 9 || word.dropFirst().contains(where: { $0.isUppercase })),
                   word.unicodeScalars.allSatisfy(latinLetter),
                   !known(layout.convert(word, fromPersian: false), fa: true),
                   !known(layout.convert(word.lowercased(), fromPersian: false), fa: true) { continue }
                pending.append((range, raw))
            }
            guard !pending.isEmpty else { return }
            let prose = pending.map { $0.raw }.joined(separator: " ")
            let upper = prose.utf8.filter { (65...90).contains($0) }.count
            let lower = prose.utf8.filter { (97...122).contains($0) }.count
            let fold = (upper >= 3 && lower == 0) || (capsLock && upper > 2 * lower)
            // Two reliable English readings can resolve short collisions such as هس (is).
            // In a two-word request preserve a common Persian word even when it also
            // maps to English (e.g. بعد would become "fun").
            let englishRun = !(persianWords == 2 && commonPersian) &&
                englishReadings >= 2 && englishReadings > knownPersian &&
                knownPersian * 2 <= persianWords && englishReadings * 4 >= persianWords * 3
            let toPersian = layout.flip(prose, activePersian: activePersian).1
            let evidence = pending.filter { token in
                let keys = fold && toPersian ? token.raw.lowercased() : token.raw
                let value = layout.convert(keys, fromPersian: !toPersian)
                return value != keys && known(value.trimmingCharacters(in: Self.edges), fa: toPersian)
            }.count
            let inSentence = !englishRun && (persianWords > 1 || knownPersian > 0 ||
                                               (persianWords > 0 && englishReadings == 0))
            if inSentence || evidence == 0 {
                // Scan only editable fragments. Map findings back through each token
                // rather than changing the spelling of unrecognized Persian words.
                var probe = ""
                var origin = [(Int, Int)]()
                var cursor = 0
                for (range, raw) in pending {
                    origin.append((cursor, range.location))
                    let folded = raw.lowercased()
                    let caps = raw.utf8.allSatisfy { $0 < 128 } && raw == raw.uppercased()
                    probe += (caps && persian[layout.convert(folded, fromPersian: false)] != nil) ? folded : raw
                    probe += " "
                    cursor += range.length + 1
                }
                var index = 0, edits = 0
                for item in scan(probe, layout: layout) where item.checked {
                    while index + 1 < origin.count && origin[index + 1].0 <= item.range.location { index += 1 }
                    let range = NSRange(location: item.range.location - origin[index].0 + origin[index].1,
                                        length: item.range.length)
                    changes.append(Suggestion(range: range, original: source.substring(with: range),
                                              replacement: item.replacement, line: 1, checked: true))
                    edits += 1
                }
                if edits > 0 { target = inSentence ? knownPersian > 0 || edits < persianWords : toPersian }
                return
            }
            for (range, raw) in pending {
                var keys = raw
                if toPersian && fold {
                    keys = raw.unicodeScalars.map { scalar -> String in
                        let s = String(scalar)
                        guard latinLetter(scalar) else { return s }
                        return s == s.uppercased() ? s.lowercased() : s.uppercased()
                    }.joined()
                }
                let value = layout.convert(keys, fromPersian: !toPersian)
                if value.utf16.elementsEqual(raw.utf16) { continue }
                target = toPersian
                changes.append(Suggestion(range: range, original: raw, replacement: value, line: 1, checked: true))
            }
        }
        for chunk in chunks.matches(in: text, range: all) {
            let range = chunk.range(at: 1)
            guard range.location != NSNotFound else { continue }
            if !line.isEmpty && (last..<range.location).contains(where: { lineBreak(source.character(at: $0)) }) {
                finishLine()
            }
            line.append((range, source.substring(with: range)))
            last = NSMaxRange(range)
        }
        finishLine()
        return (Self.apply(text, changes) ?? text, target)
    }

    /// Only expand when every nonblank line strongly supports the same direction.
    /// Keep exact UTF-16 line boundaries, including trailing blank lines and CRLF.
    func page(_ text: String, layout: FlipLayout, activePersian: Bool = false,
              capsLock: Bool = false) -> (String, Bool)? {
        let source = text as NSString
        guard source.length >= 80, source.length <= 250_000,
              !text.contains("\u{fffc}"), !text.contains("\u{fffd}"),
              !text.contains("```"), !text.contains("~~~") else { return nil }

        func counts(_ value: String) -> (fa: Int, en: Int) {
            var fa = 0, en = 0
            for scalar in value.unicodeScalars {
                if latinLetter(scalar) { en += 1 }
                else if (0x600...0x6ff).contains(scalar.value),
                        CharacterSet.letters.contains(scalar),
                        !CharacterSet.nonBaseCharacters.contains(scalar) { fa += 1 }
            }
            return (fa, en)
        }
        let result = NSMutableString(capacity: source.length)
        var direction: Bool?
        var lines = 0, total = 0, start = 0
        // Cache by bytes so canonically equivalent spellings cannot replace each other.
        var cache = [Data: String]()
        while start < source.length {
            var end = start
            while end < source.length && !lineBreak(source.character(at: end)) { end += 1 }
            if start == 0 && end == source.length { return nil }
            let line = source.substring(with: NSRange(location: start, length: end - start))
            if line.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
                result.append(line)
            } else {
                let old = counts(line)
                let letters = old.fa + old.en
                guard letters > 0, max(old.fa, old.en) * 10 >= letters * 7 else { return nil }
                let toPersian = old.en > old.fa
                guard direction == nil || direction == toPersian else { return nil }
                let key = Data(line.utf8)
                if let cached = cache[key] {
                    result.append(cached)
                } else {
                    let output = direct(line, layout: layout, activePersian: activePersian, capsLock: capsLock).0
                    let new = counts(output)
                    let changed = toPersian ? min(old.en - new.en, new.fa - old.fa)
                                             : min(old.fa - new.fa, new.en - old.en)
                    guard changed * 10 >= letters * 7 else { return nil }
                    if cache.count < 128 { cache[key] = output }
                    result.append(output)
                }
                direction = toPersian
                lines += 1
                total += letters
            }
            start = end
            while start < source.length && lineBreak(source.character(at: start)) { start += 1 }
            result.append(source.substring(with: NSRange(location: end, length: start - end)))
        }
        guard lines >= 2, total >= 80, let direction = direction, result.length <= 250_000 else { return nil }
        return (result as String, direction)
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
        if fa ? known(core, fa: true) : englishWord(core) { return nil }
        if !fa && !core.isEmpty && (core == core.uppercased() || core.dropFirst().contains(where: { $0.isUppercase })) {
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
                let tokenText = (word as NSString).substring(with: token.range)
                let raw = tokenText.trimmingCharacters(in: CharacterSet(charactersIn: "\u{200c}"))
                guard !raw.isEmpty else { continue }
                let start = range.location + token.range.location + (tokenText as NSString).range(of: raw, options: .literal).location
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
