@echo off
rem Makes the release files in dist\:  dist.bat 1.0.0
rem Set the same version in AssemblyInfo.cs first.
setlocal
cd /d "%~dp0"
if "%~1"=="" (echo Usage: dist.bat VERSION   e.g. dist.bat 1.0.0 & exit /b 1)
set VER=%~1
set NAME=Timeless65Studio-v%VER%

findstr /c:"AssemblyInformationalVersion(\"%VER%\")" AssemblyInfo.cs >nul || (echo AssemblyInfo.cs is not at version %VER%. Update it first. & exit /b 1)

call "%~dp0build.bat" || exit /b 1

if exist "dist\%NAME%" rmdir /s /q "dist\%NAME%"
if exist "dist\%NAME%.zip" del /q "dist\%NAME%.zip"
mkdir "dist\%NAME%"
copy /y Timeless65Studio.exe "dist\%NAME%\" >nul
copy /y LICENSE "dist\%NAME%\LICENSE.txt" >nul
copy /y Timeless65Studio.exe "dist\Timeless65Studio.exe" >nul

powershell -NoProfile -Command ^
  "Compress-Archive -Path 'dist\%NAME%\*' -DestinationPath 'dist\%NAME%.zip' -Force;" ^
  "$files = 'dist\Timeless65Studio.exe','dist\%NAME%.zip';" ^
  "$lines = foreach ($f in $files) { (-join ([Security.Cryptography.SHA256]::Create().ComputeHash([IO.File]::ReadAllBytes($f)) | ForEach-Object { $_.ToString('x2') })) + '  ' + (Split-Path $f -Leaf) };" ^
  "[IO.File]::WriteAllLines('dist\SHA256SUMS.txt', $lines)"
if errorlevel 1 (echo PACKAGING FAILED & exit /b 1)
rmdir /s /q "dist\%NAME%"

echo.
echo Upload these to the GitHub release v%VER%:
echo   dist\Timeless65Studio.exe
echo   dist\%NAME%.zip
echo   dist\SHA256SUMS.txt
