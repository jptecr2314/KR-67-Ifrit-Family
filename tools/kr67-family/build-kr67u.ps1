param(
    [Parameter(Mandatory)][string]$Runtime,
    [Parameter(Mandatory)][string]$Output,
    [Parameter(Mandatory)][string]$Compiler,
    [Parameter(Mandatory)][string]$FamilyDll
)
$ErrorActionPreference = 'Stop'
$Runtime = (Resolve-Path -LiteralPath $Runtime).Path
$Compiler = (Resolve-Path -LiteralPath $Compiler).Path
$repo = (Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
$managed = Join-Path $Runtime 'NuclearOption_Data/Managed'
$core = Join-Path $Runtime 'BepInEx/core'
$family = (Resolve-Path -LiteralPath $FamilyDll).Path
$plugin = Join-Path $Output 'BepInEx/plugins/Kr67U'
$references = @('mscorlib','netstandard','System','System.Core','Assembly-CSharp','UnityEngine','UnityEngine.CoreModule','Mirage') |
    ForEach-Object { "/reference:$managed/$_.dll" }
$references += @("/reference:$core/BepInEx.dll", "/reference:$core/0Harmony.dll", "/reference:$family")
New-Item -ItemType Directory -Force -Path $plugin | Out-Null
& $Compiler /noconfig /nologo /target:library /langversion:latest /nostdlib+ /deterministic+ @references "/out:$plugin/Kr67U.dll" "$repo/src/Kr67Family/Kr67UPlugin.cs"
if ($LASTEXITCODE -ne 0) { throw 'KR-67U plugin compilation failed.' }
Get-FileHash -LiteralPath "$plugin/Kr67U.dll"
