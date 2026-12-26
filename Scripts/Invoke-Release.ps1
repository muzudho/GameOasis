[CmdletBinding(SupportsShouldProcess, ConfirmImpact = 'High')]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?$')]
    [string] $Version,

    [string] $ReleaseNotes,
    [string] $BuildArtifactsPath,
    [ValidateRange(1,64)][int] $BuildMaxCpuCount = 1,

    [switch] $Publish,
    [switch] $Draft,
    [switch] $Prerelease,
    [switch] $SkipBuild,
    [switch] $SkipSmokeTests,
    [switch] $UpdateVersion,
    [switch] $AllowDirty,
    [switch] $Force
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repositoryRoot = Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $repositoryRoot

function Invoke-CheckedCommand {
    param(
        [Parameter(Mandatory)] [string] $Command,
        [Parameter(ValueFromRemainingArguments)] [string[]] $Arguments
    )

    if ($Command -eq 'dotnet' -and $BuildArtifactsPath -and $Arguments[0] -in @('build', 'run', 'publish')) {
        $isolatedArguments = @('--artifacts-path', $BuildArtifactsPath)
        $separator = [array]::IndexOf($Arguments, '--')
        if ($separator -gt 0) {
            $Arguments = @($Arguments[0..($separator - 1)]) + $isolatedArguments + @($Arguments[$separator..($Arguments.Length - 1)])
        } else { $Arguments = $Arguments + $isolatedArguments }
    }
    if ($Command -eq 'dotnet' -and $Arguments[0] -in @('build', 'publish')) {
        $Arguments = $Arguments + @("-maxcpucount:$BuildMaxCpuCount", '-nodeReuse:false')
    }
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "Command failed with exit code ${LASTEXITCODE}: $Command $($Arguments -join ' ')"
    }
}

function Assert-FileExists {
    param([Parameter(Mandatory)] [string[]] $LiteralPath)

    foreach ($path in $LiteralPath) {
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
            throw "Required file was not found: $path"
        }
    }
}

function Clear-PublishDirectory {
    param([Parameter(Mandatory)] [string] $LiteralPath)

    $fullPath = [System.IO.Path]::GetFullPath((Join-Path $repositoryRoot $LiteralPath))
    $expectedRoot = [System.IO.Path]::GetFullPath($repositoryRoot) + [System.IO.Path]::DirectorySeparatorChar
    if (-not $fullPath.StartsWith($expectedRoot, [System.StringComparison]::OrdinalIgnoreCase) -or
        -not $fullPath.EndsWith([System.IO.Path]::DirectorySeparatorChar + 'publish', [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to clear an unexpected publish directory: $fullPath"
    }
    if (Test-Path -LiteralPath $fullPath) {
        Remove-Item -LiteralPath $fullPath -Recurse -Force
    }
}

function Assert-ProjectVersion {
    param([Parameter(Mandatory)] [string] $ProjectPath)

    $actualVersion = (& dotnet msbuild $ProjectPath -nologo -getProperty:Version).Trim()
    if ($LASTEXITCODE -ne 0) {
        throw "Unable to read the effective version from ${ProjectPath}"
    }
    if ($actualVersion -ne $Version) {
        throw "Version mismatch in ${ProjectPath}: expected $Version, found $actualVersion"
    }
}

function Update-CentralVersion {
    $propsPath = Join-Path $repositoryRoot 'Directory.Build.props'
    $numericVersion = ($Version -split '-', 2)[0]
    $content = Get-Content -Raw -LiteralPath $propsPath
    $content = [regex]::Replace($content, '<Version>[^<]+</Version>', "<Version>$Version</Version>", 1)
    $content = [regex]::Replace($content, '<AssemblyVersion>[^<]+</AssemblyVersion>', "<AssemblyVersion>$numericVersion.0</AssemblyVersion>", 1)
    $content = [regex]::Replace($content, '<FileVersion>[^<]+</FileVersion>', "<FileVersion>$numericVersion.0</FileVersion>", 1)
    Set-Content -LiteralPath $propsPath -Value $content -Encoding utf8
    Write-Host "Updated central project version to $Version"
}

if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
    throw 'git was not found on PATH.'
}
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'dotnet was not found on PATH.'
}

if ($UpdateVersion) { Update-CentralVersion }

$status = @(git status --short)
if ($LASTEXITCODE -ne 0) {
    throw 'Unable to inspect the Git working tree.'
}
if ($status.Count -gt 0 -and -not $AllowDirty) {
    throw "The Git working tree is not clean. Commit or stash changes, or use -AllowDirty intentionally.`n$($status -join "`n")"
}

$versionProjects = @(
    'OasisGo/OasisGo.TournamentRules/OasisGo.TournamentRules.csproj',
    'GameOasis.Shared/GameOasis.Shared.csproj',
    'GameOasis.Shared.Gui/GameOasis.Shared.Gui.csproj',
    'OasisGo/OasisGo.Connectors.Cgos.Application/OasisGo.Connectors.Cgos.Application.csproj',
    'OasisGo/OasisGo.Connectors.Cgos.Gui/OasisGo.Connectors.Cgos.Gui.csproj',
    'OasisGo/OasisGo.Connectors.Cgos.Gui.Module/OasisGo.Connectors.Cgos.Gui.Module.csproj',
    'GameOasis.InstallerGui\GameOasis.InstallerGui.csproj',
    'GameOasis.InstallerGui.Platform\GameOasis.InstallerGui.Platform.csproj',
    'GameOasis.InstallerGui.Presentation\GameOasis.InstallerGui.Presentation.csproj',
    'GameOasis.InstallerEngine\GameOasis.InstallerEngine.csproj',
    'GameOasis.InstallerEngine.Platform\GameOasis.InstallerEngine.Platform.csproj',
    'GameOasis.InstallerEngine.JsonLines\GameOasis.InstallerEngine.JsonLines.csproj',
    'GameOasis.InstallerEngine.JsonLinesHost\GameOasis.InstallerEngine.JsonLinesHost.csproj',
    'GameOasis.LobbyEngine.JsonLines\GameOasis.LobbyEngine.JsonLines.csproj',
    'GameOasis.LobbyEngine.JsonLinesHost\GameOasis.LobbyEngine.JsonLinesHost.csproj',
    'GameOasis.PlayRoomGui.JsonLines\GameOasis.PlayRoomGui.JsonLines.csproj',
    'OasisGo/KifuwarabeGo2026.Reference.MatchRunner.Go\KifuwarabeGo2026.Reference.MatchRunner.Go.csproj',
    'GameOasis.Reference.PlayRoomGui.BoardEditor.JsonLinesHost\GameOasis.Reference.PlayRoomGui.BoardEditor.JsonLinesHost.csproj',
    'GameOasis.Reference.PlayRoomGui.Review.JsonLinesHost\GameOasis.Reference.PlayRoomGui.Review.JsonLinesHost.csproj',
    'GameOasis.Reference.PlayRoomGui.Match.JsonLinesHost\GameOasis.Reference.PlayRoomGui.Match.JsonLinesHost.csproj',
    'OasisGo/KifuwarabeGo2026.Reference.PlayRoomGui.Go.Windows\KifuwarabeGo2026.Reference.PlayRoomGui.Go.Windows.csproj',
    'GameOasis.PlayRoomEngine.JsonLines\GameOasis.PlayRoomEngine.JsonLines.csproj',
    'OasisGo/KifuwarabeGo2026.Reference.PlayRoomEngine.Go.JsonLinesHost\KifuwarabeGo2026.Reference.PlayRoomEngine.Go.JsonLinesHost.csproj',
    'OasisGo/KifuwarabeGo2026.Reference.PlayRoomEngine.Ponnuki.JsonLinesHost\KifuwarabeGo2026.Reference.PlayRoomEngine.Ponnuki.JsonLinesHost.csproj',
    'GameOasis.PlayRoomEngine.Conformance\GameOasis.PlayRoomEngine.Conformance.csproj',
    'Samples\External.PlayRoomEngine.Counter\External.PlayRoomEngine.Counter.csproj',
    'GameOasis.Gui.Windows\GameOasis.Gui.Windows.csproj',
    'GameOasis.Gui\GameOasis.Gui.csproj',
    'OasisGo/OasisGo.Connectors.Cgos.Protocol\OasisGo.Connectors.Cgos.Protocol.csproj',
    'OasisGo/KifuwarabeGo2026.FormalAdapter.Gtp\KifuwarabeGo2026.FormalAdapter.Gtp.csproj',
    'OasisGo/KifuwarabeGo2026.FormalAdapter.Sgf\KifuwarabeGo2026.FormalAdapter.Sgf.csproj',
    'OasisGo/KifuwarabeGo2026.Reference.PlayerEngine.Go.Gtp.Host\KifuwarabeGo2026.Reference.PlayerEngine.Go.Gtp.Host.csproj',
    'OasisGo/KifuwarabeGo2026.Reference.PlayerEngine.Go.Gtp\KifuwarabeGo2026.Reference.PlayerEngine.Go.Gtp.csproj',
    'OasisGo/KifuwarabeGo2026.FormalAdapter.Gtp.PlayerEngine\KifuwarabeGo2026.FormalAdapter.Gtp.PlayerEngine.csproj',
    'OasisGo/KifuwarabeGo2026.Reference.PlayerEngine\KifuwarabeGo2026.Reference.PlayerEngine.csproj',
    'OasisGo/KifuwarabeGo2026.Reference.PlayDomain.Go\KifuwarabeGo2026.Reference.PlayDomain.Go.csproj',
    'GameOasis.StationeryUI\GameOasis.StationeryUI.csproj',
    'OasisGo/OasisGo.Connectors.Cgos.Host\OasisGo.Connectors.Cgos.Host.csproj'
)
$versionProjects | ForEach-Object { Assert-ProjectVersion -ProjectPath $_ }

if ([string]::IsNullOrWhiteSpace($ReleaseNotes)) {
    # Keep the script compatible with Windows PowerShell 5.1, which can decode a
    # UTF-8 script without BOM using the active ANSI code page. Avoid non-ASCII
    # path literals and discover the uniquely named release notes instead.
    $releaseNoteMatches = @(Get-ChildItem -LiteralPath 'docs' -Recurse -File -Filter "RELEASE_NOTES_v$Version.md")
    if ($releaseNoteMatches.Count -ne 1) {
        throw "Expected exactly one release notes file for v$Version, found $($releaseNoteMatches.Count)."
    }
    $ReleaseNotes = $releaseNoteMatches[0].FullName
}
Assert-FileExists -LiteralPath $ReleaseNotes
$releaseNotesText = Get-Content -Raw -LiteralPath $ReleaseNotes
if ($releaseNotesText -notmatch "(?m)^# (?:Game Oasis|Kifuwarabe Go 2026) v$([regex]::Escape($Version))\s*$") {
    throw "Release notes do not contain the expected v$Version title: $ReleaseNotes"
}

$launcherPublish = 'GameOasis.InstallerGui\bin\Release\net8.0\win-x64\publish'
$guiPublish = 'GameOasis.Gui.Windows\bin\Release\net8.0-windows\win-x64\publish'
$enginePublish = 'OasisGo/KifuwarabeGo2026.Reference.PlayerEngine.Go.Gtp.Host\bin\Release\net8.0\win-x64\publish'
if ($BuildArtifactsPath) {
    $launcherPublish = "out/release-v$Version/Installer/publish"
    $guiPublish = "out/release-v$Version/Gui/publish"
    $enginePublish = "out/release-v$Version/Engine/publish"
}


if (-not $SkipBuild) {
    Invoke-CheckedCommand -Command dotnet -Arguments @('build', 'GameOasis.slnx', '-c', 'Release')

    if (-not $SkipSmokeTests) {
        # OasisGo's test project now belongs to its own solution and is not built by Game Oasis.slnx.
        Invoke-CheckedCommand -Command dotnet -Arguments @('build', 'OasisGo/KifuwarabeGo2026.Tests.Reference.MatchRunner.Go\KifuwarabeGo2026.Tests.Reference.MatchRunner.Go.csproj', '-c', 'Release')
        Invoke-CheckedCommand -Command dotnet -Arguments @('run', '--project', 'GameOasis.Tests.InstallerEngine\GameOasis.Tests.InstallerEngine.csproj', '-c', 'Release', '--no-build')
        Invoke-CheckedCommand -Command dotnet -Arguments @('run', '--project', 'GameOasis.Tests.EngineProfiles\GameOasis.Tests.EngineProfiles.csproj', '-c', 'Release', '--no-build')
        Invoke-CheckedCommand -Command dotnet -Arguments @('run', '--project', 'GameOasis.Tests.Gui.Portability\GameOasis.Tests.Gui.Portability.csproj', '-c', 'Release', '--no-build')
        Invoke-CheckedCommand -Command dotnet -Arguments @('run', '--project', 'GameOasis.Tests.Gui.Windows\GameOasis.Tests.Gui.Windows.csproj', '-c', 'Release', '--no-build')
        Invoke-CheckedCommand -Command dotnet -Arguments @('run', '--project', 'GameOasis.Tests.PlayRoomGui.JsonLines\GameOasis.Tests.PlayRoomGui.JsonLines.csproj', '-c', 'Release', '--no-build')
        Invoke-CheckedCommand -Command dotnet -Arguments @('run', '--project', 'OasisGo/KifuwarabeGo2026.Tests.Reference.MatchRunner.Go\KifuwarabeGo2026.Tests.Reference.MatchRunner.Go.csproj', '-c', 'Release', '--no-build')
        Invoke-CheckedCommand -Command dotnet -Arguments @('run', '--project', 'GameOasis.Tests.PlayRoomEngine.JsonLines\GameOasis.Tests.PlayRoomEngine.JsonLines.csproj', '-c', 'Release', '--no-build')
        Invoke-CheckedCommand -Command dotnet -Arguments @('run', '--project', 'GameOasis.PlayRoomEngine.Conformance\GameOasis.PlayRoomEngine.Conformance.csproj', '-c', 'Release', '--no-build')
    }

    Clear-PublishDirectory -LiteralPath $launcherPublish
    Clear-PublishDirectory -LiteralPath $guiPublish
    Clear-PublishDirectory -LiteralPath $enginePublish

    Invoke-CheckedCommand -Command dotnet -Arguments @('publish', 'GameOasis.InstallerGui\GameOasis.InstallerGui.csproj', '-c', 'Release', '-r', 'win-x64', '--self-contained', 'false', '-o', $launcherPublish)
    Invoke-CheckedCommand -Command dotnet -Arguments @('publish', 'GameOasis.InstallerEngine.JsonLinesHost\GameOasis.InstallerEngine.JsonLinesHost.csproj', '-c', 'Release', '-r', 'win-x64', '--self-contained', 'false', '-o', $launcherPublish)
    Invoke-CheckedCommand -Command dotnet -Arguments @('publish', 'GameOasis.Gui.Windows\GameOasis.Gui.Windows.csproj', '-c', 'Release', '-r', 'win-x64', '--self-contained', 'false', '-o', $guiPublish)
    Invoke-CheckedCommand -Command dotnet -Arguments @('publish', 'GameOasis.LobbyEngine.JsonLinesHost\GameOasis.LobbyEngine.JsonLinesHost.csproj', '-c', 'Release', '-r', 'win-x64', '--self-contained', 'false', '-o', "$guiPublish\Tools\LobbyEngine")
    Invoke-CheckedCommand -Command dotnet -Arguments @('publish', 'GameOasis.Reference.PlayRoomGui.BoardEditor.JsonLinesHost\GameOasis.Reference.PlayRoomGui.BoardEditor.JsonLinesHost.csproj', '-c', 'Release', '-r', 'win-x64', '--self-contained', 'false', '-o', "$guiPublish\Tools\PlayRoom\BoardEditor")
    Invoke-CheckedCommand -Command dotnet -Arguments @('publish', 'GameOasis.Reference.PlayRoomGui.Review.JsonLinesHost\GameOasis.Reference.PlayRoomGui.Review.JsonLinesHost.csproj', '-c', 'Release', '-r', 'win-x64', '--self-contained', 'false', '-o', "$guiPublish\Tools\PlayRoom\Review")
    Invoke-CheckedCommand -Command dotnet -Arguments @('publish', 'GameOasis.Reference.PlayRoomGui.Match.JsonLinesHost\GameOasis.Reference.PlayRoomGui.Match.JsonLinesHost.csproj', '-c', 'Release', '-r', 'win-x64', '--self-contained', 'false', '-o', "$guiPublish\Tools\PlayRoom\Match")
    Invoke-CheckedCommand -Command dotnet -Arguments @('publish', 'OasisGo/KifuwarabeGo2026.Reference.PlayRoomEngine.Go.JsonLinesHost\KifuwarabeGo2026.Reference.PlayRoomEngine.Go.JsonLinesHost.csproj', '-c', 'Release', '-r', 'win-x64', '--self-contained', 'false', '-o', "$guiPublish\Tools\PlaySpace")
    Invoke-CheckedCommand -Command dotnet -Arguments @('publish', 'OasisGo/KifuwarabeGo2026.Reference.PlayRoomEngine.Ponnuki.JsonLinesHost\KifuwarabeGo2026.Reference.PlayRoomEngine.Ponnuki.JsonLinesHost.csproj', '-c', 'Release', '-r', 'win-x64', '--self-contained', 'false', '-o', "$guiPublish\Tools\PlaySpace")
    Invoke-CheckedCommand -Command dotnet -Arguments @('publish', 'GameOasis.PlayRoomEngine.Conformance\GameOasis.PlayRoomEngine.Conformance.csproj', '-c', 'Release', '-r', 'win-x64', '--self-contained', 'false', '-o', "$guiPublish\Tools\Conformance\ProtocolS")
    Invoke-CheckedCommand -Command dotnet -Arguments @('publish', 'Samples\External.PlayRoomEngine.Counter\External.PlayRoomEngine.Counter.csproj', '-c', 'Release', '-r', 'win-x64', '--self-contained', 'false', '-o', "$guiPublish\Tools\Conformance\ProtocolS\Samples\Counter")
    Copy-Item -LiteralPath 'Conformance\ProtocolS\v1' -Destination "$guiPublish\Tools\Conformance\ProtocolS\Vectors" -Recurse
    Copy-Item -Path 'OasisGo\Conformance\ProtocolS\v1\*.json' -Destination "$guiPublish\Tools\Conformance\ProtocolS\Vectors"
    Invoke-CheckedCommand -Command dotnet -Arguments @('publish', 'OasisGo/KifuwarabeGo2026.Reference.PlayerEngine.Go.Gtp.Host\KifuwarabeGo2026.Reference.PlayerEngine.Go.Gtp.Host.csproj', '-c', 'Release', '-r', 'win-x64', '--self-contained', 'false', '-o', $enginePublish)

    # v3 launchers start KifuwarabeGo2026.Gui.exe. Keep that public entry point
    # as an alias of the v4 Windows host throughout the v4.x.x transition.
    Copy-Item -LiteralPath "$guiPublish\KifuwarabeGo2026.GameOasis.Gui.Windows.exe" -Destination "$guiPublish\KifuwarabeGo2026.Gui.exe"
    Copy-Item -LiteralPath "$guiPublish\KifuwarabeGo2026.GameOasis.Gui.Windows.deps.json" -Destination "$guiPublish\KifuwarabeGo2026.Gui.deps.json"
    Copy-Item -LiteralPath "$guiPublish\KifuwarabeGo2026.GameOasis.Gui.Windows.runtimeconfig.json" -Destination "$guiPublish\KifuwarabeGo2026.Gui.runtimeconfig.json"
}

# Old clients validate the Launcher-named files and request the Launcher ZIP.
# The alias apphost still loads Installer.dll, included beside both entry points.
foreach ($extension in @('exe', 'dll', 'deps.json', 'runtimeconfig.json')) {
    Copy-Item -LiteralPath "$launcherPublish\KifuwarabeGo2026.Installer.$extension" -Destination "$launcherPublish\KifuwarabeGo2026.Launcher.$extension" -Force
}

$requiredPackageFiles = @(
    "$launcherPublish\KifuwarabeGo2026.Installer.exe",
    "$launcherPublish\KifuwarabeGo2026.Installer.dll",
    "$launcherPublish\KifuwarabeGo2026.Installer.deps.json",
    "$launcherPublish\KifuwarabeGo2026.Installer.runtimeconfig.json",
    "$launcherPublish\Content\Brand\GameOasisLogo.xnb",
    "$launcherPublish\Game-Oasis.ico",
    "$launcherPublish\KifuwarabeGo2026.Launcher.exe",
    "$launcherPublish\KifuwarabeGo2026.Launcher.dll",
    "$launcherPublish\KifuwarabeGo2026.Launcher.deps.json",
    "$launcherPublish\KifuwarabeGo2026.Launcher.runtimeconfig.json",
    "$launcherPublish\KifuwarabeGo2026.InstallerEngine.JsonLinesHost.dll",
    "$launcherPublish\KifuwarabeGo2026.InstallerEngine.JsonLinesHost.deps.json",
    "$launcherPublish\KifuwarabeGo2026.InstallerEngine.JsonLinesHost.runtimeconfig.json",
    "$guiPublish\KifuwarabeGo2026.GameOasis.Gui.Windows.exe",
    "$guiPublish\KifuwarabeGo2026.Gui.exe",
    "$guiPublish\KifuwarabeGo2026.Gui.deps.json",
    "$guiPublish\KifuwarabeGo2026.Gui.runtimeconfig.json",
    "$guiPublish\KifuwarabeGo2026.GameOasis.Gui.dll",
    "$guiPublish\GameOasis.Shared.dll",
    "$guiPublish\GameOasis.Shared.Gui.dll",
    "$guiPublish\Content\Brand\GameOasisLogo.xnb",
    "$guiPublish\OasisGo.Connectors.Cgos.Application.dll",
    "$guiPublish\OasisGo.Connectors.Cgos.Gui.dll",
    "$guiPublish\KifuwarabeGo2026.Reference.PlayRoomGui.Go.Windows.exe",
    "$guiPublish\KifuwarabeGo2026.Reference.PlayRoomGui.Go.Windows.dll",
    "$guiPublish\KifuwarabeGo2026.Reference.PlayRoomGui.Go.Windows.deps.json",
    "$guiPublish\KifuwarabeGo2026.Reference.PlayRoomGui.Go.Windows.runtimeconfig.json",
    "$guiPublish\KifuwarabeGo2026.Reference.PlayRoomGui.Common.dll",
    "$guiPublish\KifuwarabeGo2026.Reference.MatchRunner.Go.dll",
    "$guiPublish\KifuwarabeGo2026.PlayRoomGui.JsonLines.dll",
    "$guiPublish\KifuwarabeGo2026.Reference.PlayRoomGui.Go.dll",
    "$guiPublish\KifuwarabeGo2026.Reference.PlayRoomGui.Go.MonoGame.dll",
    "$guiPublish\KifuwarabeGo2026.FormalAdapter.Cgos.dll",
    "$guiPublish\KifuwarabeGo2026.FormalAdapter.Gtp.dll",
    "$guiPublish\KifuwarabeGo2026.FormalAdapter.Sgf.dll",
    "$guiPublish\KifuwarabeGo2026.StationeryUI.dll",
    "$guiPublish\KifuwarabeGo2026.Reference.PlayDomain.Go.dll",
    "$guiPublish\Tools\Cgos\KifuwarabeGo2026.Reference.Communication.Cgos.Host.exe",
    "$guiPublish\Tools\Cgos\KifuwarabeGo2026.Reference.Communication.Cgos.Host.dll",
    "$guiPublish\Tools\Cgos\KifuwarabeGo2026.Reference.Communication.Cgos.Host.deps.json",
    "$guiPublish\Tools\Cgos\KifuwarabeGo2026.Reference.Communication.Cgos.Host.runtimeconfig.json",
    "$guiPublish\Tools\Cgos\KifuwarabeGo2026.FormalAdapter.Cgos.dll",
    "$guiPublish\Tools\Cgos\OasisGo.Connectors.Cgos.Gui.Module.dll",
    "$guiPublish\Tools\LobbyEngine\KifuwarabeGo2026.LobbyEngine.JsonLinesHost.exe",
    "$guiPublish\Tools\LobbyEngine\KifuwarabeGo2026.LobbyEngine.JsonLinesHost.dll",
    "$guiPublish\Tools\LobbyEngine\KifuwarabeGo2026.LobbyEngine.JsonLinesHost.deps.json",
    "$guiPublish\Tools\LobbyEngine\KifuwarabeGo2026.LobbyEngine.JsonLinesHost.runtimeconfig.json",
    "$guiPublish\Tools\PlayRoom\BoardEditor\KifuwarabeGo2026.Reference.PlayRoomGui.BoardEditor.JsonLinesHost.exe",
    "$guiPublish\Tools\PlayRoom\BoardEditor\KifuwarabeGo2026.Reference.PlayRoomGui.BoardEditor.JsonLinesHost.dll",
    "$guiPublish\Tools\PlayRoom\BoardEditor\KifuwarabeGo2026.Reference.PlayRoomGui.BoardEditor.JsonLinesHost.deps.json",
    "$guiPublish\Tools\PlayRoom\BoardEditor\KifuwarabeGo2026.Reference.PlayRoomGui.BoardEditor.JsonLinesHost.runtimeconfig.json",
    "$guiPublish\Tools\PlayRoom\Review\KifuwarabeGo2026.Reference.PlayRoomGui.Review.JsonLinesHost.exe",
    "$guiPublish\Tools\PlayRoom\Review\KifuwarabeGo2026.Reference.PlayRoomGui.Review.JsonLinesHost.dll",
    "$guiPublish\Tools\PlayRoom\Review\KifuwarabeGo2026.Reference.PlayRoomGui.Review.JsonLinesHost.deps.json",
    "$guiPublish\Tools\PlayRoom\Review\KifuwarabeGo2026.Reference.PlayRoomGui.Review.JsonLinesHost.runtimeconfig.json",
    "$guiPublish\Tools\PlayRoom\Match\KifuwarabeGo2026.Reference.PlayRoomGui.Match.JsonLinesHost.exe",
    "$guiPublish\Tools\PlayRoom\Match\KifuwarabeGo2026.Reference.PlayRoomGui.Match.JsonLinesHost.dll",
    "$guiPublish\Tools\PlayRoom\Match\KifuwarabeGo2026.Reference.PlayRoomGui.Match.JsonLinesHost.deps.json",
    "$guiPublish\Tools\PlayRoom\Match\KifuwarabeGo2026.Reference.PlayRoomGui.Match.JsonLinesHost.runtimeconfig.json",
    "$guiPublish\Tools\PlaySpace\KifuwarabeGo2026.Reference.PlayRoomEngine.Go.JsonLinesHost.exe",
    "$guiPublish\Tools\PlaySpace\KifuwarabeGo2026.Reference.PlayRoomEngine.Go.JsonLinesHost.dll",
    "$guiPublish\Tools\PlaySpace\KifuwarabeGo2026.Reference.PlayRoomEngine.Go.JsonLinesHost.deps.json",
    "$guiPublish\Tools\PlaySpace\KifuwarabeGo2026.Reference.PlayRoomEngine.Go.JsonLinesHost.runtimeconfig.json",
    "$guiPublish\Tools\PlaySpace\KifuwarabeGo2026.Reference.PlayRoomEngine.Ponnuki.JsonLinesHost.exe",
    "$guiPublish\Tools\PlaySpace\KifuwarabeGo2026.Reference.PlayRoomEngine.Ponnuki.JsonLinesHost.dll",
    "$guiPublish\Tools\PlaySpace\KifuwarabeGo2026.Reference.PlayRoomEngine.Ponnuki.JsonLinesHost.deps.json",
    "$guiPublish\Tools\PlaySpace\KifuwarabeGo2026.Reference.PlayRoomEngine.Ponnuki.JsonLinesHost.runtimeconfig.json",
    "$guiPublish\Tools\PlaySpace\go.playspace.json",
    "$guiPublish\Tools\PlaySpace\ponnuki.playspace.json",
    "$guiPublish\Tools\Conformance\ProtocolS\KifuwarabeGo2026.PlayRoomEngine.Conformance.exe",
    "$guiPublish\Tools\Conformance\ProtocolS\KifuwarabeGo2026.PlayRoomEngine.Conformance.dll",
    "$guiPublish\Tools\Conformance\ProtocolS\Vectors\conformance-vector.schema.json",
    "$guiPublish\Tools\Conformance\ProtocolS\Vectors\playspace-host-manifest.schema.json",
    "$guiPublish\Tools\Conformance\ProtocolS\Samples\Counter\External.PlayRoomEngine.Counter.dll",
    "$guiPublish\Tools\Conformance\ProtocolS\Samples\Counter\counter.playspace.json",
    "$enginePublish\KifuwarabeGo2026.Engine.exe",
    "$enginePublish\KifuwarabeGo2026.Reference.PlayDomain.Go.dll",
    "$enginePublish\KifuwarabeGo2026.FormalAdapter.Gtp.dll",
    "$enginePublish\KifuwarabeGo2026.Reference.PlayerEngine.dll",
    "$enginePublish\KifuwarabeGo2026.Reference.PlayerEngine.Go.Gtp.dll"
)
Assert-FileExists -LiteralPath $requiredPackageFiles

foreach ($packageDirectory in @($launcherPublish, $guiPublish, $enginePublish)) {
    $prefix = $packageDirectory.TrimEnd('\', '/') + [IO.Path]::DirectorySeparatorChar
    $requiredFiles = @($requiredPackageFiles | Where-Object { $_.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase) } |
        ForEach-Object { $_.Substring($prefix.Length).Replace('\', '/') })
    $manifest = [ordered]@{ schemaVersion = 1; requiredFiles = $requiredFiles; requiredDirectories = @() }
    $manifest | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $packageDirectory 'package-manifest.json') -Encoding utf8
}

if (-not $SkipSmokeTests) {
    & (Join-Path $repositoryRoot 'OasisGo/Scripts/Test-PublishedGoPlayRoom.ps1') -PublishDirectory $guiPublish
    Invoke-CheckedCommand -Command dotnet -Arguments @('run', '--project', 'OasisGo/KifuwarabeGo2026.Tests.Reference.MatchRunner.Go\KifuwarabeGo2026.Tests.Reference.MatchRunner.Go.csproj', '-c', 'Release', '--no-build', '--', '--real-host', "$guiPublish\KifuwarabeGo2026.Reference.PlayRoomGui.Go.Windows.dll")
}

$uploads = Join-Path $repositoryRoot 'Uploads'
if (-not (Test-Path -LiteralPath $uploads -PathType Container)) {
    New-Item -ItemType Directory -Path $uploads | Out-Null
}

$assets = @()
$packages = @(
    @{ Name = 'Installer'; Source = $launcherPublish },
    @{ Name = 'Launcher'; Source = $launcherPublish }, # Compatibility for existing update clients.
    @{ Name = 'Gui'; Source = $guiPublish },
    @{ Name = 'GameOasis.Gui'; Source = $guiPublish },
    @{ Name = 'Engine'; Source = $enginePublish }
)

foreach ($package in $packages) {
    $zipPath = Join-Path $uploads "KifuwarabeGo2026.$($package.Name)-v$Version-win-x64.zip"
    $hashPath = "$zipPath.sha256"
    $zipExists = Test-Path -LiteralPath $zipPath -PathType Leaf
    $hashExists = Test-Path -LiteralPath $hashPath -PathType Leaf
    if ($zipExists -or $hashExists) {
        if (-not ($Publish -and $zipExists -and $hashExists)) {
            throw "A release asset already exists; refusing to overwrite it: $zipPath"
        }
        $expectedHash = ((Get-Content -Raw -LiteralPath $hashPath).Trim() -split '\s+')[0]
        $actualHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $zipPath).Hash
        if ($expectedHash -ne $actualHash) {
            throw "Existing SHA-256 file does not match its ZIP: $zipPath"
        }
        $assets += $zipPath, $hashPath
        continue
    }

    Compress-Archive -Path "$($package.Source)\*" -DestinationPath $zipPath -CompressionLevel Optimal
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $zipPath).Hash
    $zipName = Split-Path -Leaf $zipPath
    Set-Content -LiteralPath $hashPath -Value "$hash  $zipName" -Encoding ascii
    $assets += $zipPath, $hashPath
}

Write-Host "Prepared release v$Version"
Get-Item -LiteralPath $assets | Select-Object Name, Length, LastWriteTime
Get-FileHash -Algorithm SHA256 -LiteralPath ($assets | Where-Object { $_ -like '*.zip' })

if (-not $Publish) {
    Write-Host "Assets are ready in $uploads. Re-run with -Publish to create the GitHub release."
    return
}

if (-not (Get-Command gh -ErrorAction SilentlyContinue)) {
    throw 'GitHub CLI (gh) was not found on PATH.'
}
Invoke-CheckedCommand -Command gh -Arguments @('auth', 'status')

# Resolve the current repository name by the same stable ID used by the installer.
$releaseRepositoryId = (Get-Content -Raw -LiteralPath (Join-Path $repositoryRoot 'GameOasis.InstallerEngine/ReleaseRepositoryId.txt')).Trim()
if ($releaseRepositoryId -notmatch '^\d+$') {
    throw 'Game Oasis release repository ID is invalid.'
}
$releaseRepository = (& gh api --hostname github.com "repositories/$releaseRepositoryId" --jq '.full_name')
if ($LASTEXITCODE -ne 0 -or $releaseRepository -notmatch '^[^/\s]+/[^/\s]+$') {
    throw "Unable to resolve Game Oasis release repository ID $releaseRepositoryId."
}

$branch = (git branch --show-current).Trim()
$upstream = (git rev-parse --abbrev-ref --symbolic-full-name '@{u}').Trim()
Invoke-CheckedCommand -Command git -Arguments @('fetch', '--quiet', 'origin', $branch)
$localCommit = (git rev-parse HEAD).Trim()
$upstreamCommit = (git rev-parse $upstream).Trim()
if ($localCommit -ne $upstreamCommit) {
    throw "HEAD ($localCommit) does not match $upstream ($upstreamCommit). Push or synchronize before publishing."
}

$tag = "v$Version"
git rev-parse --verify --quiet "refs/tags/$tag" | Out-Null
if ($LASTEXITCODE -eq 0) {
    throw "Local tag already exists: $tag"
}
$remoteTag = @(git ls-remote --tags origin "refs/tags/$tag" "refs/tags/$tag^{}")
if ($LASTEXITCODE -ne 0) {
    throw "Unable to inspect remote tag: $tag"
}
if ($remoteTag.Count -gt 0) {
    throw "Remote tag already exists: $tag"
}
$previousErrorActionPreference = $ErrorActionPreference
try {
    # A missing release is the expected result. Windows PowerShell 5.1 turns
    # native stderr into an ErrorRecord when ErrorActionPreference is Stop.
    $ErrorActionPreference = 'SilentlyContinue'
    gh release view $tag --repo "github.com/$releaseRepository" 2>$null | Out-Null
    $releaseExists = $LASTEXITCODE -eq 0
}
finally {
    $ErrorActionPreference = $previousErrorActionPreference
}
if ($releaseExists) {
    throw "GitHub release already exists: $tag"
}

if ($Force -or $PSCmdlet.ShouldProcess("GitHub release $tag at $localCommit", 'Create and publish release')) {
    $releaseArguments = @(
        'release', 'create', $tag
    ) + $assets + @(
        '--repo', "github.com/$releaseRepository",
        '--target', $localCommit,
        '--title', "Game Oasis $tag",
        '--notes-file', $ReleaseNotes
    )
    if ($Draft) { $releaseArguments += '--draft' }
    if ($Prerelease) { $releaseArguments += '--prerelease' }
    Invoke-CheckedCommand -Command gh -Arguments $releaseArguments
}
