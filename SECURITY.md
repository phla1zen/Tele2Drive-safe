# Security and privacy

## What the app authenticates

[Telegram.cs](native/Telegram.cs) signs in as a dedicated bot. The app uses the Bot API over HTTPS. Optional large-file support uses WTelegramClient with bot authentication and an in-memory MTProto session. No personal Telegram login session is requested. You need a Telegram account to create and use a bot. Getting developer credentials may require a separate visit to [my.telegram.org](https://my.telegram.org).

[Protect your token](https://core.telegram.org/bots/features#botfather). Anyone with it can control the bot. Use a dedicated bot with no other integrations. Pair in a private chat with a unique, one-time code. If exposed, revoke the token in @BotFather, then use Switch bot to save the replacement for the same bot.

## What is stored

| Location | Data and protection |
| --- | --- |
| Telegram | New file contents, document names and captions are visible in the bot chat. There is no extra client-side encryption for new uploads. Older encrypted files remain readable through their catalog. |
| `.tgd` | AES-256-GCM encrypted catalog containing identifiers, names, file metadata, integrity hashes and keys. A 16-byte random salt and PBKDF2-HMAC-SHA256 with 600,000 iterations derive a key from the password. |
| `.tgd.uploads` | Temporary AES-GCM encrypted blocks. Disk space and file sizes can reveal activity. Keep the queue beside the catalog until uploads complete. |
| `.tgd.recovery` | Optional catalog key encrypted under a random recovery code. Anyone who has the code and matching files can recover access. Store the code separately. Changing the password invalidates the wrapper for the current catalog. Old backups retain their earlier credentials. |
| Windows Credential Manager | The last bot token and developer API pair, stored separately per Windows user. Software running as that user may access them. Remove them with Forget token and Forget keys. |
| `%LOCALAPPDATA%\SviiDysk` | Language, last catalog path in plain text, and the extracted rclone helper. Forget path clears the remembered path. Uninstalling the app does not erase credentials, preferences, personal catalogs or chat messages. |

Implementation details are in [Catalog.cs](native/Catalog.cs), [Transfers.cs](native/Transfers.cs) and [Mount.cs](native/Mount.cs). Passwords are not saved for future unlocks. The four-character minimum exists for convenience. A short PIN is weak protection against someone who obtains a copy of the catalog. Choose a long unique passphrase. Keep your clipboard history private.

## Drive access

Mounting enables automatic uploads. Other local processes with access to the drive can read and write files. Lock the catalog before leaving a shared machine. The tray keeps the drive mounted. A loopback WebDAV bridge connects rclone using a randomized path. A separate loopback control endpoint uses a per-mount secret. These are not isolation from malicious software on the same PC.

The app checks the embedded rclone helper against a pinned SHA-256 digest. The setup wizard checks the optional WinFsp MSI against its [published digest](https://github.com/winfsp/winfsp/releases/tag/v2.2). Project builds are unsigned. A matching checksum detects differences from the supplied file but cannot establish the publisher’s identity.

## Reporting

Use **Security → Report a vulnerability** if private vulnerability reporting is enabled. If unavailable, open an issue asking for a private contact without sharing sensitive details. Never attach tokens, keys, passwords, recovery codes, catalog files, queues, personal paths or unredacted chat screenshots.

No independent security audit is claimed. The word “safe” describes the choice of bot-only authentication. It is not a guarantee of confidentiality or availability.
