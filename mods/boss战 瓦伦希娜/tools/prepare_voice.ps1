#Requires -Version 7.2
# 不改编辑器音轨和原声。用游戏同一套保音调算法离线生成 Ogg Vorbis。
param([switch]$Check,[string]$FFmpeg)
$ErrorActionPreference='Stop'
$mod=Split-Path -Parent $PSScriptRoot
$sound=Join-Path $mod 'resource/sound'
$algorithm=Join-Path $mod 'src/VoiceTempo.cs'
$source=[IO.File]::ReadAllText($algorithm).Replace([string][char]13,'')
$version=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($source)))
if(!$Check){
    if(!$FFmpeg){
        $cmd=Get-Command ffmpeg -ErrorAction SilentlyContinue
        if($cmd){$FFmpeg=$cmd.Source}
        else{$FFmpeg=python -B -c 'import imageio_ffmpeg;print(imageio_ffmpeg.get_ffmpeg_exe())'}
    }
    if(!$FFmpeg -or !(Test-Path -LiteralPath $FFmpeg -PathType Leaf)){throw '请用 -FFmpeg 指定 ffmpeg.exe'}
    $typeName='BakeVoice'+$version.Substring(0,12)
    if(!(($typeName+'.VoiceTempo') -as [type])){
        Add-Type -TypeDefinition ($source.Replace('namespace ValennaBattle','namespace '+$typeName).Replace('internal static','public static'))
    }
    $tempo=($typeName+'.VoiceTempo') -as [type]
}
function Invoke-VoiceCodec([string[]]$Options,[byte[]]$Pcm){
    $info=[Diagnostics.ProcessStartInfo]::new($FFmpeg)
    $info.UseShellExecute=$false
    $info.CreateNoWindow=$true
    $info.RedirectStandardInput=$true
    $info.RedirectStandardOutput=$true
    foreach($arg in @('-hide_banner','-v','error','-threads','1')+$Options){$info.ArgumentList.Add($arg)}
    $proc=[Diagnostics.Process]::Start($info)
    $data=[IO.MemoryStream]::new()
    try{
        $copy=$proc.StandardOutput.BaseStream.CopyToAsync($data)
        if($Pcm){$proc.StandardInput.BaseStream.Write($Pcm,0,$Pcm.Length)}
        $proc.StandardInput.Close()
        $copy.GetAwaiter().GetResult()|Out-Null
        $proc.WaitForExit()
        if($proc.ExitCode -or !$data.Length){throw "音频编解码失败 $($proc.ExitCode)"}
        return ,$data.ToArray()
    }finally{$data.Dispose();$proc.Dispose()}
}
$seen=@{}
foreach($preset in Get-ChildItem -LiteralPath "$mod/resource/skill-audio" -Filter '*.json' -File){
    foreach($cue in (Get-Content -LiteralPath $preset.FullName -Raw|ConvertFrom-Json).cues){
        $rate=[float]$cue.speed
        if(!$rate -or $rate -eq 1){continue}
        $key=[int][math]::Round($rate*1000)
        $file=$cue.file.Replace('\','/')
        if($file -notmatch '^[^:]+\.ogg$' -or $file -match '(^/|(^|/)\.\.?(/|$)|^预调速/)' -or
            $rate -lt .5 -or $rate -gt 2 -or [math]::Abs($rate*1000-$key) -gt .001){throw "无效预调速参数 $file $rate"}
        if($seen["$key/$file"]){continue}
        $seen["$key/$file"]=$true
        $original=Join-Path $sound $file
        $out=Join-Path $sound "预调速/$key/$file"
        $tag="Valenna-$key-$version-$((Get-FileHash -LiteralPath $original).Hash)"
        $raw=[IO.File]::ReadAllBytes($original)
        $at=[Text.Encoding]::ASCII.GetString($raw,0,80).IndexOf('vorbis')
        if($at -lt 1){throw "预期 Vorbis 原声 $file"}
        $ch=[int]$raw[$at+10]
        $hz=[BitConverter]::ToInt32($raw,$at+11)
        if(!$Check){
            [byte[]]$bytes=Invoke-VoiceCodec -Options @('-i',$original,'-f','f32le','pipe:1')
            $pcm=[float[]]::new($bytes.Length/4)
            [Buffer]::BlockCopy($bytes,0,$pcm,0,$bytes.Length)
            $changed=$tempo::Change($pcm,$ch,$hz,$rate,[Threading.CancellationToken]::None)
            $samples=[byte[]]::new(4*$changed.Length)
            [Buffer]::BlockCopy($changed,0,$samples,0,$samples.Length)
            $opts=@('-f','f32le','-ar',"$hz",'-ac',"$ch",'-i','pipe:0','-c:a','libvorbis','-q:a','8','-metadata',"comment=$tag",'-f','ogg','pipe:1')
            [byte[]]$result=Invoke-VoiceCodec -Options $opts -Pcm $samples
            [void][IO.Directory]::CreateDirectory((Split-Path $out))
            if(Test-Path -LiteralPath $out){
                $prev=Join-Path "$mod/temp/可直接删除" "语速备份-$PID/$key/$file"
                [void][IO.Directory]::CreateDirectory((Split-Path $prev))
                [IO.File]::Copy($out,$prev,$false)
            }
            [IO.File]::WriteAllBytes($out,$result)
        }
        $b=[IO.File]::ReadAllBytes($out)
        $meta=[Text.Encoding]::ASCII.GetString($b,0,[math]::Min($b.Length,2048))
        if(!$meta.StartsWith('OggS') -or !$meta.Contains($tag)){throw "音频缺失或已过期 $file"}
        $pos=$meta.IndexOf('vorbis')
        if($pos -lt 1 -or $b[$pos+10] -ne $ch -or [BitConverter]::ToInt32($b,$pos+11) -ne $hz){throw "声道或采样率不符 $file"}
        $tail=[Text.Encoding]::ASCII.GetString($b).LastIndexOf('OggS',[StringComparison]::Ordinal)
        $end=[Text.Encoding]::ASCII.GetString($raw).LastIndexOf('OggS',[StringComparison]::Ordinal)
        if(!($b[$tail+5] -band 4) -or [math]::Abs([BitConverter]::ToInt64($b,$tail+6)-[BitConverter]::ToInt64($raw,$end+6)/$rate) -gt 2){
            throw "音轨时长与倍率不符 $file"
        }
        Write-Output "$($preset.BaseName) $rate $file"
    }
}
Write-Output "已核对 $($seen.Count) 份预调速录音。"
