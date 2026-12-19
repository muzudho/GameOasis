[CmdletBinding()]
param([switch] $IncludeAllInOne, [string] $BuildArtifactsPath)
# Compatibility entry point. The connector package is owned by OasisGo.
& (Join-Path $PSScriptRoot '../OasisGo/Scripts/Publish-CgosConnector.ps1') @PSBoundParameters -GameOasisRoot (Split-Path -Parent $PSScriptRoot)
