# Build on Windows x64

Install [PowerShell 7](https://github.com/PowerShell/PowerShell) and [the .NET SDK](https://dotnet.microsoft.com/download/dotnet/10.0) pinned in [global.json](global.json). Run from the repository root.

```powershell
pwsh -File ./scripts/build.ps1
```

The script fetches [rclone 1.76.1](https://downloads.rclone.org/v1.76.1/SHA256SUMS), checks the archive and extracted executable, restores locked NuGet dependencies, publishes a self-contained Windows GUI and builds the installer. It downloads a hash-pinned [Inno Setup 6.7.4](https://jrsoftware.org/isdl.php) compiler into `artifacts` in portable mode. You can provide your own compiler with `-Iscc 'C:\path\to\ISCC.exe'`. Review the compiler license for your use.

- App only: `pwsh -File ./scripts/build.ps1 -AppOnly`
- Application: `artifacts/app/tele2drive-safe.exe`
- Release assets: `release/tele2drive-safe-Setup-2.0.0-x64.exe` and `release/SHA256SUMS.txt`
- Offline rebuild: provide the verified rclone.exe, a previously restored NuGet cache and project assets, then use `-Offline -Iscc <path>`.

Do not distribute a Debug build. Debug uses an isolated profile and a mock credential store. For a local smoke test, install WinFsp 2.2, build the app once, and run the following in a clean Windows test account. The test uses a temporary credential entry, a fresh directory under TEMP, a temporary virtual drive and a simulated Telegram service.

```powershell
dotnet build native/Drive.csproj -c Debug
$bin = 'native/bin/Debug/net10.0-windows/win-x64'
Copy-Item rclone.exe $bin -Force
$test = Start-Process "$bin/tele2drive-safe.exe" -ArgumentList '--test' -PassThru -Wait
$test.ExitCode
```

Check `%TEMP%\tele2drive-demo-*\result.log`. Use `--preview` instead of `--test` to render demonstration screenshots. No bot credentials are needed for these tests.

## Release checklist

1. Update the version in `native/Drive.csproj`, changelog, website and release notes together. Review dependency hashes and license notices.
2. Build locally or run **Windows installer** from Actions. The read-only workflow also builds on version tags. It produces artifacts without publishing a release.
3. Test the installer on a clean computer, including the optional WinFsp step. Test uploads, downloads, restart, recovery and uninstallation with a disposable bot and sample data before promoting the build.
4. Upload the installer and SHA256SUMS.txt from the **same build** to a GitHub Release. Separate builds can have different checksums. Keep EXEs and private data out of Git.
5. To publish the site, select Settings → Pages → Deploy from a branch → main → /docs. Project links are derived from the default GitHub Pages address. For a custom domain set the repository address in docs/index.html.
