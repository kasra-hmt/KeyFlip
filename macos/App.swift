import Cocoa
import ServiceManagement

func dataDirectory() -> URL {
    Bundle.main.resourceURL!.appendingPathComponent("data", isDirectory: true)
}

func showNotice(_ body: String) {
    NSApp.activate(ignoringOtherApps: true)
    let alert = NSAlert()
    alert.messageText = "KeyFlip"
    alert.informativeText = body
    alert.addButton(withTitle: "باشه")
    alert.runModal()
}

func textPane(_ height: CGFloat, editable: Bool) -> (NSScrollView, NSTextView) {
    let scroll = NSTextView.scrollableTextView()
    scroll.frame = NSRect(x: 0, y: 0, width: 510, height: height)
    scroll.borderType = .bezelBorder
    let box = scroll.documentView as! NSTextView
    box.font = NSFont.systemFont(ofSize: 15)
    box.textContainerInset = NSSize(width: 10, height: 10)
    box.isRichText = false
    box.allowsUndo = true
    box.isEditable = editable
    box.isAutomaticSpellingCorrectionEnabled = false
    box.isAutomaticQuoteSubstitutionEnabled = false
    box.isAutomaticDashSubstitutionEnabled = false
    box.isAutomaticTextReplacementEnabled = false
    return (scroll, box)
}

final class ReviewPanel: NSObject {
    private let value: String
    private var changes: [Suggestion]
    private let alert = NSAlert()
    private let preview: NSTextView
    private let confirm: NSButton
    private var limit: Int { min(changes.count, 400) }

    init(_ text: String, _ matches: [Suggestion]) {
        value = text
        changes = matches
        let (pane, box) = textPane(146, editable: false)
        preview = box
        confirm = alert.addButton(withTitle: "اعمال تغییرها")
        super.init()
        alert.messageText = "KeyFlip   •   بررسی واژه‌ها"
        alert.addButton(withTitle: "انصراف").keyEquivalent = "\u{1b}"
        let surface = NSView(frame: NSRect(x: 0, y: 0, width: 510, height: 354))
        surface.addSubview(pane)
        let list = NSScrollView(frame: NSRect(x: 0, y: 156, width: 510, height: 198))
        list.hasVerticalScroller = true
        list.borderType = .bezelBorder
        let height = max(198, limit * 32)
        let content = NSView(frame: NSRect(x: 0, y: 0, width: 484, height: height))
        for i in 0..<limit {
            let item = changes[i]
            let button = NSButton(checkboxWithTitle:
                "\(item.line)     \u{2068}\(item.original)\u{2069}   →   \u{2068}\(item.replacement)\u{2069}",
                target: self, action: #selector(toggle(_:)))
            button.tag = i
            button.state = item.checked ? .on : .off
            button.frame = NSRect(x: 8, y: height - (i+1)*32, width: 472, height: 31)
            content.addSubview(button)
        }
        list.documentView = content
        list.contentView.scroll(to: NSPoint(x: 0, y: max(0, height-196)))
        surface.addSubview(list)
        alert.accessoryView = surface
        update()
    }

    @objc private func toggle(_ button: NSButton) {
        changes[button.tag].checked = button.state == .on
        update()
    }

    private func update() {
        let count = changes.filter { $0.checked }.count
        alert.informativeText = "\(count) از \(changes.count) پیشنهاد انتخاب شد. نتیجه را پیش از تأیید بررسی کن."
        preview.string = Reviewer.apply(value, changes) ?? value
        confirm.isEnabled = count > 0 && preview.string != value
    }

    var result: String { preview.string }
    func run() -> String? { alert.runModal() == .alertFirstButtonReturn ? result : nil }
}

final class KeyFlipApp: NSObject, NSApplicationDelegate {
    static let shared = KeyFlipApp()
    private var item: NSStatusItem!
    private var busy = false
    private var reviewer: Reviewer?
    private var manualWindow: NSWindow?
    private weak var editor: NSTextView?
    private var lastShortcut: TimeInterval = 0
    private var checking = false
    private var installing = false
    private var shortcutMask: Int32 = 0
    private let version = Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "?"

    private func registerKeys() {
        shortcutMask = KFInstall { command, pid in
            KeyFlipApp.shared.handle(command != 1, pid: pid)
        }
    }

    func applicationDidFinishLaunching(_ notification: Notification) {
        let id = Bundle.main.bundleIdentifier ?? "io.github.kasra-hmt.KeyFlip"
        if MacRestart.requested {
            guard NSRunningApplication(processIdentifier: getppid())?.bundleIdentifier == id
            else { exit(1) }
        } else if NSRunningApplication.runningApplications(withBundleIdentifier: id).count > 1 {
            showNotice("KeyFlip در نوار منوی مک فعال است.")
            NSApp.terminate(nil)
            return
        }
        registerKeys()
        let status = shortcutMask
        item = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        item.button?.image = NSImage(systemSymbolName: "arrow.left.arrow.right.square",
                                     accessibilityDescription: "KeyFlip")
        if item.button?.image == nil { item.button?.title = "⇄" }
        item.button?.toolTip = "KeyFlip • F10 / Control+F10"
        let menu = NSMenu()
        func add(_ name: String, _ action: Selector? = nil) -> NSMenuItem {
            let choice = menu.addItem(withTitle: name, action: action, keyEquivalent: "")
            choice.target = self
            return choice
        }
        _ = add("KeyFlip \(version)   •   فارسی و English")
        _ = add("F10    تبدیل انتخاب یا خط جاری")
        _ = add("Control+F10    بررسی هوشمند")
        menu.addItem(.separator())
        _ = add("تبدیل دستی و آزمایش…", #selector(openEditor))
        _ = add("بررسی دسترسی مک…", #selector(access))
        _ = add("بررسی به‌روزرسانی…", #selector(checkUpdate(_:)))
        let auto = add("اجرا هنگام ورود", #selector(login(_:)))
        auto.state = SMAppService.mainApp.status == .enabled ? .on : .off
        menu.addItem(.separator())
        _ = add("خروج از KeyFlip", #selector(quit))
        item.menu = menu
        let edit = NSMenu(title: "Edit")
        for (label, cmd, key) in [("Undo", "undo:", "z"), ("Redo", "redo:", "Z"),
                                  ("Cut", "cut:", "x"), ("Copy", "copy:", "c"),
                                  ("Paste", "paste:", "v"), ("Select All", "selectAll:", "a")] {
            edit.addItem(withTitle: label, action: Selector(cmd), keyEquivalent: key)
        }
        let main = NSMenu()
        main.addItem(withTitle: "Edit", action: nil, keyEquivalent: "").submenu = edit
        NSApp.mainMenu = main
        if MacRestart.requested { MacRestart.reportReady(status) }
        let failed = ["F10", "Control+F10", "Control+Option+Space"].enumerated()
            .filter { status & (1 << $0.offset) == 0 }.map { $0.element }
        if !failed.isEmpty && !MacRestart.requested {
            showNotice("این میان‌برها در اختیار مک یا برنامهٔ دیگری هستند\n" + failed.joined(separator: ", "))
        }
        if !MacRestart.requested && !AXIsProcessTrusted() { access() }
    }

    func applicationWillTerminate(_ notification: Notification) { KFRemove() }
    func applicationShouldTerminate(_ sender: NSApplication) -> NSApplication.TerminateReply {
        installing ? .terminateCancel : .terminateNow
    }
    @objc private func quit() { NSApp.terminate(nil) }

    @objc private func checkUpdate(_ sender: NSMenuItem) {
        guard !checking, !busy else { return }
        checking = true
        let original = sender.title
        sender.title = "در حال بررسی نسخهٔ جدید…"
        Task { @MainActor in
            defer {
                sender.title = original
                checking = false
            }
            do {
                let update = try await MacUpdate.check()
                guard update.isNewer(than: version) else {
                    showNotice("نسخهٔ \(version) نصب است. نسخهٔ جدیدتری برای مک پیدا نشد.")
                    return
                }
                let alert = NSAlert()
                alert.messageText = "KeyFlip \(update.version)"
                alert.informativeText = "نسخهٔ \(version) نصب است. نسخهٔ جدید را از GitHub بگیرم و برنامه را دوباره اجرا کنم؟"
                alert.addButton(withTitle: "دانلود و نصب")
                alert.addButton(withTitle: "فعلاً نه")
                NSApp.activate(ignoringOtherApps: true)
                guard alert.runModal() == .alertFirstButtonReturn else { return }
                let stage = try MacStage(current: Bundle.main.bundleURL)
                defer { stage.cleanUp() }
                sender.title = "در حال دریافت و بررسی فایل…"
                let bytes = try await update.download()
                try await Task.detached(priority: .userInitiated) {
                    try stage.prepare(update, bytes: bytes)
                }.value
                guard !busy, editor?.string.isEmpty != false, NSApp.modalWindow == nil else {
                    showNotice("پیش از به‌روزرسانی، متن پنجرهٔ تبدیل دستی را ذخیره و پاک کن و بررسی واژه‌ها را ببند.")
                    return
                }
                installing = true
                busy = true
                sender.title = "در حال راه‌اندازی نسخهٔ تازه…"
                KFRemove()
                let previous = shortcutMask
                do {
                    try await Task.detached(priority: .userInitiated) {
                        try stage.replace(version: update.version) {
                            MacRestart.launch($0, preserving: previous) != nil
                        }
                    }.value
                } catch {
                    registerKeys()
                    installing = false
                    busy = false
                    throw error
                }
                stage.cleanUp()
                installing = false
                NSApp.terminate(nil)
            } catch {
                let alert = NSAlert()
                alert.messageText = "به‌روزرسانی KeyFlip"
                alert.informativeText = ((error as? UpdateProblem) ?? .unavailable).localizedDescription
                alert.addButton(withTitle: "باشه")
                alert.addButton(withTitle: "صفحهٔ دانلود در GitHub")
                NSApp.activate(ignoringOtherApps: true)
                if alert.runModal() == .alertSecondButtonReturn { NSWorkspace.shared.open(MacUpdate.releases) }
            }
        }
    }

    @objc private func access() {
        if AXIsProcessTrusted() { showNotice("دسترسی لازم فعال است."); return }
        let alert = NSAlert()
        alert.messageText = "KeyFlip   •   دسترسی به متن"
        alert.informativeText = "برای تغییر متن داخل برنامه‌های دیگر، در Privacy & Security → Accessibility به KeyFlip اجازه بده. این برنامه فقط هنگام اجرای میان‌بر، کادر فعال را می‌خواند. تبدیل دستی به این مجوز نیاز ندارد."
        alert.addButton(withTitle: "تنظیمات مک")
        alert.addButton(withTitle: "فعلاً تبدیل دستی")
        NSApp.activate(ignoringOtherApps: true)
        if alert.runModal() == .alertFirstButtonReturn {
            let options = [kAXTrustedCheckOptionPrompt.takeUnretainedValue() as String: true]
            _ = AXIsProcessTrustedWithOptions(options as CFDictionary)
        } else { openEditor() }
    }

    @objc private func login(_ sender: NSMenuItem) {
        do {
            let svc = SMAppService.mainApp
            if svc.status == .enabled { try svc.unregister() } else { try svc.register() }
            sender.state = svc.status == .enabled ? .on : .off
            if svc.status == .requiresApproval { SMAppService.openSystemSettingsLoginItems() }
        } catch { showNotice(error.localizedDescription) }
    }

    private func dictionary() throws -> Reviewer {
        if let reviewer = reviewer { return reviewer }
        let loaded = try Reviewer(data: dataDirectory())
        reviewer = loaded
        return loaded
    }

    private func review(_ source: String, layout: FlipLayout) throws -> String? {
        let suggestions = try dictionary().scan(source, layout: layout)
        if suggestions.isEmpty { showNotice("واژه‌ای برای اصلاح پیدا نشد."); return nil }
        guard suggestions.count <= 400 else { throw EditProblem.size }
        NSApp.activate(ignoringOtherApps: true)
        return ReviewPanel(source, suggestions).run()
    }

    func handle(_ smart: Bool, pid: pid_t) {
        guard !busy, ProcessInfo.processInfo.systemUptime - lastShortcut > 0.32 else { return }
        lastShortcut = ProcessInfo.processInfo.systemUptime
        if pid == getpid() {
            if manualWindow?.isKeyWindow == true { manual(smart) }
            return
        }
        busy = true
        defer { busy = false }
        do {
            let target = try FrontEditor(pid: pid)
            let draft = try Draft(target, smart: smart)
            let layout = FlipLayout(overrides: KFKeyboardMapping())
            if smart {
                guard let result = try review(draft.part, layout: layout) else { return }
                let front = NSWorkspace.shared.frontmostApplication?.processIdentifier
                guard front == getpid() || front == pid else { throw EditProblem.moved }
                if front != pid {
                    target.app.activate(options: [])
                    for _ in 0..<30 where !target.focused {
                        RunLoop.current.run(until: Date().addingTimeInterval(0.025))
                    }
                }
                try draft.replace(result)
            } else {
                try convertActive(draft, layout: layout, reviewer: dictionary())
            }
        } catch EditProblem.denied {
            access()
        } catch { showNotice(error.localizedDescription) }
    }

    @objc private func openEditor() {
        guard !installing else { return }
        if manualWindow == nil {
            let panel = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 552, height: 350),
                                 styleMask: [.titled, .closable, .miniaturizable], backing: .buffered, defer: false)
            panel.title = "KeyFlip   •   تبدیل دستی"
            panel.isReleasedWhenClosed = false
            let (pane, box) = textPane(224, editable: true)
            pane.setFrameOrigin(NSPoint(x: 21, y: 68))
            panel.contentView!.addSubview(pane)
            let label = NSTextField(labelWithString: "متن را وارد کن و روی یک خط قرار بگیر یا بخشی را انتخاب کن.")
            label.alignment = .right
            label.frame = NSRect(x: 21, y: 305, width: 510, height: 24)
            panel.contentView!.addSubview(label)
            for (i, title) in ["کپی نتیجه", "بررسی واژه‌ها", "تبدیل همهٔ کلیدها"].enumerated() {
                let button = NSButton(title: title, target: self, action: #selector(button(_:)))
                button.frame = NSRect(x: 16 + i * 175, y: 17, width: 170, height: 34)
                button.tag = i
                panel.contentView!.addSubview(button)
            }
            panel.center()
            manualWindow = panel
            editor = box
        }
        NSApp.activate(ignoringOtherApps: true)
        manualWindow?.makeKeyAndOrderFront(nil)
        manualWindow?.makeFirstResponder(editor)
    }

    @objc private func button(_ sender: NSButton) {
        if sender.tag == 0, let text = editor?.string {
            NSPasteboard.general.clearContents()
            NSPasteboard.general.setString(text, forType: .string)
        } else { manual(sender.tag == 1, literal: sender.tag == 2) }
    }

    private func manual(_ smart: Bool, literal: Bool = false) {
        guard !busy, let view = editor else { return }
        busy = true
        defer { busy = false }
        do {
            let draft = try Draft(ManualEditor(view), smart: smart)
            let layout = FlipLayout(overrides: KFKeyboardMapping())
            if smart {
                if let result = try review(draft.part, layout: layout) { try draft.replace(result) }
            } else if literal {
                let (value, fa) = layout.flip(draft.part, activePersian: KFPersianActive())
                if try draft.replace(value) { _ = KFSwitch(fa) }
            } else {
                try convertActive(draft, layout: layout, reviewer: dictionary())
            }
        } catch { showNotice(error.localizedDescription) }
    }
}

final class ManualEditor: Editor {
    let view: NSTextView
    init(_ view: NSTextView) { self.view = view }
    var focused: Bool { view.isEditable }
    func state() -> (String, NSRange) { (view.string, view.selectedRange()) }
    func select(_ range: NSRange) -> Bool { view.setSelectedRange(range); return view.selectedRange() == range }
    func insert(_ text: String) -> Bool {
        view.insertText(text, replacementRange: view.selectedRange())
        return true
    }
    func paste(_ text: String, verify: () -> Bool) throws { throw EditProblem.failed }
}
