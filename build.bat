@echo off
setlocal
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
cd /d "%~dp0"
"%FW%\csc.exe" /nologo /target:winexe /optimize+ /platform:x64 /out:Timeless65Studio.exe /win32icon:app.ico ^
 /r:"%FW%\WPF\PresentationFramework.dll" /r:"%FW%\WPF\PresentationCore.dll" /r:"%FW%\WPF\WindowsBase.dll" ^
 /r:System.Xaml.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll ^
 AssemblyInfo.cs App.cs Ui.cs Media.cs Store.cs Device.cs Hid.cs Via.cs Knob.cs Tray.cs Light.cs FnKeys.cs
if errorlevel 1 (echo BUILD FAILED & exit /b 1)
echo OK: Timeless65Studio.exe
