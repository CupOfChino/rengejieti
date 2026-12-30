# 供 Invoke-HotfixCheck 与离线回归共用。只读官方文件及工坊目录，绝不执行被检查的程序集。
function Get-HotfixStamp($gameRoot,$hotfix) {
    # 更新写入时状态文件可能短暂不可读。监测两个位置，版本校验只选取当前生效的一套。
    $roots=@("$hotfix/code/pc","$gameRoot/Depersonalization-Release_Data/StreamingAssets/HotfixBaseline/pc")
    $files=@("$gameRoot/GameAssembly.dll","$hotfix/hotfix_state.json")+
        @(foreach($root in $roots){
            if(Test-Path -LiteralPath $root -PathType Container){
                Get-ChildItem -LiteralPath $root -File -Filter '*.dll.bytes' | Sort-Object Name | ForEach-Object FullName
            }
        })
    ($files | ForEach-Object { $it=Get-Item -LiteralPath $_; "$($it.FullName) $($it.Length) $($it.LastWriteTimeUtc.Ticks)" }) -join '|'
}

function Read-HotfixState($gameRoot,$hotfix) {
    $before=Get-HotfixStamp $gameRoot $hotfix
    $state=Get-Content -Raw -LiteralPath "$hotfix/hotfix_state.json"|ConvertFrom-Json
    # 4.0.2 新母包的两个构建号均为 0。沿用正式构建的版本校验、五库检查和目录选择。
    $codeRoot=& "$PSScriptRoot/../Resolve-GameCode.ps1" -Game $gameRoot -HotfixRoot $hotfix
    $files=[ordered]@{}
    foreach($it in Get-ChildItem -LiteralPath $codeRoot -File -Filter '*.dll.bytes'|Sort-Object Name){
        $files[$it.Name]=(Get-FileHash -LiteralPath $it.FullName).Hash
    }
    $engine=(Get-FileHash -LiteralPath "$gameRoot/GameAssembly.dll").Hash
    if(!$files['Project.Scripts.Runtime.dll.bytes'] -or $before -cne (Get-HotfixStamp $gameRoot $hotfix)){throw '官方更新仍在写入，请等更新完成'}
    [pscustomobject]@{ State=$state; Engine=$engine; Files=$files; Stamp=$before; CodeRoot=$codeRoot }
}

function Compare-HotfixState($previous,$current) {
    $changes=@(($previous.Files.Keys+$current.Files.Keys) | Sort-Object -Unique | Where-Object { $previous.Files[$_] -ne $current.Files[$_] })
    $kind=if($previous.Engine -ne $current.Engine){'Engine'}
        elseif($changes.Count){'Code'}
        elseif(!$previous.State){'NoResourceBaseline'}
        elseif($previous.State.codeAssetBuildId -ne $current.State.codeAssetBuildId){'CodeId'}
        elseif(($previous.State|ConvertTo-Json -Compress) -cne ($current.State|ConvertTo-Json -Compress)){'Resources'}
        else{'Same'}
    [pscustomobject]@{Kind=$kind; Changed=$changes}
}

function Read-BusCatalog($items,[switch]$WithVergil945) {
    $bus="$items/3854908953/Bus"
    $m=[Mono.Cecil.ModuleDefinition]::ReadModule("$bus/BusCombat.GameEvents.dll.bytes")
    try {
        $c=$m.GetType('BusCombat.Gameplay.Catalog')
        $engine=($c.Fields | Where-Object Name -eq Engine).Constant
        $files=@{}; $rules=@{}; $mods=@{}
        $init=$c.Methods | Where-Object Name -eq '.cctor'
        foreach($op in $init.Body.Instructions){
            if($op.OpCode.Name -ne 'ldstr'){continue}
            $a=$op.Operand.Split('|')
            if($a[0] -eq 'game'){$files.Add($a[1],$a[2])}
            elseif($a[0] -eq 'bus'){$rules.Add($a[1],$a[2])}
            elseif($WithVergil945 -and $a.Count -eq 7 -and $a[0] -ceq 'Vergil945' -and $a[1] -ceq 'ttrpg.vergil945'){$mods.Add($a[1],$a)}
            elseif($a.Count -eq 7 -and $a[1] -match '^\d+$' -and $a[0] -match '^\w+$'){$mods.Add($a[1],$a)}
            else{throw '无法识别的 Catalog 项'}
        }
        if(!$engine -or !$files.Count -or !$rules['bind.tsv'] -or !$mods.Count){throw '缺少 Catalog 校验项'}
        foreach($name in $rules.Keys){
            if($name -notmatch '^[\w.]+$' -or (Get-FileHash -LiteralPath "$bus/$name").Hash -ne $rules[$name]){throw "回调清单不匹配 $name"}
        }
        # 与 BattleRules.Prepare 相同。全集含未发布的跑团伙伴，不能把 bind 行数当实机接入数。
        $selection=0
        foreach($row in $mods.Values){$selection=$selection -bor [int]$row[6]}
        $plan=[Mono.Cecil.ModuleDefinition]::ReadModule("$bus/rules.bytes")
        try {
            $known=@{}
            foreach($method in $plan.GetType('BusCombat.Gameplay.Rules').Methods){$known[$method.Name]=$true}
            $active=0
            foreach($line in [IO.File]::ReadLines("$bus/bind.tsv")){
                $token,$owner,$method,$flags=$line.Split([char]9)
                $set=$selection -band [int]$flags
                if($known["Rule$($token)_$set"]){$active++}
                elseif($set){throw "缺少已选组合规则 $line"}
            }
            if(!$active){throw '组合无可用回调'}
        } finally { $plan.Dispose() }
        [pscustomobject]@{Engine=$engine; Files=$files; Rules=$rules; Modules=$mods; Active=$active; State=$null}
    } finally { $m.Dispose() }
}

function Test-BusCatalog($items,$catalog,$current,[switch]$WithVergil945) {
    if((Compare-HotfixState $catalog $current).Kind -ne 'NoResourceBaseline'){throw '候选与当前引擎或官方代码不匹配'}
    if($WithVergil945){
        if($catalog.Modules.Count -ne 8 -or !$catalog.Modules.ContainsKey('ttrpg.vergil945')){throw '维吉尔开发候选缺项'}
    }elseif($catalog.Modules.Count -ne 7 -or $catalog.Modules.ContainsKey('ttrpg.vergil945')){throw '候选不是七项发布集合'}
    foreach($id in $catalog.Modules.Keys) {
        $name,$number,$entry,$hash,$sites,$size,$bit=$catalog.Modules[$id]
        $leaf="$items/$id/Bus/$name"
        if((Get-FileHash -LiteralPath "$leaf.dll.bytes").Hash -ne $hash -or
           (Get-Item -LiteralPath "$leaf.assets").Length -ne [long]$size -or
           ($sites -ne '-' -and (Get-FileHash -LiteralPath "$leaf.tsv").Hash -ne $sites)){throw "运行件不匹配 $name"}
    }
}

# 对异步回调记录外层完整重载，重找时通过编译器特性定位 MoveNext。其他生成名变化按缺失处理。
function Get-AsyncOwner($method){
    if($method.Name -ne 'MoveNext' -or !$method.DeclaringType.IsNested){return}
    foreach($outer in $method.DeclaringType.DeclaringType.Methods){
        foreach($attr in $outer.CustomAttributes){
            if($attr.AttributeType.FullName -eq 'System.Runtime.CompilerServices.AsyncStateMachineAttribute' -and
               $attr.ConstructorArguments[0].Value.FullName -ceq $method.DeclaringType.FullName){return $outer.FullName}
        }
    }
}

function Read-BusTargets($codeRoot,$items) {
    $m=[Mono.Cecil.ModuleDefinition]::ReadModule("$codeRoot/Project.Scripts.Runtime.dll.bytes")
    try {
        $bus="$items/3854908953/Bus"
        $transforms=@{}
        foreach($line in [IO.File]::ReadLines("$bus/transformed.tsv")){
            $mod,$patch,$token=$line.Split([char]9)
            $transforms[$token]=@($transforms[$token])+"$mod/$patch"
        }
        $seen=@{}
        foreach($line in [IO.File]::ReadLines("$bus/bind.tsv")){
            $token,$owner,$name,$flags=$line.Split([char]9)
            $seen.Add($token,$true)
            $method=$m.LookupToken([int]$token)
            if(!$method -or $method.DeclaringType.FullName -cne $owner.Replace('+','/') -or $method.Name -cne $name){throw "回调与参考代码不一致 $line"}
            [pscustomobject]@{
                Token=$token; Type=$method.DeclaringType.FullName; Signature=$method.FullName; Static=$method.IsStatic
                Async=Get-AsyncOwner $method; Flags=$flags; Patches=(($transforms[$token]|Sort-Object) -join '|').Trim('|')
            }
        }
        foreach($key in $transforms.Keys){if(!$seen[$key]){throw "转换缺少绑定 $key"}}
    } finally { $m.Dispose() }
}

function Compare-BusTargets($targets,$codeRoot) {
    $m=[Mono.Cecil.ModuleDefinition]::ReadModule("$codeRoot/Project.Scripts.Runtime.dll.bytes")
    try {
        # 只对已核验的代码库做完整签名迁移，仍检查唯一性、静态性与候选覆盖。
        $migrations=@{}
        $runtimeHash=(Get-FileHash -LiteralPath "$codeRoot/Project.Scripts.Runtime.dll.bytes").Hash
        if($runtimeHash -in 'CC7BBB0908E864E7B620085C0F1C1A89674DFFF9BF0C284D6C9A4ABF6115E5C3','750CABF48233737B06F91C394A1B570A2EDEDEAF1AEB0F08421FC16224472C59',
            '49447835A0885E16800B9947A409747750078F1E304584BD12DC39783B22FB28'){
            # #526 到 #597、#621 或 #660。两个特质判断分别检查 IsCrazyTrait 与 TraitData.Type，后者仍排除忽略列表。
            $migrations=@{
                'System.Boolean RoleData/<>c::<CheckCrazyTraitState>b__351_0(MOD_Dynamic_Trait)'='System.Boolean RoleData/<>c::<CheckCrazyTraitState>b__353_0(MOD_Dynamic_Trait)'
                'System.Boolean RoleData/<>c__DisplayClass351_0::<CheckCrazyTraitState>b__2(MOD.TraitData)'='System.Boolean RoleData/<>c__DisplayClass353_0::<CheckCrazyTraitState>b__2(MOD.TraitData)'
            }
        }elseif($runtimeHash -in '57643E9B08C9F3BECCE3B38C6A40706797393BEAD84C4559A1E5019D012662F4','9649E6DF409A1859918DE3C8913CB107EA2D80ACAB2B5C4700B1DEB5F488781D'){
            # 4.0.2 安装基线到 #510 或 #526。两个谓词仍分别读取 IsCrazyTrait 和 Type。
            $migrations=@{
                'System.Boolean RoleData/<>c::<CheckCrazyTraitState>b__350_0(MOD_Dynamic_Trait)'='System.Boolean RoleData/<>c::<CheckCrazyTraitState>b__351_0(MOD_Dynamic_Trait)'
                'System.Boolean RoleData/<>c__DisplayClass350_0::<CheckCrazyTraitState>b__2(MOD.TraitData)'='System.Boolean RoleData/<>c__DisplayClass351_0::<CheckCrazyTraitState>b__2(MOD.TraitData)'
            }
        }elseif($runtimeHash -eq '0AFF9BCBA33B17F3D315FB43957149B9561AA516A2F8C77C5452090CCEB3326F'){
            $migrations=@{
                'System.Threading.Tasks.Task UISpecialityInfoElement::SetElement(MOD_Dynamic_Trait,System.Boolean,UnityEngine.UI.ScrollRect)'='System.Threading.Tasks.Task UISpecialityInfoElement::SetElement(MOD_Dynamic_Trait,System.Boolean,UnityEngine.UI.ScrollRect,RoleLibraryData)'
                'System.Boolean RoleData/<>c::<CheckCrazyTraitState>b__341_0(MOD_Dynamic_Trait)'='System.Boolean RoleData/<>c::<CheckCrazyTraitState>b__350_0(MOD_Dynamic_Trait)'
                'System.Boolean RoleData/<>c__DisplayClass341_0::<CheckCrazyTraitState>b__2(MOD.TraitData)'='System.Boolean RoleData/<>c__DisplayClass350_0::<CheckCrazyTraitState>b__2(MOD.TraitData)'
            }
        }
        foreach($old in $targets) {
            $type=$m.GetType($old.Type)
            $sig=$old.Signature
            if($migrations.ContainsKey($sig)){
                $sig=$migrations[$sig]
                $type=$m.GetType(($sig.Split(' ')[1] -split '::')[0])
            }
            if($old.Async) {
                $parent=$m.GetType($old.Type.Substring(0,$old.Type.LastIndexOf('/')))
                $type=$null
                foreach($method in $parent.Methods){
                    if($method.FullName -cne $old.Async){continue}
                    foreach($attr in $method.CustomAttributes){
                        if($attr.AttributeType.FullName -ceq 'System.Runtime.CompilerServices.AsyncStateMachineAttribute'){
                            $type=$m.GetType($attr.ConstructorArguments[0].Value.FullName)
                        }
                    }
                }
                if($type){$sig=$sig.Replace($old.Type,$type.FullName)}
            }
            $match=@(foreach($method in $type.Methods){
                if($method.FullName -ceq $sig -and $method.IsStatic -eq $old.Static){$method}
            })
            $new=$null
            $status=if(!$match.Count){'Missing'}
                elseif($match.Count -gt 1){'Ambiguous'}
                else{
                    $new=[string]$match[0].MetadataToken.ToInt32()
                    if($migrations.ContainsKey($old.Signature)){'Migrated'}elseif($old.Signature -cne $sig){'AsyncRenamed'}elseif($old.Token -ne $new){'Moved'}else{'Same'}
                }
            [pscustomobject]@{Old=$old.Token; New=$new; Status=$status; Prior=$old.Signature; Current=$sig; Flags=$old.Flags; Patches=$old.Patches}
        }
    } finally { $m.Dispose() }
}

function Test-BusCoverage($diff,$targets){
    $byId=@{}
    foreach($row in $targets){$byId.Add($row.Token,$row)}
    foreach($row in $diff){
        if(!$row.New){throw "接口缺失或有歧义 $($row.Prior)"}
        $new=$byId[$row.New]
        if(!$new -or $row.Current -cne $new.Signature -or $row.Flags -ne $new.Flags -or $row.Patches -cne $new.Patches){
            throw "候选未保留原绑定或转换，请人工核对 $($row.Prior)"
        }
    }
}
