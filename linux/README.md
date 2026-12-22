# KeyFlip for Linux

[Ubuntu / Debian](https://github.com/kasra-hmt/KeyFlip/releases/download/v1.6.0/keyflip_1.6.0-1_all.deb) · [Portable archive](https://github.com/kasra-hmt/KeyFlip/releases/download/v1.6.0/KeyFlip-Linux-1.6.0.tar.gz) · [Checksums](https://github.com/kasra-hmt/KeyFlip/releases/download/v1.6.0/SHA256SUMS)

<div dir="rtl">

## دستیار نگارش با F11

در کادر نوشتن، بخشی از متن را انتخاب کن و **F11** را بزن. اگر چیزی انتخاب نکنی، دستیار کل متن کادر را می‌خواند. بین «ویرایش»، «رسمی»، «صمیمی»، «کوتاه» و «پیگیری» انتخاب کن. برای نمونه، حالت رسمی «لطفا گزارش رو بفرست.» را به «لطفاً گزارش را ارسال کنید.» تغییر می‌دهد. می‌توانی سلام و پایان ایمیل را اضافه کنی و موضوع را جداگانه کپی کنی.

هم متن اولیه و هم پیشنهاد قابل ویرایش‌اند. پس از ویرایش دستی نتیجه، «بازسازی پیشنهاد» آن را از روی متن بالا دوباره می‌سازد. «جایگزینی متن» فقط متن پیشنهادی را در مقصد اعمال می‌کند. با «انصراف» یا <bdi>Esc</bdi> تغییری در متن اصلی ایجاد نمی‌شود. این ویژگی از قواعد محلی استفاده می‌کند، ایمیل نمی‌فرستد و ممکن است برای متنی که با قواعد تطبیق ندارد تغییری پیشنهاد نکند.

برای متن بلندتر از ۱۲ هزار واحد UTF-16 بخش کوچک‌تری انتخاب کن. اگر مقصد اجازهٔ ویرایش نداد، از «کپی متن» استفاده کن. اگر F11 در دسترس نبود، «دستیار نگارش» را در پنجرهٔ KeyFlip باز کن. در محیط‌های Wayland غیر از GNOME می‌توانی کلید F11 را به فرمان <code dir="ltr">keyflip --compose</code> وصل کنی. هنگام فعال بودن میان‌بر سراسری، F11 ممکن است دیگر حالت تمام‌صفحه را در برنامه‌ها تغییر ندهد.

## به‌روزرسانی از داخل برنامه

اگر نسخهٔ قدیمی‌تر از ۱٫۴٫۷ داری، یک بار ۱٫۶٫۰ را از لینک بالا نصب کن. برای دریافت نسخه‌های تازه، KeyFlip را باز کن. نوشتهٔ داخل کادر را جایی ذخیره و کادر را خالی کن. بالای پنجره **بررسی به‌روزرسانی** را بزن. اگر نسخهٔ پایدار جدیدی برای نوع نصب تو منتشر شده باشد، همان دکمه آن را دریافت و نصب می‌کند و برنامه دوباره باز می‌شود.

در دبیان و اوبونتو ممکن است سیستم برای نصب بسته از تو اجازهٔ مدیر بخواهد. در نسخهٔ قابل‌حمل باید اجازهٔ نوشتن در پوشهٔ برنامه را داشته باشی. برای نصب نسخهٔ تازهٔ افزونهٔ گنوم در حالت قابل‌حمل، از پوشهٔ جدید دستور <code dir="ltr">gnome-extensions install --force ./KeyFlip-GNOME.zip</code> را اجرا کن. برای بارگذاری میان‌برهای جدید در هر دو نوع نصب، از حساب گنوم خارج شو و دوباره وارد شو. بررسی نسخه فقط با زدن دکمه انجام می‌شود و متن کادر و کلیپ‌بورد به گیت‌هاب فرستاده نمی‌شوند.

## نصب روی اوبونتو و دبیان

فایل <bdi>.deb</bdi> را دانلود کن. در همان پوشه ترمینال را باز کن و این فرمان را اجرا کن.

</div>

```sh
sudo apt install ./keyflip_1.6.0-1_all.deb
```

<div dir="rtl">

هر دو چیدمان <bdi>English (US)</bdi> و <bdi>Persian</bdi> را در تنظیمات کیبورد فعال کن. برای فهمیدن نوع نشست، <code dir="ltr">echo $XDG_SESSION_TYPE</code> را اجرا کن.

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

در نسخهٔ ۱٫۶٫۰، دستورهایی مانند <bdi>systemctl status</bdi> و مسیر فایل‌ها در متن ترکیبی حفظ می‌شوند. اگر <bdi>Caps Lock</bdi> روشن است، <bdi>SGHL O,F ISJD</bdi> هم به «سلام خوب هستی» تبدیل می‌شود. پیش از زدن <bdi>F10</bdi> کلید <bdi>Shift</bdi> را رها کن. میان‌بر <bdi>Shift+F10</bdi> به برنامهٔ مقصد تعلق دارد.

۳. برای اصلاح بخشی از متن یا چند خط، همان بخش را انتخاب کن. <bdi>F10</bdi> و <bdi>Ctrl+Alt+K</bdi> هم‌زمان در دسترس‌اند و هر دو همان اصلاح خودکار را انجام می‌دهند. کلیدها را رها کن. اگر انتخابی نباشد، فقط خط جاری بررسی می‌شود.

### سازگاری و حریم خصوصی

تبدیل و بررسی واژه‌ها روی دستگاه انجام می‌شود. برنامه از رابط دسترسی‌پذیری لینوکس <bdi>AT-SPI</bdi> برای خواندن و تغییر کادر فعال در زمان درخواست استفاده می‌کند. کلیدهای عادی ثبت نمی‌شوند. برنامه در فیلدهای شناخته‌شدهٔ رمز و ترمینال تبدیل مستقیم انجام نمی‌دهد.

در X11 اگر کادر اجازهٔ ویرایش مستقیم ندهد ولی متن و محدودهٔ انتخاب را گزارش کند، F10 از چسباندن متن کمک می‌گیرد. در این حالت برنامه موقتاً از کلیپ‌بورد استفاده می‌کند و متن سادهٔ قبلی را در صورت تغییر نکردن کلیپ‌بورد برمی‌گرداند. اگر کلیپ‌بورد شامل تصویر، فایل یا قالب‌بندی پشتیبانی‌نشده باشد، روش دوم متوقف می‌شود. تاریخچهٔ کلیپ‌بورد سیستم ممکن است یک نسخه از متن را نگه دارد.

بعضی مرورگرها، برنامه‌های چت و ویرایشگرهای قالب‌دار اجازهٔ تغییر متن از این راه را نمی‌دهند. در این موارد در پنجرهٔ KeyFlip بخش «کادر متن برای برنامه‌های ناسازگار» را باز کن. تغییر متن قالب‌دار می‌تواند قالب آن را عوض کند. بررسی هوشمند بر اساس واژه‌نامه است و ممکن است اسم‌ها یا کلمه‌های دوپهلو را اشتباه تشخیص دهد. برای بازگرداندن ویرایش از دستور بازگردانی در برنامهٔ مقصد استفاده کن.

</div>

## Writing suggestions

Press **F11** to preview changes to a selection or, without a selection, the entire focused draft. Edit the source or suggestion, choose polish, formal, friendly, concise or follow-up, and optionally add an email greeting and closing. Copy the subject separately. Regenerating from the source replaces any manual changes to the suggestion. Only the replace action edits the original field. Escape cancels. If the destination changes or cannot be edited, copy the result manually.

The assistant uses local Persian and English phrase rules. It never sends messages. Check the result before applying, especially for names, formatting and technical text. The input limit is 12,000 UTF-16 units. If F11 is unavailable, use the writing button in KeyFlip. While a global F11 binding is active, other apps may no longer receive F11 for full screen.

## Correcting mixed text

Press **F10** or **Ctrl+Alt+K** to correct only the selection or, if there is no selection, the current line. Both shortcuts run the same automatic action without a review dialog. Select multiple lines to check each independently. Known words are usually preserved even when selected alone. For example, «فایل دخفثس» becomes «فایل notes». Detection is heuristic and may skip or change unfamiliar words. If an application prevents editing, expand the optional text box in KeyFlip and copy the result.

Shift+F10 remains available to the active application. The X11 paste fallback checks that both trigger keys and modifiers have been released before sending selection keys.

## Desktop support

| Desktop | Shortcut setup | Switch layout after correction |
| --- | --- | --- |
| X11 | Run KeyFlip, optionally enable login startup | XKB groups for US and Persian |
| GNOME Wayland 45–50 | Enable the bundled experimental extension after signing out and in | GNOME input sources through the extension |
| Other Wayland desktops | Bind F10 and Ctrl+Alt+K to `keyflip --flip` and F11 to `keyflip --compose` | Manual |

Use the **English (US)** and **Persian** layouts. The app reads physical key positions from the system XKB data. For **Persian (Windows)**, X11 and the extension detect `ir+winkeys`. Manual commands can use `--winkeys`. Apps need to expose focused, editable plain text via AT-SPI. The manual editor is available when an application does not support direct edits.

On X11, either shortcut can also paste over a verified selection if direct edits are unavailable. This temporarily uses the plain-text clipboard, which desktop clipboard history may retain.

## Portable build

The archive includes the Python application, word lists and a GNOME extension zip. Install Python 3.9 or later, PyGObject, GTK 3 and AT-SPI 2 introspection bindings, the AT-SPI service, python-xlib, libX11, libxkbcommon and xkeyboard-config through your distribution. The launcher uses `/usr/bin/python3`. On Debian-based systems the dependencies are available with the following command.

```sh
sudo apt install python3 python3-gi gir1.2-gtk-3.0 gir1.2-atspi-2.0 at-spi2-core python3-xlib libx11-6 libxkbcommon0 xkb-data
tar -xzf KeyFlip-Linux-1.6.0.tar.gz
cd KeyFlip-Linux-1.6.0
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

The desktop suite checks X11 shortcuts, typing after conversion, a 30-line mixed selection, conflicts, F11 preview, cancellation and replacement, stale text, restricted fields and the destination reported to the GNOME helper. The GNOME mock uses Node.js. GNOME Shell integration needs a separate live Wayland test.

The original FrequencyWords lists and CC BY-SA 4.0 attribution are included in `data/ATTRIBUTION.txt`.
