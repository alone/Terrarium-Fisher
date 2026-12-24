@echo off
rem Builds "Terrarium Fisher.exe" and a zip to share, using only what comes with Windows.
setlocal
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /platform:x86 /lib:"%WINDIR%\Microsoft.NET\Framework\v4.0.30319\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll /resource:src\Window.xaml,Window.xaml /optimize /target:winexe /win32icon:src\icon.ico "/out:Terrarium Fisher.exe" src\AutoFisher.cs src\Window.cs
if errorlevel 1 (
    echo.
    echo Build failed. If Terrarium Fisher is open, close it first.
    if not defined CI pause
    exit /b 1
)
if exist "dist\Terrarium Fisher" rmdir /s /q "dist\Terrarium Fisher"
mkdir "dist\Terrarium Fisher"
copy /y "Terrarium Fisher.exe" "dist\Terrarium Fisher\" >nul
copy /y "src\Read me.txt" "dist\Terrarium Fisher\" >nul
powershell -NoProfile -Command "Compress-Archive -Path 'dist\Terrarium Fisher' -DestinationPath 'dist\Terrarium-Fisher.zip' -Force"
if errorlevel 1 exit /b 1
echo Built "Terrarium Fisher.exe" and dist\Terrarium-Fisher.zip
