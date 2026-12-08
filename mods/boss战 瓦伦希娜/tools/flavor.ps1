# 中文取自本机 9-42 页面中同名被动正文或状态浮窗的棕色斜体段落。英文对应翻译。
$flavors = [ordered]@{
    'Trait/885221' = @("与特色的战斗无疑让他变得更强。`n若是能够活下来，并将那份经验作为自身的食粮的话。", 'Fighting a Color has surely made him stronger. If he lives to learn from it.')
    'Trait/885223' = @("`“现在出手的话，说不定能把她杀掉吧。`”`n`n看着入睡的师父，卢西奥的心中总是浮现出同样的念头。`n没有付诸行动的原因，是限于早已被深深灌输的恐惧，以及被对方从后巷带走的恩情。`n但不断积累的怨恨实在太过深厚。即便嘴上说着会真心服从命令，卢西奥仍在自己心中立下誓言。`n等这场战斗结束，一定要杀了她。连剩下的那只眼睛一起，砍下、刺穿、直到彻底杀死为止。`n浑身淤青的少年眼中，第一次浮现出了活力。", "'If I struck now, perhaps I could kill her.'`nWatching his master sleep, Lucio often thought the same thing. Fear had been beaten into him, and he owed her for taking him out of the Backstreets. Those were the reasons he stayed his hand. Yet the resentment had grown too deep. Even as he pledged obedience aloud, he swore an oath of his own. When this battle was over, he would kill her. He would slash and stab her remaining eye until she was dead. For the first time, life stirred in the eyes of the bruised boy.")
    'Trait/885142' = @(
        '被称为奥丁之眼的这件遗物，实际上是被分为三份的某件遗物的碎片。',
        'The relic known as the Eye of Odin is actually a fragment of another relic that was divided into three pieces.')
    'Trait/885143' = @(
        (@(
            '巴勒莫是一种完全继承了伯纳特利家族特质的剑术。'
            '它执着地锁定某个猎物，并对其进行狩猎和解体。并不追求行动的隐秘。光明正大地，在众人见证之下杀死对手。'
            '这华丽的剑术带来了无数的荣誉，使得伯纳特利家族成为了后巷七大名门之一。'
            '完全习得了巴勒莫的瓦伦希娜，在烟霾战争中斩下了无数将校和老兵的首级，成为了烟霾战争的英雄之一。'
            '但又有谁能预想到呢，这份荣誉最终会成为她的枷锁。'
        ) -join "`n"),
        (@(
            'Palermo is a sword art that fully inherits the hallmarks of the Bognatelli Family.'
            'It fixes on a chosen quarry and pursues it until it can be hunted down and dismembered. There is no attempt at secrecy. The opponent is killed openly, before witnesses.'
            'This ornate sword art won the family countless honors and made the Bognatellis one of the seven great families of the Backstreets.'
            'Having mastered Palermo, Valencina took the heads of countless officers and veterans in the Smoke War and became one of its heroes.'
            'But who could have foreseen that this honor would become her shackles?'
        ) -join "`n"))
    'Trait/885144' = @(
        (@'
“继承了巴勒莫和家传的遗物，却露出如此丑态。”
“你继承的遗物和剑上，已经沾染了你那不光彩的余味，因此不予回收。”
“成为二老板第三天就被罢免的人，恐怕只有你一个了吧，瓦伦希娜。”
“你是我们家族的耻辱，伯纳特利家族将收回对你的爱。”
'@ -replace '\r\n', "`n"),
        (@'
"You inherited Palermo and the family relic, only to disgrace yourself like this."
"The relic and sword you inherited already bear the stain of your disgrace. We will leave them with you."
"I suspect you are the only one ever dismissed on her third day as Underboss, Valencina."
"You are a disgrace to our family. The Bognatelli Family withdraws its love from you."
'@ -replace '\r\n', "`n"))
    'Trait/885155' = @(
        @'
“呼……说到底就是按那狂信徒的计划潜入进去，然后大闹一通就行了吧……这样做真能把券券弄回来吗？”
'@
        '"Whew... So all we have to do is sneak in according to that zealot''s plan and raise hell, huh... Will that really get Ticket back?"')
    'Trait/885156' = @(
        @'
“每一次相互碰撞，这把剑就越灼热，并将我所预见的未来的到达不断加速。”
'@
        '"With every clash, this sword grows hotter and brings the future I foresaw ever closer."')
    'Buff/885135' = @(
        @'
“并非像魔法那样预测未来。这只眼睛更接近于通过分析进入视野的一切，预测即将到来的瞬间的计算机。”
'@
        '"It does not predict the future through magic. The eye is more like a computer that analyzes everything in its field of view to predict the moment to come."')
    'Buff/885138' = @(
        '刀刃越长，碰撞的次数越多，巴勒莫就越会加速。',
        'The longer the blade and the more often it clashes, the faster Palermo becomes.')
    # 鲜血护盾沿用模组原有风味文案。
    'Buff/885204' = @(
        '虽然维吉尔不在，但是维吉尔还是给你套上了一次性的盾',
        "Even though Vergilius isn't here, he still gave you a one-use shield.")
    'Buff/885139' = @(
        '如果成为伯纳特利家族的目标，将不可避免地被狩猎。',
        'Anyone chosen as a target by the Bognatelli Family will inevitably be hunted.')
}

$flavors['Trait/885225'] = $flavors['Trait/885155']
foreach ($entry in $flavors.GetEnumerator()) {
    $row = $tables["Assets/Resources/Config/Game/$($entry.Key).txt"].Data.value
    $field = if ($entry.Key.StartsWith('Trait/')) { $row.Localization_Des } else { $row.Des }
    $translation = $lexicon[$field.TarKey]
    if (!$translation -or $entry.Value.Count -ne 2) { throw "风味文本缺少双语规则字段 $($entry.Key)" }
    $translation.zh += "`n`n<color=#B48559><i>$($entry.Value[0])</i></color>"
    $translation.en += "`n`n<color=#B48559><i>$($entry.Value[1])</i></color>"
    # 游戏的 ES3 把弯双引号当成字符串边界。嵌入词库仍保留 Wiki 标点。
    $field.InputText = $translation.zh.Replace([char]0x201c, [char]0x300c).Replace([char]0x201d, [char]0x300d)
}
