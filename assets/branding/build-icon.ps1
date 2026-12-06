<#
.SYNOPSIS
    Genera assets/branding/dynamicloud.ico a partir de las formas de icon.svg.

.DESCRIPTION
    Dibuja con GDI+ (System.Drawing) las mismas figuras que icon.svg — cuadrado negro
    redondeado, nube blanca y cápsula negra — en 16, 20, 24, 32, 40, 48, 64, 128 y 256 px,
    y las guarda como PNG dentro de un único .ico. Si cambia icon.svg, actualizar aquí
    las coordenadas y volver a ejecutar:  pwsh assets/branding/build-icon.ps1
#>
param(
    [string]$Output = (Join-Path $PSScriptRoot 'dynamicloud.ico')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function New-RoundedRect([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = 2 * $r
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

function New-Cloud {
    # path de icon.svg: M82 164 C61 164 44 148 44 128 C44 108 60 92 80 92 C84 68 105 52 130 52
    # C155 52 176 67 181 91 C201 92 218 109 218 130 C218 149 202 164 182 164 H82 Z
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $p.AddBezier(82, 164, 61, 164, 44, 148, 44, 128)
    $p.AddBezier(44, 128, 44, 108, 60, 92, 80, 92)
    $p.AddBezier(80, 92, 84, 68, 105, 52, 130, 52)
    $p.AddBezier(130, 52, 155, 52, 176, 67, 181, 91)
    $p.AddBezier(181, 91, 201, 92, 218, 109, 218, 130)
    $p.AddBezier(218, 130, 218, 149, 202, 164, 182, 164)
    $p.AddLine(182, 164, 82, 164)
    $p.CloseFigure()
    return $p
}

function New-Frame([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.ScaleTransform($size / 256.0, $size / 256.0)

    $black = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::Black)
    $white = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::White)
    $g.FillPath($black, (New-RoundedRect 0 0 256 256 64))
    $g.FillPath($white, (New-Cloud))
    $g.FillPath($black, (New-RoundedRect 82 116 92 28 14))
    $g.Dispose()

    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    return , $ms.ToArray()
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$frames = foreach ($s in $sizes) { , (New-Frame $s) }

# Formato ICO: cabecera (6 bytes) + una entrada de 16 bytes por imagen + datos PNG.
$out = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $out
$w.Write([UInt16]0); $w.Write([UInt16]1); $w.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $data = $frames[$i]
    $dim = if ($s -ge 256) { 0 } else { $s }
    $w.Write([byte]$dim); $w.Write([byte]$dim); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([UInt16]1); $w.Write([UInt16]32)
    $w.Write([UInt32]$data.Length); $w.Write([UInt32]$offset)
    $offset += $data.Length
}
foreach ($data in $frames) { $w.Write([byte[]]$data) }
$w.Flush()
[System.IO.File]::WriteAllBytes($Output, $out.ToArray())
Write-Host "Icono generado: $Output ($($out.Length) bytes, $($sizes.Count) tamaños)"
