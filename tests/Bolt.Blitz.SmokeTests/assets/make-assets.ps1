# Writes the image files ImageTests load (run from any directory with Windows PowerShell 5.1:
#   powershell -ExecutionPolicy Bypass -File tests/Bolt.Blitz.SmokeTests/assets/make-assets.ps1
# ). The files are committed; this script documents and reproduces them. Every file is made here, nothing is downloaded.
# Real Blitz3D (FreeImage) and Bolt (stb_image) both read them.
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'
$dir = $PSScriptRoot

$palette = @{
    'K' = 0x000000; 'W' = 0xFFFFFF; 'r' = 0xFF0000; 'g' = 0x00FF00; 'b' = 0x0000FF
    'm' = 0xFF00FF; 'c' = 0x00FFFF; 'y' = 0xFFFF00; 'o' = 0x804020
}

function New-Bitmap([string[]] $rows) {
    $bmp = New-Object System.Drawing.Bitmap $rows[0].Length, $rows.Length, ([System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
    for ($y = 0; $y -lt $rows.Length; $y++) {
        for ($x = 0; $x -lt $rows[$y].Length; $x++) {
            $bmp.SetPixel($x, $y, [System.Drawing.Color]::FromArgb(0xFF000000 -bor $palette[[string]$rows[$y][$x]]))
        }
    }
    return $bmp
}

function Save([System.Drawing.Bitmap] $bmp, [string] $name, $format) {
    $bmp.Save((Join-Path $dir $name), $format)
    $bmp.Dispose()
}

# 7x5, every colour of the palette, black (the default mask) and magenta pixels inside.
Save (New-Bitmap @(
    'rrggbbm',
    'rKKgKbm',
    'yKmmKcc',
    'ooKWWKo',
    'mmmccyy')) 'pattern.bmp' ([System.Drawing.Imaging.ImageFormat]::Bmp)

# A strip of four 6x5 frames: frame k is filled with r, g, b, y; a white pixel at (0,0), a black (mask) pixel at (k+1,2),
# and k+1 magenta pixels along the bottom row.
$strip = @('', '', '', '', '')
foreach ($k in 0..3) {
    $fill = 'rgby'[$k]
    for ($y = 0; $y -lt 5; $y++) {
        $row = ''
        for ($x = 0; $x -lt 6; $x++) {
            $ch = $fill
            if ($x -eq 0 -and $y -eq 0) { $ch = 'W' }
            if ($x -eq $k + 1 -and $y -eq 2) { $ch = 'K' }
            if ($y -eq 4 -and $x -le $k) { $ch = 'm' }
            $row += $ch
        }
        $strip[$y] += $row
    }
}
Save (New-Bitmap $strip) 'strip.bmp' ([System.Drawing.Imaging.ImageFormat]::Bmp)

# A 20x10 sheet of 6x5 cells: 3 per row (2 white columns left over), 2 rows: cells filled r g b / y c m, each with a
# black pixel at (cell index, 1).
$sheet = @()
for ($y = 0; $y -lt 10; $y++) {
    $row = ''
    for ($x = 0; $x -lt 20; $x++) {
        if ($x -ge 18) { $row += 'W'; continue }
        $cell = [int][math]::Floor($y / 5) * 3 + [int][math]::Floor($x / 6)
        $ch = 'rgbycm'[$cell]
        if (($x % 6) -eq $cell -and ($y % 5) -eq 1) { $ch = 'K' }
        $row += $ch
    }
    $sheet += $row
}
Save (New-Bitmap $sheet) 'sheet.bmp' ([System.Drawing.Imaging.ImageFormat]::Bmp)

# 4x2 PNG with alpha: transparent pixels keep a stored colour (Blitz3D discards alpha and shows it).
$png = New-Object System.Drawing.Bitmap 4, 2, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$cells = @(
    @(0x00FF0000, 0x8000FF00, 0xFF0000FF, 0x00FFFFFF),
    @(0x00000000, 0x00123456, 0x0AFFFF00, 0xFF00FFFF))
for ($y = 0; $y -lt 2; $y++) { for ($x = 0; $x -lt 4; $x++) { $png.SetPixel($x, $y, [System.Drawing.Color]::FromArgb([int]$cells[$y][$x])) } }
Save $png 'alpha.png' ([System.Drawing.Imaging.ImageFormat]::Png)

# 16x16 JPEG in four flat 8x8 quadrants (red, green / blue, white).
$jpg = New-Bitmap ((@('rrrrrrrrgggggggg') * 8) + (@('bbbbbbbbWWWWWWWW') * 8))
$codec = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq 'image/jpeg' }
$params = New-Object System.Drawing.Imaging.EncoderParameters 1
$params.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::Quality), 100L
$jpg.Save((Join-Path $dir 'photo.jpg'), $codec, $params)
$jpg.Dispose()

# Files that are not images: a BMP signature followed by junk, and an empty file.
$junk = [byte[]](0x42, 0x4D) + [byte[]](1..60 | ForEach-Object { ($_ * 37) % 256 })
[System.IO.File]::WriteAllBytes((Join-Path $dir 'corrupt.bmp'), $junk)
[System.IO.File]::WriteAllBytes((Join-Path $dir 'empty.png'), [byte[]]@())

# A BMP header that claims 60000x60000 pixels with no pixel data.
$h = New-Object byte[] 54
$h[0] = 0x42; $h[1] = 0x4D
[BitConverter]::GetBytes([int]54).CopyTo($h, 10)
[BitConverter]::GetBytes([int]40).CopyTo($h, 14)
[BitConverter]::GetBytes([int]60000).CopyTo($h, 18)
[BitConverter]::GetBytes([int]60000).CopyTo($h, 22)
[BitConverter]::GetBytes([int16]1).CopyTo($h, 26)
[BitConverter]::GetBytes([int16]24).CopyTo($h, 28)
[System.IO.File]::WriteAllBytes((Join-Path $dir 'huge.bmp'), $h)
