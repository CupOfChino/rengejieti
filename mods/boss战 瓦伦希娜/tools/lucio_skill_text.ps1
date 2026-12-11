# 整招规则在骰段之前，每段词条按游戏中的触发顺序排列。骰面取自演出表。
function Get-LucioSkillRules($show) {
    $lines = @{
        PalermoClash = @('[对抗时] 若目标至少有 3 层震颤，判定成功区间+5。', '[On Clash] Gain +5 check success range if the target has at least 3 Tremor.')
        Heat = @('[使用时] 目标燃烧与震颤每合计 6 层，每段伤害+1，至多+2。', '[On Use] For every 6 combined Burn and Tremor on the target, each hit deals +1 damage (up to +2).')
        HunterCheck = @('[检定时] 若目标至少有 2 层决斗高潮，判定成功区间+5。', '[On Check] Gain +5 check success range if the target has at least 2 Duel Climax.')
        DeerCheck = @('[检定时] 目标每有 2 层决斗高潮，判定成功区间+5。', '[On Check] Gain +5 check success range for every 2 Duel Climax on the target.')
        Hunt = @('[使用前] 若有带 5 层决斗高潮的敌人，狩猎标记将其锁定为主目标，本技能变为范围攻击。', "[Before Use] If an enemy has 5 Duel Climax, Hunter's Mark selects it as the primary target and this skill becomes an area attack.")
        Manual = @('[使用时] 自身每有 1 层逐渐完备的教材，本技能造成的伤害+20%。', '[On Use] This skill deals +20% damage for each Evolving Manual stack on the user.')
        DeerTremor = @('[使用时] 若目标至少有 2 层决斗高潮，本技能对其施加震颤时额外施加 1 层。', '[On Use] If the target has at least 2 Duel Climax, inflict 1 additional Tremor each time this skill inflicts Tremor.')
        DeerBurn = @('[使用时] 若目标至少有 3 层决斗高潮，本技能对其施加燃烧时额外施加 1 层。', '[On Use] If the target has at least 3 Duel Climax, inflict 1 additional Burn each time this skill inflicts Burn.')
        ClashLoss = @('[对抗失败] 此技能依然命中该目标，造成的攻击伤害-90%，对该目标只能触发1次震颤引爆。', '[On Clash Loss] This skill still hits that target, deals 90% less attack damage, and can trigger Tremor Burst only once against that target.')
        Study = @('[攻击后] 获得 1 层逐渐完备的教材。', '[After Attack] Gain 1 Evolving Manual.')
        HuntEnd = @('[攻击后] 若本次解鹿为范围攻击，移除主目标的所有决斗高潮，下回合自身获得 6 层攻击等级提升和 2 层迅捷。', '[After Attack] If this skill became an area attack, remove all Duel Climax from the primary target. Next turn, gain 6 Offense Level Up and 2 Haste.')
        Kill = @('[击杀时] 每击杀一个目标，获得 1 层逐渐完备的教材。', '[On Kill] Gain 1 Evolving Manual for each target killed.')
        Equip = @('[装备时] 本轮行动开始前，获得 2 层援护防御。援护时使用「我将守护」。', '[While Equipped] Before actions begin this round, gain 2 Support Defense. Use I Will Protect when intercepting.')
        Counter = @('[对抗时] 若本轮有尚未使用的本技能行动槽，消耗其中一个。敌方掷攻击骰时，自身同时掷斗殴骰代替闪避。', '[On Clash] Spend one unused slot equipped with this skill this round. Roll Brawl against the incoming attack in place of Dodge, alongside the attack roll.')
        CounterWin = @('[对抗胜利] 闪避该次攻击，随后以本技能回击。回击时，自身检定斗殴，目标检定闪避。', '[On Clash Win] Evade the attack, then counter with this skill. Roll Brawl against the target''s Dodge for the counterattack.')
        CounterLoss = @('[对抗失败] 获得 2 层守护。敌方攻击结束后，以本技能进行同样的斗殴与闪避对抗。此次回击伤害-50%。', '[On Clash Loss] Gain 2 Protection. After the incoming attack resolves, counter with the same Brawl against Dodge check. This counter deals 50% less damage.')
        Guard = @('[使用时] 获得 3 层守护。敌方出手前，双方重新进行一次斗殴对抗。', '[On Use] Gain 3 Protection. Before the enemy strikes, both the user and the attacker make a fresh Brawl roll against each other.')
        GuardWin = @('[对抗胜利] 使敌方该次攻击落空。自身恢复 1 点精神值（每场战斗至多 2 次）。', '[On Clash Win] The incoming attack misses. Restore 1 Sanity to the user (up to twice per battle).')
        GuardLoss = @('[对抗失败] 代替友方承受该次攻击。掷一次防御骰，该次攻击每段的伤害骰点数均减少此值。', '[On Clash Loss] Take the attack in place of the protected ally. Roll the defense die once and subtract its value from every hit of this attack.')
        TremorOne = @('[命中时] 施加 1 层震颤。', '[On Hit] Inflict 1 Tremor.')
        TremorTwo = @('[命中时] 施加 2 层震颤。', '[On Hit] Inflict 2 Tremor.')
        BurnOne = @('[命中时] 施加 1 层燃烧。', '[On Hit] Inflict 1 Burn.')
        BurnTwo = @('[命中时] 施加 2 层燃烧。', '[On Hit] Inflict 2 Burn.')
        Scorch = @('[命中时] 将震颤转为震颤·灼热。', '[On Hit] Convert Tremor to Tremor - Scorch.')
        Burst = @('[命中时] 引爆震颤 1 次。', '[On Hit] Trigger Tremor Burst once.')
        BurstTwo = @('[命中时] 引爆震颤 2 次。', '[On Hit] Trigger Tremor Burst twice.')
        HunterBurst = @('[命中时] 引爆震颤 1 次。若自身带有逐渐完备的教材，额外引爆 1 次。', '[On Hit] Trigger Tremor Burst once. Trigger it once more if the user has Evolving Manual.')
        Haste = @('[命中时] 下回合获得 2 层迅捷。', '[On Hit] Gain 2 Haste next turn.')
    }
    switch ($show.id) {
        885301 { $whole = 'PalermoClash'; $hits = 'TremorOne','TremorOne'; $links = @(885132) }
        885302 { $whole = 'Heat'; $hits = 'TremorTwo','BurnOne','Burst'; $links = 885132,104,885148 }
        885303 { $whole = 'HunterCheck Heat'; $hits = 'TremorTwo','TremorTwo Scorch','Haste HunterBurst'; $links = 885331,885132,104,885134,885337,885148,885334 }
        885304 { $whole = 'DeerCheck Hunt Manual DeerTremor DeerBurn ClashLoss HuntEnd Study Kill'; $hits = 'TremorTwo BurnTwo','TremorTwo BurnTwo','Scorch BurstTwo','BurstTwo'; $links = 885331,885334,885132,104,885134,885148,885333,885337 }
        885305 { $whole = 'Equip Counter CounterWin CounterLoss'; $hits = '','TremorOne'; $links = 885335,885336,885132 }
        885306 { $whole = 'Guard GuardWin GuardLoss'; $hits = @(''); $links = 885335,885336 }
        default { throw "未知的卢西奥技能 $($show.id)" }
    }
    $count = $show.dice.Count
    $guard = $show.id -eq 885306
    if ($hits.Count -ne $count -or (!$guard -and $show.contacts.Count -ne $count)) {
        throw "$($show.name) 的规则、骰段与接触帧数量不一致"
    }
    $title = if ($guard) { '援护防御专用技能', 'Support Defense Skill' }
        elseif ($show.id -eq 885305) { "斗殴反击｜$count 段", "Brawl Counter | $count hits" }
        else { "斗殴检定｜$count 段", "Brawl Check | $count hits" }
    $numerals = 'I','II','III','IV'
    $text = foreach ($lang in 0,1) {
        $paragraphs = @(
            $title[$lang]
            foreach ($key in $whole.Split(' ')) { $lines[$key][$lang] }
            for ($i = 0; $i -lt $count; $i++) {
                $die = "【$($numerals[$i])】 1d$($show.dice[$i])"
                if ($guard) { $die += @('（防御骰）',' (defense die)')[$lang] }
                $die
                if ($hits[$i]) { foreach ($key in $hits[$i].Split(' ')) { $lines[$key][$lang] } }
            }
        )
        $paragraphs -join [char]10
    }
    return @{ Zh = $text[0]; En = $text[1]; Links = $links }
}
