# 双语正文由 rules_skills.ps1 维护。骰面与判定数必须和实际招式数据逐段相符。
function Get-LucioSkillRules($show, [System.Collections.IDictionary]$Book) {
    $rule = $Book["BattleSkill/$($show.id)"]
    if (!$rule -or ($show.id -ne 885306 -and $show.contacts.Count -ne $show.dice.Count)) {
        throw "$($show.name) 的规则、骰段与接触帧数量不一致"
    }
    foreach ($text in $rule.Zh,$rule.En) {
        $dice = @([regex]::Matches($text, '(?m)^\[\[stage:[IV]+\]\] 1d(\d+)') |
            ForEach-Object { [int]$_.Groups[1].Value })
        if (($dice -join ',') -ne ($show.dice -join ',')) { throw "$($show.name) 的说明骰面与招式数据不一致" }
    }
    return $rule
}
