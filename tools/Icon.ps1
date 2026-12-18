Add-Type -AssemblyName System.Drawing
# A single 256px PNG inside the ICO is also used by the Mac icon build.
function New-IconBrush([string]$color) {
    [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($color))
}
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
$img = [Drawing.Bitmap]::new(256,256)
$g = [Drawing.Graphics]::FromImage($img)
$navy = New-IconBrush '#10233C'
$mint = New-IconBrush '#54E3C4'
$dark = New-IconBrush '#B86A0F'
$glint = New-IconBrush '#FFEAA2'
$gold = [Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Rectangle]::new(68,42,120,120),
    [Drawing.Color]::FromArgb(255,225,103), [Drawing.Color]::FromArgb(255,161,28), 65.0)
$stream = [IO.MemoryStream]::new()
$icon = [IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\..\src\TokenMonitor.ico"))
try {
    $g.SmoothingMode = "AntiAlias"
    Paint-RoundedRect $g $navy 103 169 50 66 8
    Paint-RoundedRect $g $navy 55 217 146 29 14
    Paint-RoundedRect $g $mint 111 179 34 58 6
    Paint-RoundedRect $g $mint 62 223 132 17 8
    Paint-RoundedRect $g $navy 0 10 256 190 30
    Paint-RoundedRect $g $mint 6 16 244 178 25
    Paint-RoundedRect $g $navy 21 31 214 148 14
    $g.FillEllipse($dark,66,46,124,124)
    $g.FillEllipse($glint,66,40,124,124)
    $g.FillEllipse($gold,73,47,110,110)
    Paint-RoundedRect $g $navy 118 71 20 70 6
    Paint-RoundedRect $g $navy 92 69 72 18 7
    $img.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
    $icon.Write([uint16]0)
    $icon.Write([uint16]1)
    $icon.Write([uint16]1)
    $icon.Write([int]0)
    $icon.Write([uint16]1)
    $icon.Write([uint16]32)
    $icon.Write([int]$stream.Length)
    $icon.Write([int]22)
    $icon.Write($stream.ToArray())
    [IO.File]::WriteAllBytes("$PSScriptRoot\..\src\Assets\monitor.png",$stream.ToArray())
} finally {
    foreach ($obj in @($icon,$stream,$navy,$mint,$dark,$glint,$gold,$g,$img)) { $obj.Dispose() }
}
