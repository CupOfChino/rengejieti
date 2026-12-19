# 正式文字剧本和敌方角色。
$bossKey = 'VALENNABOSS'
$bossRoomKey = 'VALENNAARENA'
$bossName = '瓦伦希娜'
$storyName = Text-Data '拇指大厅 · 瓦伦希娜'
$storyName.TarKey = 'valenna.boss.story'
$storyPreview = Text-Data '进入拇指大厅，选择由卢西奥开场的完整接待，或直接迎战瓦伦希娜。'
$storyPreview.TarKey = 'valenna.boss.preview'
$thumbArt = 'valenna_thumb_hall'
$boss = Read-Table 'Charator/406'
$boss.CharacterId = 885201
$boss.CharacterName = Text-Data $bossName
$boss.CharacterDes = $partner.CharacterDes
$boss.CharacterIconReference = $partner.CharacterIconReference
$boss.ModelPathReference = $partner.ModelPathReference
$boss.RoleModeName = $partner.RoleModeName
$boss.BattleTips = @()
$boss.CharacterType = 0 # 人类
$boss.CanControlInBattle = $false
$boss.Strength = $partner.Strength + [ValennaBattle.StrikeProfiles]::PartnerStrengthIncrease
$boss.Dexterity = $partner.Dexterity
$boss.Intelligence = $partner.Intelligence
$boss.Constitution = $partner.Constitution - 10
# Boss 没有「战争英雄」特质，先计入该特质的 10 点意志，再加 Boss 专属的 100 点。
$boss.WillPower = $partner.WillPower + 10 + [ValennaBattle.StrikeProfiles]::PartnerWillpowerIncrease +
    [ValennaBattle.StrikeProfiles]::BossWillpowerIncrease
$boss.Luck = $partner.Luck
$boss.HP_Extra = 306 # 70 体质提供 14
$boss.MP_Extra = 15
$boss.Dodge_Extra = 0
$boss.Armor = 1
$boss.SkillSets = @($partner.SkillSets | ForEach-Object {
    $change = switch ($_.Id) { 101 { -5 }; 102 { -5 }; 301 { 5 }; 302 { 5 }; 601 { -10 }; default { 0 } }
    [ordered]@{ Id = $_.Id; Value = $_.Value + $change }
})
foreach ($field in 'ItemBagList', 'ItemEquipmentList', 'ItemWeaponList', 'ItemBagBindList',
    'ItemEquipmentBindList', 'ItemPoolList') {
    $boss[$field] = Ids 7 @()
}
$boss.ItemWeaponBindList = Ids 7 @(885111, 885113)
$boss.ItemEquipmentBindList = Ids 7 @(885112,885114)
$boss.BaseWeapon = 885111
$boss.Bufflist = Ids 5 @()
$boss.Specialist = Ids 2 @(885141, 885142, 885225, 885226, [ValennaBattle.StrikeProfiles]::AcceleratedFutureTraitId, 885202)
$boss.CustomTags = @($partner.CustomTags)
$boss.Magiclist = Ids 6 @()
$boss.CharacterSkillList = Ids 8 @($moves.Id)
$boss.MonsterSkillList = Ids 9 @()
$boss.AI = [ordered]@{
    CommonActions = @(foreach ($move in $moves) {
        [ordered]@{
            IsMonster = $false; IsMagic = $false; IsItemUsage = $false; IsThrowItem = $false
            Name = $move.Name; Id = $move.Id; Priority = 0
            RandomUseItem = $false; ItemId = 0; ItemConfigIndex = -1; PreferData = $null
        }
    })
    FixedOrderAction = $true; RandomAction = $false; ReserveAfterSelect = $false; Strategys = @()
}
Add-Table "Charator/$($boss.CharacterId)" 'MOD.CharacterData' $boss

# 直接接待保留旧版开场特质和行动槽，不携带双人阶段的触发特质。
$classicBoss = $boss | ConvertTo-Json -Depth 64 | ConvertFrom-Json -AsHashtable
$classicBoss.CharacterId = 885227
$classicBoss.ItemEquipmentBindList = Ids 7 @()
$classicBoss.HP_Extra = 80
$classicBoss.Specialist = Ids 2 @(885141,885142,885143,885155,[ValennaBattle.StrikeProfiles]::AcceleratedFutureTraitId,885228)
Add-Table 'Charator/885227' 'MOD.CharacterData' $classicBoss

# 敌方复用伙伴模型和基础属性，使用独立的角色表及接待特质。
$lucioPath = Join-Path $project 'Assets/Resources/Config/Game/PartnerData/885300.txt'
$sourceLucio = (Get-Content -LiteralPath $lucioPath -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable).Data.value
$disciple = $boss | ConvertTo-Json -Depth 64 | ConvertFrom-Json -AsHashtable
foreach ($field in 'CharacterName','CharacterDes','CharacterIconReference','ModelPathReference','RoleModeName',
    'Strength','Dexterity','Intelligence','Constitution','Luck','Armor','MP_Extra','DB_Extra','Speed_Extra','Dodge_Extra','CustomTags','SkillSets') {
    $disciple[$field] = $sourceLucio[$field]
}
$disciple.CharacterId = 885220
$disciple.WillPower = $sourceLucio.WillPower + 100
$disciple.HP_Extra = 141 # 75 体质提供 15，胸章提供 4
$disciple.ItemWeaponBindList = Ids 7 @(885310,885311)
$disciple.ItemEquipmentBindList = Ids 7 @(885312,885313,885315)
$disciple.ItemBagBindList = Ids 7 @(885314)
$disciple.BaseWeapon = 885310
$disciple.Specialist = Ids 2 @(885321,885221,885222,885323,885324,885325,885223,885224)
$disciple.CharacterSkillList = Ids 8 @(885301..885306)
$disciple.AI.CommonActions = @(foreach ($id in 885301..885305) {
    $action = $boss.AI.CommonActions[0] | ConvertTo-Json -Depth 16 | ConvertFrom-Json -AsHashtable
    $action.Id = $id
    $action.Name = @('巴勒莫之剑','纵斩','猎人','解鹿','以剑锋测量')[$id - 885301]
    $action
})
Add-Table 'Charator/885220' 'MOD.CharacterData' $disciple

foreach ($definition in @(
    @{ Id = 885221; Name = '苦战'; Rule = "[战斗开始时] 失去20%最大生命值。`n[回合开始时] 前3回合获得3层威力降低。`n瓦伦希娜登场前，自身造成的伤害-50%，生命值不会低于50%。`n首次触及生命下限后的下回合开始时，瓦伦希娜与维吉里乌斯同时登场。" },
    @{ Id = 885222; Name = '摇摇欲坠的姿势'; Rule = "[对抗后] 对目标施加1层决斗高潮。`n[命中时] 对目标施加1层决斗高潮，每次技能对同一目标限1次。决斗高潮为负面状态，最多5层。`n[回合开始时] 若有敌人带有5层决斗高潮，使用范围解鹿行动模式。使用此模式后，下一回合跳过所有含解鹿的行动模式。" },
    @{ Id = 885223; Name = '拼死奋战'; Rule = "[瓦伦希娜登场时] 获得2层守护，自身行动槽变为3个。优先与维吉里乌斯的单体攻击对抗。`n[此后每回合开始时] 获得1层援护防御。" },
    @{ Id = 885224; Name = '速战速决（卢西奥）'; Rule = "最大生命值为160，意志和意志上限+100。`n攻击无法被取消。免疫昏迷（眩晕）、魅惑、恐惧和骨折。`n受到的负面状态伤害-80%，受到的法术伤害-50%。`n[战斗开始时] 自身行动槽+1，每有1名非召唤物敌人，再获得1个行动槽。敌方行动顺位第一的角色行动槽+1，持续至战斗结束。" },
    @{ Id = 885225; Name = '心——瓦伦希娜'; Rule = "[受击时] 获得心——瓦伦希娜。`n[卢西奥阵亡时] 同样获得心——瓦伦希娜。" },
    @{ Id = 885226; Name = '卢西奥，你这没用的废物'; Rule = "卢西奥阵亡后的下回合开始时，激活狩猎时刻。" },
    @{ Id = 885202; Name = 'boss战——速战速决'; Rule = ("最大生命值为320。意志+100，意志上限+100。`n攻击无法被取消。闪避检定获得1颗奖励骰。免疫昏迷（眩晕）、魅惑、恐惧和骨折。`n受到的负面状态伤害-80%，受到的法术伤害-50%。`n[瓦伦希娜登场时] 自身行动槽+2。敌方行动槽最少的角色行动槽+1，持续至战斗结束。若此时友方行动槽总数较少，自身行动槽再+1。`n[卢西奥阵亡时] 重新比较双方行动槽。若友方较少，此项额外加成改为卢西奥阵亡前行动槽数的一半（向上取整），否则移除。`n[回合开始时] 未过热的预知眼恢复10层。`n[受击时] 预知眼损失充能。单人3层，双人2层，三人及以上1层，不计维吉里乌斯。`n[辅助闪避] 按在场敌人数消耗充能。三人及以上消耗1层，两人消耗3层，一人消耗5层。") },
    @{ Id = 885228; Name = 'boss战——速战速决'; Rule = ("意志+100，意志上限+100。`n攻击无法被取消。闪避检定获得1颗奖励骰。免疫昏迷（眩晕）、魅惑、恐惧和骨折。`n行动槽+1。开战时每有一名敌人再增加1槽，战斗中槽数不随敌人数变化。`n[战斗开始时] 敌方行动顺位第一的角色本场行动槽+1。`n[回合开始时] 未过热的预知眼恢复10层。`n[受击时] 预知眼损失5层充能。`n[辅助闪避] 按在场敌人数消耗充能。三人及以上消耗1层，两人消耗3层，一人消耗5层。") },
    @{ Id = 885203; Name = '家族肃清者'; Rule = "赢得拇指大厅的「接待」后获得。`n[进入剧本时] 持有者的背包获得一套「家族肃清者」套装。" }
)) {
    $bossTrait = [ordered]@{}
    foreach ($entry in $prescience.GetEnumerator()) { $bossTrait[$entry.Key] = $entry.Value }
    $bossTrait.Id = $definition.Id
    $bossTrait.Localization_Name = Text-Data $definition.Name
    $bossTrait.Localization_Des = Text-Data $definition.Rule
    if ($definition.Id -ge 885221) { $bossTrait.CreateEvent = Trait-Effects @() }
    if ($definition.Id -in 885202,885224,885228) {
        $dodgeReward = (Read-Table 'Buff/132').Arrts[0]
        $dodgeReward.ExDiceData.ExtraAttribute.Value = 1
        $immunity = [ordered]@{
            __type = 'MOD.TraitEvent.Trait_ImmuneBuffOption,Assembly-CSharp'
            Data = [ordered]@{ IsOpen = $true; BuffType = 0; BuffEffectType = 0; BuffList = @(101,105,113,128) }
        }
        $changes = if ($definition.Id -in 885202,885228) { @($dodgeReward) } else { @() }
        $bossTrait.CreateEvent = Trait-Effects @($changes | Where-Object { $_ }) @($immunity)
    }
    Add-Table "Trait/$($definition.Id)" 'BaseSheetData' $bossTrait
}

Add-Table 'Buff/885204' 'BaseSheetData' ([ordered]@{
    __type = 'MOD.BuffTableData,Assembly-CSharp'; Id = 885204
    Name = Text-Data '鲜血护盾'
    Des = Text-Data ("护甲+1。`n[瓦伦希娜登场时] 单人获得300层。`n直接接待中，双人每人200层，三人每人150层。`n层数大于0时，扣除相应层数代替扣除生命值。`n[回合开始时] 恢复5层。`n[命中时] 下回合对目标施加1层束缚。")
    IconPathReference = (Read-Table 'Buff/103').IconPathReference
    BuffType = 4; BuffEffectType = 1; OverlayType = 1; IsShowUI = $true; IsDeathClear = $true
    InitLayer = 300; OverrideInitLayer = $true; LayerCount = [ordered]@{ Value = '1' }; MaxLayer = 300; Duration = 0
    PlayFxInBattle = $false; PlayFxInExplore = $false
    UseFxPrefab = [ordered]@{ UseFrameEffect = $false; FxPath = $null }
    Arrts = @((Attr-Change 'RoleExAttr' 112 '1')); Events = @()
})
Add-Table 'Buff/885206' 'BaseSheetData' ([ordered]@{
    __type = 'MOD.BuffTableData,Assembly-CSharp'; Id = 885206
    Name = Text-Data '接待继续'; Des = Text-Data ("[获得时] 以当时生命值的80%开始战斗。`n受到的负面状态伤害-75%。`n技能施加震颤时，额外施加1层震颤。")
    IconPathReference = [ordered]@{ ReferenceType = 1007; Key = 'icon_buff_xuruo' }
    BuffType = 4; BuffEffectType = 2; OverlayType = 2; IsShowUI = $true; IsDeathClear = $true
    Duration = 0; PlayFxInBattle = $false; PlayFxInExplore = $false
    UseFxPrefab = [ordered]@{ UseFrameEffect = $false; FxPath = $null }
    Arrts = @(); Events = @()
})
Add-Table 'Buff/885207' 'BaseSheetData' ([ordered]@{
    __type = 'MOD.BuffTableData,Assembly-CSharp'; Id = 885207
    Name = Text-Data '紧急用K公司安瓿'
    Des = Text-Data ("[战斗开始时] 所有非召唤物的调查员与随队伙伴共用6层安瓿。`n[生命值归0时] 消耗全队1层安瓿，免于本次倒下，恢复全部生命值。")
    IconPathReference = [ordered]@{ ReferenceType = 1007; Key = 'valenna_ampule_icon' }
    BuffType = 4; BuffEffectType = 3; OverlayType = 1; IsShowUI = $true; IsDeathClear = $true
    InitLayer = 6; OverrideInitLayer = $true; LayerCount = [ordered]@{ Value = '1' }; MaxLayer = 6; Duration = 0
    PlayFxInBattle = $false; PlayFxInExplore = $false
    UseFxPrefab = [ordered]@{ UseFrameEffect = $false; FxPath = $null }
    Arrts = @(); Events = @()
})

$classicAmpule = $tables['Assets/Resources/Config/Game/Buff/885207.txt'].Data.value |
    ConvertTo-Json -Depth 64 | ConvertFrom-Json -AsHashtable
$classicAmpule.Id = 885229
$classicAmpule.InitLayer = 3
$classicAmpule.MaxLayer = 3
$classicAmpule.Des = Text-Data ("[战斗开始时] 所有非召唤物的调查员与随队伙伴共用3层安瓿。`n[生命值归0时] 消耗全队1层安瓿，免于本次倒下，恢复全部生命值，并使鲜血护盾恢复至开战时的层数。")
Add-Table 'Buff/885229' 'BaseSheetData' $classicAmpule

Add-Table "Buff/$([ValennaBattle.StrikeProfiles]::BossHuntingPreyId)" 'BaseSheetData' ([ordered]@{
    __type = 'MOD.BuffTableData,Assembly-CSharp'; Id = [ValennaBattle.StrikeProfiles]::BossHuntingPreyId
    Name = Text-Data '狩猎目标'
    Des = Text-Data ("受到标记者的伤害+20%。`n速度固定为10。`n$huntExecution`n无视状态免疫，无法净化、反弹或转移。`n处置只能锁定狩猎目标，命中后解除标记。")
    IconPathReference = [ordered]@{ ReferenceType = 1007; Key = 'valenna_hunting_prey_icon' }
    BuffType = 4; BuffEffectType = 3; OverlayType = 2; IsShowUI = $true; IsDeathClear = $false
    Duration = 0; PlayFxInBattle = $false; PlayFxInExplore = $false
    UseFxPrefab = [ordered]@{ UseFrameEffect = $false; FxPath = $null }
    Arrts = @(); Events = @()
})

foreach ($originalId in 885111, 885113, 885114, 885115, 885116) {
    $copy = $tables["Assets/Resources/Config/Game/Item/$originalId.txt"].Data.value |
        ConvertTo-Json -Depth 64 | ConvertFrom-Json -AsHashtable
    $copy.ItemId = $originalId + 100
    $copy.UniqueKey += '_reception'
    $add = switch ($originalId) {
        885111 { "`n[命中时] 射击检定成功且有加速弹时，消耗1发加速弹，对目标造成1D6点射击伤害，并触发1次震颤引爆。`n副手使用时免除副手惩罚骰。" }
        885113 { "`n[命中时] 对目标施加2层震颤。`n[闪避成功后反击] 将目标的震颤转化为震颤·灼热，再触发1次震颤引爆。`n副手使用时免除副手惩罚骰。" }
        885116 { "`n[装备时] 体质+10。" }
        default { '' }
    }
    if ($originalId -eq 885116) { $copy.EquipmentConfigData.Arrts += (Attr-Change 'RoleAttr' 6 '10') }
    $setLabel = "「家族肃清者」套装。`n"
    $copy.ItemEffectDes = Text-Data ($setLabel + $copy.ItemEffectDes.InputText + $add)
    if ($copy.EquipmentConfigData.OverrideDesc) {
        $copy.EquipmentConfigData.OverrideDesc = Text-Data ($setLabel + $copy.EquipmentConfigData.OverrideDesc.InputText + $add)
    }
    foreach ($use in $copy.ConfigData) {
        if ($use.OverrideDesc -and $originalId -notin 885114, 885115) {
            $use.OverrideDesc = Text-Data ($setLabel + $use.OverrideDesc.InputText)
        }
    }
    Add-Table "Item/$($copy.ItemId)" 'MOD.ItemData' $copy
}

# 覆盖旧测试版的幕间登记，防止已安装过该表的目录继续显示旧入口。
Add-Table "TextModule/$bossKey" 'MOD.InterludeData' ([ordered]@{
    ModuleKey = $bossKey; IsLock = $true
    Localization_ModuleName = $storyName
    StartInterludeInfo = $storyPreview
    BGM = [ordered]@{ AudioReference = [ordered]@{ ReferenceType = 1; Key = 'valenna_thumbs_down' }; Volume = 0.34; FadeTime = 1 }
    NoProfNameList = @(); LockCheckList = @(); InterludeCoverPath = ''
    Config = [ordered]@{ All = @() }
})

$streamingAssets = Split-Path -Parent $GameTables
$modulePath = "Assets/Resources/Config/GameModules/$bossKey"
$module = Get-Content -LiteralPath (Join-Path $streamingAssets 'GameModules/TOUZIWUDAOHUI/ModuleForm.txt') -Raw -Encoding UTF8 |
    ConvertFrom-Json -AsHashtable
$module.Module.value.ModuleKey = $bossKey
$module.Module.value.IsLock = $false
$module.Module.value.Type = 1
$module.Module.value.TeamLimit = 3
$module.ModuleRecord.value.ModuleKey = $bossKey
$module.Module.value.IntroduceConfig.Localization_Name = $storyName
$module.Module.value.IntroduceConfig.Localization_Des = $storyPreview
$module.Module.value.IntroduceConfig.Audio = [ordered]@{ AudioRes = ''; AudioReference = [ordered]@{ ReferenceType = 1; Key = 'valenna_thumbs_down' }; Volume = 0.34; FadeTime = 1 }
$module.Module.value.IntroduceConfig.ModuleCover = $null
$module.Module.value.IntroduceConfig.ModuleCoverReference = [ordered]@{ ReferenceType = 1009; Key = $thumbArt }
$module.Module.value.Stages = @([ordered]@{
    Name = $bossKey
    Rooms = @([ordered]@{ IsBornRoom = $true; ModuleKey = $bossKey; DataKey = $bossRoomKey; ActiveBranchId = 0 })
})
$stockPath = Join-Path $streamingAssets 'GameModules/KASENDELADEHEISEJIANIANHUA/ModuleForm.txt'
$stockSource = ((Get-Content -LiteralPath $stockPath -Raw -Encoding UTF8) -replace '\\([“”])', '$1' |
    ConvertFrom-Json -AsHashtable).Module.value.Shop
$module.Module.value.Shop = @(foreach ($stock in $stockSource | Where-Object ShopKey -in @('哈里森军火店', '医院药店')) {
    foreach ($field in 'OpenOpt', 'CloseOpt', 'TouchRoleCheck', 'TouchRoleOpt', 'ItemOptDatas') {
        $stock[$field] = @()
    }
    foreach ($field in 'PriceSucOpt', 'PriceFailOpt') {
        $stock[$field] = [ordered]@{ Checks = @(); options = @() }
    }
    $stock.IsUseSceneRole = $false
    $stock.RoleImgReference = [ordered]@{ ReferenceType = 1019; Key = $thumbArt }
    $stock
})
if ($module.Module.value.Shop.Count -ne 2) { throw '正式剧本缺少商店配置。' }
$tables["$modulePath/ModuleForm.txt"] = $module

# 原版空房提供场景节点，文字房配置提供原生叙事页面。
$room = Get-Content -LiteralPath (Join-Path $streamingAssets 'GameModules/ZHUSHENKONGJIAN/Room/ZHONGZHUAIFANGJIAN.txt') -Raw -Encoding UTF8 |
    ConvertFrom-Json -AsHashtable
$textRoomPath = Join-Path $streamingAssets 'GameModules/SHUOYUEHEIDA/Room/HAITAN.txt'
$textRoom = ((Get-Content -LiteralPath $textRoomPath -Raw -Encoding UTF8) -replace '\\([“”])', '$1' |
    ConvertFrom-Json -AsHashtable).Room.value
$room.Room.value = $textRoom
$room.Room.value.ModuleKey = $bossKey
$room.Room.value.RoomKey = $bossRoomKey
$room.Room.value.Localization_RoomName = Text-Data '拇指大厅'
$room.Room.value.Localization_RoomName.TarKey = 'valenna.boss.roomName'
$room.Room.value.ResTrigger.DefaultNormalDesc = Text-Data '拇指大厅已为接待做好准备。'
$room.Room.value.ResTrigger.DefaultNormalDesc.TarKey = 'valenna.boss.roomIntro'
$room.Room.value.ResTrigger.DefaultRoomCover = [ordered]@{ ReferenceType = 1013; Key = $thumbArt }
$room.Room.value.Auido.DefaultAudio = $module.Module.value.IntroduceConfig.Audio
$room.Room.value.Auido.AudioTriggers = @()
foreach ($field in 'NodeKeys', 'NpcKeys', 'DoorKeys', 'WayKeys', 'PerformaceStatusKeys') { $room.Room.value[$field] = @() }
$room.Room.value.DefaultBattleScene = 'VALENNAHALL'
$room.Room.value.Battlefield = [ordered]@{ DefaultBattleScene = 'VALENNAHALL'; OverrideBattleScenes = @() }
$room.Room.value.OverrideBattleScenes = @()
$tables["$modulePath/Room/$bossRoomKey.txt"] = $room

# 独立的拇指大厅真战斗场景：保留与原「教堂」一致的站位，由源工程的 VALENNAHALL.txt 维护。
$hallScenePath = 'Assets/Resources/Config/GameModules/ZHANDOUCHANGJING/Room/VALENNAHALL.txt'
$hallSceneSource = Join-Path $project $hallScenePath
if (Test-Path -LiteralPath $hallSceneSource) {
    $tables[$hallScenePath] = Get-Content -LiteralPath $hallSceneSource -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable
}
