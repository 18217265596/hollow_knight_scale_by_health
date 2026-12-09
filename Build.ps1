param([Parameter(Mandatory=$true)][string]$GameRoot, [string]$ApiArchive)
$ErrorActionPreference = 'Stop'
$managed = Join-Path $GameRoot 'hollow_knight_Data\Managed'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$build = Join-Path $PSScriptRoot 'Build'
New-Item -ItemType Directory -Path $build -Force | Out-Null
$portable = Join-Path $build 'Standalone'
New-Item -ItemType Directory -Path $portable -Force | Out-Null
$references = @('Assembly-CSharp', 'MMHOOK_Assembly-CSharp', 'MMHOOK_PlayMaker', 'PlayMaker', 'UnityEngine', 'UnityEngine.CoreModule',
    'UnityEngine.Physics2DModule', 'UnityEngine.AudioModule', 'UnityEngine.InputLegacyModule',
    'UnityEngine.UIModule', 'UnityEngine.UI', 'netstandard') | ForEach-Object { '/reference:' + (Join-Path $managed "$_.dll") }
$shared = @("$PSScriptRoot\CombatScale.cs", "$PSScriptRoot\MovementScale.cs", "$PSScriptRoot\MultiplierProfile.cs")
& $compiler /nologo /optimize+ /target:library "/out:$build\GodhomeMaskScale.dll" @references @shared "$PSScriptRoot\ScaleMenu.cs"
if ($LASTEXITCODE) { throw 'Mod compilation failed.' }
& $compiler /nologo /optimize+ /define:PORTABLE /target:library "/out:$portable\GodhomeMaskScale.dll" @references @shared
if ($LASTEXITCODE) { throw 'Standalone mod compilation failed.' }
Copy-Item -LiteralPath "$managed\Mono.Cecil.dll" -Destination $build -Force
& $compiler /nologo /optimize+ /target:exe "/out:$build\Isolate.exe" "/reference:$build\Mono.Cecil.dll" "$PSScriptRoot\Isolate.cs"
if ($LASTEXITCODE) { throw 'Isolation patcher compilation failed.' }

$package = @()
if ($ApiArchive) {
    $ApiArchive = (Resolve-Path -LiteralPath $ApiArchive).Path
    if ((Get-FileHash -LiteralPath $ApiArchive -Algorithm SHA256).Hash -ne 'bc9f0db3d0916b05cd5a2420bb602fb1b239ce3ff6c289fd84bffb682fb8f1d6') {
        throw 'The bundled Modding API must be the official Windows v77 release ZIP.'
    }
    $package += "/resource:$ApiArchive,moddingapi.v77.windows.zip"
}
$notices = Join-Path $PSScriptRoot 'THIRD-PARTY-NOTICES.txt'
& $compiler /nologo /optimize+ /target:winexe /platform:x64 /main:PortableLauncher "/out:$build\GodhomeLauncher.exe" `
    /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll `
    "/reference:$build\Mono.Cecil.dll" "/resource:$build\Mono.Cecil.dll,Mono.Cecil.dll" "/resource:$portable\GodhomeMaskScale.dll,GodhomeMaskScale.dll" `
    "/resource:$notices,THIRD-PARTY-NOTICES.txt" @package "$PSScriptRoot\PortableLauncher.cs" "$PSScriptRoot\GodhomeInstallation.cs" "$PSScriptRoot\Isolate.cs" "$PSScriptRoot\MultiplierProfile.cs"
if ($LASTEXITCODE) { throw 'Portable launcher compilation failed.' }
