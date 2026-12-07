$domainGuardIcon = Join-Path (Split-Path -Parent $mod) '自定义播放战斗背景和BGM/Project_Depersonal/Assets/Resources/Texture/Buff/icon_domain_phys_guard.png'
$guardBuffs = @(
    @{ Id = 885335; Key = 'lucio_support_protect_icon'; Name = '援护防御'; En = 'Support Defense'; Max = 2;
        File = (Join-Path $source '状态图标/SupportProtect.png');
        Zh = "上限2层。每层使自身受到的所有伤害减少1点。`n友方因对抗失败或陷入混乱而即将受到单体攻击时，消耗1层，使用「我将守护」替其迎击。优先由层数最高的友方援护，层数相同时由速度最快者援护。`n[回合结束时] 清空。";
        RulesEn = "Up to 2 stacks. Each stack reduces all damage taken by 1.`nWhen an ally is about to take a single-target hit after losing a clash or while Staggered, spend 1 stack to intercept with I Will Protect. The ally with the most stacks intercepts. Ties go to the faster ally.`n[Turn End] Remove all stacks." },
    @{ Id = 885336; Key = 'lucio_guard_protection_icon'; Name = '守护'; En = 'Protection'; Max = 10;
        File = $domainGuardIcon;
        Zh = "每层使受到的普通伤害减少10%。`n[回合结束时] 清空。";
        RulesEn = "Each stack reduces ordinary damage taken by 10%.`n[Turn End] Remove all stacks." },
    @{ Id = 885337; Key = 'lucio_haste_icon'; Name = '迅捷'; En = 'Haste'; Max = 0;
        File = (Join-Path $source '状态图标/lucio_haste.png');
        Zh = "每层使速度+10。`n[回合结束时] 清空。";
        RulesEn = "Each stack grants +10 Speed.`n[Turn End] Remove all stacks." }
)

foreach ($spec in $guardBuffs) {
    $record = Read-Table 'Buff/885138'
    $buff = $record.Data.value
    $buff.Id = $spec.Id
    $buff.Name = Lucio-Text "Buff.$($spec.Id).Name" $spec.Name $spec.En
    $buff.Des = Lucio-Text "Buff.$($spec.Id).Description" $spec.Zh $spec.RulesEn $true
    $buff.IconPath = "UI/Textures/Icon/Buff/$($spec.Key)"
    $buff.IconPathReference = Ref 1007 $spec.Key
    $buff.BuffEffectType = 1
    $buff.InitLayer = 1
    $buff.MaxLayer = $spec.Max
    $buff.Arrts = @()
    $buff.Events = @(
        foreach ($trigger in 3,12) {
            [ordered]@{
                __type = 'MOD.BuffEventData,Assembly-CSharp'
                EBuffTrigger = $trigger
                Funcs = @([ordered]@{
                    __type = 'MOD.Buff_BuffChangeOption,Assembly-CSharp'
                    ChangeType = 2
                    TargetType = 0
                    IsSelf = $true
                })
            }
        }
    )
    Lucio-Image $spec.File 'BuffIcon' '1007' $spec.Key
    Stage-Table "Buff/$($buff.Id)" $record
}
