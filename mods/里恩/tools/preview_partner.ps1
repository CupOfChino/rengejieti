param(
    [string]$Ffmpeg=$env:RIEN_FFMPEG,
    [string]$OutFile
)
# 用插件内的高清帧按正式动作表预演，不占用游戏存档。
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
if (!$Ffmpeg) {
    $Ffmpeg=(& python -c "import imageio_ffmpeg;print(imageio_ffmpeg.get_ffmpeg_exe())").Trim()
}
if (!$OutFile) { $OutFile=Join-Path $root '特效预览/里恩伙伴-基础动作.mp4' }
if (Test-Path -LiteralPath $OutFile) {throw '请指定新预览名或先备份上一版'}
Add-Type -AssemblyName System.Drawing
$lib=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/plugins/RienPartner.dll"))
$assets="$root/Project_Depersonal/Assets/Resources"
$part=(Get-Content -LiteralPath "$assets/Config/Game/PartnerData/886101.txt" -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable).Data.value
$model=(Get-Content -LiteralPath "$assets/Config/Game/RoleModel/$($part.RoleModeName).txt" -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable).Data.value
$face=[Drawing.Bitmap]::new("$assets/Texture/HeadIcon/$($part.HeadCoverIcon.Key).png")
$frames=@{}
foreach ($key in $lib.GetManifestResourceNames()) {
    if (!$key.EndsWith('.png')) {continue}
    $stream=$lib.GetManifestResourceStream($key)
    $src=[Drawing.Bitmap]::new($stream)
    $frames[$key]=[Drawing.Bitmap]::new($src)
    $src.Dispose()
    $stream.Dispose()
}
$bg=[Drawing.Bitmap]::new(960,540)
$g=[Drawing.Graphics]::FromImage($bg)
$g.TextRenderingHint='AntiAliasGridFit'
$g.Clear([Drawing.ColorTranslator]::FromHtml('#8C888C'))
function New-RienBrush($Hex) { [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#'+$Hex)) }
$dark=New-RienBrush '171D27'
$muted=New-RienBrush 'A0AFBF'
$white=New-RienBrush 'EEF5FC'
$accent=New-RienBrush '8FD8E8'
$dim=New-RienBrush '344354'
$shadow=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(50,15,12,18))
function New-RienFont($Size,[string]$Weight='Regular'){
    [Drawing.Font]::new('Microsoft YaHei UI',$Size,[Drawing.FontStyle]$Weight,[Drawing.GraphicsUnit]::Pixel)
}
$caption=New-RienFont 16
$main=New-RienFont 21
$title=New-RienFont 34 Bold
$numeral=New-RienFont 21 Bold
$g.FillRectangle($dark,0,0,310,540)
$g.FillRectangle($dim,309,0,1,540)
$g.FillRectangle($accent,30,35,24,2)
$g.DrawString('伙 伴    /    基 础 动 作',$caption,$accent,65,24)
$g.DrawImageUnscaled($face,29,86)
$g.DrawString($part.CharacterName.InputText,$title,$white,108,78)
$g.DrawString($part.CharacterDes.InputText,$caption,$muted,111,127)
$g.FillRectangle($dim,30,175,246,1)
$i=0
foreach ($key in 'Strength','Dexterity','Constitution','Intelligence','WillPower','Luck') {
    $y=193+36*$i
    $g.DrawString(@('力量','敏捷','体质','智力','意志','幸运')[$i],$main,$muted,27,$y)
    $g.DrawString([string]$part[$key],$numeral,$white,245,$y)
    $g.FillRectangle($dim,99,$y+14,122,3)
    $g.FillRectangle($accent,99,$y+14,[int]($part[$key]*1.22),3)
    $i++
}
$g.FillRectangle($dim,30,431,246,1)
$g.DrawString('动作预览    /    原速',$caption,$muted,27,454)
$g.Dispose()
$clips=@(
    @('idle','待机',1),@('walk','移动',3),@('guard','格挡',2),
    @('battle_idle','战斗待机',1),@('attack','普通攻击',2),
    @('gethit','受击',1),@('dodge','闪避',1),@('cast','施法',1),@('idle','待机',1)
)
$total=0
foreach ($c in $clips) { $total+=($model.AnimationList | Where-Object Key -eq $c[0]).SpriteDatas.Count*$c[2] }
$start=[Diagnostics.ProcessStartInfo]::new()
$start.FileName=$Ffmpeg
$start.UseShellExecute=$false
$start.CreateNoWindow=$true
$start.RedirectStandardInput=$true
foreach ($arg in @('-v','error','-threads','1','-filter_threads','1','-f','image2pipe','-framerate','10','-i','pipe:0','-an','-c:v','libx264','-threads','1','-preset','veryfast','-crf','15','-pix_fmt','yuv420p','-movflags','+faststart','-n',$OutFile)) { $start.ArgumentList.Add($arg) }
$proc=[Diagnostics.Process]::Start($start)
$n=0
try {
    foreach ($c in $clips) {
        $clip=$model.AnimationList | Where-Object Key -eq $c[0]
        for($loop=0;$loop -lt $c[2];$loop++) {
            foreach ($step in $clip.SpriteDatas) {
                $frame=[Drawing.Bitmap]::new($bg)
                $draw=[Drawing.Graphics]::FromImage($frame)
                $buf=[IO.MemoryStream]::new()
                try {
                    $draw.TextRenderingHint='AntiAliasGridFit'
                    $draw.InterpolationMode='HighQualityBicubic'
                    $draw.DrawString($c[1],$main,$white,27,480)
                    $draw.FillRectangle($accent,0,536,[int](310*($n+1)/$total),4)
                    $im=$frames['Rien.HD.'+$step.AnimSprite.Key+'.png']
                    $scale=.91
                    $draw.FillEllipse($shadow,558,465,155,18)
                    $draw.DrawImage($im,[Drawing.RectangleF]::new((635-$im.Width*$scale/2),(477-$im.Height*$scale),($im.Width*$scale),($im.Height*$scale)))
                    $frame.Save($buf,[Drawing.Imaging.ImageFormat]::Png)
                    $buf.Position=0
                    $buf.CopyTo($proc.StandardInput.BaseStream)
                    $n++
                } finally { $draw.Dispose(); $frame.Dispose(); $buf.Dispose() }
            }
        }
    }
} finally {
    $proc.StandardInput.Close()
    $proc.WaitForExit()
    foreach($obj in @($face,$bg,$main,$caption,$numeral,$title,$dark,$white,$muted,$accent,$dim,$shadow)+@($frames.Values)) { $obj.Dispose() }
}
if($proc.ExitCode -ne 0 -or $n -ne $total) { throw "导出失败 $n/$total" }
Write-Output "输出 $OutFile $total 帧"
