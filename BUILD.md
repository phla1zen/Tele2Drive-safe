# Build on Windows x64

Install [PowerShell 7](https://github.com/PowerShell/PowerShell) and [the .NET SDK](https://dotnet.microsoft.com/download/dotnet/10.0) pinned in [global.json](global.json). Install [WinFsp 2.2](https://github.com/winfsp/winfsp/releases/tag/v2.2) with the managed binding in its default location. Run from the repository root.

```powershell
pwsh -File ./scripts/build.ps1
```

The build verifies the SHA-256 of the reference assembly, restores locked NuGet dependencies, publishes a self-contained Windows GUI and builds the installer. It downloads a hash-pinned [Inno Setup 6.7.4](https://jrsoftware.org/isdl.php) compiler into `artifacts` in portable mode. You can provide your own compiler with `-Iscc 'C:\path\to\ISCC.exe'`. Review the compiler license for your use.

- Build just the app with `pwsh -File ./scripts/build.ps1 -AppOnly`
- Find the app at `artifacts/app/tele2drive-safe.exe`
- The release files are `release/tele2drive-safe-Setup-2.1.2-x64.exe` and `release/SHA256SUMS.txt`
- To rebuild offline, provide the installed WinFsp 2.2 binding, a previously restored NuGet cache and project assets, then use `-Offline -Iscc <path>`.

Do not distribute a Debug build. Debug uses an isolated profile and a mock credential store. For a local smoke test, install WinFsp 2.2, build the app once, and run the following in a clean Windows test account. The test uses a temporary credential entry, a fresh directory under TEMP, a temporary virtual drive and a simulated Telegram service. Allow 7 GB of free space for the 3 GB source file and encrypted staging.

```powershell
dotnet build native/Drive.csproj -c Debug
$bin = 'native/bin/Debug/net10.0-windows/win-x64'
$test = Start-Process "$bin/tele2drive-safe.exe" -ArgumentList '--test' -PassThru -Wait
$test.ExitCode
```

Check `%TEMP%\tele2drive-demo-*\result.log`. Use `--preview` instead of `--test` to render demonstration screenshots. No bot credentials are needed for these tests.

## Video playback check

After the Debug build, use FFmpeg to generate a silent H.264 MP4 with the index at the end. This test uses the Windows WPF MediaPlayer, a temporary drive and simulated storage. It checks seeking to 20 seconds and back to 5 seconds.

~~~powershell
ffmpeg -nostdin -f lavfi -i testsrc2=size=960x540:rate=24 -t 24 -c:v libx264 -preset ultrafast -pix_fmt yuv420p -g 24 -b:v 8000k -an "$bin/seek.mp4"
$video = Start-Process "$bin/tele2drive-safe.exe" -ArgumentList '--video-test' -WindowStyle Hidden -PassThru -Wait
$video.ExitCode
~~~

## Sign an automatic update

The publisher uses PowerShell 7 under the Windows account with the non-exportable CNG key named Tele2Drive-safe.Release.phla1zen.v1. On that machine run the following after reviewing the source.

~~~powershell
pwsh -File ./scripts/build.ps1 -SignUpdate
~~~

For an existing trusted local build, run `pwsh -File ./scripts/sign-update.ps1` from the same checkout. Publish the resulting EXE and SHA256SUMS.txt together in a stable release. Keep both lines intact. The first contains the SHA-256 digest, two spaces and the exact filename. The second carries the ECDSA P-256 signature over the first ASCII line without its line ending. The signed filename binds the version. Use a tag like v.2.1.3, v2.1.3 or 2.1.3 for the matching package.

GitHub Actions and other accounts can build installers for manual use. Their plain checksums cannot authorize automatic updates. Never upload a private key. To rotate keys, distribute the new public key in a build signed with the old key before losing access to it. If the old key is lost, users must manually install a trusted new baseline. Forks should change the repository, key and installer identity before enabling updates.

Debug builds disable background installation. Use --update-test for simulated release checks and --release-probe for a read-only GitHub API check. Put the signed installer and SHA256SUMS.txt next to the Debug EXE to include the actual package in --update-test. Tests never execute that package.

## Release checklist

1. Update the version in `native/Drive.csproj`, changelog, website and release notes together. Review dependency hashes and license notices.
2. Build locally or run **Windows installer** from Actions. The read-only workflow also builds on version tags. It produces artifacts without publishing a release.
3. Test the installer on a clean computer, including the optional WinFsp step. Test uploads, downloads, restart, recovery and uninstallation with a disposable bot and sample data before promoting the build.
4. For automatic updates, sign locally first. Upload the installer and SHA256SUMS.txt from the **same build** to a GitHub Release. Separate builds can have different checksums. Keep EXEs and private data out of Git.
5. To publish the site, select Settings → Pages → Deploy from a branch → main → /docs. Project links are derived from the default GitHub Pages address. For a custom domain set the repository address in docs/index.html.

[WinFsp - Windows File System Proxy, Copyright (C) Bill Zissimopoulos](https://github.com/winfsp/winfsp)
