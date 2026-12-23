Add-Type -AssemblyName System.Drawing
# The token is the iris. Only the eye outline changes with the system bar.
function Paint-Eye($g,$ink,$size) {
    $path = [Drawing.Drawing2D.GraphicsPath]::new()
    $pen = [Drawing.Pen]::new($ink,[single]15)
    try {
        $g.ScaleTransform($size/256.0,$size/256.0)
        $path.AddBezier(10,128,62,22,194,22,246,128)
        $path.AddBezier(246,128,194,234,62,234,10,128)
        $path.CloseFigure()
        $pen.LineJoin = 'Round'
        $g.DrawPath($pen,$path)
    } finally {
        $g.ResetTransform()
        $pen.Dispose()
        $path.Dispose()
    }
}

# The small sprites keep the highlight and shadow separate at tray resolution.
$coins = @{
    8 = @(
        '..kkkk..'
        '.kwwygk.'
        'kwygggok'
        'kygwggok'
        'kgggggok'
        'kogggork'
        '.koorrk.'
        '..kkkk..'
    )
    10 = @(
        '...kkkk...'
        '.kkwyygkk.'
        '.kwgoogyk.'
        'kwogwyggok'
        'kyowwgggok'
        'kgoyggggok'
        'kgogggggok'
        '.kgoooogk.'
        '.kkgoorkk.'
        '...kkkk...'
    )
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
        $ink = if ($dark) { [Drawing.Brushes]::White } else { [Drawing.Brushes]::Black }
        $g.SmoothingMode = 'AntiAlias'
        $g.PixelOffsetMode = 'Half'
        Paint-Eye $g $ink $size
        $center = $size/2
        $g.SmoothingMode = 'None'
        $sprite = $coins[[Math]::Min(16,[int]($size/2))]
        $step = $size / (2 * $sprite.Count)
        $top = $center - $size/4
        for ($y=0; $y -lt $sprite.Count; $y++) {
            for ($x=0; $x -lt $sprite.Count; $x++) {
                $key = [string]$sprite[$y][$x]
                if ($key -eq '.') { continue }
                $color = [Drawing.ColorTranslator]::FromHtml($palette[$key])
                $pen = [Drawing.SolidBrush]::new($color)
                try {
                    $left = [int][Math]::Round($size/4 + $x*$step)
                    $right = [int][Math]::Round($size/4 + ($x+1)*$step)
                    $upper = [int][Math]::Round($top + $y*$step)
                    $lower = [int][Math]::Round($top + ($y+1)*$step)
                    $g.FillRectangle($pen,$left,$upper,($right-$left),($lower-$upper))
                } finally { $pen.Dispose() }
            }
        }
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
