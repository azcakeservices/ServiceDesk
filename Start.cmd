@echo off
cd /d "%~dp0"
if not exist ServiceDesk.exe (
 echo Extract all files before starting.
 pause
 exit /b 1
)
echo Service Desk demo - http://localhost:5080
start "" /b powershell.exe -NoProfile -Command "for ($i=0; $i -lt 40; $i++) { try { $r=Invoke-WebRequest -UseBasicParsing -Uri http://localhost:5080/api/profiles -TimeoutSec 1; if ($r.StatusCode -eq 200) { Start-Process 'http://localhost:5080'; break } } catch {}; Start-Sleep -Milliseconds 500 }"
ServiceDesk.exe --urls http://localhost:5080
if errorlevel 1 pause
