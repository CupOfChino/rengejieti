function Assert-GameClosed {
    if(Get-Process -Name Depersonalization-Release -ErrorAction SilentlyContinue){throw '请先正常退出游戏，未切换运行件'}
}

# 仅更新已有的同名 Bus 文件。表、Uploader、玩家配置、外置素材和其它订阅都不纳入写入范围。
function Get-LocalChanges($source,$destination,$catalog){
    foreach($id in $catalog.Modules.Keys | Sort-Object {$_ -eq '3854908953'}){
        $name=$catalog.Modules[$id][0]
        $allow=@("$name.assets","$name.dll.bytes","$name.tsv","BusEnable.$name.dll")
        if($id -eq '3854908953'){$allow+=@('BusCombat.Loader.dll','BusCombat.GameEvents.dll.bytes')+$catalog.Rules.Keys}
        foreach($root in $source,$destination){
            foreach($path in "$root/$id","$root/$id/Bus"){
                if((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint){throw "条目为链接，停止 $path"}
            }
        }
        foreach($file in Get-ChildItem -LiteralPath "$source/$id/Bus" -Force){
            $key="$id/Bus/$($file.Name)"
            $to=Get-Item -LiteralPath "$destination/$key"
            # 原版心光随自定义心独立分发。热更只核对该资源，不能借此替换任意外置素材。
            $shin=$id -eq '3801085814' -and $name -ceq 'XinEditor' -and $file.Name -ceq 'ShinNative.bytes'
            if((!$shin -and $file.Name -cnotin $allow) -or $file.PSIsContainer -or $to.PSIsContainer -or
                (($file.Attributes -bor $to.Attributes) -band [IO.FileAttributes]::ReparsePoint)){throw "不支持的运行文件 $key"}
            $old=(Get-FileHash -LiteralPath $to.FullName).Hash
            $new=(Get-FileHash -LiteralPath $file.FullName).Hash
            if($shin -and $old -ne $new){throw "原版心光与候选不一致，请先通过 Steam 同步自定义心 $key"}
            if($old -ne $new){[pscustomobject]@{Path=$key; Old=$old; New=$new}}
        }
    }
}

function Copy-LocalChanges($work,$source,$destination,$changes){
    ConvertTo-Json -InputObject @($changes) | Set-Content -LiteralPath "$work/changes.json"
    foreach($file in $changes){
        $rel=$file.Path
        [void][IO.Directory]::CreateDirectory((Split-Path "$work/backup/$rel"))
        Copy-Item -LiteralPath "$destination/$rel" -Destination "$work/backup/$rel"
        if((Get-FileHash -LiteralPath "$work/backup/$rel").Hash -ne $file.Old){throw "备份不符 $rel"}
    }
    Assert-GameClosed
    foreach($file in $changes){
        $rel=$file.Path
        if((Get-FileHash -LiteralPath "$destination/$rel").Hash -ne $file.Old){throw "订阅已变化 $rel"}
        Copy-Item -LiteralPath "$source/$rel" -Destination "$destination/$rel" -Force
        if((Get-FileHash -LiteralPath "$destination/$rel").Hash -ne $file.New){throw "复制失败 $rel"}
    }
}

function Restore-LocalChanges($work,$destination,$changes){
    Assert-GameClosed
    foreach($file in $changes){
        $rel=$file.Path
        $actual=(Get-FileHash -LiteralPath "$destination/$rel").Hash
        if($actual -eq $file.Old){continue}
        if($actual -ne $file.New -or (Get-FileHash -LiteralPath "$work/backup/$rel").Hash -ne $file.Old){
            Write-Warning "其他进程改写了 $rel，保留备份待核对"
            continue
        }
        Copy-Item -LiteralPath "$work/backup/$rel" -Destination "$destination/$rel" -Force
        if((Get-FileHash -LiteralPath "$destination/$rel").Hash -ne $file.Old){throw "还原失败 $rel"}
    }
}

function Test-MenuLog($text,$state,$catalog,$workshop,[switch]$Closed){
    $build=[int]$state.buildId
    $code=[int]$state.codeAssetBuildId
    if($text -match '(?m)^\[BusWorkshop\].*(失败|无法|异常|Exception|需要同时启用|errors=[1-9]|pending=[1-9])'){throw "框架报错 $($Matches[0])"}
    if($text -notmatch "(?m)^\[HotfixRuntimeEntry\] 热更层初始化完成 .*BuildId=#$build, CodeAssetBuildId=#$code\)"){throw '热更版本与日志不符'}
    foreach($id in $catalog.Modules.Keys){
        $name=$catalog.Modules[$id][0]
        $path=[regex]::Escape([IO.Path]::GetFullPath("$workshop/$id").Replace('\','/'))
        if($text.Replace('\','/') -notmatch "(?m)^\[BusWorkshop\] $name 来自 $path/?\s*$"){throw "未从预期工坊目录加载 $name"}
    }
    if($text -notmatch "(?m)^\[BusWorkshop\] 单机战斗方法已接入 $($catalog.Active)\s*$"){throw '接入方法数量与订阅组合不符'}
    $status='modules=7 hooks=([1-9]\d*) invocations=(\d+) errors=0 pending=0 transforms=\d+'
    if($text -notmatch "(?m)^\[BusWorkshop\] 已启动 $status\b"){throw '七项回调未就绪'}
    $hooks=$Matches[1]
    $calls=[int]$Matches[2]
    if($text -notmatch '(?s)\[存档加载\] 大厅模组与角色准备完成.*?总加载时间[:：]\s*(\d+)ms'){throw '尚未完成大厅加载'}
    $ms=$Matches[1]
    if($text -notmatch '(?m)^\[BusInterlude\] 标题 采样 [1-9]\d* 帧'){throw '尚无标题画面采样'}
    $endHooks=$null
    if($Closed){
        # 读表后还会新增动态注册，退出时不能减少，且应观察到实际调用。
        if($text -notmatch "(?m)^\[BusWorkshop\] 停止 $status\b" -or [int]$Matches[1] -lt [int]$hooks -or [int]$Matches[2] -le $calls){throw '退出记录或实际回调次数异常'}
        $endHooks=[int]$Matches[1]
        $calls=[int]$Matches[2]
    }
    [pscustomobject]@{Resources=$build; Code=$code; Modules=7; Active=$catalog.Active; Hooks=[int]$hooks; EndHooks=$endHooks; Calls=$calls; LoadMs=[int]$ms; Closed=$Closed.IsPresent}
}

function Test-MenuReady([string]$text){
    # 首次启动时 Unity 可能刚创建空日志。Get-Content 的空管道不能用连续 -notmatch 排除。
    return ($text -match '总加载时间[:：]' -and $text -match '\[BusWorkshop\] 已启动' -and $text -match '\[BusInterlude\] 标题 采样')
}

function Invoke-MenuTest($work,$gameRoot,$state,$catalog,$workshop,$timeout,$hold){
    Assert-GameClosed
    if(!(Get-Process -Name steam -ErrorAction SilentlyContinue)){throw '请先登录 Steam'}
    Add-Type -TypeDefinition @'
using System;
using System.Text;
using System.Runtime.InteropServices;
public static class BusMenuWindow {
    private delegate bool Callback(IntPtr handle, IntPtr arg);
    [DllImport("user32.dll")] static extern bool EnumWindows(Callback cb, IntPtr arg);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder name,int count);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h,int msg,IntPtr w,IntPtr l);
    public static bool Find(uint id, bool close) {
        bool found=false;
        EnumWindows((h,arg)=>{
            GetWindowThreadProcessId(h, out uint pid);
            if(pid!=id) return true;
            var name=new StringBuilder(128);
            GetClassName(h,name,128);
            if(name.ToString()!="UnityWndClass") return true;
            found=close ? PostMessageW(h,16,IntPtr.Zero,IntPtr.Zero) : SetWindowPos(h,(IntPtr)1,0,0,0,0,0x53);
            return !found;
        },IntPtr.Zero);
        return found;
    }
}
'@
    $log="$work/menu.log"
    if(Test-Path -LiteralPath $log){throw '日志必须为本次启动单独创建'}
    $env:SteamAppId=$env:SteamGameId='1477070'
    $proc=Start-Process -FilePath "$gameRoot/Depersonalization-Release.exe" -WorkingDirectory $gameRoot -WindowStyle Hidden -ArgumentList ('-logFile "'+$log+'" -screen-fullscreen 0 -screen-width 960 -screen-height 540 -force-d3d11 -silent-crashes') -PassThru
    $proc.Id | Set-Content -LiteralPath "$work/menu.pid"
    Write-Host "后台启动 PID $($proc.Id)，日志 $log"
    $watch=[Diagnostics.Stopwatch]::StartNew()
    $shown=$false
    $result=$null
    try{
        while(!$proc.HasExited -and $watch.Elapsed.TotalSeconds -lt $timeout){
            Start-Sleep -Seconds 3
            if(!$shown){$shown=[BusMenuWindow]::Find($proc.Id,$false)}
            if(!(Test-Path -LiteralPath $log)){continue}
            $text=Get-Content -LiteralPath $log -Raw
            if($text -match '(?m)^\[BusWorkshop\].*(无法开通|启动失败)'){throw $Matches[0]}
            if(!(Test-MenuReady $text)){continue}
            $result=Test-MenuLog $text $state $catalog $workshop
            Write-Host "大厅加载完成，等待 $hold 秒后正常退出"
            Start-Sleep -Seconds $hold
            if($proc.HasExited){throw '主菜单停留时游戏自行退出'}
            break
        }
        if(!$result){throw '未到达主菜单或游戏提前退出，请检查本次日志及官方更新提示'}
    } catch {
        Write-Warning "主菜单验收中断，退出前的错误为 $($_.Exception.Message)"
        throw
    } finally {
        try{
            if(!$proc.HasExited){
                [void][BusMenuWindow]::Find($proc.Id,$true)
                if(!$proc.WaitForExit(45000)){throw '游戏尚未退出，未强制关闭。保留备份待检查'}
            }
        } finally { $proc.Dispose() }
    }
    Test-MenuLog (Get-Content -LiteralPath $log -Raw) $state $catalog $workshop -Closed
}
