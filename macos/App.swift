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

final class KeyFlipApp: NSObject, NSApplicationDelegate {
    static let shared = KeyFlipApp()
    private var item: NSStatusItem!
    private var busy = false
    private var reviewer: Reviewer?
    private var status: NSMenuItem!
    private var writing: NSMenuItem!
    private var retry: Timer?
    private var lastShortcut: TimeInterval = 0
    private var checking = false
    private var installing = false
    private var shortcutMask: Int32 = 0
    private let version = Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "?"

    private func registerKeys() {
        guard !installing else { return }
        shortcutMask = KFInstall { key, pid in KeyFlipApp.shared.handle(pid: pid, writing: key == 3) }
        writing.title = shortcutMask & 4 == 0 ? "دستیار نگارش…  (F11 در دسترس نیست)" : "دستیار نگارش…   F11"
        let keys = ["F10", "Control + Option + K"].enumerated()
            .filter { shortcutMask & (1 << $0.offset) != 0 }.map { $0.element }
        status.title = keys.isEmpty ? "در انتظار میان‌بر آزاد" : keys.joined(separator: "    /    ")
        item.button?.toolTip = "KeyFlip  •  " + status.title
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
        item = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        item.button?.image = NSImage(systemSymbolName: "arrow.left.arrow.right.square",
                                     accessibilityDescription: "KeyFlip")
        if item.button?.image == nil { item.button?.title = "⇄" }
        let menu = NSMenu()
        func add(_ name: String, _ action: Selector? = nil) -> NSMenuItem {
            let choice = menu.addItem(withTitle: name, action: action, keyEquivalent: "")
            choice.target = self
            return choice
        }
        _ = add("KeyFlip \(version)   •   فارسی و English")
        status = add("")
        _ = add("اصلاح خودکار انتخاب یا خط جاری")
        menu.addItem(.separator())
        writing = add("دستیار نگارش…", #selector(openWriting))
        _ = add("بررسی دسترسی مک…", #selector(access))
        _ = add("بررسی به‌روزرسانی…", #selector(checkUpdate(_:)))
        let auto = add("اجرا هنگام ورود", #selector(login(_:)))
        auto.state = SMAppService.mainApp.status == .enabled ? .on : .off
        menu.addItem(.separator())
        _ = add("خروج از KeyFlip", #selector(quit))
        item.menu = menu
        registerKeys()
        retry = Timer.scheduledTimer(withTimeInterval: 15, repeats: true) { [weak self] _ in
            Task { @MainActor in self?.registerKeys() }
        }
        if MacRestart.requested { MacRestart.reportReady(shortcutMask) }
        if !MacRestart.requested && !AXIsProcessTrusted() { access() }
    }

    func applicationWillTerminate(_ notification: Notification) { retry?.invalidate(); KFRemove() }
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
                guard !busy, NSApp.modalWindow == nil else {
                    showNotice("پس از پایان اصلاح متن، دوباره به‌روزرسانی را بزن.")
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
                    installing = false
                    registerKeys()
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
        alert.informativeText = "برای تغییر متن داخل برنامه‌های دیگر، در Privacy & Security → Accessibility به KeyFlip اجازه بده. این برنامه فقط هنگام اجرای میان‌بر، کادر فعال را می‌خواند."
        alert.addButton(withTitle: "تنظیمات مک")
        alert.addButton(withTitle: "فعلاً نه")
        NSApp.activate(ignoringOtherApps: true)
        if alert.runModal() == .alertFirstButtonReturn {
            let options = [kAXTrustedCheckOptionPrompt.takeUnretainedValue() as String: true]
            _ = AXIsProcessTrustedWithOptions(options as CFDictionary)
        }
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

    @objc private func openWriting() {
        handle(pid: getpid(), writing: true, manual: true)
    }

    private func handle(pid: pid_t, writing: Bool, manual: Bool = false) {
        guard (manual || pid != getpid()), !busy, (!writing || !checking),
              ProcessInfo.processInfo.systemUptime - lastShortcut > 0.32 else { return }
        lastShortcut = ProcessInfo.processInfo.systemUptime
        busy = true
        Task { @MainActor in
            defer { busy = false }
            do {
                let draft: Draft?
                if manual {
                    draft = nil
                } else {
                    do {
                        let captured = try Draft(FrontEditor(pid: pid), smart: writing)
                        draft = writing && captured.part.utf16.count > Writer.limit ? nil : captured
                    } catch EditProblem.moved { return }
                    catch where writing { draft = nil }
                }
                // Pin the selection before waiting. Keep the Carbon event loop free
                // to deliver key-up and allow Draft.replace to recheck the target.
                let deadline = ProcessInfo.processInfo.systemUptime + 1.5
                while KFShortcutHeld() || !NSEvent.modifierFlags.intersection([.control, .option, .command, .shift]).isEmpty {
                    guard ProcessInfo.processInfo.systemUptime < deadline, draft?.editor.focused != false else { return }
                    try await Task.sleep(nanoseconds: 15_000_000)
                }
                if writing {
                    guard draft?.current != false else { return }
                    let panel = WritingPanel(writer: try Writer(data: dataDirectory()), draft: draft)
                    await panel.present()
                } else if let draft = draft {
                    try convertActive(draft, layout: FlipLayout(overrides: KFKeyboardMapping()), reviewer: dictionary())
                }
            } catch EditProblem.denied { access() }
            catch EditProblem.empty, EditProblem.protected, EditProblem.moved { return }
            catch { showNotice(error.localizedDescription) }
        }
    }
}

#if KEYFLIP_TESTS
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

#endif
