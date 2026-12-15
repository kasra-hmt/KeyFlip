using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace KeyFlip {
internal static class KeyboardChecks {
    [DllImport("user32.dll", EntryPoint="PostMessageW")]
    static extern bool PostMessage(IntPtr window, int message, IntPtr key, IntPtr detail);

    static void Check(bool success, string name) {
        if (!success) throw new InvalidOperationException(name);
        Console.WriteLine("PASS " + name);
    }

    internal static int SelectionRules() {
        var us = new IntPtr(0x04090409);
        var uk = new IntPtr(0x08090809);
        var fa = new IntPtr(0x04290429);
        var standard = new IntPtr(unchecked((int)0xf03a0429));
        var other = new IntPtr(0x04070407);
        var installed = new[] { other, uk, standard, us, fa };
        Check(KeyboardLanguage.Choose(us, installed, true, false) == fa, "target Persian with other languages installed");
        Check(KeyboardLanguage.Choose(us, installed, true, true) == standard, "standard Persian");
        Check(KeyboardLanguage.Choose(fa, installed, false, false) == us, "US English");
        Check(KeyboardLanguage.Choose(uk, installed, false, false) == uk, "English already active");
        Check(KeyboardLanguage.Choose(fa, installed, true, false) == fa, "Persian already active");
        Check(KeyboardLanguage.Choose(uk, new[] { us, other }, true, false) == IntPtr.Zero, "absent Persian");
        Check(KeyboardLanguage.Choose(standard, new[] { uk, fa }, false, true) == uk, "fallback to installed English");
        return 0;
    }

    static async Task WaitUntil(Func<bool> ready, string failure) {
        for (int i = 0; i < 150; i++) {
            if (ready()) return;
            await Task.Delay(20);
        }
        throw new InvalidOperationException(failure);
    }

    static async Task Case(TextBoxBase box, IntPtr owner, bool installed, string original,
                           int offset, int length, string converted, bool expectPersian, string name) {
        box.Text = original;
        box.Focus();
        box.Select(offset, length);
        await Task.Delay(100);
        var target = new Target();
        if (!target.Same() || target.Field != box.Handle || Win.Modifiers())
            throw new InvalidOperationException("The private test field lost focus before " + name);
        if (installed) {
            if (!Win.Key(0x79, 0)) throw new InvalidOperationException("F10 failed");
        } else {
            string message = await ActionEngine.Run(owner, target);
            if (message != null) throw new InvalidOperationException(message);
        }
        await WaitUntil(() => box.Text == converted, name + " text mismatch: " + box.Text);
        await Task.Delay(130);
        await WaitUntil(() => KeyboardLanguage.IsPersian(Win.GetKeyboardLayout(target.ThreadId)) == expectPersian,
                        name + " wrong keyboard after conversion");
        if (!target.Same() || !box.Focused) throw new InvalidOperationException("Lost focus after conversion");
        // The form's message loop translates a virtual key via the actual thread layout.
        // Only this test textbox can receive it.
        int at = box.SelectionStart;
        string letter = expectPersian ? "س" : Control.IsKeyLocked(Keys.CapsLock) ? "S" : "s";
        if (installed) {
            if (!target.Same() || !Win.Key((ushort)Keys.S,0)) throw new InvalidOperationException("Lost focus before S");
        } else {
            PostMessage(box.Handle, 0x100, (IntPtr)Keys.S, (IntPtr)0x001f0001);
            PostMessage(box.Handle, 0x101, (IntPtr)Keys.S, (IntPtr)unchecked((int)0xc01f0001));
        }
        await Task.Delay(150);
        if (box.Text != converted.Insert(at, letter))
            Console.WriteLine("caret before={0}, after={1}, length={2}, active={3:X8}, focus={4}, typed-fa={5}, typed-en={6}",
                at,box.SelectionStart,box.Text.Length,Win.GetKeyboardLayout(target.ThreadId).ToInt64(),target.Same(),
                box.Text==converted.Insert(at,"س"),box.Text==converted.Insert(at,"s"));
        await WaitUntil(() => box.Text == converted.Insert(at, letter), name + " next letter mismatch");
        Check(true, name + " | " + converted + " | next S = " + letter);
        await Task.Delay(150);
    }

    internal static int Run(bool installed, bool manualStart = false) {
        int result = 1;
        Application.EnableVisualStyles();
        using (var owner = new HotWindow(false))
        using (var form = new Form())
        using (var box = new TextBox())
        using (var rich = new RichTextBox()) {
            form.Text = "KeyFlip 1.4  |  آزمون ادامهٔ تایپ";
            form.Width = 470;
            form.Height = manualStart ? 210 : 170;
            form.StartPosition = FormStartPosition.CenterScreen;
            box.Multiline = true;
            box.Dock = DockStyle.Top;
            box.Height = 60;
            rich.Dock = DockStyle.Bottom;
            rich.Height = 60;
            form.Controls.Add(box);
            form.Controls.Add(rich);
            var start = new Button { Dock=DockStyle.Fill, Text="شروع آزمایش F10", Visible=manualStart };
            form.Controls.Add(start);
            start.BringToFront();
            var started = new TaskCompletionSource<bool>();
            start.Click += (sender, args) => started.TrySetResult(true);
            form.Shown += (s,e) => form.BeginInvoke((Action)(async () => {
                var previous = InputLanguage.CurrentInputLanguage;
                try {
                    if (manualStart) {
                        if (await Task.WhenAny(started.Task, Task.Delay(90000)) != started.Task) return;
                        start.Visible = false;
                        previous = InputLanguage.CurrentInputLanguage;
                    }
                    form.Activate();
                    box.Focus();
                    await Task.Delay(250);
                    await WaitUntil(() => form.ContainsFocus && Win.GetForegroundWindow() == form.Handle, "Test form not active");
                    foreach (InputLanguage lang in InputLanguage.InstalledInputLanguages) {
                        if (lang.Culture.Name == "en-US") InputLanguage.CurrentInputLanguage = lang;
                    }
                    await Task.Delay(150);
                    Check(!KeyboardLanguage.IsPersian(Win.GetKeyboardLayout(0)), "start typing in English");
                    await Case(box, owner.Handle, installed, "sghl o,f isjd", 13, 0, "سلام خوب هستی", true, "whole line EN to FA");
                    await Case(box, owner.Handle, installed, "اثممخ", 0, 5, "hello", false, "selection FA to EN");
                    await Case(rich, owner.Handle, installed, "one sghl two", 4, 4, "one سلام two", true, "rich selection EN to FA");
                    await Case(rich, owner.Handle, installed, "sghl", 2, 0, "سلام", true, "already Persian");
                    await Case(box, owner.Handle, installed, "   ", 1, 0, "   ", true, "unchanged line");
                    await Case(rich, owner.Handle, installed, "اثممخ", 2, 0, "hello", false, "rich line FA to EN");
                    result = 0;
                } catch (Exception ex) {
                    Console.WriteLine(ex);
                } finally {
                    if (form.ContainsFocus) InputLanguage.CurrentInputLanguage = previous;
                    form.Close();
                }
            }));
            Application.Run(form);
        }
        return result;
    }
}
}
