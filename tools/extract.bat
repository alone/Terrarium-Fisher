@echo off
rem Developer tool: refreshes src\data.txt and src\weapons.bin from the installed game after a Terraria update.
rem Usage: tools\extract.bat <Terraria folder without spaces> [facts^|shops^|bags^|mobs^|moods^|arrivals^|angler^|modifiers^|weapons to redo just one part]
rem It takes about two minutes. "weapons" plays every weapon in an empty world and writes down what flies where.
setlocal
cd /d "%~dp0.."
set OUT=dist\extract
if not exist %OUT% mkdir %OUT%
powershell -NoProfile -Command "$a=[Reflection.Assembly]::ReflectionOnlyLoadFrom('%~1\Terraria.exe'); foreach($r in $a.GetManifestResourceNames()|?{$_ -like '*.ReLogic.dll'}){$s=$a.GetManifestResourceStream($r);$f=[IO.File]::Create((Join-Path (Get-Location) '%OUT%\ReLogic.dll'));$s.CopyTo($f);$f.Close()}"
if errorlevel 1 exit /b 1
set XNA=%WINDIR%\Microsoft.NET\assembly\GAC_32\Microsoft.Xna.Framework\v4.0_4.0.0.0__842cf8be1de50553
set GAME=%WINDIR%\Microsoft.NET\assembly\GAC_32\Microsoft.Xna.Framework.Game\v4.0_4.0.0.0__842cf8be1de50553
if not exist "%GAME%" set GAME=%WINDIR%\Microsoft.NET\assembly\GAC_MSIL\Microsoft.Xna.Framework.Game\v4.0_4.0.0.0__842cf8be1de50553
set GFX=%WINDIR%\Microsoft.NET\assembly\GAC_32\Microsoft.Xna.Framework.Graphics\v4.0_4.0.0.0__842cf8be1de50553
"%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /platform:x86 /out:%OUT%\ExtractData.exe "/r:%~1\Terraria.exe,%OUT%\ReLogic.dll" "/r:%XNA%\Microsoft.Xna.Framework.dll" "/r:%GAME%\Microsoft.Xna.Framework.Game.dll" "/r:%GFX%\Microsoft.Xna.Framework.Graphics.dll" tools\*.cs
if errorlevel 1 exit /b 1
powershell -NoProfile -Command "$w='%~2';$p='facts','shops','bags1','bags2','bags3','bags4','mobs','moods','arrivals1','arrivals2','arrivals3','angler','modifiers','weapons0','weapons1','weapons2','weapons3'|?{!$w -or $_ -like ($w+'*')}|%%{$x=Start-Process '%OUT%\ExtractData.exe' -ArgumentList ('\"%~1\" \"%OUT%\{0}.txt\" \"%CD%\%OUT%\saves-{0}\" {0}' -f $_) -NoNewWindow -PassThru -RedirectStandardOutput ('%OUT%\{0}.log' -f $_);$null=$x.Handle;$x};$p|%%{$_.WaitForExit()}"
type %OUT%\*.log 2>nul
copy /b %OUT%\facts.txt+%OUT%\shops.txt+%OUT%\bags1.txt+%OUT%\bags2.txt+%OUT%\bags3.txt+%OUT%\bags4.txt+%OUT%\mobs.txt+%OUT%\moods.txt+%OUT%\arrivals1.txt+%OUT%\arrivals2.txt+%OUT%\arrivals3.txt+%OUT%\angler.txt+%OUT%\modifiers.txt src\data.txt >nul
if errorlevel 1 exit /b 1
powershell -NoProfile -Command "$f=[IO.File]::Create((Join-Path (Get-Location) 'src\weapons.bin'));$z=New-Object IO.Compression.GZipStream($f,[IO.Compression.CompressionLevel]::Optimal);0..3|%%{$b=[IO.File]::ReadAllBytes((Join-Path (Get-Location) ('%OUT%\weapons{0}.txt.bin' -f $_)));$z.Write($b,0,$b.Length)};$z.Close()"
