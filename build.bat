@echo off
rem Builds the app and a zip to share, using only what comes with Windows.
rem Everything goes in dist\package. A copy you play with, and its saved totals, is never touched.
setlocal
cd /d "%~dp0"
set "OUT=dist\package\Terrarium Fisher"
if not exist "%OUT%" mkdir "%OUT%"
"%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /platform:x86 /lib:"%WINDIR%\Microsoft.NET\Framework\v4.0.30319\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll /resource:src\Window.xaml,Window.xaml /resource:src\data.txt,data.txt /resource:src\places.txt,places.txt /resource:src\bosses.txt,bosses.txt /resource:src\hardmode.txt,hardmode.txt /resource:src\biomes.txt,biomes.txt /resource:src\npcs.txt,npcs.txt /resource:src\events.txt,events.txt /resource:src\builds.txt,builds.txt /resource:src\mobs.txt,mobs.txt /resource:src\weapons.bin,weapons.bin /optimize /target:winexe /win32icon:src\icon.ico "/out:%OUT%\Terrarium Fisher.exe" src\*.cs
if errorlevel 1 (
    echo.
    echo Build failed. If Terrarium Fisher is open from dist\package, close it first.
    if not defined CI pause
    exit /b 1
)
copy /y "src\Read me.txt" "%OUT%\" >nul
if exist "%OUT%\AutoFisher.save" (
    echo dist\package has a personal AutoFisher.save in it, so it can't be zipped to share. Move that file away and build again.
    if not defined CI pause
    exit /b 1
)
powershell -NoProfile -Command "Compress-Archive -Path '%OUT%' -DestinationPath 'dist\Terrarium-Fisher.zip' -Force"
if errorlevel 1 exit /b 1
echo Built "%OUT%\Terrarium Fisher.exe" and dist\Terrarium-Fisher.zip
