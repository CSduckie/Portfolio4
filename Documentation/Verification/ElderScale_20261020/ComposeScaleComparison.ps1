param([string]$OutputPath = '')

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $OutputPath = Join-Path $PSScriptRoot 'Scale_Comparison.png'
}

# Compose the original captures without cropping, retouching, or changing their aspect ratio.
$canvas = [System.Drawing.Bitmap]::new(2200, 1500)
$graphics = [System.Drawing.Graphics]::FromImage($canvas)
$resources = [System.Collections.Generic.List[System.IDisposable]]::new()
$images = [System.Collections.Generic.List[System.Drawing.Image]]::new()

function New-PageFont([single]$Size, [bool]$Bold = $false) {
    $style = if ($Bold) { [System.Drawing.FontStyle]::Bold } else { [System.Drawing.FontStyle]::Regular }
    $font = [System.Drawing.Font]::new('Microsoft YaHei', $Size, $style, [System.Drawing.GraphicsUnit]::Pixel)
    $resources.Add($font)
    return $font
}
function New-PageBrush([int]$Red, [int]$Green, [int]$Blue) {
    $brush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb($Red, $Green, $Blue))
    $resources.Add($brush)
    return $brush
}
function Draw-PageText([string]$Text, [System.Drawing.Font]$Font, [System.Drawing.Brush]$Brush,
    [single]$X, [single]$Y, [single]$MaxWidth = 2060) {
    $measured = $graphics.MeasureString($Text, $Font)
    if ($measured.Width -gt $MaxWidth -or $X + $measured.Width -gt $canvas.Width -or
        $Y + $measured.Height -gt $canvas.Height) {
        throw "Text exceeds its available area: $Text"
    }
    $graphics.DrawString($Text, $Font, $Brush, $X, $Y)
}
function Draw-CenteredText([string]$Text, [System.Drawing.Font]$Font, [System.Drawing.Brush]$Brush,
    [single]$CenterX, [single]$Y, [single]$MaxWidth) {
    $measured = $graphics.MeasureString($Text, $Font)
    Draw-PageText $Text $Font $Brush ($CenterX - $measured.Width / 2) $Y $MaxWidth
}

try {
    $graphics.Clear([System.Drawing.Color]::FromArgb(248, 249, 252))
    $graphics.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $titleFont = New-PageFont 42 $true
    $subtitleFont = New-PageFont 26
    $labelFont = New-PageFont 30 $true
    $tableFont = New-PageFont 25
    $smallFont = New-PageFont 23
    $ink = New-PageBrush 28 36 53
    $muted = New-PageBrush 86 101 119
    $accent = New-PageBrush 35 103 125
    $tableBackground = New-PageBrush 233 237 244
    $border = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(210, 216, 225), 1)
    $resources.Add($border)

    Draw-PageText 'Level04 尺寸统一 · 同镜头实景对照' $titleFont $ink 70 22
    Draw-PageText '正交镜头 5.6 · 原始画幅 1200 × 675 · 角色世界高度约 1.28 m' $subtitleFont $muted 72 80
    Draw-PageText '截图等比排版；人物站位仅为对照安排。Level02 / Level03 只作参照，未修改。' $smallFont $muted 72 118

    $panels = @(
        @{ File = 'Level02_Scale_Before.png'; Label = 'Level02 参考'; X = 70; LabelY = 151; ImageY = 190 },
        @{ File = 'Level03_Scale_Before.png'; Label = 'Level03 参考'; X = 1170; LabelY = 151; ImageY = 190 },
        @{ File = 'Level04_Scale_Before.png'; Label = 'Level04 调整前'; X = 70; LabelY = 746; ImageY = 785 },
        @{ File = 'Level04_Scale_After.png'; Label = 'Level04 调整后'; X = 1170; LabelY = 746; ImageY = 785 }
    )
    foreach ($panel in $panels) {
        $source = [System.Drawing.Image]::FromFile((Join-Path $PSScriptRoot $panel.File))
        $images.Add($source)
        if ($source.Width -ne 1200 -or $source.Height -ne 675) {
            throw "Unexpected source dimensions for $($panel.File): $($source.Width)x$($source.Height)"
        }
        $labelBrush = if ($panel.File -eq 'Level04_Scale_After.png') { $accent } else { $ink }
        Draw-PageText $panel.Label $labelFont $labelBrush $panel.X $panel.LabelY 960
        # 1200x675 -> 960x540 is exactly 80% in both axes, preserving the complete native image.
        $destination = [System.Drawing.Rectangle]::new($panel.X, $panel.ImageY, 960, 540)
        $graphics.DrawImage($source, $destination, 0, 0, $source.Width, $source.Height, [System.Drawing.GraphicsUnit]::Pixel)
        $graphics.DrawRectangle($border, $panel.X - 1, $panel.ImageY - 1, 962, 542)
    }

    $graphics.FillRectangle($tableBackground, 70, 1347, 2060, 100)
    $columnCenters = @(500, 965, 1430, 1895)
    $headings = @('Level02', 'Level03', 'Level04 调整前', 'Level04 调整后')
    $rises = @('1.56 m', '1.90 m', '2.88 m', '1.80 m')
    $bases = @('1.32–1.56 m', '1.90 m', '2.64–5.20 m', '1.65 m')
    Draw-PageText '普通升高' $tableFont $ink 88 1380 260
    Draw-PageText '基底厚度' $tableFont $ink 88 1412 260
    for ($i = 0; $i -lt 4; $i++) {
        Draw-CenteredText $headings[$i] $tableFont $muted $columnCenters[$i] 1349 450
        Draw-CenteredText $rises[$i] $tableFont $ink $columnCenters[$i] 1380 450
        Draw-CenteredText $bases[$i] $tableFont $ink $columnCenters[$i] 1412 450
    }
    Draw-PageText '角色与镜头均未缩放；本轮统一 Level04 的地形与道具尺寸。' $smallFont $muted 72 1463
    $canvas.Save($OutputPath, [System.Drawing.Imaging.ImageFormat]::Png)
    Write-Output ([System.IO.Path]::GetFullPath($OutputPath))
}
finally {
    foreach ($source in $images) { $source.Dispose() }
    foreach ($resource in $resources) { $resource.Dispose() }
    $graphics.Dispose()
    $canvas.Dispose()
}
