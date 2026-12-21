# tele2drive-safe 2.1.2 · Windows x64

Copy a file in Explorer and receive it in your own Telegram bot chat. The desktop app uses a dedicated bot token, so you never enter a personal Telegram login code in the app.

## Download

Choose **tele2drive-safe-Setup-2.1.2-x64.exe** under Assets. The source archives are for developers. Windows 10 build 19041 or later on x64 is required. The installer offers WinFsp 2.2 if the Explorer driver is missing.

The Windows installer has no Authenticode certificate. The update manifest is signed separately. Compare the output below with **SHA256SUMS.txt** from the same release before running the installer.

```powershell
Get-FileHash .\tele2drive-safe-Setup-2.1.2-x64.exe -Algorithm SHA256
```

## Highlights

The Windows installer enables automatic updates by default. The app checks [phla1zen/Tele2Drive-safe releases](https://github.com/phla1zen/Tele2Drive-safe/releases) at startup and every six hours while running. It downloads a newer stable Windows x64 installer in the background and checks its size, SHA-256 and the publisher signature in SHA256SUMS.txt. It installs on **Exit**. Closing an unlocked window sends the app to the tray. Open the app again after installation.

Use **Updates** in the title bar for a manual check or **Settings → Automatic updates** to disable automatic checks and installation. Use the installer once to upgrade from 2.1.1 or earlier. Updates replace program files and preserve catalogs, preferences and pending uploads.

## Before upgrading

Wait for pending uploads, back up your .tgd file and exit the old app from its tray menu. Open the catalog with the same bot. Generate a recovery code in Settings and keep it separately from the .tgd and .recovery files.

**Privacy and limits.** New files and names are visible in the Telegram chat. The local catalog and pending blocks are encrypted. Other apps can access a mounted drive. The displayed 1 PB is virtual. Keep independent backups.

**Validation.** Tested release detection against GitHub, signature checks with a simulated newer release and an isolated Windows upgrade. Automatic delivery from a future public release still needs verification.

[WinFsp - Windows File System Proxy, Copyright (C) Bill Zissimopoulos](https://github.com/winfsp/winfsp)
