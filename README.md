# KeyFlip

Fix text typed with the wrong Persian or English keyboard layout on Windows and Linux. Press **F10** to convert the selection or current line. Use **Ctrl+F10** to review individual words in a mixed draft.

[Windows .exe](https://github.com/kasra-hmt/KeyFlip/releases/download/v1.4.1/KeyFlip.exe) · [Ubuntu / Debian .deb](https://github.com/kasra-hmt/KeyFlip/releases/download/linux-v1.4.1/keyflip_1.4.1-1_all.deb) · [Linux .tar.gz](https://github.com/kasra-hmt/KeyFlip/releases/download/linux-v1.4.1/KeyFlip-Linux-1.4.1.tar.gz) · [Linux setup](linux/README.md)

<div dir="rtl">

## اصلاح متن فارسی و انگلیسی در ویندوز و لینوکس

اگر به‌جای «سلام خوب هستی» نوشته‌ای <code dir="ltr">sghl o,f isjd</code>، نشانگر را روی همان خط بگذار و <bdi>F10</bdi> بزن. KeyFlip متن را اصلاح می‌کند و کیبورد را روی فارسی می‌گذارد. برای تبدیل «اثممخ» به <bdi>hello</bdi> و ادامهٔ تایپ به انگلیسی هم همین کلید را بزن.

### نصب در لینوکس

در اوبونتو یا دبیان [بستهٔ نصب](https://github.com/kasra-hmt/KeyFlip/releases/download/linux-v1.4.1/keyflip_1.4.1-1_all.deb) را بگیر. در پوشهٔ دانلود فرمان <code dir="ltr">sudo apt install ./keyflip_1.4.1-1_all.deb</code> را اجرا کن. در X11 برنامه را از منو باز کن. در GNOME روی Wayland، پس از خروج و ورود دوباره، افزونهٔ KeyFlip را فعال کن. [راهنمای فارسی لینوکس و محدودیت‌ها](linux/README.md)

### نصب در ویندوز

در بخش <bdi>Releases</bdi> فایل <bdi>KeyFlip.exe</bdi> را بگیر و اجرا کن. آیکن برنامه کنار ساعت ویندوز ظاهر می‌شود. از منوی راست‌کلیک می‌توانی اجرای خودکار با ورود به ویندوز و نوع چیدمان فارسی را تنظیم کنی.

### میان‌برها

- **F10** متن انتخاب‌شده یا خط جاری را تبدیل می‌کند و زبان کیبورد را با نتیجه هماهنگ می‌کند.
- **Ctrl+F10** یا **Ctrl+Alt+Space** واژه‌های مشکوک را در بخش انتخاب‌شده یا کل کادر نوشتن نشان می‌دهد. پیشنهادها را مرور کن و «اعمال تغییرها» را بزن.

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
.\tests\Check.exe --compat
.\tests\Check.exe --keyboard
.\tests\Check.exe --smart
.\tests\Check.exe --smart-native
```

The output is `KeyFlip.exe`. To try the shortcuts, run it once, open [the sample](KeyFlip-Sample.txt) in a text editor, then press **Ctrl+F10** to review suggested changes before applying them.

## Dictionary credits

The offline English and Persian word lists come from [FrequencyWords](https://github.com/hermitdave/FrequencyWords) by Hermit Dave, based on the 2018 OpenSubtitles corpus from OPUS. The lists are distributed under [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/). See [data attribution and sources](data/ATTRIBUTION.txt).
