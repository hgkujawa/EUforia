<#
  Baut EUforia als MSIX zum direkten Installieren, ohne Store: alles Nötige ist enthalten (.NET und Windows App Runtime).
  Name und Herausgeber unterscheiden sich vom Store-Paket, denn dessen Signatur kommt von Microsoft.
  Signiert wird mit einem Zertifikat aus dem eigenen Windows-Zertifikatspeicher; der Herausgeber muss dessen Betreff sein.
  Aufruf: powershell -File tools/heimpaket.ps1 -Version 1.3.1.0
#>
param([string]$Version = '1.3.1.0', [string]$Publisher = 'CN=M-Mail', [string]$Name = 'EUforia.Zuhause')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$work = Join-Path $root '.build\heim'
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory $work | Out-Null

dotnet build "$root\src\EUforia" -c Release -p:Platform=x64 -p:Store=true -p:WindowsAppSDKSelfContained=true "-p:OutDir=$work\bin\" "-p:AppxPackageDir=$work\paket\" -v:q -nologo
if ($LASTEXITCODE) { throw 'Der Build ist fehlgeschlagen.' }
$source = (Get-ChildItem "$work\paket" -Recurse -Filter '*.msix' | Select-Object -First 1).FullName
$kit = Get-ChildItem "$env:USERPROFILE\.nuget\packages\microsoft.windows.sdk.buildtools" -Recurse -Filter makeappx.exe | Where-Object FullName -like '*\x64\*' | Select-Object -Last 1
$signtool = Join-Path $kit.DirectoryName 'signtool.exe'

& $kit.FullName unpack /p $source /d "$work\inhalt" /o | Out-Null
if ($LASTEXITCODE) { throw 'Auspacken fehlgeschlagen.' }
# Eine Bibliothek für einen anderen Prozessor ließe die App beim Start abstürzen.
foreach ($dll in 'EUforia.dll', 'EUforia.Core.dll') {
    $cpu = [Reflection.AssemblyName]::GetAssemblyName("$work\inhalt\$dll").ProcessorArchitecture
    if ($cpu -notin 'Amd64', 'MSIL') { throw "$dll ist für $cpu gebaut, nicht für x64." }
}
$file = "$work\inhalt\AppxManifest.xml"
$manifest = New-Object System.Xml.XmlDocument
$manifest.PreserveWhitespace = $true
$manifest.Load($file)
$manifest.Package.Identity.SetAttribute('Name', $Name)
$manifest.Package.Identity.SetAttribute('Publisher', $Publisher)
$manifest.Package.Identity.SetAttribute('Version', $Version)
$manifest.Package.Properties.DisplayName = 'EUforia Social'
$manifest.Save($file)

$target = "$root\.build\EUforia_${Version}_x64.msix"
& $kit.FullName pack /d "$work\inhalt" /p $target /o | Out-Null
if ($LASTEXITCODE) { throw 'Packen fehlgeschlagen.' }
$cert = Get-ChildItem Cert:\CurrentUser\My | Where-Object { $_.Subject -eq $Publisher -and $_.HasPrivateKey } | Select-Object -First 1
if (-not $cert) { throw "Kein Zertifikat mit privatem Schlüssel für $Publisher gefunden." }
& $signtool sign /fd SHA256 /sha1 $cert.Thumbprint $target | Out-Null
if ($LASTEXITCODE) { throw 'Signieren fehlgeschlagen.' }
"$target  ($((Get-AuthenticodeSignature $target).Status), $([math]::Round((Get-Item $target).Length / 1MB)) MB)"
