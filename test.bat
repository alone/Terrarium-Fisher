@echo off
rem test.bat       runs the fishing simulation
rem test.bat live  also checks the window against a running Terraria (never clicks) and saves pictures
setlocal
cd /d "%~dp0"
if not exist dist\test mkdir dist\test
"%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /platform:x86 /lib:"%WINDIR%\Microsoft.NET\Framework\v4.0.30319\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll /resource:src\Window.xaml,Window.xaml /main:Tests /out:dist\test\Tests.exe src\AutoFisher.cs src\Window.cs tests\Tests.cs
if errorlevel 1 exit /b 1
if "%1"=="live" (dist\test\Tests.exe dist\test) else (dist\test\Tests.exe)
if errorlevel 1 (echo Some tests failed.& exit /b 1)
echo All tests passed.
