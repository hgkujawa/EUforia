<#
  Zeichnet die Symbole mit der Zahl neuer Benachrichtigungen: tray-1 bis tray-9 und tray-10 ("9+") für den Infobereich,
  overlay-* für die Ecke des Symbols in der Taskleiste. Nur nötig, wenn sich das App-Symbol ändert.
  Aufruf: powershell -File tools/zahlen.ps1
#>
param([string]$Icon = "$PSScriptRoot\..\src\EUforia\Assets\EUforia.ico", [string]$Out = "$PSScriptRoot\..\src\EUforia\Assets\Badge")
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force $Out | Out-Null

# Eine ICO-Datei aus mehreren PNG-Bildern.
function Save-Icon([string]$Path, $Bitmaps) {
    $images = foreach ($b in $Bitmaps) { $m = New-Object IO.MemoryStream; $b.Save($m, [Drawing.Imaging.ImageFormat]::Png); , $m.ToArray() }
    $w = New-Object IO.BinaryWriter([IO.File]::Create($Path))
    $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$images.Count)
    $offset = 6 + 16 * $images.Count
    for ($i = 0; $i -lt $images.Count; $i++) {
        $size = [byte]$Bitmaps[$i].Width
        $w.Write($size); $w.Write($size); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32)
        $w.Write([uint32]$images[$i].Length); $w.Write([uint32]$offset); $offset += $images[$i].Length
    }
    foreach ($image in $images) { $w.Write([byte[]]$image) }
    $w.Dispose()
}

# Das größte Bild der ICO-Datei. System.Drawing.Icon verträgt keine Einträge im PNG-Format.
$bytes = [IO.File]::ReadAllBytes((Resolve-Path $Icon))
$largest = 0..([BitConverter]::ToUInt16($bytes, 4) - 1) | ForEach-Object { $at = 6 + 16 * $_
    [pscustomobject]@{ Width = if ($bytes[$at]) { $bytes[$at] } else { 256 }; Length = [BitConverter]::ToInt32($bytes, $at + 8); Offset = [BitConverter]::ToInt32($bytes, $at + 12) } } |
    Sort-Object Width | Select-Object -Last 1
$source = [Drawing.Image]::FromStream((New-Object IO.MemoryStream(, [byte[]]$bytes[$largest.Offset..($largest.Offset + $largest.Length - 1)])))

function Draw([int]$Size, [string]$Text, [bool]$WithIcon) {
    $b = New-Object Drawing.Bitmap $Size, $Size
    $g = [Drawing.Graphics]::FromImage($b)
    $g.SmoothingMode = 'AntiAlias'; $g.InterpolationMode = 'HighQualityBicubic'
    if ($WithIcon) {
        $g.DrawImage($source, 0, 0, $Size, $Size)
        $h = [math]::Round($Size * 0.66)
    }
    else { $h = $Size }
    $wide = if ($Text.Length -gt 1 -and $WithIcon) { [math]::Round($Size * 0.86) } else { $h }
    $x = $Size - $wide; $y = $Size - $h
    $path = New-Object Drawing.Drawing2D.GraphicsPath
    $path.AddArc($x, $y, $h - 0.5, $h - 0.5, 90, 180); $path.AddArc($x + $wide - $h, $y, $h - 0.5, $h - 0.5, 270, 180); $path.CloseFigure()
    $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(0xD1, 0x34, 0x38))), $path)
    # Die Ziffer als Umriss, damit sie genau in der Mitte sitzt.
    $digits = New-Object Drawing.Drawing2D.GraphicsPath
    $digits.AddString($Text, (New-Object Drawing.FontFamily 'Segoe UI'), 1, 100, (New-Object Drawing.PointF 0, 0), [Drawing.StringFormat]::GenericTypographic)
    $r = $digits.GetBounds()
    $scale = [math]::Min($h * 0.68 / $r.Height, $wide * 0.74 / $r.Width)
    $matrix = New-Object Drawing.Drawing2D.Matrix
    $matrix.Translate($x + $wide / 2 - 0.25, $y + $h / 2 - 0.25); $matrix.Scale($scale, $scale); $matrix.Translate(-$r.X - $r.Width / 2, -$r.Y - $r.Height / 2)
    $digits.Transform($matrix)
    $g.FillPath([Drawing.Brushes]::White, $digits)
    $g.Dispose()
    $b
}

foreach ($n in 1..10) {
    $text = if ($n -gt 9) { '9+' } else { "$n" }
    Save-Icon "$Out\tray-$n.ico" @(16, 20, 24, 32, 40, 48 | ForEach-Object { Draw $_ $text $true })
    Save-Icon "$Out\overlay-$n.ico" @(16, 20, 24, 32, 40, 48 | ForEach-Object { Draw $_ $text $false })
}
