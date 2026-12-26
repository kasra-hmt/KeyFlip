import Cocoa
import ApplicationServices

/// Run recognition over a snapshot, never touching the editor from a worker thread.
struct Correction {
    let output: String
    let toPersian: Bool
    let wholePage: Bool

    init(text: String, selection: NSRange, layout: FlipLayout, reviewer: Reviewer,
         activePersian: Bool = false, capsLock: Bool = false) throws {
        guard let range = flipRange(text, selection, smart: false) else { throw EditProblem.field }
        if selection.length == 0,
           let page = reviewer.page(text, layout: layout, activePersian: activePersian, capsLock: capsLock) {
            (output, toPersian) = page
            wholePage = true
        } else {
            let part = (text as NSString).substring(with: range)
            guard !part.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else { throw EditProblem.empty }
            (output, toPersian) = reviewer.direct(part, layout: layout, activePersian: activePersian, capsLock: capsLock)
            wholePage = false
        }
    }
}

func convertActive(_ draft: Draft, correction: Correction) throws {
    if try draft.commit(correction), draft.editor.focused, !KFSwitch(correction.toPersian) {
        throw EditProblem.language
    }
}

#if KEYFLIP_TESTS
func convertActive(_ draft: Draft, layout: FlipLayout, reviewer: Reviewer) throws {
    let correction = try Correction(text: draft.original, selection: draft.selection, layout: layout,
                                    reviewer: reviewer, activePersian: KFPersianActive(),
                                    capsLock: NSEvent.modifierFlags.contains(.capsLock))
    try convertActive(draft, correction: correction)
}
#endif

enum EditProblem: LocalizedError {
    case field, moved, protected, empty, size, denied, failed, verify, language, clipboard
    var errorDescription: String? {
        switch self {
        case .field: return "این کادر دسترسی به متن نمی‌دهد."
        case .moved: return "کادر، متن یا انتخاب عوض شده است. دوباره امتحان کن."
        case .protected: return "تبدیل داخل فیلد رمز یا ترمینال غیرفعال است."
        case .empty: return "خط جاری یا متن انتخاب‌شده خالی است."
        case .size: return "متن بزرگ یا قالب‌دار است. بخش کوچک‌تری را انتخاب کن."
        case .denied: return "در تنظیمات مک، دسترسی Accessibility را برای KeyFlip فعال کن."
        case .failed: return "برنامه اجازهٔ انتخاب یا تغییر متن را نداد."
        case .verify: return "نتیجهٔ جایگزینی تأیید نشد. متن را پیش از ادامه بررسی کن."
        case .language: return "متن تبدیل شد. برای تغییر زبان، Persian و ABC یا U.S. را در Input Sources فعال کن."
        case .clipboard: return "برای حفظ کلیپ‌بورد، چسباندن خودکار انجام نشد."
        }
    }
}

protocol Editor: AnyObject {
    var focused: Bool { get }
    func state() throws -> (String, NSRange)
    func select(_ range: NSRange) -> Bool
    func insert(_ text: String) -> Bool
    func paste(_ text: String, verify: () -> Bool) throws
}

struct Draft {
    let editor: Editor
    let original: String
    let selection: NSRange
    private(set) var span: NSRange
    var part: String { (original as NSString).substring(with: span) }

    init(_ editor: Editor, smart: Bool) throws {
        guard editor.focused else { throw EditProblem.moved }
        self.editor = editor
        (original, selection) = try editor.state()
        guard original.utf16.count <= 250_000 else { throw EditProblem.size }
        guard let range = flipRange(original, selection, smart: smart) else { throw EditProblem.field }
        span = range
        guard selection.length == 0 || !part.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else { throw EditProblem.empty }
        guard !part.contains("\u{fffc}") else { throw EditProblem.size }
    }

    private func same(_ range: NSRange) -> Bool {
        guard editor.focused, let (text, selected) = try? editor.state() else { return false }
        return selected == range && text.utf16.elementsEqual(original.utf16)
    }

    var current: Bool { same(selection) }

    @discardableResult
    func commit(_ correction: Correction) throws -> Bool {
        guard !correction.wholePage || (selection.length == 0 && !original.contains("\u{fffc}") &&
              !original.contains("\u{fffd}")) else { throw EditProblem.field }
        var target = self
        if correction.wholePage { target.span = NSRange(location: 0, length: original.utf16.count) }
        return try target.replace(correction.output)
    }

    @discardableResult
    func replace(_ replacement: String) throws -> Bool {
        guard !part.utf16.elementsEqual(replacement.utf16) else { return false }
        guard same(selection) else { throw EditProblem.moved }
        if span != selection && !editor.select(span) { throw EditProblem.failed }
        guard same(span) else { throw EditProblem.moved }
        let expected = (original as NSString).replacingCharacters(in: span, with: replacement)
        do {
            if !editor.insert(replacement) && same(span) {
                try editor.paste(replacement, verify: { self.same(self.span) })
            }
        } catch {
            if same(span) && span != selection { _ = editor.select(selection) }
            throw error
        }
        let deadline = Date().addingTimeInterval(0.65)
        repeat {
            guard editor.focused else { throw EditProblem.verify }
            if let (text, _) = try? editor.state(), text.utf16.elementsEqual(expected.utf16) {
                if editor.focused {
                    _ = editor.select(NSRange(location: span.location + replacement.utf16.count, length: 0))
                }
                return true
            }
            RunLoop.current.run(until: Date().addingTimeInterval(0.025))
        } while Date() < deadline
        if same(span) && span != selection { _ = editor.select(selection) }
        throw EditProblem.verify
    }
}

private func readAX(_ element: AXUIElement, _ attribute: String) -> CFTypeRef? {
    var value: CFTypeRef?
    guard AXUIElementCopyAttributeValue(element, attribute as CFString, &value) == .success else { return nil }
    return value
}

final class FrontEditor: Editor {
    let pid: pid_t
    let app: NSRunningApplication
    let field: AXUIElement
    let owner: AXUIElement

    private static func current(_ owner: AXUIElement) -> AXUIElement? {
        guard let object = readAX(owner, kAXFocusedUIElementAttribute),
              CFGetTypeID(object) == AXUIElementGetTypeID() else { return nil }
        return (object as! AXUIElement)
    }

    init(pid: pid_t) throws {
        guard AXIsProcessTrusted() else { throw EditProblem.denied }
        guard pid > 0, let app = NSWorkspace.shared.frontmostApplication,
              app.processIdentifier == pid else { throw EditProblem.moved }
        if ["com.apple.Terminal", "com.googlecode.iterm2", "com.mitchellh.ghostty",
            "net.kovidgoyal.kitty", "dev.warp.Warp-Stable"].contains(app.bundleIdentifier ?? "") {
            throw EditProblem.protected
        }
        self.pid = pid
        self.app = app
        let owner = AXUIElementCreateApplication(pid)
        self.owner = owner
        AXUIElementSetMessagingTimeout(owner, 0.6)
        guard let field = Self.current(owner) else { throw EditProblem.field }
        self.field = field
        AXUIElementSetMessagingTimeout(field, 0.6)
        try allowed()
    }

    private func allowed() throws {
        let role = readAX(field, kAXRoleAttribute) as? String ?? ""
        let sub = readAX(field, kAXSubroleAttribute) as? String ?? ""
        if sub.contains("Secure") || role.contains("Secure") || sub.contains("Password") ||
            role.contains("Password") || readAX(field, "AXProtectedContent") as? Bool == true {
            throw EditProblem.protected
        }
        let editable = readAX(field, "AXEditable") as? Bool
        guard editable != false, readAX(field, kAXEnabledAttribute) as? Bool != false,
              ["AXTextField","AXTextArea","AXComboBox","AXSearchField"].contains(role) ||
                editable == true else { throw EditProblem.field }
        if let ranges = readAX(field, kAXSelectedTextRangesAttribute) as? [Any], ranges.count > 1 {
            throw EditProblem.field
        }
    }

    var acceptsParagraphs: Bool {
        (readAX(field, kAXRoleAttribute) as? String) == "AXTextArea" ||
            (readAX(field, "AXMultiLine") as? Bool) == true
    }

    var focused: Bool {
        guard !app.isTerminated, NSWorkspace.shared.frontmostApplication?.processIdentifier == pid,
              let active = Self.current(owner) else { return false }
        return CFEqual(active, field)
    }

    func state() throws -> (String, NSRange) {
        try allowed()
        if let length = readAX(field, kAXNumberOfCharactersAttribute) as? Int, length > 250_000 {
            throw EditProblem.size
        }
        var range = CFRange(location: 0, length: 0)
        guard let item = readAX(field, kAXSelectedTextRangeAttribute),
              CFGetTypeID(item) == AXValueGetTypeID(),
              AXValueGetValue(item as! AXValue, .cfRange, &range),
              range.location >= 0, range.length >= 0,
              let value = readAX(field, kAXValueAttribute) as? String else { throw EditProblem.field }
        return (value, NSRange(location: range.location, length: range.length))
    }

    func select(_ range: NSRange) -> Bool {
        var r = CFRange(location: range.location, length: range.length)
        guard focused, let val = AXValueCreate(.cfRange, &r) else { return false }
        return AXUIElementSetAttributeValue(field, kAXSelectedTextRangeAttribute as CFString, val) == .success
    }

    func insert(_ text: String) -> Bool {
        var writable = DarwinBoolean(false)
        let attr = kAXSelectedTextAttribute as CFString
        guard focused, AXUIElementIsAttributeSettable(field, attr, &writable) == .success,
              writable.boolValue else { return false }
        // Once a direct write has been attempted, a timeout is ambiguous. Never paste twice.
        let result = AXUIElementSetAttributeValue(field, attr, text as CFString)
        return result != .attributeUnsupported && result != .notImplemented
    }

    func paste(_ text: String, verify: () -> Bool) throws {
        let board = NSPasteboard.general
        let count = board.changeCount
        let entries = board.pasteboardItems ?? []
        guard entries.count <= 1, entries.allSatisfy({ item in
            item.types.allSatisfy { [.string, NSPasteboard.PasteboardType("NSStringPboardType")].contains($0) }
        }) else { throw EditProblem.clipboard }
        let old = board.string(forType: .string)
        guard (entries.isEmpty || old != nil), (old?.utf8.count ?? 0) <= 1_000_000,
              verify(), board.changeCount == count else { throw EditProblem.clipboard }
        board.clearContents()
        let written = board.setString(text, forType: .string)
        let mine = board.changeCount
        defer {
            if board.changeCount == mine {
                board.clearContents()
                if let old = old { board.setString(old, forType: .string) }
            }
        }
        guard written, verify(), board.changeCount == mine, focused, KFSendPaste() else {
            throw EditProblem.failed
        }
        RunLoop.current.run(until: Date().addingTimeInterval(0.42))
    }
}
