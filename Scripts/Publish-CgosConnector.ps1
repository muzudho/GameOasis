[CmdletBinding()]
param([switch] $IncludeAllInOne, [string] $BuildArtifactsPath)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$repository = Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $repository
$sourceManifest = Get-Content -Raw -LiteralPath (Join-Path $repository 'OasisGo/OasisGo.Connectors.Cgos.Host/connector.json') | ConvertFrom-Json
$version = $sourceManifest.version
$output = Join-Path $repository ('out/cgos-connector-v' + $version + '-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $output | Out-Null
function Publish-Project([string] $Project, [string] $Destination) {
    $isolatedArguments = @()
    if ($BuildArtifactsPath) { $isolatedArguments = @('--artifacts-path', $BuildArtifactsPath) }
    & dotnet publish $Project -c Release -r win-x64 --self-contained true -p:DebugType=None -p:DebugSymbols=false -o $Destination -v:q @isolatedArguments
    if ($LASTEXITCODE -ne 0) { throw "Publish failed: $Project" }
}
function Archive-Package([string] $Source, [string] $Name) {
    $archive = Join-Path $output $Name
    Compress-Archive -Path (Join-Path $Source '*') -DestinationPath $archive -CompressionLevel Optimal
    $hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
    [System.IO.File]::WriteAllText($archive + '.sha256', "$hash  $Name`n")
}
$connector = Join-Path $output 'CGOS-Connector'
Publish-Project 'OasisGo/OasisGo.Connectors.Cgos.Host/OasisGo.Connectors.Cgos.Host.csproj' $connector
$manifest = Get-Content -Raw -LiteralPath (Join-Path $connector 'connector.json') | ConvertFrom-Json
if ($manifest.version -ne $version -or -not (Test-Path -LiteralPath (Join-Path $connector $manifest.executable))) { throw 'Connector package is incomplete' }
if (-not (Test-Path -LiteralPath (Join-Path $connector $manifest.guiModule.assembly) -PathType Leaf)) { throw 'Connector GUI is missing from package' }
Archive-Package $connector "CGOS-Connector-v$version-win-x64.zip"
if ($IncludeAllInOne) {
    $all = Join-Path $output 'GameOasis-Go-AllInOne'
    Publish-Project 'KifuwarabeGo2026.GameOasis.Gui.Windows/KifuwarabeGo2026.GameOasis.Gui.Windows.csproj' $all
    Publish-Project 'OasisGo/KifuwarabeGo2026.Reference.PlayRoomGui.Go.Windows/KifuwarabeGo2026.Reference.PlayRoomGui.Go.Windows.csproj' $all
    Publish-Project 'KifuwarabeGo2026.LobbyEngine.JsonLinesHost/KifuwarabeGo2026.LobbyEngine.JsonLinesHost.csproj' (Join-Path $all 'Tools/LobbyEngine')
    Publish-Project 'OasisGo/KifuwarabeGo2026.Reference.PlayerEngine.Go.Gtp.Host/KifuwarabeGo2026.Reference.PlayerEngine.Go.Gtp.Host.csproj' $all
    Copy-Item -LiteralPath (Join-Path $all 'KifuwarabeGo2026.GameOasis.Gui.Windows.exe') -Destination (Join-Path $all 'GameOasis.exe')
    [System.IO.File]::WriteAllText((Join-Path $all 'START-HERE.txt'), @'
ゲームオアシス 囲碁一体型パッケージ

1. ZIPをフォルダーへすべて解凍してください。
2. GameOasis.exe を起動してください。
3. 同梱の囲碁GUI・Kifuwarabe思考エンジン・CGOSコネクターを使えます。

.NETランタイムも同梱しており、追加のダウンロードは不要です。
CGOSのアカウントやパスワードは利用者ごとに入力してください。
サーバーへ自動接続する設定や個人の認証情報は含まれていません。
既存の利用者設定は保持されます。新規環境では同梱エンジンが初期登録されます。
既存環境でエンジンが見つからない場合は、エンジン登録から同じフォルダーの
KifuwarabeGo2026.Engine.exe を指定してください。

CGOS Connectorを単体で追加する場合は、コネクター登録 -> REGISTER EXEから
Tools/Cgos/KifuwarabeGo2026.Reference.Communication.Cgos.Host.exe を選べます。
フォルダー内のDLLやContent等は移動・削除せず、そのまま使用してください。
'@)
    foreach ($file in @('GameOasis.exe', 'KifuwarabeGo2026.Engine.exe', 'KifuwarabeGo2026.Reference.PlayRoomGui.Go.Windows.exe', 'Tools/Cgos/connector.json')) {
        if (-not (Test-Path -LiteralPath (Join-Path $all $file))) { throw "All-in-one package missing $file" }
    }
    Archive-Package $all "GameOasis-Go-AllInOne-cgos-v$version-win-x64.zip"
}
Write-Output "PACKAGE_OUTPUT=$output"
