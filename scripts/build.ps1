# Run in PowerShell 7 on Windows x64 with the SDK from global.json.
param([string]$Iscc = '',[switch]$AppOnly,[switch]$Offline,[switch]$SignUpdate)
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
  $binding=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'WinFsp/bin/winfsp-msil.dll'
  if(Test-Path 'artifacts/ref/winfsp-msil.dll'){$binding='artifacts/ref/winfsp-msil.dll'}
  Assert-Digest $binding 'ffbf43da5ebe957d0eaa3b8430048282241e3061bf306d3f2d51b5662ebe32a2'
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
  if($SignUpdate){ & "$PSScriptRoot/sign-update.ps1" }
  else { Write-Warning 'Manual installation only. Publisher builds need -SignUpdate for automatic installation.' }
} finally {Pop-Location}
