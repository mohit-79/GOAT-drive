@echo off
setlocal enabledelayedexpansion
title Goat Drive - One-Click Build & Launch

echo ============================================================
echo   GOAT DRIVE - Native Windows Cloud Filter for Google Drive
echo ============================================================
echo.

set CSC="C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if not exist %CSC% (
    echo [-] Error: .NET Framework 4.x compiler not found at:
    echo     %CSC%
    pause
    exit /b 1
)

if not exist credentials.json (
    if not exist token.json (
        echo [!] WARNING: credentials.json not found!
        echo.
        echo     To connect your Google Drive:
        echo     1. Go to Google Cloud Console ^(console.cloud.google.com^)
        echo     2. Create an OAuth 2.0 Client ID ^(Desktop app^)
        echo     3. Download JSON and rename it to 'credentials.json' in this folder.
        echo     ^(See credentials.example.json for reference^)
        echo.
        pause
    )
)

echo [*] Compiling GoatDaemon.exe (Cloud Filter Background Engine)...
%CSC% /nologo /target:exe /out:GoatDaemon.exe GoatDaemon.cs GoogleDriveClient.cs
if %errorlevel% neq 0 (
    echo [-] Build failed for GoatDaemon.exe!
    pause
    exit /b 1
)
echo [+] GoatDaemon.exe built successfully.

echo [*] Compiling GoatTray.exe (System Tray & Quota Manager)...
%CSC% /nologo /target:winexe /out:GoatTray.exe GoatTray.cs GoogleDriveClient.cs
if %errorlevel% neq 0 (
    echo [-] Build failed for GoatTray.exe!
    pause
    exit /b 1
)
echo [+] GoatTray.exe built successfully.

echo [*] Creating Desktop Shortcut...
powershell -ExecutionPolicy Bypass -File create_shortcut.ps1

echo.
echo ============================================================
echo   BUILD COMPLETE! Launching Goat Drive...
echo ============================================================
start "" "GoatTray.exe"
echo [+] Goat Drive is now running in your Windows System Tray!
timeout /t 3 >nul
