# KeyFlip

Fix text typed with the wrong Persian or English keyboard layout on Windows, Linux and macOS. Press **F10** to convert the selection or current line. Windows users can also press **Ctrl+Alt+K** to avoid laptop function keys. Use **Ctrl+F10** to review individual words in a mixed draft.

On Windows, highlight only the mistyped fragment and press **Ctrl+Alt+J**. This shortcut never selects a line automatically. It replaces the selection in place and leaves the converted text on the clipboard when available, replacing its previous contents. If an editor blocks automatic paste, check the selection before using **Ctrl+V**.

Windows 1.4.5 accounts for Caps Lock in direct conversion. For example, `SGHL O,F ISJD` becomes «سلام خوب هستی». KeyFlip also recognizes some earlier conversions filled with shifted punctuation. Detection is heuristic. Choose an explicit direction in the manual window to use the literal Shift mapping.

| Platform | Download | Setup |
|---|---|---|
| Windows 10 and 11 | [KeyFlip.exe](https://github.com/kasra-hmt/KeyFlip/releases/download/v1.4.9/KeyFlip.exe) | [Windows](Readme-fa.txt) |
| macOS 13+ · Apple silicon and Intel | [KeyFlip.app in ZIP](https://github.com/kasra-hmt/KeyFlip/releases/download/v1.4.9/KeyFlip-macOS-1.4.9.zip) | [macOS](macos/README.md) |
| Ubuntu and Debian | [Debian package](https://github.com/kasra-hmt/KeyFlip/releases/download/v1.4.9/keyflip_1.4.9-1_all.deb) | [X11 and Wayland](linux/README.md) |
| Other Linux distributions | [Portable archive](https://github.com/kasra-hmt/KeyFlip/releases/download/v1.4.9/KeyFlip-Linux-1.4.9.tar.gz) | [Dependencies](linux/README.md#portable-build) |

The Windows executable is unsigned and may trigger Microsoft SmartScreen. The Mac build is ad hoc signed and has not been notarized by Apple. The GNOME Wayland extension is experimental. [Download the 1.4.9 packages and checksums](https://github.com/kasra-hmt/KeyFlip/releases/tag/v1.4.9).

On all three platforms, try **F10** on «فایل دخفثس رو پیدا کن». The result is «فایل notes رو پیدا کن». When KeyFlip recognizes a Persian sentence, it corrects likely keyboard mistakes and preserves unfamiliar spellings. An isolated word can still be converted directly. In a long selection, different lines can use different languages. Review ambiguous names or short phrases with **Ctrl+F10**.

Release the shortcut keys before typing. On Windows and Linux, **Shift+F10** can open the editor's context menu. KeyFlip leaves that shortcut available to the editor. To reverse an edit, use the editor's Undo command where supported. Pressing F10 again runs detection on the new text.

On Windows 1.4.9, **F10**, **Ctrl+Alt+K** and **Ctrl+Alt+J** preserve recognized English words inside a phrase, common commands, flags and inline code. For example, `sghl systemctl status o,f` becomes «سلام systemctl status خوب». Recognition is offline and can miss unfamiliar names or ambiguous abbreviations. Use **Ctrl+F10** to review individual changes or choose an explicit direction in the manual window to convert every key.

## Updating on macOS and Linux

If you have a version older than 1.4.7, install 1.4.9 manually once. On macOS, choose **بررسی به‌روزرسانی…** from the menu bar and confirm the installation. On Linux, clear the manual editor after saving your work and click **بررسی به‌روزرسانی** at the top of the window. This also installs the update if available. Debian and Ubuntu may ask for administrator approval. Portable installations need a writable folder.

The check runs only on request. It looks for the newest stable package for your installation among the last 100 GitHub releases and verifies its size and SHA-256 against GitHub before installation. It sends no draft or clipboard content. KeyFlip restarts after installation. See the [Mac](macos/README.md) and [Linux](linux/README.md) guides for permissions and limitations.

## Updating on Windows

Starting with 1.4.6, right-click the KeyFlip tray icon and choose **بررسی و نصب به‌روزرسانی از GitHub** to check for and install a newer stable Windows build. One click downloads the executable and restarts KeyFlip in place. The installed folder must be writable. Close any manual conversion window first. Older versions require a one-time manual upgrade.

The check contacts GitHub only on request. It sends no draft or clipboard text. KeyFlip looks for the highest stable `vX.Y.Z` release with a `KeyFlip.exe` asset among the 100 most recent releases. It validates the size, GitHub SHA-256 digest, assembly name and version before replacing the running program. This verifies the download against the repository. It does not provide an independent publisher signature. If the new app fails to start, KeyFlip attempts to restore the previous executable.

<div dir="rtl">

## اصلاح متن فارسی و انگلیسی در ویندوز، لینوکس و مک

اگر به‌جای «سلام خوب هستی» نوشته‌ای <code dir="ltr">sghl o,f isjd</code>، نشانگر را روی همان خط بگذار و <bdi>F10</bdi> بزن. KeyFlip متن را اصلاح می‌کند و کیبورد را روی فارسی می‌گذارد. برای تبدیل «اثممخ» به <bdi>hello</bdi> و ادامهٔ تایپ به انگلیسی هم همین کلید را بزن.

### نصب در مک

فایل ZIP مک را باز کن و KeyFlip را به پوشهٔ Applications ببر. برای ویرایش نوشتهٔ برنامه‌های دیگر، در تنظیمات مک دسترسی Accessibility را برای آن فعال کن. اگر F10 صدا را قطع می‌کند، Fn را هم نگه دار. فایل امضای محلی دارد و توسط اپل تأیید نشده است. [راهنمای فارسی مک](macos/README.md)

### نصب در لینوکس

در اوبونتو یا دبیان [بستهٔ نصب](https://github.com/kasra-hmt/KeyFlip/releases/download/v1.4.9/keyflip_1.4.9-1_all.deb) را بگیر. در پوشهٔ دانلود فرمان <code dir="ltr">sudo apt install ./keyflip_1.4.9-1_all.deb</code> را اجرا کن. در X11 برنامه را از منو باز کن. در GNOME روی Wayland، پس از خروج و ورود دوباره، افزونهٔ KeyFlip را فعال کن. [راهنمای فارسی لینوکس و محدودیت‌ها](linux/README.md)

### نصب در ویندوز

در بخش <bdi>Releases</bdi> فایل <bdi>KeyFlip.exe</bdi> را بگیر و اجرا کن. آیکن برنامه کنار ساعت ویندوز ظاهر می‌شود. از منوی راست‌کلیک می‌توانی اجرای خودکار با ورود به ویندوز و نوع چیدمان فارسی را تنظیم کنی.

### میان‌برها

در نسخهٔ ۱٫۴٫۹ ویندوز، مک و لینوکس، اگر «فایل دخفثس رو پیدا کن» را تبدیل کنی، نتیجه «فایل notes رو پیدا کن» می‌شود. این قابلیت برای تشخیص چیدمان اشتباه است و غلط‌گیر املایی نیست. برای دیدن پیشنهادها پیش از تغییر از <bdi>Ctrl+F10</bdi> استفاده کن.

کلید میان‌بر را رها کن و بعد به تایپ ادامه بده. در ویندوز و لینوکس، <bdi>Shift+F10</bdi> ممکن است منوی راست‌کلیک برنامهٔ مقصد را باز کند. برای بازگرداندن آخرین ویرایش از دستور Undo در همان برنامه استفاده کن. زدن دوبارهٔ F10 متن جدید را دوباره بررسی می‌کند.

در ویندوز از نسخهٔ ۱٫۴٫۸، تبدیل مستقیم واژه‌های انگلیسی شناخته‌شده در جمله و دستورهای رایج را حفظ می‌کند. مثلاً <bdi>sghl systemctl status o,f</bdi> به «سلام systemctl status خوب» تبدیل می‌شود. تشخیص محلی است و ممکن است در نام‌های خاص و مخفف‌ها اشتباه کند. برای مرور تغییرها پیش از اعمال، <bdi>Ctrl+F10</bdi> را بزن.

- **F10** متن انتخاب‌شده یا خط جاری را تبدیل می‌کند و زبان کیبورد را با نتیجه هماهنگ می‌کند.
- در ویندوز، اگر با Caps Lock روشن تایپ کردی یا نسخهٔ قبلی به‌جای حروف، اعراب و علامت ساخته، همان قسمت را انتخاب کن و F10 بزن. تشخیص خودکار ممکن است در متن‌های کوتاه خطا کند.
- در ویندوز می‌توانی همین کار را با **Ctrl+Alt+K** انجام بدهی. برای فعال و غیرفعال کردن هر میان‌بر، روی آیکون KeyFlip کنار ساعت راست‌کلیک کن.
- **Ctrl+Alt+J** در ویندوز فقط قسمت انتخاب‌شده را تبدیل می‌کند و سراغ کل خط نمی‌رود. اگر کلیپ‌بورد در دسترس باشد، نتیجه جای محتوای قبلی آن را می‌گیرد. اگر چسباندن خودکار انجام نشد، انتخاب را بررسی کن و **Ctrl+V** بزن.
- **Ctrl+F10** یا **Ctrl+Alt+Space** واژه‌های مشکوک را در بخش انتخاب‌شده یا کل کادر نوشتن نشان می‌دهد. پیشنهادها را مرور کن و «اعمال تغییرها» را بزن.
- در مک از **Control+F10** یا **Control+Option+Space** برای بررسی واژه‌ها استفاده کن.

### به‌روزرسانی مک و لینوکس

اگر نسخه‌ات قدیمی‌تر از ۱٫۴٫۷ است، نسخهٔ ۱٫۴٫۹ را یک بار دستی نصب کن. در مک از آیکون نوار منو **بررسی به‌روزرسانی…** را بزن و نصب را تأیید کن. در لینوکس بعد از ذخیره و پاک کردن متن کادر، بالای پنجره **بررسی به‌روزرسانی** را بزن. برنامه نسخهٔ پایدار مناسب دستگاهت را بررسی و در صورت وجود نسخهٔ تازه، نصب می‌کند و دوباره باز می‌شود. در اوبونتو و دبیان ممکن است سیستم اجازهٔ مدیر را بخواهد.

### به‌روزرسانی ویندوز

از نسخهٔ ۱٫۴٫۶ روی آیکون کنار ساعت راست‌کلیک کن و **بررسی و نصب به‌روزرسانی از GitHub** را بزن. اگر نسخهٔ پایدار جدیدی برای ویندوز منتشر شده باشد، برنامه آن را دریافت و بررسی می‌کند و خودش دوباره اجرا می‌شود. تنظیمات و میان‌برها حفظ می‌شوند. در نسخه‌های قدیمی‌تر ابتدا یک بار فایل جدید را دستی جایگزین کن.

در حالت هوشمند، یک واژه ممکن است در هر دو زبان معتبر باشد. برای متن دوزبانه، پیش‌نمایش را بررسی کن. اگر کادر نوشتن اجازهٔ خواندن متن را ندهد، از گزینهٔ «تبدیل دستی و آزمایش» در منوی برنامه استفاده کن.

### سازگاری و حریم خصوصی

در ویندوز، اگر کادر قابل ویرایش باشد ولی محدودهٔ خط را گزارش نکند، برنامه با کلیدهای Home و Shift+End سطر را انتخاب و متن انتخابی را دوباره بررسی می‌کند. در کادرهای دارای شکست خودکار، برای تبدیل کل پاراگراف بهتر است خودت محدوده را انتخاب کنی. در لینوکس با X11، اگر برنامه ویرایش مستقیم را رد کند ولی انتخاب قابل تأیید باشد، KeyFlip مسیر چسباندن متن را هم امتحان می‌کند.

KeyFlip روی ویندوز ۱۰ و ۱۱ با <bdi>.NET Framework 4.8</bdi> اجرا می‌شود. برای تغییر زبان پس از تبدیل، هر دو کیبورد فارسی و انگلیسی را در ویندوز فعال کن. برنامه از فارسی، فارسی استاندارد و چیدمان انگلیسی آمریکا پشتیبانی می‌کند.

تبدیل و بررسی واژه‌ها روی دستگاه انجام می‌شود. در برخی ویرایشگرها، برنامه برای خواندن و جایگزینی متن موقتاً از کلیپ‌بورد استفاده می‌کند. در کادرهای قالب‌دار ممکن است بخشی از قالب‌بندی تغییر کند.

[راهنمای فارسی](Readme-fa.txt) · [متن نمونه](KeyFlip-Sample.txt)

</div>

## Build and test on Windows

Run these commands from the repository root in Windows PowerShell with .NET Framework 4.8 installed. The build uses the Windows C# compiler and embeds both word lists in the executable.

```powershell
.\Build.cmd
.\tests\BuildTests.cmd
.\tests\Check.exe
.\tests\Check.exe --line-controls
.\tests\Check.exe --fixture
.\tests\Check.exe --compat
.\tests\Check.exe --rich-test
.\tests\Check.exe --keyboard
.\tests\Check.exe --smart
.\tests\Check.exe --smart-native
.\tests\Check.exe --updates
.\tests\Check.exe --update-restart
```

The optional `tests\Check.exe --update-live` check downloads and verifies the public Windows release in memory without installing it. To publish an update, build `KeyFlip.exe` with assembly version `X.Y.Z.0` and attach it to a stable `vX.Y.Z` release in this repository. Keep the restart handshake compatible with earlier updaters.

The output is `KeyFlip.exe`. To try the shortcuts, run it once, open [the sample](KeyFlip-Sample.txt) in a text editor, then press **Ctrl+F10** to review suggested changes before applying them.

With Node.js 22+ and Chrome installed at the path in `tests/Chromium.cjs`, run `node tests/Chromium.cjs` after building the tests. This uses a separate headless browser profile and synthetic text. It checks editable HTML, textarea, search and combo boxes. It verifies selection and neighboring text and checks for Enter and context-menu events. The bridge exercises the conversion and editor navigation logic without a physical keyboard or a signed-in chat session.

## Dictionary credits

The offline English and Persian word lists come from [FrequencyWords](https://github.com/hermitdave/FrequencyWords) by Hermit Dave, based on the 2018 OpenSubtitles corpus from OPUS. The lists are distributed under [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/). See [data attribution and sources](data/ATTRIBUTION.txt).
