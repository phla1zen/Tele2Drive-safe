![tele2drive-safe — A Windows drive for your Telegram bot](docs/images/cover.png)

# tele2drive-safe

**Copy a file in Windows Explorer. Find it in a private chat with your own Telegram bot.** The desktop app signs in as the bot. It never asks for your personal Telegram phone number, login code, QR sign-in or two-step password.

[Download for Windows x64](../../releases/latest) · [Українською](README.uk.md) · [Security model](SECURITY.md) · [Build from source](BUILD.md)

![File browser showing a sample catalog and transfer status](docs/images/files.png)

## How it works

Select **Mount drive** and open **This PC**. Drag a video onto the new drive. With **Large files** connected and the queue free, the first 16 MiB can start uploading while Explorer copies the rest. A 3 GB video arrives as two documents, `.part 001` and `.part 002`. Explorer still shows one video. Download it through the app to reassemble and verify it.

- Close the window to keep transfers running in the Windows tray.
- Search the current folder, watch the queue and resume interrupted uploads.
- Switch between English and Ukrainian. The app remembers the last catalog path.
- Use **Join parts** to combine documents saved from the bot chat manually.

**Before you delete an original**, wait for the queue to finish and verify the downloaded copy. Keep an independent backup. The 1 PB displayed in Explorer is a virtual size. Telegram does not promise that capacity.

## Install and connect

1. Open [Releases](../../releases) and download `tele2drive-safe-Setup-2.0.0-x64.exe` from the release assets. Use Windows 10 build 19041 or newer on x64. The installer includes .NET and rclone. No Python or command window is required.
2. If [WinFsp](https://github.com/winfsp/winfsp/releases/tag/v2.2) is missing, the installer offers to download its official driver for drive mounting. Windows may ask for administrator approval for the driver. The app itself installs for the current user.
3. In Telegram, send `/newbot` to [@BotFather](https://t.me/BotFather). Use a dedicated bot. Paste its token into the app and choose **New catalog**. Send only the one-time `disk-…` pairing code to your bot in a private chat.
4. Save the `.tgd` catalog outside the installation folder. Choose a long, unique password. In **Settings → Password recovery**, create a code and keep it separately. Back up the catalog and its `.recovery` file.
5. Select **Mount drive** or **Upload files**. For files over 16 MiB, open **Large files** and enter your own [Telegram App ID and App Hash](https://core.telegram.org/api/obtaining_api_id). Obtaining these credentials may require signing in on Telegram’s website. The desktop app still connects as the bot.

Already have a catalog? Choose it once and use the original bot. On the same Windows account, with the token saved, the next launch asks only for the catalog password.

| Unlock your catalog | Manage access and recovery |
| --- | --- |
| ![Password-only unlock with a demo catalog](docs/images/unlock.png) | ![Settings page with password recovery](docs/images/settings.png) |

## What “safe” means here

| Area | What to expect |
| --- | --- |
| Telegram access | The app uses [bot credentials](https://core.telegram.org/bots/features#botfather). It does not create a personal Telegram user session. You still need an existing Telegram account to create and use the bot. |
| On your PC | AES-256-GCM protects the catalog and queued data blocks. Windows Credential Manager stores the bot token and API pair after successful connections. The catalog password is never saved for the next login. |
| In the chat | **New documents and filenames are visible in Telegram.** The app adds no end-to-end encryption to those uploads. Anyone with your token can control the bot. |
| While mounted | Other apps running on your PC can read the drive and add files that will be sent to Telegram. Hiding the window leaves access active. Use **Lock catalog** to disconnect. |

The local queue needs sufficient space beside the catalog. Files sent manually to the bot are not imported. Overwriting and deleting nonempty files through the drive are disabled. [Read the full guide](docs/Guide-EN.txt) before using it with important data.

## Project background

Inspired by [Tele2Drive](https://github.com/dimzfrantic/Tele2Drive), which mounts storage using a Telegram user account. This independent C# and WPF implementation keeps the Explorer workflow and uses a dedicated bot instead. It is unaffiliated with Telegram and the Tele2Drive maintainers.

The installer is unsigned. Windows may display a publisher warning. Check the release checksum and source before installing. Local tests covered a real WinFsp mount with a simulated Telegram service. Live Telegram delivery and fresh driver installation still need independent verification.

[MIT license](LICENSE) for the project code · [Third-party licenses](licenses/ThirdParty.txt) · [Release notes](CHANGELOG.md)
