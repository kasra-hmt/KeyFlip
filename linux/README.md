# KeyFlip for Linux

[Ubuntu / Debian](https://github.com/kasra-hmt/KeyFlip/releases/download/v1.7.0/keyflip_1.7.0-1_all.deb) · [Portable archive](https://github.com/kasra-hmt/KeyFlip/releases/download/v1.7.0/KeyFlip-Linux-1.7.0.tar.gz) · [Checksums](https://github.com/kasra-hmt/KeyFlip/releases/download/v1.7.0/SHA256SUMS)

<div dir="rtl">

## نصب روی اوبونتو ۲۶٫۰۴

[بستهٔ دبیان ۱٫۷٫۰ را دانلود کن](https://github.com/kasra-hmt/KeyFlip/releases/download/v1.7.0/keyflip_1.7.0-1_all.deb). اگر نسخهٔ قبلی را نصب کرده‌ای، همین مراحل آن را ارتقا می‌دهد. فایل‌های بازت را ذخیره کن. در پوشه‌ای که فایل را دانلود کرده‌ای، ترمینال باز کن و این دو فرمان را به ترتیب اجرا کن.

</div>

```bash
sudo apt install ./keyflip_1.7.0-1_all.deb
keyflip-setup
```

<div dir="rtl">

فرمان دوم را با حساب خودت و بدون <bdi>sudo</bdi> اجرا کن. این کار دسترس‌پذیری برنامه‌ها را برای حساب تو فعال می‌کند تا KeyFlip بتواند کادر فعال را از طریق AT-SPI بخواند و ویرایش کند. برنامه‌های دسترس‌پذیری دیگر هم می‌توانند از این قابلیت استفاده کنند. در GNOME روی Wayland، افزونهٔ KeyFlip هم فعال می‌شود. در پنجرهٔ KeyFlip نیز می‌توانی از دکمهٔ «راه‌اندازی میان‌برها» استفاده کنی.

**یک بار از حساب اوبونتو خارج شو و دوباره وارد شو** تا GNOME نسخهٔ تازهٔ افزونه را بارگذاری کند. قفل و بازکردن صفحه کافی نیست. در تنظیمات Keyboard چیدمان‌های English (US) و Persian را اضافه کن. برای استفاده روی GNOME لازم نیست پنجرهٔ برنامه باز بماند.

**آزمون سریع** در برنامهٔ Text Editor یک سند تازه باز کن، <bdi>sghl o,f isjd</bdi> بنویس، آن را انتخاب کن و F10 بزن. باید «سلام خوب هستی» ببینی. حالا با همان متن انگلیسی و بدون انتخاب، <bdi>Ctrl+Alt+K</bdi> را امتحان کن. این دو میان‌بر یک کار انجام می‌دهند. در ترمینال و فیلد رمز عبور ویرایش مستقیم غیرفعال است.

### اگر F10 در همهٔ برنامه‌ها خطا می‌دهد

پس از ورود مجدد، این دو فرمان را اجرا کن. عیب‌یابی محتوای پنجره‌ها یا کلیپ‌بورد را نمی‌خواند.

</div>

```bash
/usr/bin/keyflip --version
keyflip-doctor
```

<div dir="rtl">

- اگر نسخهٔ ۱٫۷٫۰ را نمی‌بینی یا هنوز پیام قدیمی «اصلاح متن در این کادر انجام نشد» می‌آید، نسخهٔ برنامه و افزونه را بررسی کن. پس از نصب بستهٔ جدید باید از حساب خارج شوی و دوباره وارد شوی.
- اگر کنار Accessibility یا AT-SPI علامت [!] دیدی، <bdi>keyflip-setup</bdi> را اجرا کن و برنامهٔ مقصد را ببند و دوباره باز کن. اگر مشکل باقی ماند از حساب خارج شو و دوباره وارد شو.
- اگر Extensions switch غیرفعال است، کلید اصلی برنامهٔ Extensions را بررسی کن. راه‌انداز این گزینهٔ سراسری را تغییر نمی‌دهد.
- اگر KeyFlip active غیرفعال است، پس از ورود مجدد دستور <code dir="ltr">gnome-extensions enable keyflip@kasra-hmt.github.io</code> را اجرا کن و دوباره وضعیت را ببین.
- اگر User extension یا PATH علامت دارد، ممکن است قبلاً نسخهٔ قابل‌حمل را نصب کرده باشی. برای بررسی از <code dir="ltr">gnome-extensions info keyflip@kasra-hmt.github.io</code> و <code dir="ltr">type -a keyflip</code> استفاده کن. نسخهٔ شخصی افزونه بر نسخهٔ سیستمی اولویت دارد. در صورت استفاده از بستهٔ دبیان، از نسخهٔ شخصی قبلی پشتیبان بگیر و آن را از پوشهٔ افزونه‌های حساب بیرون ببر.
- اگر فقط یک برنامه اجازهٔ ویرایش نمی‌دهد، ابتدا همان بخش اشتباه را انتخاب کن و کلیدها را رها کن. اگر باز هم نشد، از کادر متن داخل KeyFlip و دکمهٔ کپی استفاده کن. نتیجهٔ سالم عیب‌یابی تضمین نمی‌کند که همهٔ کادرها قابل ویرایش باشند.

## به‌روزرسانی از داخل برنامه

اگر نسخهٔ قدیمی‌تر از ۱٫۴٫۷ داری، یک بار ۱٫۷٫۰ را از لینک بالا نصب کن. برای دریافت نسخه‌های تازه، KeyFlip را باز کن. نوشتهٔ داخل کادر را جایی ذخیره و کادر را خالی کن. بالای پنجره **بررسی به‌روزرسانی** را بزن. اگر نسخهٔ پایدار جدیدی برای نوع نصب تو منتشر شده باشد، همان دکمه آن را دریافت و نصب می‌کند و برنامه دوباره باز می‌شود.

در دبیان و اوبونتو ممکن است سیستم برای نصب بسته از تو اجازهٔ مدیر بخواهد. در نسخهٔ قابل‌حمل باید اجازهٔ نوشتن در پوشهٔ برنامه را داشته باشی. برای نصب نسخهٔ تازهٔ افزونهٔ گنوم در حالت قابل‌حمل، از پوشهٔ جدید دستور <code dir="ltr">gnome-extensions install --force ./KeyFlip-GNOME.zip</code> را اجرا کن. برای بارگذاری میان‌برهای جدید در هر دو نوع نصب، از حساب گنوم خارج شو و دوباره وارد شو. بررسی نسخه فقط با زدن دکمه انجام می‌شود و متن کادر و کلیپ‌بورد به گیت‌هاب فرستاده نمی‌شوند.

## سایر محیط‌های لینوکس

برای دیدن نوع نشست از <code dir="ltr">echo $XDG_SESSION_TYPE</code> استفاده کن.

### اگر خروجی x11 است

برنامهٔ KeyFlip را از منوی برنامه‌ها باز کن. با بستن پنجره، برنامه در پس‌زمینه می‌ماند. برای شروع خودکار در ورودهای بعدی، «اجرا هنگام ورود» را تیک بزن. برای باز کردن دوبارهٔ پنجره یا خروج، KeyFlip را از منو باز کن. پنجره میان‌برهای فعال را نشان می‌دهد. اگر میان‌بری در دسترس نباشد، هر ۱۵ ثانیه ثبت همان میان‌بر را دوباره امتحان می‌کند.

### اگر خروجی wayland است

**در GNOME نسخه‌های ۴۵ تا ۵۰** افزونهٔ آزمایشی همراه بستهٔ نصب است. یک بار از حساب لینوکس خارج شو، دوباره وارد شو و افزونهٔ KeyFlip را در برنامهٔ Extensions یا با فرمان زیر فعال کن. با فعال بودن افزونه، برای میان‌برهای سراسری نیازی به باز ماندن پنجرهٔ KeyFlip نیست.

</div>

```sh
gnome-extensions enable keyflip@kasra-hmt.github.io
```

<div dir="rtl">

**در سایر محیط‌های Wayland**، در تنظیمات میان‌برهای دسکتاپ، هر دو کلید <bdi>F10</bdi> و <bdi>Ctrl+Alt+K</bdi> را به فرمان <code dir="ltr">keyflip --flip</code> وصل کن. در این حالت تغییر خودکار چیدمان سیستم پشتیبانی نمی‌شود. برای تبدیل دستی هم می‌توانی KeyFlip را باز کنی، متنت را در کادر بچسبانی و سپس نتیجه را کپی کنی.

### امتحان کردن

۱. در ویرایشگر متن ساده، با کیبورد انگلیسی <code dir="ltr">sghl o,f isjd</code> بنویس. بدون انتخاب متن <bdi>F10</bdi> بزن. همان خط باید به «سلام خوب هستی» تبدیل شود. در X11 و با افزونهٔ GNOME، اگر هر دو زبان موجود باشند، می‌توانی بعدش فارسی تایپ کنی.

۲. در جملهٔ «فایل دخفثس رو پیدا کن» کلید <bdi>F10</bdi> را بزن. نتیجه «فایل <bdi>notes</bdi> رو پیدا کن» می‌شود. یک بار دیگر کلید را بزن تا مطمئن شوی متن درست باقی می‌ماند. اگر فقط «اثممخ» را انتخاب کنی، همان بخش به <bdi>hello</bdi> تبدیل می‌شود. در متن چندخطی، هر خط جداگانه بررسی می‌شود.

در نسخهٔ ۱٫۷٫۰، دستورهایی مانند <bdi>systemctl status</bdi> و مسیر فایل‌ها در متن ترکیبی حفظ می‌شوند. اگر <bdi>Caps Lock</bdi> روشن است، <bdi>SGHL O,F ISJD</bdi> هم به «سلام خوب هستی» تبدیل می‌شود. پیش از زدن <bdi>F10</bdi> کلید <bdi>Shift</bdi> را رها کن. میان‌بر <bdi>Shift+F10</bdi> به برنامهٔ مقصد تعلق دارد.

۳. برای اصلاح بخشی از متن یا چند خط، همان بخش را انتخاب کن. <bdi>F10</bdi> و <bdi>Ctrl+Alt+K</bdi> هم‌زمان در دسترس‌اند و هر دو همان اصلاح خودکار را انجام می‌دهند. کلیدها را رها کن. اگر انتخابی نداری و کل کادر با یک چیدمان اشتباه تایپ شده، یک بار F10 می‌تواند کل صفحه را اصلاح کند. برنامه دست‌کم دو خط غیرخالی و ۸۰ حرف فارسی یا انگلیسی لازم دارد. در هر خط باید حداقل ۷۰ درصد حروف در یک جهت تغییر کنند. خط خالی آخر مانع اصلاح نیست. اگر این شرایط برقرار نباشد، فقط خط جاری بررسی می‌شود. در متن ترکیبی یا کادرهای ناسازگار، برای اصلاح چند خط، آن‌ها را انتخاب کن. تبدیل خودکار ممکن است اشتباه کند و قالب‌بندی متن را تغییر دهد.

در لینوکس اندازهٔ کادر تا یک میلیون نویسه و اندازهٔ هر ویرایش مستقیم تا ۲۵۰ هزار نویسه است. مسیر جایگزین چسباندن در GNOME فقط روی انتخاب تأییدشدهٔ حداکثر ۱۶ هزار نویسه کار می‌کند.

### سازگاری و حریم خصوصی

تبدیل و بررسی واژه‌ها روی دستگاه انجام می‌شود. برنامه از رابط دسترسی‌پذیری لینوکس <bdi>AT-SPI</bdi> برای خواندن و تغییر کادر فعال در زمان درخواست استفاده می‌کند. کلیدهای عادی ثبت نمی‌شوند. برنامه در فیلدهای شناخته‌شدهٔ رمز و ترمینال تبدیل مستقیم انجام نمی‌دهد.

در GNOME روی Wayland، اگر ویرایش مستقیم ممکن نباشد، افزونه فقط پس از تطبیق متن انتخاب‌شده و کادر فعال تلاش می‌کند از کلیپ‌بورد برای چسباندن نتیجه استفاده کند. در این حالت هم ابزارهای تاریخچهٔ کلیپ‌بورد ممکن است متن را نگه دارند.

در X11 اگر کادر اجازهٔ ویرایش مستقیم ندهد ولی متن و محدودهٔ انتخاب را گزارش کند، F10 از چسباندن متن کمک می‌گیرد. در این حالت برنامه موقتاً از کلیپ‌بورد استفاده می‌کند و متن سادهٔ قبلی را در صورت تغییر نکردن کلیپ‌بورد برمی‌گرداند. اگر کلیپ‌بورد شامل تصویر، فایل یا قالب‌بندی پشتیبانی‌نشده باشد، روش دوم متوقف می‌شود. تاریخچهٔ کلیپ‌بورد سیستم ممکن است یک نسخه از متن را نگه دارد.

بعضی مرورگرها، برنامه‌های چت و ویرایشگرهای قالب‌دار اجازهٔ تغییر متن از این راه را نمی‌دهند. در این موارد در پنجرهٔ KeyFlip بخش «کادر متن برای برنامه‌های ناسازگار» را باز کن. تغییر متن قالب‌دار می‌تواند قالب آن را عوض کند. بررسی هوشمند بر اساس واژه‌نامه است و ممکن است اسم‌ها یا کلمه‌های دوپهلو را اشتباه تشخیص دهد. برای بازگرداندن ویرایش از دستور بازگردانی در برنامهٔ مقصد استفاده کن.

</div>

## Ubuntu 26.04

Download the Debian package above and open a terminal in the download folder. Run `sudo apt install ./keyflip_1.7.0-1_all.deb`, then `keyflip-setup` **without sudo** in the desktop session. The second command enables toolkit accessibility for the current user, which also lets other accessibility clients access applications. On GNOME Wayland it enables only the KeyFlip extension and preserves other extension settings. Sign out and back in once even after an upgrade.

Run `keyflip-doctor` to check the application, session, accessibility bus and GNOME extension without reading your text. If you have a personal copy of the extension, it can override the Debian package. Test F10 on `sghl` in Text Editor. Do not use a terminal as the test field. The writing assistant is disabled in this release.

## Correcting mixed text

Press **F10** or **Ctrl+Alt+K** to correct the selection or a mistyped draft. Both shortcuts run the same automatic action without a review dialog. With no selection, one press can correct a whole page typed in the wrong layout, even from a blank final line. KeyFlip requires at least two nonempty lines and 80 English or Persian letters. On each nonempty line, at least 70% of the letters must switch scripts in the same direction. If those checks fail, KeyFlip uses the current line. An explicit selection always takes priority. For a mixed document or an editor that cannot expose its full text, select the lines to correct. Whole-page replacement uses plain text and may change formatting. Known words are usually preserved even when selected alone. For example, «فایل دخفثس» becomes «فایل notes». Detection is heuristic and may skip or change unfamiliar words. If an application prevents editing, expand the optional text box in KeyFlip and copy the result.

Shift+F10 remains available to the active application. The X11 paste fallback checks that both trigger keys and modifiers have been released before sending selection keys.

## Desktop support

| Desktop | Shortcut setup | Switch layout after correction |
| --- | --- | --- |
| X11 | Run KeyFlip, optionally enable login startup | XKB groups for US and Persian |
| GNOME Wayland 45–50 | Enable the bundled experimental extension after signing out and in | GNOME input sources through the extension |
| Other Wayland desktops | Bind F10 and Ctrl+Alt+K to `keyflip --flip` | Manual |

Use the **English (US)** and **Persian** layouts. The app reads physical key positions from the system XKB data. For **Persian (Windows)**, X11 and the extension detect `ir+winkeys`. Manual commands can use `--winkeys`. Apps need to expose focused, editable plain text via AT-SPI. The manual editor is available when an application does not support direct edits.

On X11, either shortcut can also paste over a verified selection if direct edits are unavailable. This temporarily uses the plain-text clipboard, which desktop clipboard history may retain.

On GNOME Wayland, a fallback for selected text can paste the result when the editor exposes a matching editable selection but cannot replace text directly. This temporarily uses the clipboard. Clipboard history tools may retain text. If the selection, clipboard or focus cannot be verified, use the manual editor.

## Portable build

The archive includes the Python application, word lists and a GNOME extension zip. Install Python 3.9 or later, PyGObject, GTK 3 and AT-SPI 2 introspection bindings, the AT-SPI service, python-xlib, libX11, libxkbcommon and xkeyboard-config through your distribution. The launcher uses `/usr/bin/python3`. On Debian-based systems the dependencies are available with the following command.

```sh
sudo apt install python3 python3-gi gir1.2-gtk-3.0 gir1.2-atspi-2.0 at-spi2-core python3-xlib libx11-6 libxkbcommon0 xkb-data
tar -xzf KeyFlip-Linux-1.7.0.tar.gz
cd KeyFlip-Linux-1.7.0
./keyflip
```

For GNOME Wayland with the portable build, keep the extracted folder in a permanent location and make `keyflip` available on the desktop session's PATH. From the extracted directory, run the following commands. Skip this step if you installed the Debian package.

```sh
mkdir -p "$HOME/.local/bin"
ln -s "$PWD/keyflip" "$HOME/.local/bin/keyflip"
gnome-extensions install ./KeyFlip-GNOME.zip
```

Sign out, sign in, then run `gnome-extensions enable keyflip@kasra-hmt.github.io`. Use `gnome-extensions disable keyflip@kasra-hmt.github.io` to turn off the shortcuts.

## Checking for updates

Starting with 1.4.7, click **بررسی به‌روزرسانی** with an empty editor to check, install and restart. Only this action contacts GitHub. It selects a stable release matching the installation type and checks the size and SHA-256 supplied by GitHub. This relies on the repository and GitHub account remaining trusted.

The Debian package uses the system authentication dialog through `pkexec` and APT. The portable updater checks the new launcher before and after replacing program files in the original writable folder. It attempts to restore the previous files if the installation check fails. After a portable upgrade, run `gnome-extensions install --force ./KeyFlip-GNOME.zip` from the extracted directory. A previously installed user extension takes precedence over the Debian package. Replace that user copy too if installed. Sign out and back in to load the new shortcuts after upgrading. Source checkouts should be updated with Git.

## Build and verification

From the repository root on Linux, run unit tests, then build with `dpkg-deb` and `glib-compile-schemas`. The output directory is `linux/dist`.

```sh
python3 linux/tests/test_core.py
python3 linux/tests/test_session.py
python3 linux/tests/test_updates.py
node linux/tests/gnome.cjs
python3 linux/build.py
printf 'sghl o,f isjd' | ./linux/keyflip --stdin
```

To exercise actual shortcuts and edits, install Xvfb, xauth, xdotool, x11-xkb-utils and dbus-run-session. Always run this test in an isolated virtual display and session bus. It types into fixture fields and changes the virtual keyboard layout.

```sh
xvfb-run -a -s '-screen 0 1280x820x24 -noreset -nolisten tcp' \
  dbus-run-session -- env -u WAYLAND_DISPLAY -u AT_SPI_BUS_ADDRESS \
  GDK_BACKEND=x11 XDG_SESSION_TYPE=x11 KEYFLIP_TEST_XVFB=1 \
  python3 linux/tests/desktop.py
xvfb-run -a dbus-run-session -- env -u WAYLAND_DISPLAY -u AT_SPI_BUS_ADDRESS \
  GDK_BACKEND=x11 XDG_SESSION_TYPE=x11 KEYFLIP_TEST_XVFB=1 \
  python3 linux/tests/update_packages.py
```

The desktop suite checks X11 shortcuts, typing after conversion, a 30-line mixed selection, conflicts, stale text, restricted fields and the destination reported to the GNOME helper. The GNOME mock uses Node.js. GNOME Shell integration needs a separate live Wayland test.

The original FrequencyWords lists and CC BY-SA 4.0 attribution are included in `data/ATTRIBUTION.txt`.
