@echo off
rem test.bat            runs the fishing simulation and checks the wiki and boss guide
rem test.bat live       also checks the Fishing tab against a running Terraria (never clicks) and saves pictures
rem After either of those, side by side if you like:
rem test.bat tour       checks the other tabs and saves pictures
rem test.bat pages 0 4  draws the first of four parts of all item pages. Run 0 to 3 side by side.
setlocal
cd /d "%~dp0"
if "%1"=="tour" (dist\test\Tests.exe tour dist\test & exit /b)
if "%1"=="pages" (dist\test\Tests.exe pages %2 %3 & exit /b)
if not exist dist\test mkdir dist\test
"%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /platform:x86 /lib:"%WINDIR%\Microsoft.NET\Framework\v4.0.30319\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll /resource:src\Window.xaml,Window.xaml /resource:src\data.txt,data.txt /resource:src\places.txt,places.txt /resource:src\bosses.txt,bosses.txt /main:Tests /out:dist\test\Tests.exe src\*.cs tests\*.cs
if errorlevel 1 exit /b 1
if "%1"=="live" (dist\test\Tests.exe dist\test) else (dist\test\Tests.exe)
if errorlevel 1 (echo Some tests failed.& exit /b 1)
echo All tests passed.
