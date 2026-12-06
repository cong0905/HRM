@echo off
setlocal
set "hrmPwsh=%ProgramFiles%\PowerShell\7\pwsh.exe"
if exist "%hrmPwsh%" goto :run
where pwsh.exe >nul 2>&1
if not errorlevel 1 (
  set "hrmPwsh=pwsh.exe"
  goto :run
)
where powershell.exe >nul 2>&1
if errorlevel 1 (
  echo Neither PowerShell 7 nor Windows PowerShell was found.
  exit /b 1
)
set "hrmPwsh=powershell.exe"
:run
"%hrmPwsh%" -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\Start-HrmShared.ps1" %*
exit /b %errorlevel%
