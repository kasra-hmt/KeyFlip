import Cocoa

// A menu-bar app has no Edit menu to route these shortcuts to NSTextView.
private final class WritingWindow: NSPanel {
    override func performKeyEquivalent(with event: NSEvent) -> Bool {
        if event.modifierFlags.intersection([.command, .control, .option, .shift]) == .command,
           let view = firstResponder as? NSTextView {
            switch event.charactersIgnoringModifiers {
            case "a": view.selectAll(nil)
            case "c": if !view.isFieldEditor { view.copy(nil) }
            case "x": if !view.isFieldEditor { view.cut(nil) }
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
    private let window = WritingWindow(contentRect: NSRect(x: 0, y: 0, width: 600, height: 642),
                                       styleMask: [.titled, .closable], backing: .buffered, defer: false)
    private let writer: Writer
    private var draft: Draft?
    private let input = textPane(100, editable: true)
    private let output = textPane(132, editable: true)
    private let styles = NSSegmentedControl(labels: ["ویرایش", "رسمی", "صمیمی", "کوتاه", "پیگیری"],
                                             trackingMode: .selectOne, target: nil, action: nil)
    private let email = NSButton(checkboxWithTitle: "سلام و پایان ایمیل", target: nil, action: nil)
    private let subject = NSTextField(labelWithString: "")
    private let hint = NSTextField(labelWithString: "")
    private let apply = NSButton(title: "جایگزینی", target: nil, action: nil)
    private let copyBody = NSButton(title: "کپی متن", target: nil, action: nil)
    private let copyTitle = NSButton(title: "کپی موضوع", target: nil, action: nil)
    private let service = NSPopUpButton(frame: .zero, pullsDown: false)
    private let language = NSPopUpButton(frame: .zero, pullsDown: false)
    private let secret = NSSecureTextField(frame: .zero)
    private let privacy = NSTextField(labelWithString: "")
    private let translate = NSButton(title: "ترجمه", target: nil, action: nil)
    private let rewrite = NSButton(title: "بازنویسی", target: nil, action: nil)
    private let stop = NSButton(title: "توقف", target: nil, action: nil)
    private var work: Task<Void, Never>?
    private var generation = 0
    private let refresh = NSButton(title: "پیشنهاد آفلاین", target: nil, action: nil)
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
        window.title = "KeyFlip   •   ترجمه و نگارش"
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
        caption(draft == nil ? "متن را اینجا وارد کنید" : "متن انتخاب‌شده", 602)
        let shortcut = NSTextField(labelWithString: "KeyFlip  •  ⌃⌥J")
        shortcut.textColor = .secondaryLabelColor
        place(shortcut, 24, 602, 220, 20)
        place(input.0, 24, 494, 552, 100)
        styles.selectedSegment = 0
        styles.target = self
        styles.action = #selector(changed)
        for index in 0..<styles.segmentCount { styles.setWidth(74, forSegment: index) }
        place(styles, 192, 451, 388, 34)
        button(email, 24, 452, 166, #selector(changed))
        service.addItems(withTitles: ["Ollama • محلی", "OpenAI • آنلاین"])
        service.selectItem(at: 0)
        service.target = self
        service.action = #selector(providerChanged)
        service.setAccessibilityLabel("سرویس ترجمه و بازنویسی")
        place(service, 20, 411, 166, 30)
        secret.placeholderString = "OpenAI API key  •  فقط این پنجره"
        secret.setAccessibilityLabel("کلید OpenAI")
        place(secret, 194, 416, 380, 24)
        privacy.alignment = .right
        privacy.font = .systemFont(ofSize: 12)
        place(privacy, 24, 388, 552, 22)
        language.addItems(withTitles: ["فارسی ↔ انگلیسی", "به فارسی", "به انگلیسی"])
        language.selectItem(at: 0)
        language.setAccessibilityLabel("زبان مقصد ترجمه")
        place(language, 406, 349, 174, 30)
        button(translate, 278, 349, 122, #selector(ask(_:)))
        button(rewrite, 152, 349, 122, #selector(ask(_:)))
        button(stop, 19, 349, 114, #selector(cancelWork))
        caption("پیشنهاد قابل ویرایش", 292)
        button(refresh, 19, 289, 148, #selector(regenerate))
        place(output.0, 24, 148, 552, 132)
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
        providerChanged()
        regenerate()
    }

    private var provider: WritingProvider { service.indexOfSelectedItem == 1 ? .openAI : .local }

    @objc private func providerChanged() {
        cancelWork()
        let cloud = provider == .openAI
        secret.isHidden = !cloud
        if !cloud { secret.stringValue = "" }
        privacy.textColor = cloud ? .systemOrange : .secondaryLabelColor
        privacy.stringValue = cloud
            ? "با زدن ترجمه یا بازنویسی، متن بالا به OpenAI ارسال می‌شود. ممکن است هزینه داشته باشد."
            : "ترجمه و بازنویسی روی همین مک به Ollama و مدل gemma3:4b نیاز دارند."
        updateActions()
    }

    @objc private func cancelWork() {
        generation += 1
        work?.cancel()
        work = nil
        updateActions()
    }

    @objc private func ask(_ sender: NSButton) {
        guard work == nil, WritingStyle.allCases.indices.contains(styles.selectedSegment),
              let target = WritingTarget(rawValue: language.indexOfSelectedItem) else { return }
        let source = input.1.string
        let request: ModelRequest
        do {
            request = try ModelRequest(source: source, style: WritingStyle.allCases[styles.selectedSegment],
                                       email: email.state == .on, translate: sender === translate,
                                       target: target, provider: provider, key: secret.stringValue)
        } catch {
            hint.stringValue = (error as? ModelProblem ?? .input).localizedDescription
            return
        }
        delay?.invalidate()
        generation += 1
        let id = generation
        work = Task.detached { [weak self] in
            let outcome: Result<String, ModelProblem>
            do {
                outcome = .success(try await request.send())
            } catch {
                let fallback: ModelProblem = request.provider == .local ? .localUnavailable : .onlineUnavailable
                outcome = .failure(error as? ModelProblem ?? fallback)
            }
            guard !Task.isCancelled else { return }
            // NSApp.runModal has its own event loop. DispatchQueue.main alone can stall here.
            RunLoop.main.perform(inModes: [.modalPanel, .default]) { [weak self] in
                MainActor.assumeIsolated { self?.receive(outcome, id: id, source: source) }
            }
        }
        updateActions()
    }

    private func receive(_ outcome: Result<String, ModelProblem>, id: Int, source: String) {
        guard id == generation, work != nil else { return }
        work = nil
        guard input.1.string.utf16.elementsEqual(source.utf16) else { changed(); return }
        switch outcome {
        case .success(let result):
            output.1.string = result
            output.1.undoManager?.removeAllActions()
            subject.stringValue = writer.suggest(result, style: .polish, email: false).subject
            pending = false
            edited = true
            updateActions()
        case .failure(let issue):
            updateActions()
            hint.stringValue = issue.localizedDescription
        }
    }

    private func updateActions() {
        let working = work != nil
        let textReady = !input.1.string.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
        translate.isEnabled = !working && textReady
        rewrite.isEnabled = translate.isEnabled
        stop.isHidden = !working
        language.isEnabled = !working
        secret.isEnabled = !working
        refresh.isEnabled = !working
        let result = output.1.string
        let valid = !working && !pending && result.utf16.count <= Writer.limit &&
            !result.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
        let fits = multiline || result.rangeOfCharacter(from: .newlines) == nil
        refresh.isHidden = !edited && !pending
        copyTitle.isEnabled = !working && !pending && !subject.stringValue.isEmpty
        copyBody.isEnabled = valid
        apply.isEnabled = valid && draft != nil && fits && result != draft?.part
        if working { hint.stringValue = "در حال پردازش… با ویرایش متن، درخواست لغو می‌شود." }
        else if pending && edited { hint.stringValue = "برای متن جدید، پیشنهاد آفلاین، ترجمه یا بازنویسی را انتخاب کنید." }
        else if input.1.string.utf16.count > Writer.limit || result.utf16.count > Writer.limit {
            hint.stringValue = "متن طولانی است. حداکثر \(Writer.limit) واحد نوشتاری را وارد کنید."
        } else if draft == nil { hint.stringValue = "حالت دستی • نتیجه را کپی کنید." }
        else if !fits { hint.stringValue = "کادر اصلی ممکن است تک‌خطی باشد. از کپی متن استفاده کنید." }
        else if result == draft?.part { hint.stringValue = "تغییری پیشنهاد نشد. لحن دیگری را امتحان کنید." }
        else { hint.stringValue = "موضوع جداگانه کپی می‌شود. فقط متن پیشنهاد جایگزین می‌شود." }
    }

    func textDidChange(_ notification: Notification) {
        delay?.invalidate()
        if work != nil { cancelWork() }
        if (notification.object as? NSTextView) === output.1 {
            edited = true
            updateActions()
        } else {
            changed()
        }
    }

    @objc private func changed() {
        if work != nil { cancelWork() }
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
    @objc private func dismiss() { cancelWork(); NSApp.stopModal() }
    func windowShouldClose(_ sender: NSWindow) -> Bool { dismiss(); return false }
    func windowDidResignKey(_ notification: Notification) {
        if !requested && NSApp.modalWindow === window {
            draft = nil
            cancelWork()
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
    private var testStep = 0
    @objc private func simulateClick(_ timer: Timer) {
        switch testStep {
        case 0:
            precondition(work == nil && provider == .local && secret.isHidden)
            ask(translate)
            precondition(work != nil && !apply.isEnabled && !copyBody.isEnabled)
            let obsolete = generation
            cancelWork()
            receive(.success("stale"), id: obsolete, source: input.1.string)
            precondition(output.1.string == "Please check the file.")
            ask(translate)
        case 1:
            guard work == nil else { return }
            precondition(output.1.string == "لطفاً فایل را بررسی کن." && copyBody.isEnabled)
            service.selectItem(at: 1)
            providerChanged()
            precondition(!secret.isHidden && privacy.stringValue.contains("OpenAI"))
            ask(rewrite)
            precondition(work == nil)
            secret.stringValue = "synthetic"
            ask(rewrite)
        case 2:
            guard work == nil else { return }
            precondition(output.1.string == "Can you check the file?")
            service.selectItem(at: 0)
            providerChanged()
            precondition(secret.stringValue.isEmpty && secret.isHidden)
            timer.invalidate()
            dismiss()
        default: fatalError("unexpected test step")
        }
        testStep += 1
    }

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
            let timer = Timer(timeInterval: 0.1, target: self, selector: #selector(simulateClick(_:)), userInfo: nil, repeats: true)
            let safety = Timer(timeInterval: 10, target: self, selector: #selector(dismiss), userInfo: nil, repeats: false)
            RunLoop.main.add(timer, forMode: .modalPanel)
            RunLoop.main.add(safety, forMode: .modalPanel)
            precondition(!open() && testStep == 3)
            timer.invalidate()
            safety.invalidate()
            print("PASS modal translate, cancellation, stale reply, privacy and two mocked model providers")
        }
        print("PASS native writing controls, email frame, single-line safety, edit protection and cancellation")
    }
    #endif

    func present() async {
        defer { delay?.invalidate(); cancelWork(); secret.stringValue = "" }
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
