@echo off
setlocal
set "SOURCE=%~dp0Exchange"
if not exist "%SOURCE%\Exchange.dll" set "SOURCE=%~dp0Exchange-Preview"
if not exist "%SOURCE%\Exchange.dll" goto missing
if not exist "%SOURCE%\Exchange.mjs" goto missing
if not exist "%SOURCE%\Exchange.css" goto missing
if not exist "%SOURCE%\mod.json" goto missing
if not exist "%SOURCE%\exchange-icons\Economy.svg" goto missing
powershell.exe -NoProfile -NonInteractive -Command "if (Get-Process -Name Cities2 -ErrorAction SilentlyContinue) { exit 10 }"
if errorlevel 11 goto failed
if errorlevel 10 goto running
if errorlevel 1 goto failed
set "TARGET=%USERPROFILE%\AppData\LocalLow\Colossal Order\Cities Skylines II\Mods\Exchange"
if not exist "%TARGET%\" mkdir "%TARGET%"
if not exist "%TARGET%\" goto failed
robocopy "%SOURCE%" "%TARGET%" /E /IS /IT /R:0 /W:0 /NFL /NDL /NJH /NJS /NP
if errorlevel 8 goto failed
echo Exchange installed. You can now start Cities: Skylines II.
if /I not "%~1"=="/quiet" pause
exit /b 0

:missing
echo Installation files are missing. Extract the entire ZIP before running this file.
goto stop
:running
echo Close Cities: Skylines II, then run this installer again.
goto stop
:failed
echo Installation failed. Check that your Windows account can write to the game Mods folder.
:stop
if /I not "%~1"=="/quiet" pause
exit /b 1
