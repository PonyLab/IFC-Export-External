param([string]$AssetsRoot=$PSScriptRoot)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$source=[Drawing.Image]::FromFile((Join-Path $AssetsRoot 'AppIcon.png'))
$sizes=@(16,20,24,32,40,48,64,128,256)
$frames=@()
try {
 foreach($size in $sizes){
  $bitmap=New-Object Drawing.Bitmap($size,$size)
  $graphics=[Drawing.Graphics]::FromImage($bitmap)
  $stream=New-Object IO.MemoryStream
  try {
   $graphics.Clear([Drawing.Color]::Transparent)
   $graphics.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
   $graphics.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::HighQuality
   $scale=[Math]::Min($size/$source.Width,$size/$source.Height)
   $width=[int][Math]::Round($source.Width*$scale);$height=[int][Math]::Round($source.Height*$scale)
   $graphics.DrawImage($source,[Drawing.Rectangle]::new([int](($size-$width)/2),[int](($size-$height)/2),$width,$height))
   $bitmap.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
   $frames+=,@{Size=$size;Bytes=$stream.ToArray()}
  } finally {$graphics.Dispose();$bitmap.Dispose();$stream.Dispose()}
 }
 $output=[IO.File]::Create((Join-Path $AssetsRoot 'AppIcon.ico'));$writer=New-Object IO.BinaryWriter($output)
 try {
  $writer.Write([UInt16]0);$writer.Write([UInt16]1);$writer.Write([UInt16]$frames.Count)
  $offset=6+16*$frames.Count
  foreach($frame in $frames){$dimension=if($frame.Size -eq 256){0}else{$frame.Size};$writer.Write([byte]$dimension);$writer.Write([byte]$dimension);$writer.Write([byte]0);$writer.Write([byte]0);$writer.Write([UInt16]1);$writer.Write([UInt16]32);$writer.Write([UInt32]$frame.Bytes.Length);$writer.Write([UInt32]$offset);$offset+=$frame.Bytes.Length}
  foreach($frame in $frames){$writer.Write([byte[]]$frame.Bytes)}
 } finally {$writer.Dispose();$output.Dispose()}
} finally {$source.Dispose()}
