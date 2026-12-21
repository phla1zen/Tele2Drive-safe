# tele2drive-safe 2.0.0 · Windows x64

Copy a file in Explorer and receive it in your own Telegram bot chat. The desktop app uses a dedicated bot token, so you never enter a personal Telegram login code in the app.

## Download

Choose **tele2drive-safe-Setup-2.0.0-x64.exe** under Assets. The source archives are for developers. Windows 10 build 19041 or later on x64 is required. The installer offers WinFsp 2.2 if the Explorer driver is missing.

This build is unsigned. Compare the output below with **SHA256SUMS.txt** from the same release before running the installer.

```powershell
Get-FileHash .\tele2drive-safe-Setup-2.0.0-x64.exe -Algorithm SHA256
```

## Highlights

- Native C# and WPF interface in English and Ukrainian, no Python installation.
- Copy files through Explorer, watch the transfer queue and keep uploads running in the tray.
- Connect Large files with your own App ID and App Hash for files over 16 MiB. Documents split at 2 GB and reassemble on download.
- Password-protected catalog, recovery code and remembered catalog path.

## Before upgrading

Wait for pending uploads, back up your .tgd file and exit the old app from its tray menu. Open the catalog with the same bot. Generate a recovery code in Settings and keep it separately from the .tgd and .recovery files.

**Privacy and limits.** New files and names are visible in the Telegram chat. The local catalog and pending blocks are encrypted. Other apps can access a mounted drive. The displayed 1 PB is virtual. Keep independent backups.

**Validation.** Local installation and removal, a WinFsp test drive and transfers with a simulated Telegram service were tested. Live Telegram delivery, Windows machines without WinFsp and GitHub-hosted builds still need verification.
