@echo off
setlocal
cd /d "%~dp0.."
set "FX=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
"%FX%\csc.exe" /nologo /define:KEYFLIP_TESTS /target:exe /main:KeyFlip.Check /codepage:65001 /out:tests\Check.exe /resource:data\writing.tsv,KeyFlip.writing /resource:data\fa.txt,KeyFlip.fa /resource:data\en.txt,KeyFlip.en /resource:data\ATTRIBUTION.txt,KeyFlip.Credits /reference:System.dll,System.Core.dll,System.Runtime.Serialization.dll,System.Xml.dll,System.Drawing.dll,System.Windows.Forms.dll /reference:"%FX%\WPF\UIAutomationClient.dll" /reference:"%FX%\WPF\UIAutomationTypes.dll" /reference:"%FX%\WPF\WindowsBase.dll" App.cs Writing.cs Composer.cs WindowsUpdate.cs Layout.cs Windows.cs KeyboardLanguage.cs Clipboard.cs Selection.cs ChatLine.cs SmartWords.cs SmartDraft.cs SmartReview.cs SmartRanges.cs tests\WritingChecks.cs tests\Check.cs tests\UpdateChecks.cs tests\ChromiumBridge.cs tests\LiveComposer.cs tests\SmartChecks.cs tests\KeyboardChecks.cs
exit /b %errorlevel%
