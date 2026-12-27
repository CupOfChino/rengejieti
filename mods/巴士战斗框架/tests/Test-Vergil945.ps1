#Requires -Version 7.2
# 在独立 pwsh 进程运行。只读本地开发候选，使用 Cecil 解析元数据，不执行游戏程序集。
param([Parameter(Mandatory)][string]$Candidate,[string]$Game='E:/SteamLibrary/steamapps/common/Depersonalization')
$ErrorActionPreference='Stop'
$Candidate=(Get-Item -LiteralPath $Candidate).FullName
$framework=(Get-Item $PSScriptRoot).Parent.FullName
$source=(Get-Item "$framework/../维吉尔").FullName
$items="$Candidate/pack/items"
$root="$items/ttrpg.vergil945"
$bus="$items/3854908953/Bus"
$dll="$root/Bus/Vergil945.dll.bytes"
Add-Type -Path "$Candidate/rules/Mono.Cecil.dll"
. "$framework/IL2CPP/Workshop/Hotfix.Runtime.ps1"
$catalog=Read-BusCatalog $items -WithVergil945
$hot=Read-HotfixState $Game "$env:USERPROFILE/AppData/LocalLow/MeowNature/Depersonalization-Release/HotfixUpdate"
Test-BusCatalog $items $catalog $hot -WithVergil945
$row=$catalog.Modules['ttrpg.vergil945']
if($row[2] -cne 'Vergil945.Plugin' -or $row[4] -ne '-' -or $row[6] -ne '0' -or $catalog.Modules.ContainsKey('0')){
    throw '维吉尔开发清单异常'
}
if((Get-FileHash $dll).Hash -ne (Get-FileHash "$Candidate/game/Vergil945.dll").Hash){throw '采集回调与打包所用的程序集不同'}
& pwsh -NoProfile -File "$source/tests/targets.ps1" -Candidate $Candidate -Dll $dll -Game $Game
if($LASTEXITCODE){throw '维吉尔补丁参数签名检查失败'}

# 既要核对原始签名，也要在最终包中查找真正绑定的令牌，特别是被改写的 BusCombat。
$hooks=@(Import-Csv "$Candidate/check/refs.csv" | Where-Object Mod -eq '维吉尔')
$classes=@($hooks.Patch | ForEach-Object {($_ -split '::')[0]} | Sort-Object -Unique)
$targets=@($hooks.Signature | Sort-Object -Unique)
if($classes.Count -lt 36 -or !($targets -match ' BusCombat\.StatusDice::Bonus\(')){throw '维吉尔补丁采集不完整'}
$gearTargets=@{
    Enter='GameNetRoleTrigger::EnterModule(Game.BattleRole,System.Object[])'
    Load='GameWorld::Install(BaseWorldCreateInfo)'
    Skills='RoleData::FreshBattleSkill(System.Collections.Generic.List`1<System.Int32>)'
}
foreach($key in $gearTargets.Keys){
    $hook=@($hooks | Where-Object Patch -ceq "Vergil945.Gear/$($key)::Postfix")
    if($hook.Count -ne 1 -or $hook[0].Signature -cne "System.Threading.Tasks.Task $($gearTargets[$key])"){
        throw "维吉尔装备回调缺失或签名变化 $key"
    }
}
$map=@{}
foreach($file in "$bus/applied.tsv","$bus/BusCombat.tsv"){
    foreach($line in [IO.File]::ReadLines($file)){
        $fields=$line.Split([char]9)
        if($fields[7] -cin $targets){$map.Add($fields[7],$fields)}
    }
}
$rules=[Mono.Cecil.ModuleDefinition]::ReadModule("$bus/rules.bytes")
$combat=[Mono.Cecil.ModuleDefinition]::ReadModule("$bus/BusCombat.dll.bytes")
$plugin=[Mono.Cecil.ModuleDefinition]::ReadModule($dll)
$slots=[Mono.Cecil.ModuleDefinition]::ReadModule("$items/3813306323/Bus/DuoActionSlot.dll.bytes")
try{
    $entry=$plugin.GetType($row[2])
    $meta=$entry.CustomAttributes | Where-Object {$_.AttributeType.FullName -ceq 'BepInEx.BepInPlugin'}
    if($meta.ConstructorArguments[0].Value -cne $row[1]){throw '插件 GUID 与开发标识不一致'}
    foreach($hook in $hooks){
        $owner,$method=$hook.Patch -split '::'
        if($method -cnotin $plugin.GetType($owner).Methods.Name){throw "缺少回调 $($hook.Patch)"}
    }
    $awake=($entry.Methods | Where-Object Name -ceq Awake).Body.Instructions.Operand
    foreach($call in 'get_Location','PatchAll','Slots'){
        if($call -cnotin $awake.Name){throw "维吉尔初始化缺少 $call"}
    }
    # Awake 将 CreateProfile 的返回值交给 BusApi.Register。牌组与伙伴神话槽都在该配置中登记。
    $profile=$entry.Methods | Where-Object Name -ceq CreateProfile
    if(!$profile -or $profile.FullName -cnotin $awake.FullName -or
        'System.IDisposable BusCombat.BusApi::Register(System.String,BusCombat.BusProfile)' -cnotin $awake.FullName -or
        'System.Void Vergil945.Investigator::Start(System.String)' -cnotin $awake.FullName){throw '维吉尔配置或调查员入口没有接入 Awake'}
    $calls=$profile.Body.Instructions.Operand | Where-Object {$_.DeclaringType.FullName -ceq 'BusCombat.BusProfile'}
    if('Vergil945.Battle/Entry::Postfix' -cnotin $hooks.Patch -or
        !$combat.GetType('BusCombat.BattleClash/Execute') -or
        !$combat.GetType('BusCombat.CoinClash') -or
        !(Select-String -LiteralPath "$bus/applied.tsv" -SimpleMatch 'BattleActiveBehaviorData' | Where-Object Line -Match 'DiceCheckProcess')){
        throw '开发包缺少试战入口或框架检定回调'
    }
    foreach($call in 'BindHand','LockPartnerMythicalItem','ClashBattle','ClashAttack'){
        if($call -cnotin $calls.Name){throw "维吉尔配置缺少 $call"}
    }
    $late=($entry.Methods | Where-Object Name -ceq LateUpdate).Body.Instructions.Operand
    if('System.Void Vergil945.Film::Tick()' -cnotin $late.FullName){throw 'LateUpdate 未调用 Film.Tick'}
    $api=$slots.GetType('DuoActionSlot.ExtraActionSlotApi')
    $signatures=@('System.Int32 GetEditingIndex(Game.BattleRole)','System.Int32 GetSlotCount(Game.BattleRole)',
        'BattleActiveBehaviorData GetSlotData(Game.BattleRole,System.Int32)',
        'System.Void RegisterSlotCountProvider(System.String,System.Func`2<Game.BattleRole,System.Int32>)',
        'System.Void UnregisterSlotCountProvider(System.String)')
    $public=@($api.Methods | Where-Object {$_.IsStatic -and $_.IsPublic} | ForEach-Object {$_.FullName.Replace($api.FullName+'::','')})
    foreach($s in $signatures){if($s -cnotin $public){throw "多行动槽接口变化 $s"}}
    $allowed=@('BusCombat','BusCombat.GameEvents')
    foreach($ref in $plugin.AssemblyReferences.Name){
        if($ref -notin $allowed -and $ref -in @($catalog.Modules.Values|ForEach-Object {$_[0]})){throw "维吉尔意外依赖 $ref"}
    }
    $masks=@{}
    foreach($line in [IO.File]::ReadLines("$bus/bind.tsv")){
        $fields=$line.Split([char]9)
        $masks.Add($fields[0],[int]$fields[3])
    }
    $known=$rules.GetType('BusCombat.Gameplay.Rules').Methods.Name
    # 覆盖仅框架、与两款角色模组及箭头的所有组合。多槽、自定义心和背景都不占转换位。
    foreach($signature in $targets){
        $site=$map[$signature]
        if(!$site){throw "回调未绑定 $signature"}
        $token=$site[6]
        if($site[0] -eq 'BusCombat.dll'){
            if($combat.LookupToken([int]$token).FullName -cne $signature){throw "框架回调令牌不匹配 $signature"}
        }else{
            if($site[0] -ne 'Project.Scripts.Runtime.dll' -or !$masks.ContainsKey($token)){throw "缺少游戏绑定 $signature"}
            for($flags=1;$flags -le 15;$flags+=2){
                $set=$flags -band $masks[$token]
                if("Rule$($token)_$set" -cnotin $known){throw "组合 $flags 缺少 $signature"}
            }
        }
    }
}finally{foreach($m in $rules,$combat,$plugin,$slots){$m.Dispose()}}
Write-Host "维吉尔 $($classes.Count) 类、$($hooks.Count) 个回调方法、$($targets.Count) 个目标，八组规则均匹配。"

# 接待战的旧向导编号及素材仍归瓦伦希娜。检查实际打包文件，包括分镜按相对路径读取的音效。
$native="$root/Bus/ShinNative.bytes"
if((Get-FileHash -LiteralPath $native).Hash -ne (Get-FileHash -LiteralPath "$items/3801085814/Bus/ShinNative.bytes").Hash){
    throw '独立维导双层心光与原版数据不匹配'
}
$files=1
foreach($dir in 'Project_Depersonal','resource/skills','resource/vfx/vergilius','resource/sound/维吉里乌斯','resource/sound/生死局/维吉里乌斯','resource/sound/蜚蠊皇帝'){
    $paths=[IO.Directory]::GetFiles("$source/$dir",'*','AllDirectories')
    if(!$paths.Length){throw "缺少维吉尔素材 $dir"}
    foreach($path in $paths){
        $rel=[IO.Path]::GetRelativePath($source,$path)
        if($rel.Replace('\','/') -match '^resource/vfx/vergilius/glow/xin_glow_[0-9]{2}\.png$'){
            if(Test-Path -LiteralPath "$root/$rel"){throw "开发包仍含旧心光 $rel"}
            continue
        }
        if((Get-FileHash -LiteralPath $path).Hash -ne (Get-FileHash -LiteralPath "$root/$rel").Hash){throw "素材不匹配 $rel"}
        $files++
    }
}
if([IO.Directory]::GetFiles($root,'*','AllDirectories').Length -ne $files+4){throw '开发包存在未登记的文件'}
foreach($scene in Get-ChildItem "$root/resource/skills" -File -Filter '*.json' | Where-Object BaseName -ne words){
    foreach($cue in (Get-Content -LiteralPath $scene.FullName -Raw|ConvertFrom-Json).cues){
        if(!$cue.file -or $cue.file.Contains('..') -or !(Test-Path -LiteralPath "$root/resource/sound/$($cue.file)" -PathType Leaf)){throw "音轨引用缺失 $($cue.file)"}
    }
}
$cfg='Project_Depersonal/Assets/Resources/Config/Game'
foreach($file in Get-ChildItem "$root/$cfg" -Recurse -File -Filter '*.txt'){
    $key=[IO.Path]::GetRelativePath("$root/$cfg",$file.FullName)
    if($file.BaseName -match '^8854' -or (Test-Path -LiteralPath "$items/3845388588/$cfg/$key")){throw "维吉尔与瓦伦希娜数据表重名 $key"}
}
$trial="$root/$cfg"+"Modules"
$info=(Get-Content -Raw -LiteralPath "$trial/VG945TRIAL/ModuleForm.txt"|ConvertFrom-Json).Module.value
$room=(Get-Content -Raw -LiteralPath "$trial/VG945TRIAL/Room/VG945LOBBY.txt"|ConvertFrom-Json).Room.value
$arena=(Get-Content -Raw -LiteralPath "$trial/ZHANDOUCHANGJING/Room/VG945ARENA.txt"|ConvertFrom-Json).Room.value
$enemy=(Get-Content -Raw -LiteralPath "$root/$cfg/Charator/887480.txt"|ConvertFrom-Json).Data.value
$skill=(Get-Content -Raw -LiteralPath "$root/$cfg/BattleSkill/887481.txt"|ConvertFrom-Json).Data.value
$model=(Get-Content -Raw -LiteralPath "$root/$cfg/RoleModel/vg945_spar.txt"|ConvertFrom-Json).Data.value
if($info.ModuleKey -cne 'VG945TRIAL' -or $info.IsLock -or !$info.Stages[0].Rooms[0].IsBornRoom -or
    $info.Stages[0].Rooms[0].DataKey -cne 'VG945LOBBY' -or $room.RoomKey -cne 'VG945LOBBY' -or
    $room.DefaultBattleScene -cne 'VG945ARENA' -or $arena.RoomKey -cne 'VG945ARENA' -or
    $enemy.CharacterId -ne 887480 -or $enemy.RoleModeName -cne $model.ModelName -or
    $skill.Id -ne 887481 -or $skill.Id -notin $enemy.CharacterSkillList.Ids -or !$skill.NeedDice){
    throw '试战剧本、房间、敌人、模型或攻击配置不匹配'
}
Write-Host "试战入口、检定与演练敌人配置通过。维吉尔 $files 个外置文件与源工程一致。"
