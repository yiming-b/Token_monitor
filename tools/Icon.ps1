Add-Type -AssemblyName System.Drawing
# The lens enlarges the token's stepped highlight. Draw the rim last so
# the clipped gold and white pixels meet a smooth circular edge.
function Paint-Magnifier($g,[int]$size,[bool]$dark) {
    $state = $g.Save()
    $clip = [Drawing.Drawing2D.GraphicsPath]::new()
    $ink = [Drawing.ColorTranslator]::FromHtml('#1B1921')
    $rim = if ($size -le 24) { 9.0 } else { 7.6 }
    $pen = [Drawing.Pen]::new($ink,[single]14)
    $brush = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#FFBB1C'))
    try {
        $g.ScaleTransform($size/128.0,$size/128.0)
        $g.SmoothingMode = 'AntiAlias'
        $pen.StartCap = $pen.EndCap = 'Round'
        if ($dark) {
            $pen.Color = [Drawing.Color]::White
            $pen.Width = 19
            $g.DrawLine($pen,77.5,77.5,97.5,97.5)
            $g.FillEllipse([Drawing.Brushes]::White,26.5,26.5,65,65)
        }
        $pen.Color = $ink
        $pen.Width = 14
        $g.DrawLine($pen,77.5,77.5,97.5,97.5)
        $radius = 30 - $rim/2
        $clip.AddEllipse((59-$radius),(59-$radius),(2*$radius),(2*$radius))
        $g.SetClip($clip)
        $g.SmoothingMode = 'None'
        $g.FillRectangle($brush,29,29,60,60)
        $brush.Color = [Drawing.ColorTranslator]::FromHtml('#FFDB54')
        $g.FillRectangle($brush,29,29,60,17)
        $g.FillRectangle($brush,29,46,48,16)
        $g.FillRectangle($brush,29,62,32,16)
        $g.FillRectangle([Drawing.Brushes]::White,29,29,48,17)
        $g.FillRectangle([Drawing.Brushes]::White,29,46,32,16)
        $g.FillRectangle([Drawing.Brushes]::White,29,62,16,16)
        $g.ResetClip()
        $g.SmoothingMode = 'AntiAlias'
        $pen.Width = $rim
        $g.DrawPath($pen,$clip)
    } finally {
        $g.Restore($state)
        $brush.Dispose()
        $pen.Dispose()
        $clip.Dispose()
    }
}

# The small sprites keep the highlight and shadow separate at tray resolution.
$coins = @{
    12 = @(
        '....kkkk....'
        '..kkwyygkk..'
        '.kwyooooygk.'
        '.kwogyyggyk.'
        'kyogywygggok'
        'kyogwwggggok'
        'kgogyggggook'
        'kgoggggggook'
        '.kgoggggook.'
        '.kogoooogrk.'
        '..kkgoorkk..'
        '....kkkk....'
    )
    16 = @(
        '.....kkkkkk.....'
        '...kkwwyyggkk...'
        '..kwwyggggooyk..'
        '.kwyoooooooogyk.'
        '.kyoggyyygggogk.'
        'kwogywwygggggoyk'
        'kyogywwygggggogk'
        'kyogywyggggggogk'
        'kgogyggggggggoek'
        'kgoggggggggggoek'
        'kgogggggggggogek'
        '.koogggggggoggk.'
        '.keogoooooogork.'
        '..kroggggggork..'
        '...kkorrreekk...'
        '.....kkkkkk.....'
    )
}
$palette = @{k='#48251E';r='#AB4312';e='#CB5811';o='#E68008';g='#FFB51B';y='#FFD64B';w='#FFF4A1'}

function New-MonitorIconBytes([int]$size, [bool]$dark) {
    $img = [Drawing.Bitmap]::new($size,$size)
    $g = [Drawing.Graphics]::FromImage($img)
    $stream = [IO.MemoryStream]::new()
    try {
        $g.PixelOffsetMode = 'Half'
        $g.SmoothingMode = 'None'
        $sprite = if ($size -eq 16) { $coins[12] } else { $coins[16] }
        $step = $size * 0.875 / $sprite.Count
        $inset = $size/16
        for ($y=0; $y -lt $sprite.Count; $y++) {
            for ($x=0; $x -lt $sprite.Count; $x++) {
                $key = [string]$sprite[$y][$x]
                if ($key -eq '.') { continue }
                $color = [Drawing.ColorTranslator]::FromHtml($palette[$key])
                $pen = [Drawing.SolidBrush]::new($color)
                try {
                    $left = [int][Math]::Round($inset + $x*$step)
                    $right = [int][Math]::Round($inset + ($x+1)*$step)
                    $upper = [int][Math]::Round($inset + $y*$step)
                    $lower = [int][Math]::Round($inset + ($y+1)*$step)
                    $g.FillRectangle($pen,$left,$upper,($right-$left),($lower-$upper))
                } finally { $pen.Dispose() }
            }
        }
        Paint-Magnifier $g $size $dark
        $img.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
        return ,$stream.ToArray()
    } finally {
        $stream.Dispose()
        $g.Dispose()
        $img.Dispose()
    }
}

[IO.File]::WriteAllBytes("$PSScriptRoot\..\src\Assets\monitor.png",(New-MonitorIconBytes 1024 $false))

$root = "$PSScriptRoot\..\src"
$sizes = @(16,20,24,32,40,48,64,128,256)
foreach ($variant in 'light','dark') {
    $dark = $variant -eq 'dark'
    $file = if ($dark) { "$root\TokenMonitorDark.ico" } else { "$root\TokenMonitor.ico" }
    $icon = [IO.BinaryWriter]::new([IO.File]::Create($file))
    try {
        $icon.Write([uint16]0)
        $icon.Write([uint16]1)
        $icon.Write([uint16]$sizes.Count)
        $offset = 6 + 16 * $sizes.Count
        $frames = @()
        foreach ($size in $sizes) {
            $frame = New-MonitorIconBytes $size $dark
            if ($size -in 20,40) {
                [IO.File]::WriteAllBytes("$root\Assets\tray-$variant-$size.png",$frame)
            }
            $frames += ,$frame
            $icon.Write([byte]($size % 256))
            $icon.Write([byte]($size % 256))
            $icon.Write([uint16]0)
            $icon.Write([uint16]1)
            $icon.Write([uint16]32)
            $icon.Write([int]$frame.Length)
            $icon.Write([int]$offset)
            $offset += $frame.Length
        }
        foreach ($frame in $frames) { $icon.Write([byte[]]$frame) }
    } finally { $icon.Dispose() }
}
