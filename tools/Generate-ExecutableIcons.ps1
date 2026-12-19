param(
    [string]$RepositoryRoot = (Split-Path -Parent $PSScriptRoot)
)

Add-Type -AssemblyName System.Drawing

function New-IconPng([int]$Size, [scriptblock]$Draw) {
    $bitmap = [System.Drawing.Bitmap]::new($Size, $Size)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $graphics.Clear([System.Drawing.Color]::Transparent)
        & $Draw $graphics $Size
        $stream = [System.IO.MemoryStream]::new()
        $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
        return (, $stream.ToArray())
    }
    finally {
        $graphics.Dispose()
        $bitmap.Dispose()
    }
}

function Write-Ico([string]$Path, [scriptblock]$Draw) {
    $sizes = @(16, 24, 32, 48, 64, 128, 256)
    $images = @($sizes | ForEach-Object { New-IconPng $_ $Draw })
    $stream = [System.IO.File]::Create($Path)
    $writer = [System.IO.BinaryWriter]::new($stream)
    try {
        $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$sizes.Count)
        $offset = 6 + 16 * $sizes.Count
        for ($i = 0; $i -lt $sizes.Count; $i++) {
            $dimension = if ($sizes[$i] -eq 256) { 0 } else { $sizes[$i] }
            $writer.Write([byte]$dimension); $writer.Write([byte]$dimension)
            $writer.Write([byte]0); $writer.Write([byte]0)
            $writer.Write([uint16]1); $writer.Write([uint16]32)
            $writer.Write([uint32]$images[$i].Length); $writer.Write([uint32]$offset)
            $offset += $images[$i].Length
        }
        foreach ($image in $images) { $writer.Write($image) }
    }
    finally {
        $writer.Dispose()
    }
}

$engineDraw = {
    param($g, $s)
    $dark = [System.Drawing.Color]::FromArgb(255, 31, 45, 61)
    $blue = [System.Drawing.Color]::FromArgb(255, 64, 177, 232)
    $face = [System.Drawing.RectangleF]::new($s * 0.12, $s * 0.20, $s * 0.76, $s * 0.66)
    $g.FillRectangle([System.Drawing.SolidBrush]::new($dark), $face)
    $g.DrawRectangle([System.Drawing.Pen]::new($blue, [Math]::Max(1, $s * 0.055)), $face.X, $face.Y, $face.Width, $face.Height)
    $g.DrawLine([System.Drawing.Pen]::new($dark, [Math]::Max(1, $s * 0.055)), $s * 0.5, $s * 0.20, $s * 0.5, $s * 0.08)
    $g.FillEllipse([System.Drawing.SolidBrush]::new($blue), $s * 0.44, $s * 0.035, $s * 0.12, $s * 0.12)
    $eye = $s * 0.15
    $g.FillEllipse([System.Drawing.SolidBrush]::new($blue), $s * 0.27 - $eye / 2, $s * 0.43 - $eye / 2, $eye, $eye)
    $g.FillEllipse([System.Drawing.SolidBrush]::new($blue), $s * 0.73 - $eye / 2, $s * 0.43 - $eye / 2, $eye, $eye)
    $mouthPen = [System.Drawing.Pen]::new($blue, [Math]::Max(1, $s * 0.045))
    $g.DrawLine($mouthPen, $s * 0.29, $s * 0.68, $s * 0.71, $s * 0.68)
    foreach ($x in @(0.40, 0.50, 0.60)) { $g.DrawLine($mouthPen, $s * $x, $s * 0.62, $s * $x, $s * 0.74) }
}

$brandDirectory = Join-Path $RepositoryRoot 'docs\Design\GameOasis-Hotel'
$guiDirectory = Join-Path $RepositoryRoot 'KifuwarabeGo2026.GameOasis.Gui'
Copy-Item -LiteralPath (Join-Path $brandDirectory 'Game-Oasis.ico') -Destination (Join-Path $guiDirectory 'GuiIcon.ico') -Force

# MonoGame DesktopGL reads Icon.bmp from the entry assembly for the window icon.
$shortcut = [System.Drawing.Image]::FromFile((Join-Path $brandDirectory 'shortcut.png'))
try {
    $windowIcon = [System.Drawing.Bitmap]::new($shortcut, 256, 256)
    try {
        $windowIcon.Save((Join-Path $guiDirectory 'Icon.bmp'), [System.Drawing.Imaging.ImageFormat]::Bmp)
    }
    finally {
        $windowIcon.Dispose()
    }
}
finally {
    $shortcut.Dispose()
}

Write-Ico (Join-Path $RepositoryRoot 'OasisGo/KifuwarabeGo2026.Reference.PlayerEngine.Go.Gtp.Host\EngineIcon.ico') $engineDraw
