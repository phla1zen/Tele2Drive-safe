# Run in PowerShell 7 on Windows x64 with the SDK from global.json.
param([string]$Iscc = '',[switch]$AppOnly,[switch]$Offline)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$root=Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
  $version=([xml](Get-Content native/Drive.csproj -Raw)).Project.PropertyGroup.Version
  $name="tele2drive-safe-Setup-$version-x64.exe"
  New-Item -ItemType Directory -Force artifacts,release,artifacts/app | Out-Null
  function Assert-Digest([string]$file,[string]$expected){
    if((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $expected){throw "SHA-256 mismatch for $file"}
  }
  function Get-Pinned([string]$url,[string]$file,[string]$hash){
    if(!(Test-Path -LiteralPath $file)){
      if($Offline){throw "Missing $file in offline mode"}
      Invoke-WebRequest -Uri $url -OutFile $file
    }
    Assert-Digest $file $hash
  }
  if(!(Test-Path rclone.exe)){
    Get-Pinned 'https://downloads.rclone.org/v1.76.1/rclone-v1.76.1-windows-amd64.zip' 'artifacts/rclone.zip' 'dd427474e0cdb8bf1461c742340c893f153ec7bede92e5c1c80659248ec1dfa8'
    Expand-Archive artifacts/rclone.zip artifacts/rclone -Force
    Copy-Item 'artifacts/rclone/rclone-v1.76.1-windows-amd64/rclone.exe' 'rclone.exe'
  }
  Assert-Digest 'rclone.exe' 'a85e45ea173c71fba29698c784a2af6173a3baafc522e67b409c3de6c4ad80c7'
  if(!$Offline){
    dotnet restore native/Drive.csproj --locked-mode --source https://api.nuget.org/v3/index.json
    if($LASTEXITCODE){throw 'Restore failed'}
  }
  dotnet publish native/Drive.csproj -c Release --no-restore --output artifacts/app --disable-build-servers
  if($LASTEXITCODE){throw 'Publish failed'}
  if($AppOnly){return}
  if(!$Iscc){
    Get-Pinned 'https://github.com/jrsoftware/issrc/releases/download/is-6_7_4/innosetup-6.7.4.exe' 'artifacts/inno.exe' 'a549929319f9120716677c685535ca4671e4b937b5fdc87e2585f32d8eb30e8c'
    $compiler=Join-Path $root 'artifacts\inno'
    $opts='/PORTABLE=1 /CURRENTUSER /VERYSILENT /NOICONS /NORESTART /SUPPRESSMSGBOXES /DIR="'+$compiler+'"'
    $result=Start-Process -FilePath (Join-Path $root 'artifacts/inno.exe') -ArgumentList $opts -Wait -WindowStyle Hidden -PassThru
    if($result.ExitCode){throw 'Inno Setup extraction failed'}
    $Iscc=Join-Path $compiler 'ISCC.exe'
  }
  & $Iscc '/Q' "/DVersion=$version" 'installer/setup.iss'
  if($LASTEXITCODE){throw 'Installer build failed'}
  $digest=(Get-FileHash "release/$name" -Algorithm SHA256).Hash.ToLowerInvariant()
  "$digest  $name" | Set-Content release/SHA256SUMS.txt -Encoding ascii
  Write-Output "release/$name $digest"
} finally {Pop-Location}
