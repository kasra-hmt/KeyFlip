@echo off
setlocal
cd /d "%~dp0"
set "FX=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
"%FX%\csc.exe" /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /win32manifest:KeyFlip.manifest /win32icon:KeyFlip.ico /out:KeyFlip.exe /resource:data\writing.tsv,KeyFlip.writing /resource:data\fa.txt,KeyFlip.fa /resource:data\en.txt,KeyFlip.en /resource:data\ATTRIBUTION.txt,KeyFlip.Credits /reference:System.dll,System.Core.dll,System.Runtime.Serialization.dll,System.Xml.dll,System.Drawing.dll,System.Windows.Forms.dll /reference:"%FX%\WPF\UIAutomationClient.dll" /reference:"%FX%\WPF\UIAutomationTypes.dll" /reference:"%FX%\WPF\WindowsBase.dll" App.cs Writing.cs Composer.cs WindowsUpdate.cs Layout.cs Windows.cs KeyboardLanguage.cs Clipboard.cs Selection.cs ChatLine.cs SmartWords.cs SmartDraft.cs SmartReview.cs SmartRanges.cs
exit /b %errorlevel%
