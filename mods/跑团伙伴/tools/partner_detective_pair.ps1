function Show-DetectiveAction([string]$Key,[int]$Target,[bool]$Field=$false){
    $show=New-FrameEffect $Key $false 1.08
    $show.EffectShows[0].Duration=.80
    $accent=(New-FrameEffect ($Key+'_accent') $false .80).EffectShows[0]
    $accent.DelayTime=if($Field){.24}else{.16}
    if($Field){
        $show.EffectShows[0].PlayCenterPoint=$true
        $show.EffectShows[0].IsGroupCenter=$true
        $accent.PlayCenterPoint=$true
        $accent.IsGroupCenter=$true
    }
    $show.EffectShows+=@($accent)
    @{__type='BattleSkillEvent.PlayEffectShowOption,Assembly-CSharp';TargetType=$Target;
      UseCommonEffect=$false;EffectShow=$show;IsUnBlock=$true}
}

function Write-DetectivePartners {
    $emma=@{
        Id=884105;Key='table_emma';Name='艾玛';Str=40;Con=50;Dex=65;Int=55;Pow=55;Luck=60;Career=1
        Skill=@(40,40,50,60,55,70,60,40,50,30,50,30)
        Bio='年轻的侦探所所长。她用左眼看清那些转瞬即逝的线索。事务所隔壁，是恋恋的花店。'
        Note='预知眼在连续防御时会消耗充能，归零会过热。'
        Flavor='说是预知，其实更像是在瞬间完成了超高强度的计算。'
    }
    $florist=@{
        Id=884106;Key='table_koishi';Name='恋恋';Str=40;Con=45;Dex=50;Int=65;Pow=55;Luck=60;Career=8
        Skill=@(30,30,45,35,50,50,70,70,60,40,35,55)
        Bio='侦探事务所隔壁的花店老板。她擅长护理花草，也替艾玛调配提神的花草。'
        Note='防身烟雾也会影响己方射击。防狼喷雾对神话生物无效。'
        Flavor='我没什么远大的志向，我只想和我爱的人安稳地度过余生。'
    }
    Write-PartnerItem 884181 '便携型手表麻醉枪' 'table_emma_watch' '最大充能 3，新开副本补满。战斗中使用同名行动，每次消耗 1 点。' '她把第三枚细针压进卡槽，再扣上表带。' @() $false $false '护甲超过 2 或属于神话生物的目标免疫昏睡。' 3
    Write-PartnerItem 884182 '侦探必备单框眼镜——左' 'table_emma_monocle' '观察、感知各 +5。' '镜片擦得很干净，镜框内侧却有一道磨痕。' @((New-PartnerAttribute 'RoleSkill' 302 '5');(New-PartnerAttribute 'RoleSkill' 301 '5'))
    Write-PartnerItem 884183 '福尔摩斯同款烟斗' 'table_emma_pipe' '探索用道具。携带恋恋调配的花草，由支持该道具的探索场景调用。' '点燃它，不需要抽，照样可以提神。' @() $false $true
    Write-PartnerItem 884184 '朋友的眼睛（预知眼——左）' 'table_emma_eye' '最大充能 6。战斗中的闪避检定消耗 1 点，获得 2 颗奖励骰。被敌方攻击命中也会消耗 1 点。每轮恢复 1 点，过热时恢复 2 点。' '想让我带上她的眼睛，带着她看遍这个世界。' @() $false $false '充能归零时失去 1D2 理智。过热期间运动、射击、斗殴和闪避各 −10，充满后恢复。' 6
    Write-PartnerItem 884185 '艾玛制防身烟雾弹' 'table_koishi_smoke' '最大充能 2，新开副本补满。制造 3 轮烟雾，全场隐匿奖励 1 颗骰，射击惩罚 1 颗骰。' '“只需轻轻一拉，就会碰的一声放出超多烟雾哦！”' @() $false $false '烟雾同时影响友方和敌方。' 2
    Write-PartnerItem 884186 '艾玛制一次性防狼喷雾' 'table_koishi_spray' '最大充能 1，新开副本补满。人形或普通野兽失去 1 轮主动行动，2 轮行动检定区间 −5。' '“随身带着，我可不希望你遇到危险。”' @() $false $false '神话生物免疫。' 1
    Write-PartnerItem 884187 '花匠的帽子' 'table_koishi_hat' '能工巧匠 +5。' '她照着花店里第一朵雏菊，缝了一枚帽针。' @((New-PartnerAttribute 'RoleSkill' 601 '5')) $true
    Write-PartnerItem 884188 '绣着艾玛卡通画的香囊' 'table_koishi_sachet' '探索中由相应场景调用心理学检定，帮助自己或一名同伴恢复理智。' '针脚细密，绣上去的人却有些歪。' @() $false $true

    Write-PartnerTrait 884191 '侦探界的新星' '观察 +10，已计入初始技能。警察关系与物资补给由相应副本处理。' '“这么隐秘的线索都能被您找到。”'
    Write-PartnerTrait 884192 '加速的时间' '预知眼消耗每点充能使敏捷 +5，最高 90。过热时清空叠加。' '眼睛的功率提高，连时间也像是放慢了。'
    Write-PartnerTrait 884193 '心灵手巧' '能工巧匠检定获得 1 颗奖励骰。' '她常在空闲时捣鼓些奇怪的小玩意。' @((New-PartnerDice 'ExploreSkill' 601 1))
    Write-PartnerTrait 884194 '恋人' '恋恋在队时，检定区间 +5，失去理智后恢复 1 点。探索补救、主动挡刀与离队剧情由副本处理。' '外出以前，她总会先去花店一趟。'
    Write-PartnerTrait 884195 '平淡的生活就很满足' '检定原区间至少 50 时区间 +5，低于 50 时区间 −5。' '我没什么远大的志向。'
    Write-PartnerTrait 884196 '自强不息' '结算成长时，原技能低于 50 的项目可额外成长一次，由副本结算调用。' '我会努力的，让自己不拖大家后腿。'
    Write-PartnerTrait 884197 '花店看板娘' '完成调查后，同队调查员额外恢复 1D4 理智。' '门铃响时，她总愿意抬头笑一笑。'
    Write-PartnerTrait 884198 '草药研究员' '医学 +15，已计入初始技能。' '她能在闻到花香以前认出那株药草。'
    Write-PartnerTrait 884199 '恋人' '艾玛在队时，检定区间 +5，失去理智后恢复 1 点。探索补救、主动挡刀与离队剧情由副本处理。' '雨天的侦探事务所，也能闻见窗边的花香。'

    Write-PartnerStatus 884142 '烟雾' '隐匿获得 1 颗奖励骰，射击获得 1 颗惩罚骰。' 3 @(
        (New-PartnerDice 'ExploreSkill' 203 1);(New-PartnerDice 'ExploreSkill' 102 -1))
    Write-PartnerStatus 884143 '昏睡' '暂时无法在战斗中主动行动。' 3
    Write-PartnerStatus 884144 '喷雾刺激' '暂时无法在战斗中主动行动。' 1
    Write-PartnerStatus 884145 '视野受阻' '行动检定区间 −5。' 2

    foreach($key in 'table_emma_dart','table_koishi_smoke','table_koishi_spray'){
        Write-FrameAnimation ($key+'_charge') 8 .0625 .88
        $scale=if($key -eq 'table_koishi_smoke'){1.72}else{1.34}
        Write-FrameAnimation $key 16 .05 $scale
        Write-FrameAnimation ($key+'_accent') 16 .05 $scale
    }
    Write-FrameAnimation 'table_emma_eye' 16 .045 .78
    Write-FrameAnimation 'table_emma_overheat' 16 .045 .90
    $dart=@((Show-DetectiveAction 'table_emma_dart' 1))
    New-PartnerSpell 884177 'table_emma_dart' '手表麻醉枪' '消耗一枚充能。以 1 颗奖励骰进行射击检定，成功使命中的目标昏睡，持续时间随体质缩短，最多 3 轮。' '失败仍消耗充能。护甲超过 2 或属于神话生物的目标免疫昏睡。' '“看表的人不一定在等时间。”' 2 1 '' '' 102 0 @((Event-Block 5 $dart)) 884181
    $smoke=@((Show-DetectiveAction 'table_koishi_smoke' 3 $true);(Reset-PartnerStatus 884142 2);(Reset-PartnerStatus 884142 3))
    New-PartnerSpell 884178 'table_koishi_smoke' '防身烟雾弹' '消耗一枚充能。烟雾持续 3 轮。全场隐匿奖励 1 颗骰，射击惩罚 1 颗骰。' '开枪以前，先想清楚队友站在哪里。' '“总会有用的，你就拿着吧。”' 3 1 '' '' 0 0 @((Event-Block 5 $smoke)) 884185
    $spray=@((Show-DetectiveAction 'table_koishi_spray' 1))
    New-PartnerSpell 884179 'table_koishi_spray' '一次性防狼喷雾' '消耗一枚充能。人形或普通野兽失去 1 轮主动行动，2 轮行动检定区间 −5。' '神话生物免疫。' '“在你包里，右手边的那一格。”' 2 1 '' '' 0 0 @((Event-Block 5 $spray)) 884186

    $record=New-PartnerRecord $emma
    $record.value.ItemEquipmentBindList.Ids=@(884182)
    $record.value.ItemBagBindList.Ids=@(884181,884183,884184)
    $record.value.Specialist.Ids=@(884191,884192,884193,884194)
    $record.value.Magiclist.Ids=@(884177)
    Write-PartnerProfile $record
    Write-PartnerModel $emma

    $record=New-PartnerRecord $florist
    $record.value.ItemEquipmentBindList.Ids=@(884187)
    $record.value.ItemBagBindList.Ids=@(884185,884186,884188)
    $record.value.Specialist.Ids=@(884195,884196,884197,884198,884199)
    $record.value.Magiclist.Ids=@(884178,884179)
    Write-PartnerProfile $record
    Write-PartnerModel $florist
}
