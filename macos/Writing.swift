import Foundation

enum WritingStyle: String, CaseIterable {
    case polish, formal, friendly, concise, followup
}

struct Writer {
    static let limit = 12_000
    private struct Rule {
        let style: WritingStyle
        let match: NSRegularExpression
        let replacement: String
    }
    private let rules: [Rule]

    init() throws {
        guard let data = Data(base64Encoded: writingRulesBase64), let raw = String(data: data, encoding: .utf8)
            else { throw CocoaError(.fileReadCorruptFile) }
        rules = try raw.split(whereSeparator: \.isNewline).map { row in
            let fields = row.split(separator: "\t", omittingEmptySubsequences: false).map(String.init)
            guard fields.count == 4, ["fa", "en"].contains(fields[0]),
                  let style = WritingStyle(rawValue: fields[1]), !fields[2].isEmpty else {
                throw CocoaError(.fileReadCorruptFile)
            }
            let phrase = NSRegularExpression.escapedPattern(for: fields[2])
            let boundary = #"[\p{L}\p{M}\p{N}_\u200C]"#
            let match = try NSRegularExpression(pattern: "(?<!\(boundary))\(phrase)(?!\(boundary))",
                                                  options: .caseInsensitive)
            let replacement = fields[3] == "~" ? "" : fields[3]
            return Rule(style: style, match: match,
                        replacement: NSRegularExpression.escapedTemplate(for: replacement))
        }
        guard Set(rules.map(\.style)).count == WritingStyle.allCases.count else {
            throw CocoaError(.fileReadCorruptFile)
        }
    }

    // Mask protected spans once, then restore them verbatim in their original order.
    private static let token = "\u{E000}"
    private static let protected = try! NSRegularExpression(
        pattern: #"(?im)^\h*>[^\r\n]*|^\h*(?:sudo|systemctl|git|ssh|curl|docker|kubectl|npm|python3?|brew|export)\h+[^\r\n]*|\x60{3}[\s\S]*?(?:\x60{3}|\z)|\x60[^\x60\r\n]*\x60|(?<!\S)[^\s\x60]*[@_/\\=#\p{N}][^\s\x60]*|(?:\w+://|www\.|[/\\]|[a-z]:\\|~/|\.\.?/|[@#])\S+|[\p{L}\p{N}._%+\-]+@[\p{L}\p{N}.\-]+|[\p{L}\p{N}\-]+(?:\.[\p{L}\p{N}\-]+)+(?:[/?#]\S*)?|[\p{L}\p{N}._:/+\-]*[\p{N}_][\p{L}\p{N}._:/+\-]*|[\p{L}]+(?:-[\p{L}]+)+"#)
    private static let greeting = #"(?i)^(?:با سلام(?: و احترام)?|سلام(?: وقت بخیر)?|درود|hi|hello|dear|hey|good (?:morning|afternoon|evening))(?=[\s,،.!:]|$)(?:\h+[\p{L}’'-]+(?:\h+[\p{L}’'-]+){0,2}(?=[,،!:]|\R|$))?[,،.!:]*\h*"#
    private static let ending = #"(?im)^\h*(?:با (?:تشکر|احترام|سپاس)|ارادتمند|سپاسگزارم|متشکرم|ممنونم?|مرسی|سپاس|best(?: regards)?|(?:kind |warm )?regards|sincerely|thanks|thank you|cheers|--)[\h,،.!]*$"#

    private func revise(_ source: String, style: WritingStyle) -> String {
        guard !source.contains(Self.token) else { return source }
        let range = NSRange(location: 0, length: source.utf16.count)
        let saved = Self.protected.matches(in: source, range: range).map {
            (source as NSString).substring(with: $0.range)
        }
        var text = Self.protected.stringByReplacingMatches(in: source, range: range, withTemplate: Self.token)
        func sub(_ pattern: String, _ replacement: String) {
            text = text.replacingOccurrences(of: pattern, with: replacement, options: .regularExpression)
        }
        sub(#"(?<=\S) {2,}(?=\S)"#, " ")
        sub(#" +([.,،!؟?؛:;])"#, "$1")
        sub(#"([,،!؟?؛:;])(?=\p{L})"#, "$1 ")
        var passes: [WritingStyle] = [.polish]
        if style == .followup { passes.append(.formal) }
        if style != .polish { passes.append(style) }
        for pass in passes {
            for rule in rules where rule.style == pass {
                let span = NSRange(location: 0, length: text.utf16.count)
                text = rule.match.stringByReplacingMatches(in: text, range: span, withTemplate: rule.replacement)
            }
        }
        sub(#"(?<=\S) {2,}(?=\S)"#, " ")
        sub(#"(?m)^ (?=\S)"#, "")
        // Capitalize only the first lowercase letter of a normal English sentence.
        let starts = try! NSRegularExpression(pattern: #"(?m)(?:^|[.!?]\h+)([a-z])(?=[a-z]|\b)"#)
        let single = source.range(of: #"^[a-z]+$"#, options: .regularExpression) != nil
        let matches = single ? [] : starts.matches(in: text, range: NSRange(location: 0, length: text.utf16.count))
        let result = NSMutableString(string: text)
        for match in matches.reversed() {
            let r = match.range(at: 1)
            result.replaceCharacters(in: r, with: result.substring(with: r).uppercased())
        }
        let parts = (result as String).components(separatedBy: Self.token)
        guard parts.count == saved.count + 1 else { return source }
        var body = parts[0]
        for (i, item) in saved.enumerated() { body += item + parts[i + 1] }
        return body.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty ? source : body
    }

    func suggest(_ source: String, style: WritingStyle, email: Bool) -> (body: String, subject: String) {
        guard source.utf16.count <= Self.limit, let start = source.firstIndex(where: { !$0.isWhitespace }),
              let end = source.lastIndex(where: { !$0.isWhitespace })
            else { return ("", "") }
        let newline = source.contains("\r\n") ? "\r\n" : "\n"
        var core = String(source[start...end])
        var first = "", last = ""
        let greeting = core.range(of: Self.greeting, options: .regularExpression)
        if let prefix = greeting {
            var after = prefix.upperBound
            if after != core.endIndex, core[after].isNewline { after = core.index(after: after) }
            first = String(core[..<after])
            core = String(core[after...])
        }
        if let start = core.range(of: Self.ending, options: .regularExpression)?.lowerBound {
            last = String(core[start...])
            core = String(core[..<start])
        }
        let clean = Self.protected.stringByReplacingMatches(in: source,
            range: NSRange(location: 0, length: source.utf16.count), withTemplate: "")
        let fa = clean.unicodeScalars.filter { (0x0600...0x06FF).contains($0.value) }.count >
                 clean.unicodeScalars.filter { $0.isASCII && CharacterSet.letters.contains($0) }.count
        var body = revise(core, style: style)
        let intro = fa ? "پیرو پیام قبلی،" : "Following up on my previous message,"
        let friendly = style == .friendly
        if style == .followup && !source.localizedCaseInsensitiveContains("پیرو پیام قبلی") &&
            !source.localizedCaseInsensitiveContains("following up on my previous message") {
            if let final = first.last, !final.isNewline {
                first = first.trimmingCharacters(in: .whitespaces) + newline
            }
            first += intro + newline
        }
        if email {
            if greeting == nil {
                let hello = fa ? (friendly ? "سلام" : "با سلام و احترام") : (friendly ? "Hi," : "Hello,")
                first = hello + newline + newline + first
            }
            if last.isEmpty {
                let bye = fa ? (friendly ? "با تشکر" : "با احترام") : (friendly ? "Best," : "Best regards,")
                last = newline + newline + bye
            }
        }
        let lines = body.split(whereSeparator: \.isNewline).map { $0.trimmingCharacters(in: .whitespaces) }
        let topic = lines.first { !$0.isEmpty && !$0.localizedCaseInsensitiveContains(intro) } ?? ""
        let subject = String(topic.prefix(66)) + (topic.count > 66 ? "…" : "")
        body = String(source[..<start]) + first + body + last + String(source[source.index(after: end)...])
        return (body, subject)
    }
}
