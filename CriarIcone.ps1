using namespace System.Drawing
using namespace System.Drawing.Drawing2D
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
function Draw-Capsule($x,$y,$w,$h,$r,$a,$b){
 $p=[GraphicsPath]::new()
 $p.AddArc($x,$y,$r,$r,180,90)
 $p.AddArc(($x+$w-$r),$y,$r,$r,270,90)
 $p.AddArc(($x+$w-$r),($y+$h-$r),$r,$r,0,90)
 $p.AddArc($x,($y+$h-$r),$r,$r,90,90)
 $p.CloseFigure()
 $brush=[LinearGradientBrush]::new([Rectangle]::new($x,$y,$w,$h),[ColorTranslator]::FromHtml($a),[ColorTranslator]::FromHtml($b),65.0)
 $g.FillPath($brush,$p)
 $brush.Dispose();$p.Dispose()
}
$src=[Bitmap]::new(1024,1024)
$g=[Graphics]::FromImage($src);$g.ScaleTransform(4,4);$g.SmoothingMode='AntiAlias'
Draw-Capsule 4 4 248 248 128 '#B2E9FF' '#3F559E'
Draw-Capsule 8 8 240 240 120 '#284969' '#0A102D'
Draw-Capsule 42 53 172 40 40 '#E0FDFF' '#42C9FF'
Draw-Capsule 42 109 40 40 40 '#BDFFEE' '#39E4BD'
Draw-Capsule 98 109 116 40 40 '#B7CFFF' '#7283FF'
Draw-Capsule 42 165 116 40 40 '#90EEFF' '#398DFF'
$g.Dispose()
$sizes=16,20,24,32,40,48,64,96,128,256
$writer=[IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\PainelDesktop.ico"))
$writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$sizes.Count)
$offset=6+16*$sizes.Count;$data=@()
foreach($n in $sizes){
 $bm=[Bitmap]::new($n,$n);$g=[Graphics]::FromImage($bm);$g.InterpolationMode='HighQualityBicubic';$g.PixelOffsetMode='Half';$g.DrawImage($src,0,0,$n,$n);$g.Dispose()
 $ms=[IO.MemoryStream]::new();$bm.Save($ms,[Imaging.ImageFormat]::Png);$data+=,($ms.ToArray())
 if($n -eq 256){[IO.File]::WriteAllBytes("$PSScriptRoot\PainelDesktop.png",$ms.ToArray())}
 $writer.Write([byte]($n%256));$writer.Write([byte]($n%256));$writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]32);$writer.Write([uint32]$ms.Length);$writer.Write([uint32]$offset);$offset+=$ms.Length
 $ms.Dispose();$bm.Dispose()
}
foreach($bytes in $data){$writer.Write([byte[]]$bytes)}
$writer.Dispose();$src.Dispose()
