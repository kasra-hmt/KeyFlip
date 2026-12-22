# KeyFlip

Fix text typed with the wrong Persian or English keyboard layout. Select a fragment or put the caret on the line to correct.

**Press F10 and release it.** The backup shortcut is **Ctrl+Alt+K** on Windows and Linux, or **Control+Option+K** on macOS. Both shortcuts do the same thing. KeyFlip checks each selected line, keeps recognized words and commands, then requests the matching keyboard layout after an edit. It does not monitor ordinary typing.

| Platform | Download | Setup |
|---|---|---|
| Windows 10 and 11 | [KeyFlip.exe](https://github.com/kasra-hmt/KeyFlip/releases/download/v1.6.0/KeyFlip.exe) | [Windows](Readme-fa.txt) |
| macOS 13+ · Apple silicon and Intel | [KeyFlip.app in ZIP](https://github.com/kasra-hmt/KeyFlip/releases/download/v1.6.0/KeyFlip-macOS-1.6.0.zip) | [macOS](macos/README.md) |
| Ubuntu and Debian | [Debian package](https://github.com/kasra-hmt/KeyFlip/releases/download/v1.6.0/keyflip_1.6.0-1_all.deb) | [X11 and Wayland](linux/README.md) |
| Other Linux distributions | [Portable archive](https://github.com/kasra-hmt/KeyFlip/releases/download/v1.6.0/KeyFlip-Linux-1.6.0.tar.gz) | [Dependencies](linux/README.md#portable-build) |

The Windows executable is unsigned and may trigger Microsoft SmartScreen. The Mac build is ad hoc signed and has not been notarized by Apple. The GNOME Wayland extension is experimental. [Download the 1.6.0 packages and checksums](https://github.com/kasra-hmt/KeyFlip/releases/tag/v1.6.0).

| Sample input | After either shortcut |
|---|---|
| `sghl o,f isjd` | سلام خوب هستی |
| فایل دخفثس رو پیدا کن | فایل <bdi>notes</bdi> رو پیدا کن |
| `sghl systemctl status o,f` | سلام <bdi>systemctl status</bdi> خوب |
| اثممخ | `hello` |

To check several lines, select them first. To undo an edit use the editor's Undo command. Applying the shortcut again checks the new text. Detection is offline and heuristic. Short words and proper names can be ambiguous.

On Mac, the backup shortcut stays available to VoiceOver when it is enabled. On Linux, use X11 or enable the bundled GNOME Shell extension on supported Wayland sessions. Other Wayland desktops require manual key bindings and may limit layout switching. See the platform guides above.

## F11 writing assistant

Select part of an email and press **F11**. With no selection, KeyFlip tries to use the **entire draft** in the focused editor. Compare five editable suggestions, then choose Replace, Copy or Cancel. Email mode adds a greeting and sign-off where needed. Copy the suggested subject separately. KeyFlip never sends a message.

| Style | Example input | Suggestion |
|---|---|---|
| Formal | لطفا گزارش رو بفرست. | لطفاً گزارش را ارسال کنید. |
| Friendly | Thank you for the update. | Thanks for the update. |
| Concise | We need this in order to proceed. | We need this to proceed. |

The assistant uses [local phrase rules](data/writing.tsv) for Persian and English. It needs no API key or network. It can miss context or change meaning. Review names, dates, technical text and formatting before replacing. Editing the input regenerates suggestions. A replacement is plain text and may discard formatting. Some apps require temporary clipboard access, so external clipboard managers might retain text.

F11 can take over the full-screen shortcut. If the key is reserved, use the writing action in KeyFlip. Use a smaller selection for drafts over 12,000 UTF-16 units. For unsupported fields or a changed destination, open the assistant manually and copy the result. See the [Windows](Readme-fa.txt), [macOS](macos/README.md) and [Linux](linux/README.md) guides for shortcuts and limitations.

## Updating on macOS and Linux

If you have a version older than 1.4.7, install 1.6.0 manually once. On macOS, choose **بررسی به‌روزرسانی…** from the menu bar and confirm the installation. On Linux, save and clear any text in the optional editor, then click **بررسی به‌روزرسانی** in the window. This also installs the update if available. After updating a portable installation on GNOME Wayland, reinstall the bundled extension and sign out and back in. Debian and Ubuntu may ask for administrator approval. Portable installations need a writable folder.

The check runs only on request. It looks for the newest stable package for your installation among the last 100 GitHub releases and verifies its size and SHA-256 against GitHub before installation. It sends no draft or clipboard content. KeyFlip restarts after installation. See the [Mac](macos/README.md) and [Linux](linux/README.md) guides for permissions and limitations.

## Updating on Windows

Starting with 1.4.6, right-click the KeyFlip tray icon and choose **بررسی به‌روزرسانی** (previously **بررسی و نصب به‌روزرسانی از GitHub**) to check for and install a newer stable Windows build. One click downloads the executable and restarts KeyFlip in place. The installed folder must be writable. Close any manual conversion window first. Older versions require a one-time manual upgrade.

The check contacts GitHub only on request. It sends no draft or clipboard text. KeyFlip looks for the highest stable `vX.Y.Z` release with a `KeyFlip.exe` asset among the 100 most recent releases. It validates the size, GitHub SHA-256 digest, assembly name and version before replacing the running program. This verifies the download against the repository. It does not provide an independent publisher signature. If the new app fails to start, KeyFlip attempts to restore the previous executable.

<div dir="rtl">

## اصلاح متن فارسی و انگلیسی در ویندوز، لینوکس و مک

اگر به‌جای «سلام خوب هستی» نوشته‌ای <code dir="ltr">sghl o,f isjd</code>، نشانگر را روی همان خط بگذار و میان‌بر فعال را بزن. KeyFlip متن را اصلاح می‌کند و کیبورد را روی فارسی می‌گذارد. برای تبدیل «اثممخ» به <bdi>hello</bdi> و ادامهٔ تایپ به انگلیسی هم همین کلید را بزن.

### نصب در مک

فایل ZIP مک را باز کن و KeyFlip را به پوشهٔ Applications ببر. برای ویرایش نوشتهٔ برنامه‌های دیگر، در تنظیمات مک دسترسی Accessibility را برای آن فعال کن. اگر F10 صدا را قطع می‌کند، Fn را هم نگه دار. فایل امضای محلی دارد و توسط اپل تأیید نشده است. [راهنمای فارسی مک](macos/README.md)

### نصب در لینوکس

در اوبونتو یا دبیان [بستهٔ نصب](https://github.com/kasra-hmt/KeyFlip/releases/download/v1.6.0/keyflip_1.6.0-1_all.deb) را بگیر. در پوشهٔ دانلود فرمان <code dir="ltr">sudo apt install ./keyflip_1.6.0-1_all.deb</code> را اجرا کن. در X11 برنامه را از منو باز کن. در GNOME روی Wayland، پس از خروج و ورود دوباره، افزونهٔ KeyFlip را فعال کن. [راهنمای فارسی لینوکس و محدودیت‌ها](linux/README.md)

### نصب در ویندوز

در [نسخهٔ ۱٫۶٫۰](https://github.com/kasra-hmt/KeyFlip/releases/tag/v1.6.0) فایل <bdi>KeyFlip.exe</bdi> را بگیر. اگر نسخهٔ دیگری باز است ابتدا از آیکن کنار ساعت خارج شو. برنامهٔ جدید را اجرا کن و برای دیدن میان‌برهای فعال روی آیکن کلیک کن.

### میان‌برها

- در هر سه سیستم‌عامل، <bdi>F10</bdi> کلید اصلی است. در ویندوز و لینوکس از <bdi>Ctrl+Alt+K</bdi> و در مک از <bdi>Control+Option+K</bdi> هم می‌توانی استفاده کنی. هر دو میان‌بر همان اصلاح خودکار را انجام می‌دهند. وقتی VoiceOver روشن باشد، مک میان‌بر دوم را برای آن آزاد می‌گذارد.
- اگر چیزی انتخاب نکرده باشی، برنامه خط جاری را بررسی می‌کند. اگر بخشی از متن را انتخاب کنی، فقط همان بخش اصلاح می‌شود. به انتخاب حالت یا تأیید تک‌تک واژه‌ها نیازی نیست.

برای چند خط، محدوده را انتخاب کن. «فایل دخفثس رو پیدا کن» به «فایل notes رو پیدا کن» تبدیل می‌شود. تشخیص محلی است و ممکن است در نام‌های خاص و مخفف‌ها اشتباه کند. برای بازگرداندن ویرایش از Undo در همان برنامه استفاده کن.

### به‌روزرسانی مک و لینوکس

اگر نسخه‌ات قدیمی‌تر از ۱٫۴٫۷ است، نسخهٔ ۱٫۶٫۰ را یک بار دستی نصب کن. در مک از آیکون نوار منو **بررسی به‌روزرسانی…** را بزن و نصب را تأیید کن. در لینوکس اگر در کادر برنامه متنی داری، آن را ذخیره و کادر را خالی کن. سپس **بررسی به‌روزرسانی** را بزن. برنامه نسخهٔ پایدار مناسب دستگاهت را بررسی و در صورت وجود نسخهٔ تازه، نصب می‌کند و دوباره باز می‌شود. در اوبونتو و دبیان ممکن است سیستم اجازهٔ مدیر را بخواهد. در نصب قابل‌حمل روی GNOME Wayland، افزونهٔ همراه نسخهٔ جدید را دوباره نصب کن و از حساب کاربری خارج شو و دوباره وارد شو.

### به‌روزرسانی ویندوز

از آیکن کنار ساعت «بررسی به‌روزرسانی» را بزن. برنامه نسخهٔ پایدار جدیدتر را از GitHub دریافت و بررسی می‌کند و پس از نصب دوباره اجرا می‌شود. نسخهٔ آزمایشی از این مسیر نصب نمی‌شود.

### سازگاری و حریم خصوصی

در ویندوز، اگر کادر قابل ویرایش باشد ولی محدودهٔ خط را گزارش نکند، برنامه با کلیدهای Home و Shift+End سطر را انتخاب و متن انتخابی را دوباره بررسی می‌کند. در کادرهای دارای شکست خودکار، برای تبدیل کل پاراگراف بهتر است خودت محدوده را انتخاب کنی. در لینوکس با X11، اگر برنامه ویرایش مستقیم را رد کند ولی انتخاب قابل تأیید باشد، KeyFlip مسیر چسباندن متن را هم امتحان می‌کند.

KeyFlip روی ویندوز ۱۰ و ۱۱ با <bdi>.NET Framework 4.8</bdi> اجرا می‌شود. برای تغییر زبان پس از تبدیل، هر دو کیبورد فارسی و انگلیسی را در ویندوز فعال کن. برنامه از فارسی، فارسی استاندارد و چیدمان انگلیسی آمریکا پشتیبانی می‌کند.

تبدیل و بررسی واژه‌ها روی دستگاه انجام می‌شود. در برخی ویرایشگرها، برنامه برای خواندن و جایگزینی متن موقتاً از کلیپ‌بورد استفاده می‌کند. در کادرهای قالب‌دار ممکن است بخشی از قالب‌بندی تغییر کند.

[راهنمای فارسی](Readme-fa.txt) · [متن نمونه](KeyFlip-Sample.txt)

</div>

برای پیشنهاد نگارشی، بخشی از متن را انتخاب کن و <bdi>F11</bdi> بزن. بدون انتخاب، دستیار تلاش می‌کند کل پیش‌نویس کادر فعال را بخواند. لحن دلخواهت را انتخاب کن. اگر «قالب ایمیل» را فعال کنی، برای متن سلام و عبارت پایانی پیشنهاد می‌شود. موضوع را جداگانه کپی کن. فقط «جایگزینی» متن اصلی را تغییر می‌دهد. پیشنهادها آفلاین و مبتنی بر قواعد هستند و ممکن است اشتباه کنند.

## Shared regression tests

The Windows, macOS and Linux test suites read [the same input and expected output pairs](tests/automatic.tsv). Each pair is checked again after correction to catch accidental reversals. The platform suites also exercise selection boundaries, focus changes and updates.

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
.\tests\Check.exe --writing
.\tests\Check.exe --updates
.\tests\Check.exe --update-restart
```

The optional `tests\Check.exe --update-live` check downloads and verifies the public Windows release in memory without installing it. To publish an update, build `KeyFlip.exe` with assembly version `X.Y.Z.0` and attach it to a stable `vX.Y.Z` release in this repository. Keep the restart handshake compatible with earlier updaters.

The output is `KeyFlip.exe`. To try the shortcuts, run it once, open [the sample](KeyFlip-Sample.txt) in a text editor, select a few lines and press **F10** or **Ctrl+Alt+K**. Run `tests\Check.exe --tray-preview` to render the menu in an isolated window station at 100% and 150%.

With Node.js 22+ and Chrome installed at the path in `tests/Chromium.cjs`, run `node tests/Chromium.cjs` after building the tests. This uses a separate headless browser profile and synthetic text. It checks editable HTML, textarea, search and combo boxes. It verifies selection and neighboring text and checks for Enter and context-menu events. The bridge exercises the conversion and editor navigation logic without a physical keyboard or a signed-in chat session.

## Dictionary credits

The offline English and Persian word lists come from [FrequencyWords](https://github.com/hermitdave/FrequencyWords) by Hermit Dave, based on the 2018 OpenSubtitles corpus from OPUS. The lists are distributed under [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/). See [data attribution and sources](data/ATTRIBUTION.txt).
