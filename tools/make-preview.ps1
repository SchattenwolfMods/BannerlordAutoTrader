<#
.SYNOPSIS
    Draws the workshop preview image docs/release/images/preview.png (1280x720, original art, primitives only).
.EXAMPLE
    powershell -NoProfile -File tools\make-preview.ps1
#>
param(
    [string]$OutFile = (Join-Path (Split-Path -Parent $PSScriptRoot) 'docs\release\images\preview.png')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function New-Color([string]$Hex, [int]$Alpha = 255) {
    $c = [Drawing.ColorTranslator]::FromHtml($Hex)
    [Drawing.Color]::FromArgb($Alpha, $c.R, $c.G, $c.B)
}

function New-Brush([string]$Hex, [int]$Alpha = 255) {
    New-Object Drawing.SolidBrush (New-Color $Hex $Alpha)
}

function New-Pen([string]$Hex, [single]$Width, [int]$Alpha = 255) {
    $pen = New-Object Drawing.Pen ((New-Color $Hex $Alpha), $Width)
    $pen.StartCap = [Drawing.Drawing2D.LineCap]::Round
    $pen.EndCap = [Drawing.Drawing2D.LineCap]::Round
    $pen
}

# A coin seen from the side and slightly above: rim, face and an inner ring.
function Add-Coin([single]$X, [single]$Y, [single]$W) {
    $h = $W * 0.36
    $g.FillEllipse((New-Brush '#8a6420'), $X - $W / 2, $Y - $h / 2 + 9, $W, $h)
    $g.FillRectangle((New-Brush '#8a6420'), $X - $W / 2, $Y, $W, 9)
    $g.FillEllipse((New-Brush '#e2b95a'), $X - $W / 2, $Y - $h / 2, $W, $h)
    $g.DrawEllipse((New-Pen '#f6dc92' 2), $X - $W / 2, $Y - $h / 2, $W, $h)
    $g.DrawEllipse((New-Pen '#a97c2c' 2), $X - $W * 0.32, $Y - $h * 0.32, $W * 0.64, $h * 0.64)
}

# One pan hanging on three chains from the end of the beam.
function Add-Pan([single]$X, [single]$Top, [single]$PanY) {
    $chain = New-Pen '#c9a45c' 3
    $g.DrawLine($chain, $X, $Top, $X - 92, $PanY)
    $g.DrawLine($chain, $X, $Top, $X + 92, $PanY)
    $g.DrawLine($chain, $X, $Top, $X, $PanY)
    $g.FillPie((New-Brush '#a67c33'), $X - 105, $PanY - 46, 210, 92, 0, 180)
    $g.FillEllipse((New-Brush '#d7ae58'), $X - 105, $PanY - 13, 210, 26)
    $g.DrawEllipse((New-Pen '#f3d991' 3), $X - 105, $PanY - 13, 210, 26)
    $g.FillEllipse((New-Brush '#d7ae58'), $X - 8, $Top - 8, 16, 16)
}

function Add-Text([string]$Text, [string]$Family, [single]$Size, [Drawing.FontStyle]$Style, [string]$Hex, [single]$CenterX, [single]$Y) {
    $font = New-Object Drawing.Font ($Family, $Size, $Style, [Drawing.GraphicsUnit]::Pixel)
    $format = New-Object Drawing.StringFormat
    $format.Alignment = [Drawing.StringAlignment]::Center
    $g.DrawString($Text, $font, (New-Brush '#000000' 150), [single]($CenterX + 3), [single]($Y + 4), $format)
    $g.DrawString($Text, $font, (New-Brush $Hex), $CenterX, $Y, $format)
    $font.Dispose()
    $format.Dispose()
}

$bitmap = New-Object Drawing.Bitmap (1280, 720, [Drawing.Imaging.PixelFormat]::Format24bppRgb)
$g = [Drawing.Graphics]::FromImage($bitmap)
try {
    $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.TextRenderingHint = [Drawing.Text.TextRenderingHint]::AntiAliasGridFit

    # Dark leather background with a warm glow behind the scales.
    $area = New-Object Drawing.Rectangle (0, 0, 1280, 720)
    $back = New-Object Drawing.Drawing2D.LinearGradientBrush ($area, (New-Color '#2b2118'), (New-Color '#120d09'), 90)
    $g.FillRectangle($back, $area)
    $glowPath = New-Object Drawing.Drawing2D.GraphicsPath
    $glowPath.AddEllipse(190, -40, 900, 640)
    $glow = New-Object Drawing.Drawing2D.PathGradientBrush ($glowPath)
    $glow.CenterColor = New-Color '#8a6a36' 120
    $glow.SurroundColors = [Drawing.Color[]]@((New-Color '#8a6a36' 0))
    $g.FillPath($glow, $glowPath)

    # Double frame with corner diamonds.
    $g.DrawRectangle((New-Pen '#c9a45c' 4), 24, 24, 1231, 671)
    $g.DrawRectangle((New-Pen '#c9a45c' 1.5 150), 38, 38, 1203, 643)
    foreach ($corner in @(@(38, 38), @(1241, 38), @(38, 681), @(1241, 681))) {
        $cx = $corner[0]
        $cy = $corner[1]
        $points = [Drawing.PointF[]]@(
            (New-Object Drawing.PointF ($cx, ($cy - 12))), (New-Object Drawing.PointF (($cx + 12), $cy)),
            (New-Object Drawing.PointF ($cx, ($cy + 12))), (New-Object Drawing.PointF (($cx - 12), $cy)))
        $g.FillPolygon((New-Brush '#e2b95a'), $points)
    }

    # Balance scales: foot, column, level beam and two pans.
    $g.FillEllipse((New-Brush '#000000' 90), 500, 388, 280, 36)
    $g.FillPie((New-Brush '#a67c33'), 540, 374, 200, 64, 180, 180)
    $g.FillRectangle((New-Brush '#d7ae58'), 632, 128, 16, 260)
    $g.DrawLine((New-Pen '#d7ae58' 14), 400, 130, 880, 130)
    $g.FillEllipse((New-Brush '#e2b95a'), 616, 106, 48, 48)
    $g.FillEllipse((New-Brush '#7d5a1e'), 630, 120, 20, 20)
    $g.FillEllipse((New-Brush '#e2b95a'), 627, 76, 26, 26)
    Add-Pan 400 130 298
    Add-Pan 880 130 298

    # Coins in the left pan, a tied sack in the right one.
    foreach ($coin in @(@(362, 288), @(362, 276), @(362, 264), @(438, 288), @(438, 276), @(400, 290), @(400, 278), @(400, 266), @(400, 254))) {
        Add-Coin $coin[0] $coin[1] 52
    }
    $g.FillEllipse((New-Brush '#9c8058'), 834, 224, 92, 74)
    $g.FillPolygon((New-Brush '#9c8058'), [Drawing.PointF[]]@(
            (New-Object Drawing.PointF (862, 236)), (New-Object Drawing.PointF (850, 196)),
            (New-Object Drawing.PointF (880, 208)), (New-Object Drawing.PointF (910, 196)),
            (New-Object Drawing.PointF (898, 236))))
    $g.DrawLine((New-Pen '#5a432a' 7), 862, 228, 898, 228)

    # Loose coins beside the foot.
    foreach ($coin in @(@(196, 404), @(196, 392), @(196, 380), @(258, 408), @(258, 396), @(1022, 408), @(1022, 396), @(1022, 384), @(1022, 372), @(1086, 406))) {
        Add-Coin $coin[0] $coin[1] 62
    }

    Add-Text 'AutoTrader Speed' 'Georgia' 108 ([Drawing.FontStyle]::Bold) '#f2e2bd' 640 450
    $g.DrawLine((New-Pen '#c9a45c' 2), 390, 588, 890, 588)
    Add-Text 'Smart party trading' 'Georgia' 46 ([Drawing.FontStyle]::Italic) '#d9bd82' 640 598
    Add-Text 'by Schattenwolf' 'Georgia' 24 ([Drawing.FontStyle]::Regular) '#a8936a' 1100 638

    $folder = Split-Path -Parent $OutFile
    New-Item -ItemType Directory -Force -Path $folder | Out-Null
    $bitmap.Save($OutFile, [Drawing.Imaging.ImageFormat]::Png)
}
finally {
    $g.Dispose()
    $bitmap.Dispose()
}

$size = (Get-Item -LiteralPath $OutFile).Length
if ($size -ge 1MB) { throw "preview is $size bytes, the limit is below 1 MB" }
Write-Output ('preview written: 1280x720, {0} KB' -f [int]($size / 1KB))
