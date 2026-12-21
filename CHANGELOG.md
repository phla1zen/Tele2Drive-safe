# Changelog

## 2.1.2

- Check stable GitHub releases on startup, every six hours and on demand. Accept v.2.1.2, v2.1.2 and 2.1.2 tags.
- Download signed updates in the background, validate the installer again on exit and replace app files in place. Keep user files and remove verified obsolete helpers.
- Add a manual check and an automatic update preference in both languages.

## 2.1.1

- Start playback and seek through a mounted Windows drive with smaller verified reads. Documents over 16 MiB uploaded in 2.1.1 carry SHA-256 hashes for each 512 KiB range in the encrypted catalog.
- Use **Open** in the app to buffer the beginning and end of a video before starting your default player. This also works on existing catalogs. Earlier uploads keep their original 16 MiB verification blocks and can take longer to open.
- Unrelated reads can run concurrently. Repeated requests for the same range share one transfer. The app retries an expired Telegram file reference once.

## 2.1.0

- Open supported documents and media directly from the mounted drive. Verified blocks are cached in memory for seeking.
- Keep a 3 GB video as one Explorer file while Telegram receives a 2 GB document and a 1 GB document.
- Switch between dark and light themes in the title bar or Settings. The selection persists.
- Reconnect Large files on unlock using the API pair saved in Windows Credential Manager.
- Wait for Telegram publication during Windows copies. The drive now uses WinFsp directly. Explorer may pause before completion. On error, check Transfers and resume any queued file before copying again.

## 2.0.0

- Native C# and WPF desktop app for Windows x64, with English and Ukrainian interfaces.
- Dedicated bot authentication, encrypted local catalog, optional recovery code and remembered catalog path.
- WinFsp and rclone drive mounting, local upload queue, large-file splitting and reassembly.
- Per-user Windows installer with optional desktop shortcut and verified WinFsp download.
- Builds are unsigned. Live Telegram delivery and the fresh driver setup path still need verification.

[WinFsp - Windows File System Proxy, Copyright (C) Bill Zissimopoulos](https://github.com/winfsp/winfsp)
