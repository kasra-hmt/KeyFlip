import Cocoa

// A menu-bar app has no Edit menu to route these shortcuts to NSTextView.
private final class WritingWindow: NSPanel {
    override func performKeyEquivalent(with event: NSEvent) -> Bool {
        if event.modifierFlags.intersection([.command, .control, .option, .shift]) == .command,
           let view = firstResponder as? NSTextView {
            switch event.charactersIgnoringModifiers {
            case "a": view.selectAll(nil)
            case "c": view.copy(nil)
            case "x": view.cut(nil)
            case "v": view.pasteAsPlainText(nil)
            case "z": view.undoManager?.undo()
            default: return super.performKeyEquivalent(with: event)
            }
            return true
        }
        return super.performKeyEquivalent(with: event)
    }
}

@MainActor
final class WritingPanel: NSObject, NSTextViewDelegate, NSWindowDelegate {
    private let window = WritingWindow(contentRect: NSRect(x: 0, y: 0, width: 600, height: 568),
                                       styleMask: [.titled, .closable], backing: .buffered, defer: false)
    private let writer: Writer
    private var draft: Draft?
    private let input = textPane(124, editable: true)
    private let output = textPane(156, editable: true)
    private let styles = NSSegmentedControl(labels: ["ویرایش", "رسمی", "صمیمی", "کوتاه", "پیگیری"],
                                             trackingMode: .selectOne, target: nil, action: nil)
    private let email = NSButton(checkboxWithTitle: "سلام و پایان ایمیل", target: nil, action: nil)
    private let subject = NSTextField(labelWithString: "")
    private let hint = NSTextField(labelWithString: "")
    private let apply = NSButton(title: "جایگزینی", target: nil, action: nil)
    private let copyBody = NSButton(title: "کپی متن", target: nil, action: nil)
    private let copyTitle = NSButton(title: "کپی موضوع", target: nil, action: nil)
    private let refresh = NSButton(title: "بازسازی پیشنهاد", target: nil, action: nil)
    private var requested = false
    private var edited = false
    private var pending = false
    private var multiline = false
    private var delay: Timer?

    init(writer: Writer, draft: Draft?) {
        self.writer = writer
        self.draft = draft
        super.init()
        multiline = (draft?.editor as? FrontEditor)?.acceptsParagraphs ?? false
        window.title = "KeyFlip   •   دستیار نگارش"
        window.isReleasedWhenClosed = false
        window.hidesOnDeactivate = false
        window.delegate = self
        window.center()
        func place(_ item: NSView, _ x: CGFloat, _ y: CGFloat, _ w: CGFloat, _ h: CGFloat) {
            item.frame = NSRect(x: x, y: y, width: w, height: h)
            window.contentView?.addSubview(item)
        }
        func button(_ item: NSButton, _ x: CGFloat, _ y: CGFloat, _ w: CGFloat, _ action: Selector) {
            item.target = self
            item.action = action
            place(item, x, y, w, 32)
        }
        func caption(_ title: String, _ y: CGFloat) {
            let label = NSTextField(labelWithString: title)
            label.font = .systemFont(ofSize: 14, weight: .semibold)
            label.alignment = .right
            place(label, 270, y, 306, 22)
        }
        caption(draft == nil ? "متن را اینجا وارد کنید" :
                (draft!.selection.length == 0 ? "تمام متن کادر" : "متن انتخاب‌شده"), 528)
        let privacy = NSTextField(labelWithString: "پردازش روی مک  •  بدون ارسال")
        privacy.textColor = .secondaryLabelColor
        place(privacy, 24, 528, 224, 20)
        place(input.0, 24, 396, 552, 124)
        styles.selectedSegment = 0
        styles.target = self
        styles.action = #selector(changed)
        for index in 0..<styles.segmentCount { styles.setWidth(74, forSegment: index) }
        place(styles, 192, 350, 388, 34)
        button(email, 24, 351, 166, #selector(changed))
        caption("پیشنهاد قابل ویرایش", 316)
        button(refresh, 19, 313, 148, #selector(regenerate))
        place(output.0, 24, 152, 552, 156)
        button(copyTitle, 19, 104, 112, #selector(copySubject))
        subject.isSelectable = true
        subject.lineBreakMode = .byTruncatingTail
        subject.alignment = .right
        subject.setAccessibilityLabel("موضوع پیشنهادی")
        place(subject, 144, 109, 432, 22)
        hint.alignment = .right
        hint.textColor = .secondaryLabelColor
        hint.font = .systemFont(ofSize: 12)
        place(hint, 24, 70, 552, 22)
        button(apply, 453, 18, 128, #selector(confirm))
        apply.bezelColor = .controlAccentColor
        button(copyBody, 337, 18, 112, #selector(copyResult))
        let cancel = NSButton(title: "انصراف", target: nil, action: nil)
        button(cancel, 19, 18, 104, #selector(dismiss))
        cancel.keyEquivalent = "\u{1B}"
        input.1.setAccessibilityLabel("متن اولیه")
        output.1.setAccessibilityLabel("پیشنهاد")
        input.1.string = draft?.part ?? ""
        input.1.delegate = self
        output.1.delegate = self
        regenerate()
    }

    private func updateActions() {
        let result = output.1.string
        let valid = !pending && result.utf16.count <= Writer.limit &&
            !result.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
        let fits = multiline || result.rangeOfCharacter(from: .newlines) == nil
        refresh.isHidden = !edited
        copyTitle.isEnabled = !pending && !subject.stringValue.isEmpty
        copyBody.isEnabled = valid
        apply.isEnabled = valid && draft != nil && fits && result != draft?.part
        if pending && edited { hint.stringValue = "بازسازی پیشنهاد، ویرایش دستی را جایگزین می‌کند." }
        else if input.1.string.utf16.count > Writer.limit || result.utf16.count > Writer.limit {
            hint.stringValue = "متن طولانی است. حداکثر \(Writer.limit) واحد نوشتاری را وارد کنید."
        } else if draft == nil { hint.stringValue = "حالت دستی • نتیجه را کپی کنید." }
        else if !fits { hint.stringValue = "کادر اصلی ممکن است تک‌خطی باشد. از کپی متن استفاده کنید." }
        else if result == draft?.part { hint.stringValue = "تغییری پیشنهاد نشد. لحن دیگری را امتحان کنید." }
        else { hint.stringValue = "موضوع جداگانه کپی می‌شود. فقط متن پیشنهاد جایگزین می‌شود." }
    }

    func textDidChange(_ notification: Notification) {
        delay?.invalidate()
        if (notification.object as? NSTextView) === output.1 {
            edited = true
            updateActions()
        } else {
            changed()
        }
    }

    @objc private func changed() {
        delay?.invalidate()
        pending = true
        updateActions()
        if !edited {
            let timer = Timer(timeInterval: 0.16, target: self,
                              selector: #selector(regenerate), userInfo: nil, repeats: false)
            delay = timer
            RunLoop.main.add(timer, forMode: .modalPanel)
        }
    }

    @objc private func regenerate() {
        delay?.invalidate()
        guard WritingStyle.allCases.indices.contains(styles.selectedSegment) else { return }
        let style = WritingStyle.allCases[styles.selectedSegment]
        let suggestion = writer.suggest(input.1.string, style: style, email: email.state == .on)
        output.1.string = suggestion.body
        subject.stringValue = suggestion.subject
        output.1.undoManager?.removeAllActions()
        edited = false
        pending = false
        updateActions()
    }

    private func put(_ text: String) {
        let board = NSPasteboard.general
        board.clearContents()
        hint.stringValue = board.setString(text, forType: .string) ? "کپی شد." : "کپی انجام نشد."
    }

    @objc private func copySubject() { put(subject.stringValue) }
    @objc private func copyResult() { put(output.1.string) }
    @objc private func confirm() {
        guard apply.isEnabled else { return }
        requested = true
        NSApp.stopModal()
    }
    @objc private func dismiss() { NSApp.stopModal() }
    func windowShouldClose(_ sender: NSWindow) -> Bool { dismiss(); return false }
    func windowDidResignKey(_ notification: Notification) {
        if !requested && NSApp.modalWindow === window {
            draft = nil
            updateActions()
        }
    }

    private func open() -> Bool {
        requested = false
        NSApp.activate(ignoringOtherApps: true)
        window.initialFirstResponder = input.1
        NSApp.runModal(for: window)
        window.orderOut(nil)
        return requested
    }

    #if KEYFLIP_TESTS
    // Drive the actual controls with a synthetic selection; never touch the pasteboard.
    func testControls() {
        precondition(input.1.string == "Please check teh file.")
        precondition(output.1.string == "Please check the file." && apply.isEnabled)
        styles.selectedSegment = 1
        email.state = .on
        regenerate()
        precondition(output.1.string == "Hello,\n\nPlease check the file.\n\nBest regards,")
        precondition(!apply.isEnabled && copyBody.isEnabled && copyTitle.isEnabled)
        output.1.string = "An edited result."
        textDidChange(Notification(name: NSText.didChangeNotification, object: output.1))
        changed()
        precondition(output.1.string == "An edited result." && !refresh.isHidden && !apply.isEnabled)
        email.state = .off
        regenerate()
        precondition(apply.isEnabled && refresh.isHidden)
        if ProcessInfo.processInfo.environment["GITHUB_ACTIONS"] == "true" {
            let timer = Timer(timeInterval: 0.2, target: self, selector: #selector(dismiss), userInfo: nil, repeats: false)
            RunLoop.main.add(timer, forMode: .modalPanel)
            precondition(!open())
        }
        print("PASS native F11 controls, email frame, single-line safety, edit protection and cancellation")
    }
    #endif

    func present() async {
        defer { delay?.invalidate() }
        while open() {
            guard let original = draft, let editor = original.editor as? FrontEditor else { return }
            do {
                let active = NSWorkspace.shared.frontmostApplication?.processIdentifier
                guard active == getpid() || active == editor.pid else { throw EditProblem.moved }
                if !editor.focused { _ = editor.app.activate(options: []) }
                for _ in 0..<40 {
                    if editor.focused { break }
                    try await Task.sleep(nanoseconds: 20_000_000)
                }
                let result = output.1.string
                guard editor.focused, editor.acceptsParagraphs || result.rangeOfCharacter(from: .newlines) == nil
                    else { throw EditProblem.moved }
                try original.replace(result)
                return
            } catch {
                draft = nil
                updateActions()
                hint.stringValue = error.localizedDescription + " نتیجه را کپی کنید."
            }
        }
    }
}
