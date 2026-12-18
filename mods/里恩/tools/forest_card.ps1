# 用本地维基保存页的原图排版。仅换美术时手动运行，构建时使用已导出的两张 PNG。
using namespace System.Windows
using namespace System.Windows.Media
using namespace System.Windows.Media.Imaging
param([string]$Wiki, [string]$Output="$PSScriptRoot/../resource/屋顶")
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore,WindowsBase
if(!$Wiki){ $Wiki=(Get-ChildItem "$PSScriptRoot/../../../巴士本地wiki/森罗炎象*_files" -Directory | Select-Object -First 1).FullName }
$Output=(Resolve-Path -LiteralPath $Output).Path
function Read-Art([string]$name) {
    [BitmapFrame]::Create([uri](Join-Path $Wiki $name),[BitmapCreateOptions]::None,[BitmapCacheOption]::OnLoad)
}
function Save-Art([string]$name,$visual,[int]$w,[int]$h) {
    $image=[RenderTargetBitmap]::new($w,$h,96,96,[PixelFormats]::Pbgra32)
    $image.Render($visual)
    $encoder=[PngBitmapEncoder]::new()
    $encoder.Frames.Add([BitmapFrame]::Create($image))
    $file=[IO.File]::Create((Join-Path $Output $name))
    try{$encoder.Save($file)}finally{$file.Dispose()}
    return $image
}
function Paint-Path($shape,$fill,$stroke=$null,$width=1){
    $pen=if($stroke){[Pen]::new($stroke,$width)}
    $dc.DrawGeometry($fill,$pen,[Geometry]::Parse($shape))
}
function Paint-Label($s,$family,$size,$color,$cx,$y) {
    $label=[FormattedText]::new($s,[Globalization.CultureInfo]::InvariantCulture,[FlowDirection]::LeftToRight,
        [Typeface]::new([FontFamily]::new($family),[FontStyles]::Normal,[FontWeights]::Bold,[FontStretches]::Normal),
        $size,$color,1.0)
    $dc.DrawText($label,[Point]::new(($cx-$label.Width/2),$y))
}
$visual=[DrawingVisual]::new()
$dc=$visual.RenderOpen()
$dc.PushClip([Geometry]::Parse('M62 25 H110 L146 60 V127 L83 156 L21 127 V60 Z'))
$dc.DrawRectangle('#190f0b',$null,[Rect]::new(0,0,168,168))
$dc.DrawImage((Read-Art '60px-20401_awaken_profile.png'),[Rect]::new(15,20,138,138))
$dc.Pop()
$dc.DrawImage((Read-Art '80px-Icon_skillFrame_1_1.png'),[Rect]::new(6,0,156,168))
$dc.Close()
$icon=Save-Art '森罗炎象行动.png' $visual 168 168

$visual=[DrawingVisual]::new()
$dc=$visual.RenderOpen()
$gold=[LinearGradientBrush]::new([Color]'#fff1ac',[Color]'#bb7438',90.0)
$gold.GradientStops.Add([GradientStop]::new('#a35a20',0.55))
$gold.GradientStops.Add([GradientStop]::new('#ffca74',0.82))
$body=[LinearGradientBrush]::new([Color]'#392113',[Color]'#0c0605',90.0)
$body.GradientStops.Add([GradientStop]::new('#100907',0.27))
$body.GradientStops.Add([GradientStop]::new('#44160a',0.86))
Paint-Path 'M26 5 H406 L427 26 V598 L399 626 H33 L5 598 V26 Z' $body '#120805' 9
Paint-Path 'M26 5 H406 L427 26 V598 L399 626 H33 L5 598 V26 Z' $null $gold 6
Paint-Path 'M30 14 H402 L417 29 V594 L394 616 H38 L15 594 V29 Z' $null '#c08342' 2
Paint-Path 'M18 65 H414 M30 60 H402' $null '#ba7531' 2
$dc.DrawImage((Read-Art '85px-MainUI_MainDungeon_7_11.png'),[Rect]::new(28,17,116,40))
Paint-Label 'E.G.O' 'Georgia' 26 '#ffe4ab' 349 21
Paint-Path 'M151 38 H281 M201 38 L216 24 L231 38 L216 52 Z' '#311108' $gold 2
Paint-Path 'M209 38 L216 30 L223 38 L216 46 Z' '#ffba54'
$dc.DrawImage((Read-Art '400px-20401_cg.png'),[Rect]::new(16,75,400,390))
foreach($radius in 198,193) {
    $dc.DrawEllipse($null,[Pen]::new($gold,2),[Point]::new(216,270),$radius,($radius-5))
}
foreach($a in 45,135,225,315){
    $dc.PushTransform([RotateTransform]::new($a,216,270))
    Paint-Path 'M165 72 L203 69 L216 57 L229 69 L267 72 L232 74 L216 89 L200 74 Z' '#1c0e08' $gold 2
    Paint-Path 'M209 73 L216 65 L223 73 L216 81 Z' '#ffb452'
    $dc.Pop()
}
Paint-Path 'M16 479 H416 V565 H16 Z' '#260e06' $gold 2
Paint-Path 'M16 484 H416 M16 560 H416' $null '#8f471d' 2
$dc.DrawImage($icon,[Rect]::new(19,460,114,114))
Paint-Label '森罗炎象' 'KaiTi' 62 '#ffdc90' 269 492
Paint-Path 'M52 591 H151 M281 591 H380 M44 591 L52 585 L60 591 L52 597 Z M372 591 L380 585 L388 591 L380 597 Z' $gold $gold 2
$dc.DrawImage((Read-Art '70px-良秀logo.png'),[Rect]::new(163,566,49,49))
Paint-Label '良秀' 'KaiTi' 30 '#ecb46b' 243 575
$dc.Close()
$null=Save-Art '森罗炎象卡.png' $visual 432 632
