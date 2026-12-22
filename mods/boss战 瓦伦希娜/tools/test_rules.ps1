#Requires -Version 7.2
# 只读。用发布所用的双语生成器在内存里重排，与已交付的表、词库及特质阅读页逐项比对。
$ErrorActionPreference = 'Stop'
$mod = Split-Path $PSScriptRoot -Parent
$game = Join-Path $mod 'Project_Depersonal/Assets/Resources/Config/Game'
$tables = [ordered]@{}
$original = @{}
$traitIds = @()
foreach ($kind in 'BattleSkill','Buff','Trait','Item','MythicalItem') {
    foreach ($file in Get-ChildItem -LiteralPath "$game/$kind" -File -Filter '885*.txt') {
        $path = "Assets/Resources/Config/Game/$kind/$($file.Name)"
        $record = Get-Content -LiteralPath $file.FullName -Raw | ConvertFrom-Json -AsHashtable
        $tables[$path] = $record
        $original[$path] = $record.Data.value | ConvertTo-Json -Compress -Depth 64
        if ($kind -eq 'Trait') { $traitIds += [int]$file.BaseName }
    }
}
$plugin = Get-Content -LiteralPath "$mod/src/ValennaPlugin.cs" -Raw
$pages = [regex]::Match($plugin,'(?s)foreach\s*\(int trait in new\[\]\s*\{([\d,\s]+)\}\)\s*profile\.TraitPages\.Add\(trait,').Groups[1].Value
$ids = @([regex]::Matches($pages, '\d+') | ForEach-Object { [int]$_.Value })
if (!$ids.Count -or (Compare-Object ($traitIds | Sort-Object) ($ids | Sort-Object))) { throw '特质阅读页与配置表不符或重复登记' }

$raw = Get-Content -LiteralPath "$mod/resource/localization.json" -Raw
$lexicon = $raw | ConvertFrom-Json -AsHashtable
$old = $raw | ConvertFrom-Json -AsHashtable
. "$PSScriptRoot/format_rules.ps1"
$stats = Format-ValennaRules $tables $lexicon
. "$PSScriptRoot/flavor.ps1"
foreach ($pair in $tables.GetEnumerator()) {
    $row = $pair.Value.Data.value
    if (($row | ConvertTo-Json -Compress -Depth 64) -cne $original[$pair.Key]) { throw "请重新生成说明或链接 $($pair.Key)" }
    if ($pair.Key -match '/Trait/\d+\.txt$') {
        # 双栏阅读器只为紧贴六位色词名的标签生成可点击链接。
        $body = ($row.Localization_Des.InputText -split '<color=#B48559>')[0]
        $tokens = [regex]::Matches($body, '\[\[buff:(\d+)\]\]<color=#[0-9A-Fa-f]{6}>[^<]+</color>')
        if ($tokens.Count -ne [regex]::Matches($body, '\[\[buff:').Count) { throw "特质词条无法点击 $($pair.Key)" }
        foreach ($token in $tokens) {
            if ([int]$token.Groups[1].Value -notin $row.BuffsLink) { throw "特质右栏未登记 $($pair.Key) $token" }
        }
    }
    foreach ($id in $row.BuffsLink) {
        if ($id -in 101,103,104,113,128) { continue }
        $dir = if ($id -in 97264001..97264028) { "$mod/../巴士战斗框架/Project_Depersonal/Assets/Resources/Config/Game" } else { $game }
        if (!(Test-Path -LiteralPath "$dir/Buff/$id.txt")) { throw "关联状态缺失 $($pair.Key) $id" }
    }
}
$hits = @{121=2;122=2;123=3;124=2;125=2;126=3;127=3;128=4;129=5;301=2;302=3;303=3;304=4;305=2;306=1;401=3;402=3;403=3;404=3;405=4}
$roman = 'I','II','III','IV','V'
$checked = 0
foreach ($key in $lexicon.Keys) {
    if ($key -notmatch '^valenna\.(?:lucio\.)?(BattleSkill|Buff|Trait|Item|MythicalItem)\.885(\d{3})\.(.+)$') { continue }
    $kind,$id,$field = $Matches[1],[int]$Matches[2],$Matches[3]
    if ($field -notin 'Description','Des','ItemEffectDes','EquipmentConfigData.OverrideDesc','ConfigData.0.OverrideDesc',
        'Localization_Effct','Effects','Equipment','Use' -and !($kind -eq 'Trait' -and $field -eq 'Localization_Des')) { continue }
    $checked++
    foreach ($lang in 'zh','en') {
        $value = $lexicon[$key][$lang]
        if (!$value -or $value -cne $old[$key][$lang]) { throw "词库与生成源不符 $key $lang" }
        $text = ($value -split '<color=#B48559>')[0]
        $plain = $text -replace '<[^>]+>', ''
        if ($plain -cmatch '[\u2060\u2063\u2064]|【[IVX]+】|\dD\d|最多|最高|至少|精神值|原版|暗骰|扣费|「望」|伤害骰(?:子?威力)?\+|(?:每|本)段伤害\+\d+(?![\d%])|[{}]') { throw "旧格式 $key $lang $($Matches[0])" }
        if ($text -match '(?m)^\[(?!\[)' -or $text -match '\[\[buff:\d+\]\]\[\[') { throw "时机缺颜色或重复图标 $key $lang" }
        if ($kind -eq 'MythicalItem' -and $text.Contains('[[')) { throw "神话摘要包含图标 $key" }
        if ($kind -eq 'BattleSkill') {
            if ($id -eq 129 -and $lang -eq 'zh' -and !$plain.Contains('每段额外掷1颗伤害骰')) { throw '处置须写明额外投骰' }
            if ($id -in 401..405 -and $lang -eq 'zh' -and !$plain.Contains('每段伤害骰点数+1')) { throw '向导加值应为点数' }
            $stages = @([regex]::Matches($text,'\[\[stage:([^\]]+)\]\]') | ForEach-Object { $_.Groups[1].Value })
            $n = [int]$hits[$id]
            if ($stages.Count -ne $n -or ($n -and ($stages -join ',') -cne ($roman[0..($n-1)] -join ','))) { throw "技能段数或次序错误 $key $lang" }
            if ($id -eq 128 -and ([regex]::Matches($text,'\[(消耗加速弹并命中时|On Hit After Spending Ammo)\]')).Count -ne 3) { throw "解象耗弹条目缺失 $lang" }
        }
    }
}
if ($checked -ne $stats.RuleFields) { throw "规则总数不匹配 $checked / $($stats.RuleFields)" }
"通过 $($tables.Count) 张表、$checked 条双语规则、$($stats.BuffLinks) 条状态链接与 $($ids.Count) 个特质阅读页登记。"
