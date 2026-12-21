# Run locally on the publisher's PC after reviewing the build.
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$root=Split-Path $PSScriptRoot -Parent
$version=([xml](Get-Content -LiteralPath "$root/native/Drive.csproj" -Raw)).Project.PropertyGroup.Version
if($version -notmatch '^\d+\.\d+\.\d+$'){throw 'Expected a three-part stable version'}
$name="tele2drive-safe-Setup-$version-x64.exe"
$exe=Join-Path $root "release/$name"
if((Get-Item -LiteralPath $exe).VersionInfo.ProductVersion.Trim() -ne $version){throw 'Installer version mismatch'}
$hash=(Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash.ToLowerInvariant()
$line="$hash  $name"
$key=[System.Security.Cryptography.CngKey]::Open('Tele2Drive-safe.Release.phla1zen.v1')
$signer=[System.Security.Cryptography.ECDsaCng]::new($key)
try {
  $public=[Convert]::ToBase64String($signer.ExportSubjectPublicKeyInfo())
  if(!(Get-Content -LiteralPath "$root/native/Updates.cs" -Raw).Contains('PublicKey="'+$public+'"')){throw 'Wrong release signing key'}
  $data=[Text.Encoding]::ASCII.GetBytes($line)
  $sig=$signer.SignData($data,[System.Security.Cryptography.HashAlgorithmName]::SHA256,[System.Security.Cryptography.DSASignatureFormat]::IeeeP1363FixedFieldConcatenation)
  if(!$signer.VerifyData($data,$sig,[System.Security.Cryptography.HashAlgorithmName]::SHA256)){throw 'Signature self-test failed'}
  @($line,("# tele2drive-safe-v1 "+[Convert]::ToBase64String($sig)))|Set-Content -LiteralPath "$root/release/SHA256SUMS.txt" -Encoding ascii
  Write-Output "Signed update manifest for $name"
} finally {$signer.Dispose();$key.Dispose()}
