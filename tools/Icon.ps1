Add-Type -AssemblyName System.Drawing
# Draw the monitor and pixel coin at native sizes for Windows and macOS.
function Paint-RoundedRect($g,$brush,$x,$y,$w,$h,$r) {
    $path = [Drawing.Drawing2D.GraphicsPath]::new()
    try {
        $d = 2 * $r
        $path.AddArc($x,$y,$d,$d,180,90)
        $path.AddArc(($x+$w-$d),$y,$d,$d,270,90)
        $path.AddArc(($x+$w-$d),($y+$h-$d),$d,$d,0,90)
        $path.AddArc($x,($y+$h-$d),$d,$d,90,90)
        $path.CloseFigure()
        $g.FillPath($brush,$path)
    } finally { $path.Dispose() }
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
        # Snap edges to whole pixels so the tray outline never loses a side.
        $border = [int][Math]::Round($size/16)
        $inset = [int][Math]::Floor($size/64)
        $center = [int][Math]::Round(104*$size/256)
        $height = [int][Math]::Round(184*$size/256)
        $width = $size - 2*$inset
        $start = $center - [int][Math]::Ceiling($height/2)
        $radius = [int][Math]::Round(27*$size/256)
        $leg = [int][Math]::Max(1.0,[Math]::Round(10*$size/256))
        $base = $size - [Math]::Round($size/14) - $border
        $g.FillRectangle($ink,($size/2-$leg),($start+$height-1),(2*$leg),($base-$start-$height+2))
        Paint-RoundedRect $g $ink ($size/4) $base ($size/2) $border ($border/3)
        Paint-RoundedRect $g $ink $inset $start $width $height $radius
        $g.CompositingMode = 'SourceCopy'
        Paint-RoundedRect $g ([Drawing.Brushes]::Transparent) ($inset+$border) ($start+$border) ($width-2*$border) ($height-2*$border) ([Math]::Max(0.5,($radius-$border)))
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
