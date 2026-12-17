function Write-LilyScissors {
    $record=Read-Data (Join-Path $GameTables 'Item/5014.txt')
    $item=$record.value
    $item.ItemId=884171
    $item.UniqueKey=$null
    $item.ItemName=Text-Data '自己的剪刀'
    $item.ItemDes=Text-Data '她攒了半年钱才买下它。每一次开合，她都听得出自己的东西是什么声音。'
    $item.ItemEffectDes=Text-Data '单手近战武器，使用斗殴检定，基础伤害 1D4。'
    $item.IconPath=$null
    $item.IconPathReference=Asset-Ref 1004 'table_lily_scissors'
    $item.IsBindCharacter=$true
    $item.IsCantDisboard=$true
    $item.MythicalId=0
    $item.EditorSheetKey=$null
    foreach($key in 'GetItemOpts','EndingOpts','Terms','BuffsLink','ItemStaticAffixList','ItemDynamicAffixList','ItemAttrValue'){$item[$key]=@()}
    $weapon=$item.EquipmentConfigData
    $weapon.InfoDatas=@()
    $weapon.Arrts=@()
    $weapon.Skills=@()
    $weapon.CheckSkill=101
    $weapon.AttackCount=1
    $weapon.ContinuousAttackCount=1
    $weapon.NeedReloadEffect=$false
    $weapon.Damage.Value='1D4'
    $weapon.Damage.DB_Bonus=0
    $weapon.Damage.AddAttrs=@()
    $weapon.Damage.UseCommonEffect=$true
    $weapon.Damage.CommonEffectId=1
    Write-Table 'Item' '884171' $record
}

function Write-SecondWavePartners {
    $lily=@{
        Id=884103;Key='table_lily';Name='莉莉';Str=55;Con=60;Dex=55;Int=55;Pow=60;Luck=50;Career=6;WalkSpeed=1.125
        Skill=@(40,20,50,60,60,55,40,45,25,5,45,25)
        Bio='多洛莉丝庄园的女仆。她记得蔷薇岬的每一条后廊，也记得小棠在家等她。'
        Note='两位想守护的人都在队伍时，斗殴检定区间 +10。'
        Flavor='她认得每一把锁，也记得哪一扇门永远不该再关上。'
    }
    $xiaotang=@{
        Id=884104;Key='table_xiaotang';Name='小棠';Str=35;Con=45;Dex=60;Int=60;Pow=45;Luck=55;Career=8
        Skill=@(15,15,40,40,50,45,45,50,45,5,70,20)
        Bio='多洛莉丝庄园的女仆，负责针线和衣物整理。她曾在北街的布行做学徒，记得线头藏在哪里，也记得账本上每一笔往来。'
        Note='莉莉在队伍时，意志检定得到 1 颗奖励骰。莉莉缺席时，意志检定区间 −5。'
        Flavor='等姐姐回来，她就把走线最整齐的那一段给姐姐看。'
    }

    Write-LilyScissors
    Write-PartnerItem 884172 '翻面围裙' 'table_lily_apron' '莉莉的侍女围裙，磨白的那面朝外。' '红带早已剪断，围裙还能继续用。' @() $true
    Write-PartnerItem 884173 '剪断的红丝带' 'table_lily_ribbon' '莉莉贴身收着的一小截红带。' '她没扔。留着，为了记得。' @() $false $true
    Write-PartnerItem 884174 '针线包' 'table_xiaotang_sewing' '顶针、小剪刀、粗细针和几卷线。' '走歪的线可以拆掉重缝。' @() $false $true
    Write-PartnerItem 884175 '缺口的瓷杯' 'table_xiaotang_cup' '杯沿有一块旧豁口。' '认准杯口另一边，仍然可以好好喝一杯热茶。' @() $false $true
    Write-PartnerItem 884176 '旧账簿' 'table_xiaotang_ledger' '记录了永昌布行旧日往来的账簿。' '她一页页抄出来，错账另起一行。' @() $false $true

    Write-PartnerTrait 884162 '院里的手' '熟知蔷薇岬的作息、后廊与门锁。该处的侦察、潜行与开锁由副本场景调用奖励骰。' '她能凭记忆画出那里的每一条后廊。'
    Write-PartnerTrait 884163 '熬药的舌头' '能辨认被下药的饮食，熟悉镇静和致敏两种「甜水」的配料。可在支持这些原料的副本里使用。' '她尝得出甜味里多了什么。'
    Write-PartnerTrait 884164 '陪睡的草席' '幽闭空间里也能安静守夜。夜间警戒与感知检定区间 +10，由副本的夜间检定调用。' '她习惯了在脚步声停下以前不睡。'
    Write-PartnerTrait 884165 '不会再松手' '多洛莉丝或小棠在战斗队伍中时，意志检定获得 1 颗奖励骰。两人同时在队时，斗殴检定区间 +10。' '“这一次我自己来开门。”'
    Write-PartnerTrait 884166 '布行学徒' '能工巧匠检定获得 1 颗奖励骰。夹层、暗袋与衣装改制由副本配方处理。' '她能把一件穿旧的衣裳缝成另外一副样子。' @((New-PartnerDice 'ExploreSkill' 601 1))
    Write-PartnerTrait 884167 '会记账的小脑子' '看过的名册、账页和数字可以凭记忆复述。' '她记得是哪一天、谁欠了多少线钱。'
    Write-PartnerTrait 884168 '什么都不知道' '战斗中受恐惧时，若莉莉或多洛莉丝在队，先尝试由她们安抚。副本中的惊叫与安抚由场景处理。' '她只当姐姐一直在给贵人做工。' @() '安抚失败，恐惧照常生效。'
    Write-PartnerTrait 884169 '姐姐的影子' '战斗中，莉莉在队则意志检定获得 1 颗奖励骰，莉莉缺席则意志检定区间 −5。' '她听见姐姐的脚步，就知道自己可以喘口气。'

    $record=New-PartnerRecord $lily
    $record.value.ItemWeaponBindList.Ids=@(884171)
    $record.value.ItemEquipmentBindList.Ids=@(884172)
    $record.value.ItemBagList.Ids=@(884173)
    $record.value.Specialist.Ids=@(884162,884163,884164,884165)
    Write-PartnerProfile $record
    Write-PartnerModel $lily

    $record=New-PartnerRecord $xiaotang
    $record.value.ItemBagList.Ids=@(884174,884175,884176)
    $record.value.Specialist.Ids=@(884166,884167,884168,884169)
    Write-PartnerProfile $record
    Write-PartnerModel $xiaotang
}
