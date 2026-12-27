# 一次生成同源的中英文规则与状态编号。技能配置直接使用这份结果。
function New-ValennaRuleBook {
    # 每行「时机~中文~英文」，无时机时省略首列。花括号按状态名精确引用，避免“望”误伤普通句子。
    $timings = @{}
    foreach ($line in @'
55D8EF 战斗开始时 Battle Start
55D8EF 回合开始时 Turn Start
55D8EF 回合结束时 Turn End
55D8EF 使用前 Before Use
55D8EF 使用时 On Use
55D8EF 装备时 On Equip
55D8EF 进入剧本时 On Scenario Entry
55D8EF 获得时 On Gain
79CAD7 对抗时 On Clash
79CAD7 检定时 On Check
FFA15E 攻击前 Before Attack
FFA15E 反击时 On Counter
FFA15E 引爆时 On Burst
FFA15E 消耗时 On Spend
A8E96D 对抗胜利 On Clash Win
A8E96D 命中时 On Hit
A8E96D 消耗加速弹并命中时 On Hit After Spending Ammo
A8E96D 闪避成功时 On Successful Dodge
A8E96D 击杀时 On Kill
A8E96D 攻击后 After Attack
B3F26E 暴击命中时 On Critical Hit
EE827B 对抗失败 On Clash Lose
EE827B 受到攻击时 On Taking an Attack
EE827B 受到致命伤害时 On Lethal Damage
BFA4EB 战斗结束时 Battle End
'@ -split '\r?\n') {
        $color,$zh,$en = $line -split ' ',3
        $timings[$zh] = @("<color=#$color>[$zh]</color> ", "<color=#$color>[$en]</color> ")
    }
    # 公共状态使用框架编号。末段专用望、卢西奥援护、两种决斗和两种猎物必须指向各自的实际说明。
    $terms = @{}
    foreach ($line in @'
104 F35D50 燃烧 Burn
103 E76160 流血 Bleed
97264001 FFA15E 震颤 Tremor
97264002 F35D50 震颤·灼热 Tremor - Scorch
97264003 FFA15E 震颤引爆 Tremor Burst
97264004 EABA6D 攻击强化 Attack Up
97264005 8CD6EB 守护 Protection
97264006 EABA6D 攻击等级提升 Offense Level Up
97264007 8CD6EB 迅捷 Haste
97264008 8CD6EB 束缚 Bind
97264009 EE827B 威力降低 Power Down
97264010 EBC556 呼吸法 Poise
97264013 EE827B 防御等级降低 Defense Level Down
97264017 EE827B 易损 Fragile
97264018 F9CA75 望 Mang
97264023 EE827B 虚弱 Feeble
97264028 8CD6EB 坚守 Steadfast
0 AAC4D2 护甲 Armor
101 D196C7 昏迷 Stun
113 D196C7 魅惑 Charm
128 D196C7 恐惧 Fear
885135 8CD6EB 预知眼 Eye of Precognition
885136 E77167 预知眼·过热 Eye of Precognition - Overheat
885137 79CAD7 加速弹 Acceleration Round
885138 77D1DC 加速的未来 Accelerating Future
885139 E76160 狩猎目标 Game Target
885140 DCA56A 心——瓦伦希娜 Shin (心) - Valencina
885150 D196C7 醉酒 Drunk
97264018 F9CA75 末段望 Mang
885158 77D1DC 瞬间的预知 Momentary Foresight
885159 8CD6EB 不完善的预知眼 Imperfect Eye of Precognition
885160 E77167 不完善的预知眼·过热 Imperfect Eye of Precognition - Overheat
885204 8CD6EB 鲜血护盾 Blood Shield
885208 E76160 首领猎物 Game Target
885331 E76160 决斗高潮 Duel Climax
885332 EE827B 肌腱切断 Severed Tendon
885334 EBC556 逐渐完备的教材 Evolving Manual
885335 8CD6EB 援护防御 Support Defense
885338 E76160 首领决斗 Duel Climax
885431 8CD6EB 鲜血屏障 Blood Barrier
885432 EE827B 高温装置 High Temperature Device
885433 F9CA75 心——猩红视线 Shin — The Red Gaze
'@ -split '\r?\n') {
        $id,$color,$term,$en = $line -split ' ',4
        $zh = switch ($term) {
            '末段望' { '望' }
            '首领猎物' { '狩猎目标' }
            '首领决斗' { '决斗高潮' }
            default { $term }
        }
        $icon = if ($id -ne '0') { "[[buff:$id]]" } else { '' }
        $terms[$term] = @("$icon<color=#$color>$zh</color>", "$icon<color=#$color>$en</color>")
    }
    $terms['引爆震颤'] = @('[[buff:97264003]]引爆<color=#FFA15E>震颤</color>', $terms['震颤引爆'][1])
    $rules = @{}
    . (Join-Path $PSScriptRoot 'rules_skills.ps1')
    . (Join-Path $PSScriptRoot 'rules_traits.ps1')
    . (Join-Path $PSScriptRoot 'rules_items.ps1')

    $book = @{}
    foreach ($key in $rules.Keys) {
        $links = [Collections.Generic.List[int]]::new()
        $rows = @([Collections.Generic.List[string]]::new(), [Collections.Generic.List[string]]::new())
        foreach ($line in $rules[$key] -split '\r?\n') {
            if (!$line.Trim()) { continue }
            $parts = $line.Trim().Split('~')
            $tag = @('','')
            if ($parts.Count -eq 3) {
                $tag = $timings[$parts[0]]
                if (!$tag) { throw "未知时机 $key / $line" }
            } elseif ($parts.Count -ne 2) { throw "双语规则不完整 $key / $line" }
            for ($lang=0; $lang -lt 2; $lang++) {
                $text = [regex]::Replace($parts[$parts.Count-2+$lang], '\{([^{}]+)\}', {
                    param($match)
                    $word = $match.Groups[1].Value
                    if (!$terms.Contains($word)) { throw "未知状态 $key / $word" }
                    $terms[$word][$lang]
                })
                if (!$text.Trim()) { throw "规则为空 $key / $line" }
                $rows[$lang].Add($tag[$lang] + $text)
            }
        }
        $zh = $rows[0] -join "`n"
        $en = $rows[1] -join "`n"
        $icons = '\[\[buff:(\d+)\]\]'
        $a = @([regex]::Matches($zh,$icons) | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
        $b = @([regex]::Matches($en,$icons) | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
        if (($a -join ',') -ne ($b -join ',')) { throw "中英文词条不一致 $key" }
        foreach ($hit in [regex]::Matches($zh,$icons)) {
            $link = [int]$hit.Groups[1].Value
            # 公共望图标相同，但框架通用说明是奖励骰。瓦伦希娜链接末段专属状态，向导在技能内列出本招实际加成。
            if ($link -eq 97264018) {
                if ($key -in 'BattleSkill/885404','BattleSkill/885405') { continue }
                $link = 885154
            }
            if (!$links.Contains($link)) { $links.Add($link) }
        }
        $book[$key] = @{ Zh = $zh; En = $en; Links = $links.ToArray() }
    }
    return $book
}

# 在分配 TarKey 后统一填写正文、物品别名及词条链接。风味原文由主入口最后追加。
function Format-ValennaRules([System.Collections.IDictionary]$Tables, [System.Collections.IDictionary]$Lexicon,
                             [System.Collections.IDictionary]$Book = (New-ValennaRuleBook)) {
    $stats = @{ RuleFields = 0; StyledFields = 0; BuffLinks = 0 }
    function Set-RuleField($field, [string]$key) {
        $ref = $field.TarKey
        $rule = $Book[$key]
        if (!$ref -or !$Lexicon.Contains($ref) -or !$rule) { throw "规则字段或词条缺失 $key / $ref" }
        foreach ($link in $rule.Links) {
            if (!$links.Contains($link)) { $links.Add($link) }
        }
        $stats.RuleFields++
        if ($field.InputText -cne $rule.Zh -or $Lexicon[$ref].en -cne $rule.En) { $stats.StyledFields++ }
        $field.InputText = $rule.Zh
        $Lexicon[$ref].zh = $rule.Zh
        $Lexicon[$ref].en = $rule.En
    }

    foreach ($entry in $Tables.GetEnumerator()) {
        if ($entry.Key -notmatch '/Game/(Trait|Buff|Item|MythicalItem|BattleSkill)/(885\d{3})\.txt$') { continue }
        $kind = $Matches[1]
        $number = $Matches[2]
        $row = $entry.Value.Data.value
        $links = [Collections.Generic.List[int]]::new()
        switch ($kind) {
            'Trait' { Set-RuleField $row.Localization_Des "Trait/$number" }
            'Buff' { Set-RuleField $row.Des "Buff/$number" }
            'BattleSkill' { Set-RuleField $row.Description "BattleSkill/$number" }
            'MythicalItem' { Set-RuleField $row.Localization_Effct "MythicalItem/$number" }
            'Item' {
                Set-RuleField $row.ItemEffectDes "Item/$number"
                Set-RuleField $row.EquipmentConfigData.OverrideDesc "Equip/$number"
                if ($Book["Use/$number"]) { Set-RuleField $row.ConfigData[0].OverrideDesc "Use/$number" }
            }
        }
        if ($row.Contains('BuffsLink')) {
            # 武器的附带效果仍可从向导的技能页查阅。
            if ($kind -eq 'BattleSkill' -and [int]$number -in 885401..885405) { $links.Add(885432) }
            $stats.BuffLinks += $links.Count
            $row.BuffsLink = $links.ToArray()
        }
    }
    return $stats
}
