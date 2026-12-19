# 教本沿用伏特加的战斗/探索使用入口、充能消耗和装备确认窗口。
$bookRecord = Read-Table 'Item/885115'
$book = $bookRecord.Data.value
$book.ItemId = 885314
$book.UniqueKey = 'lucio_textbook'
$bookIcon = 'lucio_textbook_icon'
$book.ItemName = Lucio-Text 'Item.885314.Name' '教本' 'Textbook'
$book.ItemDes = Lucio-Text 'Item.885314.ItemDes' '被杀死，就是作为教本的职责。' 'To be killed is the duty of a textbook.'
$book.ItemAttrValue = @(6)
$book.MythicalId = 0
$book.ThrowConfigData = $null
$book.BuffsLink = @()
$book.IconPath = "UI/Textures/Icon/Item/$bookIcon"
$book.IconPathReference = Ref 1004 $bookIcon
$book.ItemEffectDes = Lucio-Text 'Item.885314.Effects' "[装备时] 造成的伤害-90%。`n[使用时] 消耗1层充能，恢复全部生命值。战斗中也可使用。" "[While Equipped] Damage dealt -90%.`n[On Use] Spend 1 charge to restore all HP. Usable in battle." $true
$book.EquipmentConfigData.EquipType = 0
$book.EquipmentConfigData.OverrideDesc = Lucio-Text 'Item.885314.Equipment' '[装备时] 造成的伤害-90%。' '[While Equipped] Damage dealt -90%.' $true
$book.EquipmentConfigData.ConfirmEquipDesc = Lucio-Text 'Item.885314.Confirm' '装备教本后，造成的伤害降低90%。确定要装备吗？' 'Equipping the Textbook reduces damage dealt by 90%. Equip it?'
$bookUse = $book.ConfigData[0]
$bookUse.OverrideDesc = Lucio-Text 'Item.885314.Use' '[使用时] 消耗1层充能，恢复全部生命值。战斗中也可使用。' '[On Use] Spend 1 charge to restore all HP. Usable in battle.' $true
$vodkaOptions = $bookUse.ResultFuncs['2']
# 共用瓦伦希娜的动态全额治疗选项，生命上限超过999时也按实际缺口恢复。
$bookUse.ResultFuncs['2'] = @($vodkaOptions[0], $vodkaOptions[2])
Lucio-Image (Join-Path $source "装备图标/$bookIcon.png") 'ItemIcon' '1004' $bookIcon
Stage-Table 'Item/885314' $bookRecord

$manualRecord = Read-Table 'Item/885112'
$manual = $manualRecord.Data.value
$manual.ItemId = $manual.MythicalId = 885315
$manual.UniqueKey = 'lucio_palermo_manual'
$manual.ItemName = Lucio-Text 'Item.885315.Name' '巴勒莫教材' 'Palermo Manual'
$manual.ItemDes = Lucio-Text 'Item.885315.ItemDes' '给「教材」的剑术范本。' 'A swordsmanship manual for a "textbook."'
$manualIcon = 'lucio_mythic_manual_icon'
$manual.IconPath = "UI/Textures/Icon/Item/$manualIcon"
$manual.IconPathReference = Ref 1004 $manualIcon
$manual.BuffsLink = @()
$manual.ThrowConfigData = $null
$manual.IsCantDisboard = $false
$manual.IsBindCharacter = $false
$manual.EquipmentConfigData.EquipType = 1 # 原生书籍栏
$manualRules = "所有对抗获得1颗奖励骰。对抗成功时，恢复1点精神值。`n每2点斗殴，使自身受到的所有伤害-1%，最多50%。优先于护甲等减伤结算，对法术和持续伤害同样生效。"
$manualRulesEn = "Gain 1 bonus die on all opposed checks. Restore 1 Sanity on winning an opposed check.`nFor every 2 points of Brawl, reduce all incoming damage by 1%, up to 50%. Applies before armor and other mitigation, including against spells and damage over time."
$manual.ItemEffectDes = Lucio-Text 'Item.885315.Effects' $manualRules $manualRulesEn $true
$manual.EquipmentConfigData.OverrideDesc = Lucio-Text 'Item.885315.Equipment' $manualRules $manualRulesEn $true
$manualArt = Join-Path $source "装备图标/$manualIcon.png"
Lucio-Image $manualArt 'ItemIcon' '1004' $manualIcon
Stage-Table 'Item/885315' $manualRecord

$mythRecord = Read-Table 'MythicalItem/885112'
$myth = $mythRecord.Data.value
$myth.Index = $myth.ItemId = $manual.ItemId
$myth.DefaultUnLock = $true
$myth.Localization_Name = Lucio-Text 'MythicalItem.885315.Name' '巴勒莫教材' 'Palermo Manual'
$myth.Localization_Des = Lucio-Text 'MythicalItem.885315.Localization_Des' '给「教材」的剑术范本。' 'A swordsmanship manual for a "textbook."'
$myth.Localization_Effct = Lucio-Text 'MythicalItem.885315.Effects' $manualRules $manualRulesEn $true
$myth.TriggerEven.Opts[0].ItemList = @($manual.ItemId)
$myth.TriggerEven.Opts[0]._baseKey = [string]$manual.ItemId
$projection = 'lucio_mythic_manual_projection'
$myth.Icon = "UI/Textures/Icon/MythologicalObj/$manualIcon"
$myth.ProjectionIcon = "UI/Textures/Icon/MythologicalObj/$projection"
$myth.IconReference = Ref 1005 $manualIcon
$myth.ProjectionIconReference = Ref 1005 $projection
# 原生详情卡将物品置于中央，投影横幅将物品置于右侧。透明画布交给界面叠放标题与说明。
$art = [Drawing.Image]::FromFile($manualArt)
try {
    foreach ($layout in @(
        @{ Key=$manualIcon; W=128; H=194; X=32; Y=58; Size=64 }
        @{ Key=$projection; W=166; H=54; X=101; Y=1; Size=52 }
    )) {
        $relative = "$texture/MythologicalObj/$($layout.Key).png"
        $canvas = [Drawing.Bitmap]::new($layout.W, $layout.H)
        try {
            $graphics = [Drawing.Graphics]::FromImage($canvas)
            try {
                $graphics.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                $graphics.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::HighQuality
                $graphics.DrawImage($art, [Drawing.Rectangle]::new($layout.X,$layout.Y,$layout.Size,$layout.Size))
            } finally { $graphics.Dispose() }
            $canvas.Save((Stage-Path $relative), [Drawing.Imaging.ImageFormat]::Png)
        } finally { $canvas.Dispose() }
        foreach ($suffix in '.rtmeta','.rtview') {
            $old = Join-Path $project ($relative + $suffix)
            if ([IO.File]::Exists($old)) { [IO.File]::Copy($old, (Stage-Path ($relative + $suffix)), $true) }
        }
        Register-Image '1005' $relative
    }
} finally { $art.Dispose() }
Stage-Table 'MythicalItem/885315' $mythRecord
$partner.MythicalItemList = @([ordered]@{ Grade = 1; Index = $manual.ItemId })
