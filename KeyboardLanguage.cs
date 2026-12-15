using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace KeyFlip {
internal static class KeyboardLanguage {
    const uint InputLanguageChangeRequest = 0x0050;
    const int Persian = 0x0429;
    const int EnglishUS = 0x0409;
    const int PrimaryLanguageMask = 0x3ff;
    const string Unconfirmed = "متن تبدیل شد، اما تغییر زبان کیبورد در این برنامه تأیید نشد.";

    [DllImport("user32.dll")]
    static extern int GetKeyboardLayoutList(int length, [Out] IntPtr[] layouts);

    [DllImport("user32.dll", EntryPoint="PostMessageW")]
    static extern bool PostMessage(IntPtr window, uint message, IntPtr flags, IntPtr layout);

    static bool IsEnglish(IntPtr layout) {
        return (layout.ToInt64() & PrimaryLanguageMask) == (EnglishUS & PrimaryLanguageMask);
    }

    internal static bool IsPersian(IntPtr layout) {
        return (layout.ToInt64() & 0xffff) == Persian;
    }

    static bool IsStandard(IntPtr layout) {
        int id = (int)((layout.ToInt64() >> 16) & 0xffff);
        return id == 0xf03a || id == 0x0005;
    }

    // Keep an already-correct language, including the user's active English variant.
    // Otherwise prefer US English or the Persian variant used for the conversion.
    internal static IntPtr Choose(IntPtr current, IntPtr[] layouts, bool toPersian, bool standard) {
        if (toPersian ? IsPersian(current) : IsEnglish(current)) return current;
        IntPtr fallback = IntPtr.Zero;
        foreach (IntPtr candidate in layouts) {
            if (toPersian) {
                if (!IsPersian(candidate)) continue;
                if (IsStandard(candidate) == standard) return candidate;
            } else {
                if (!IsEnglish(candidate)) continue;
                if ((candidate.ToInt64() & 0xffffffffL) == 0x04090409) return candidate;
            }
            if (fallback == IntPtr.Zero) fallback = candidate;
        }
        return fallback;
    }

    internal static IntPtr[] Installed() {
        int count = GetKeyboardLayoutList(0, null);
        if (count < 1) return new IntPtr[0];
        var layouts = new IntPtr[count];
        int copied = GetKeyboardLayoutList(count, layouts);
        if (copied < count) Array.Resize(ref layouts, Math.Max(0, copied));
        return layouts;
    }

    internal static async Task<string> AfterEdit(Target target, bool fromPersian, bool standard) {
        if (!target.Same() || Win.GetForegroundWindow() != target.Window) return null;
        uint process;
        uint thread = Win.GetWindowThreadProcessId(target.Field, out process);
        if (thread == 0 || process != target.FieldPid) return null;
        IntPtr current = Win.GetKeyboardLayout(thread);
        if (current == IntPtr.Zero) return Unconfirmed;
        IntPtr destination = Choose(current, Installed(), !fromPersian, standard);
        if (destination == current) return null;
        if (destination == IntPtr.Zero) {
            string language = fromPersian ? "انگلیسی" : "فارسی";
            return "متن تبدیل شد. برای ادامهٔ تایپ، کیبورد " + language + " را به زبان‌های ویندوز اضافه کن.";
        }
        // A manual switch, focus change or new application takes precedence.
        if (!target.Same() || Win.GetKeyboardLayout(thread) != target.HKL) return null;
        if (!PostMessage(target.Field, InputLanguageChangeRequest, IntPtr.Zero, destination)) return Unconfirmed;
        for (int attempt = 0; attempt < 20; attempt++) {
            await Task.Delay(20);
            if (!target.Same() || Win.GetKeyboardLayout(thread) == destination) return null;
        }
        return Unconfirmed;
    }

    // Give the editor time to consume Ctrl+V. Switch as soon as the old selection
    // disappears, while the clipboard is still held for slow paste handlers.
    internal static async Task<string> AfterPaste(Target target, Selection before, bool fromPersian, bool standard) {
        if (before.Element == null) {
            await Task.Delay(45);
        } else {
            for (int attempt = 0; attempt < 6; attempt++) {
                await Task.Delay(20 + 15 * attempt);
                if (!target.Same()) return null;
                var read = Task.Run((Func<Selection>)Selection.Inspect);
                if (await Task.WhenAny(read, Task.Delay(500)) != read) return Unconfirmed;
                var now = await read;
                if (!before.SameElement(now)) return null;
                if (now.Collapsed || now.Range == null && before.Range == null) break;
                if (attempt == 5) return "جایگزینی متن تأیید نشد. زبان کیبورد را بررسی کن.";
            }
        }
        return await AfterEdit(target, fromPersian, standard);
    }
}
}
