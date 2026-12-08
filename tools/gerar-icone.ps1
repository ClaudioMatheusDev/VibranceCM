# Gera src/VibranceCM/Assets/vibrancecm.ico (16 a 256 px, PNG dentro do .ico)
# e vibrancecm.png (256 px) para o logo grande da janela, que fica nítido em qualquer escala.
# Uso: pwsh tools/gerar-icone.ps1
Add-Type -AssemblyName System.Drawing

function New-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality

    # Quadrado arredondado com gradiente (rosa -> roxo -> ciano), estilo Windows 11.
    $pad = [math]::Max(1, $size * 0.04)
    $rect = [System.Drawing.RectangleF]::new($pad, $pad, $size - 2 * $pad, $size - 2 * $pad)
    $radius = $rect.Width * 0.24
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $radius * 2
    $path.AddArc($rect.X, $rect.Y, $d, $d, 180, 90)
    $path.AddArc($rect.Right - $d, $rect.Y, $d, $d, 270, 90)
    $path.AddArc($rect.Right - $d, $rect.Bottom - $d, $d, $d, 0, 90)
    $path.AddArc($rect.X, $rect.Bottom - $d, $d, $d, 90, 90)
    $path.CloseFigure()

    $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, ([System.Drawing.Color]::Black), ([System.Drawing.Color]::Black), 45.0
    $blend = New-Object System.Drawing.Drawing2D.ColorBlend 3
    $blend.Colors = @(
        [System.Drawing.Color]::FromArgb(255, 236, 72, 153),   # rosa
        [System.Drawing.Color]::FromArgb(255, 139, 92, 246),   # roxo
        [System.Drawing.Color]::FromArgb(255, 34, 211, 238))   # ciano
    $blend.Positions = @(0.0, 0.5, 1.0)
    $brush.InterpolationColors = $blend
    $g.FillPath($brush, $path)

    # Símbolo de vibrância: círculo branco com metade preenchida (◐).
    $c = $size / 2.0
    $r = $size * 0.25
    $stroke = [math]::Max(1.2, $size * 0.07)
    $circle = [System.Drawing.RectangleF]::new($c - $r, $c - $r, 2 * $r, 2 * $r)
    $white = [System.Drawing.Color]::White
    $g.FillPie((New-Object System.Drawing.SolidBrush $white), $circle, 90, 180)
    $g.DrawEllipse((New-Object System.Drawing.Pen $white, $stroke), $circle)

    $g.Dispose()
    return $bmp
}

$sizes = 16, 20, 24, 32, 48, 64, 256
$pngs = foreach ($s in $sizes) {
    $bmp = New-IconBitmap $s
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    , $ms.ToArray()
}

$out = Join-Path $PSScriptRoot '..\src\VibranceCM\Assets\vibrancecm.ico'
New-Item -ItemType Directory -Force (Split-Path $out) | Out-Null
$fs = [System.IO.File]::Create($out)
$w = New-Object System.IO.BinaryWriter $fs
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)   # ICONDIR
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {                                   # ICONDIRENTRY
    $s = $sizes[$i]; $len = $pngs[$i].Length
    $w.Write([byte]($(if ($s -ge 256) { 0 } else { $s })))
    $w.Write([byte]($(if ($s -ge 256) { 0 } else { $s })))
    $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$len); $w.Write([uint32]$offset)
    $offset += $len
}
foreach ($p in $pngs) { $w.Write($p) }
$w.Dispose()
$png = Join-Path (Split-Path $out) 'vibrancecm.png'
[System.IO.File]::WriteAllBytes($png, $pngs[-1])
"Ícone gerado em $((Resolve-Path $out).Path) e $((Resolve-Path $png).Path)"
