# Draws the pictures of the sprites example and the images tutorial into docs/help/sprites, for the code on the help
# pages; the examples have copies in their own media folders (a test compares them: copy a changed picture there too).
# (Run with Windows PowerShell 5.1 from any directory:
#   powershell -ExecutionPolicy Bypass -File tools/ExampleMedia/make-sprites.ps1
# ). The BMP files are committed; this script documents and reproduces them. Original pixel art made for Bolt: plain
# shapes, no smoothing, on black where a sprite is see-through (black is Blitz's default mask colour, so no drawn pixel
# is pure black).
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'
$dir = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\docs\help\sprites'))

function New-Canvas([int] $w, [int] $h, [int] $background) {
    $bmp = New-Object System.Drawing.Bitmap $w, $h, ([System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::None
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half
    $g.Clear((C $background))
    return @($bmp, $g)
}

function C([int] $rgb) { [System.Drawing.Color]::FromArgb(0xFF000000 -bor $rgb) }
function Fill($g, [int] $rgb) { New-Object System.Drawing.SolidBrush (C $rgb) }

function Save($canvas, [string] $name) {
    $canvas[1].Dispose()
    $canvas[0].Save((Join-Path $dir $name), [System.Drawing.Imaging.ImageFormat]::Bmp)
    $canvas[0].Dispose()
}

# tile.bmp, 32x32: a floor tile (dark blue slab, lighter edges, four rivets). Drawn with TileBlock: no mask.
$t = New-Canvas 32 32 0x1C2A44
$g = $t[1]
$g.FillRectangle((Fill $g 0x2C3E60), 0, 0, 32, 2)
$g.FillRectangle((Fill $g 0x2C3E60), 0, 0, 2, 32)
$g.FillRectangle((Fill $g 0x141E30), 0, 30, 32, 2)
$g.FillRectangle((Fill $g 0x141E30), 30, 0, 2, 32)
foreach ($p in @(@(6, 6), @(24, 6), @(6, 24), @(24, 24))) { $g.FillRectangle((Fill $g 0x50648C), $p[0], $p[1], 2, 2) }
Save $t 'tile.bmp'

# ship.bmp, four 32x32 frames side by side: a saucer whose three lights turn round from frame to frame.
$s = New-Canvas 128 32 0x000000
$g = $s[1]
$lights = @(0xFF4040, 0xFFD040, 0x40FF60)
for ($k = 0; $k -lt 4; $k++) {
    $x = $k * 32
    $g.FillEllipse((Fill $g 0x70C8E0), $x + 9, 5, 14, 14)      # dome
    $g.FillEllipse((Fill $g 0xC0F0FF), $x + 12, 7, 5, 5)       # its shine
    $g.FillEllipse((Fill $g 0x8090A8), $x + 1, 13, 30, 12)     # hull
    $g.FillRectangle((Fill $g 0x505A6C), $x + 4, 22, 24, 2)    # hull's shadow
    for ($i = 0; $i -lt 3; $i++) {
        $slot = ($i + $k) % 4                                  # four places along the rim, three lights
        $g.FillRectangle((Fill $g $lights[$i]), $x + 5 + $slot * 6, 17, 4, 3)
    }
}
Save $s 'ship.bmp'

# orb.bmp, 24x24: an orange ball with a highlight.
$o = New-Canvas 24 24 0x000000
$g = $o[1]
$g.FillEllipse((Fill $g 0xC05010), 1, 1, 22, 22)
$g.FillEllipse((Fill $g 0xF08020), 3, 3, 16, 16)
$g.FillEllipse((Fill $g 0xFFD090), 6, 5, 6, 5)
Save $o 'orb.bmp'

# rover.bmp, 32x24: a green rover with two wheels and an antenna.
$r = New-Canvas 32 24 0x000000
$g = $r[1]
$g.FillRectangle((Fill $g 0x40A040), 3, 8, 26, 9)
$g.FillRectangle((Fill $g 0x80E080), 8, 4, 12, 5)
$g.FillRectangle((Fill $g 0xE0E0E0), 24, 1, 1, 7)
$g.FillRectangle((Fill $g 0xFF4040), 23, 0, 3, 2)
$g.FillEllipse((Fill $g 0x303030), 3, 14, 9, 9)
$g.FillEllipse((Fill $g 0x303030), 20, 14, 9, 9)
$g.FillEllipse((Fill $g 0xA0A0A0), 6, 17, 3, 3)
$g.FillEllipse((Fill $g 0xA0A0A0), 23, 17, 3, 3)
Save $r 'rover.bmp'
