#Requires -Version 7.2
# 独立 pwsh 运行。直接编译坚守实现，模拟原版 SetDamage 与 NotifyActualHpDamage 的先后顺序。
param([string]$Package,[string]$CecilPath)
$ErrorActionPreference='Stop'
$root=(Get-Item -LiteralPath $PSScriptRoot).Parent.FullName
$source=[IO.File]::ReadAllText("$root/src/Steadfast.cs").Replace('static class Steadfast','static partial class Steadfast')
$fixture=@'
namespace Game.SkillData {}
namespace HarmonyLib {}
namespace MOD {}
namespace UnityEngine {
    static class Debug { public static List<string> LogLines=new(); public static void Log(string s)=>LogLines.Add(s); }
}
namespace Game {
    class BuffData { public bool DisableBuff; public int CurLayer=1; }
    class BattleRole {
        public bool IsAlly;
        public int ConfigId=>885201;
        public BattleRole Data => this;
        public BuffData BuffList=new BuffData();
        public BuffData GetBuff(int id) => id==97264028 ? BuffList : null;
    }
    class RoleHitData { public int Damage; }
    class Fight { public int Round=>9; }
    static class BattleHelper { public static bool IsInBattle=true; public static Fight FightContent=new(); }
    enum EDamageSourceType { BattleSkill, Buff, DamageAttrInteraction }
    class DamageAdditionalData { public EDamageSourceType SourceType; }
    class DiceData { public int Count, CustomValue; public bool IsNegativeValue; public string SourceKey; }
    class DiceValueData {
        public string StrValue;
        public int AddValue;
        public object AddVariableValue;
        public List<DiceData> Dices=new List<DiceData>();
    }
}
namespace BusCombat {
    static class BattleStatus { public const int SteadfastId=97264028; }
    internal static partial class Steadfast {
        internal static void RunChecks() {
            int passed=0;
            void Check(bool ok,string test) { if(!ok)throw new Exception(test); passed++; }
            var enemy=new BattleRole();
            var ally=new BattleRole{IsAlly=true};
            var holder=new BattleRole{IsAlly=true};
            var hit=new RoleHitData();
            var logs=UnityEngine.Debug.LogLines;
            ReportGrant(holder);
            Check(logs.Count==1 && logs[0].Contains("第 9 轮 885201 坚守已生效"),"确认授予");
            uint Hit(uint n) { TakeDamage(holder,ref n,hit);return n; }
            Check(Hit(0)==0 && Hit(1)==1 && Hit(2)==2,"零伤害、下限与取整");
            Check(Hit(50)==30 && hit.Damage==30,"初始减伤和伤害上下文");
            Record(holder,0);
            Check(Hit(10)==6,"完全吸收不累计");
            Record(holder,11);Record(holder,8);Record(holder,-5);
            Check(Hit(10)==6,"实际损失19点，治疗不抵扣");
            Record(holder,1);
            Check(Hit(10)==2 && Hit(1)==1,"恰好20，80%替换40%");
            uint dot=5; TakeDamage(holder,ref dot,null);
            Check(dot==1,"无命中数据的固定伤害");
            Check(logs.Count==3 && logs[1].Contains("40%") && logs[2].Contains("80% 屏障前 10→2"),"每档仅记录一次");
            Record(holder,19);
            Check(LimitSides(enemy,holder,5)==5,"39点不改骰");
            Record(holder,1);
            Check(Hit(10)==2 && LimitSides(enemy,holder,5)==2,"40点保留减伤并减半");
            Check(LimitSides(enemy,holder,1)==1 && LimitSides(enemy,holder,2)==1,"最低1面");
            Check(LimitSides(ally,holder,8)==8 && LimitSides(holder,holder,8)==8 &&
                  LimitSides(null,holder,8)==8 && LimitSides(enemy,ally,8)==8,"队友、自身、无来源、群攻另一目标");
            var dice=new DiceValueData{AddValue=3,AddVariableValue=new object(),StrValue="2d5+3"};
            dice.Dices.Add(new DiceData{Count=2,CustomValue=5,SourceKey="test"});
            var reduced=ForTarget(dice,enemy,holder,new DamageAdditionalData());
            Check(reduced.Dices[0].CustomValue==2 && reduced.Dices[0].Count==2 && reduced.AddValue==3 &&
                  reduced.Dices[0].SourceKey=="test" && reduced.AddVariableValue==dice.AddVariableValue,"2d5+3 到 2d2+3");
            Check(dice.Dices[0].CustomValue==5 && ForTarget(dice,enemy,ally,null)==dice,"不改共享骰");
            dice.Dices.Add(new DiceData{Count=1,CustomValue=6});
            dice.Dices.Add(new DiceData{Count=1,CustomValue=4,IsNegativeValue=true});
            var multi=ForTarget(dice,enemy,holder,null);
            Check(multi.Dices[1].CustomValue==3 && multi.Dices[2].CustomValue==4,"多种骰及负修正");
            Check(ForTarget(dice,enemy,holder,new DamageAdditionalData{SourceType=EDamageSourceType.Buff})==dice,"状态伤害不改骰");
            holder.BuffList.DisableBuff=true;
            Check(Hit(25)==25 && LimitSides(enemy,holder,12)==12,"禁用");
            holder.BuffList.DisableBuff=false;
            Forget(holder.BuffList);
            Check(Hit(25)==15 && LimitSides(enemy,holder,12)==12,"移除后复用实例也清零");
            Check(Hit(100)==60,"跨越两档的当次仍按初始值");
            Record(holder,60); Record(holder,int.MaxValue);
            Check(Hit(100)==20 && LimitSides(enemy,holder,12)==6,"单次跨两档且计数不溢出");
            holder.BuffList=new BuffData();
            Check(Hit(100)==60,"重新获得独立计数");
            holder.BuffList=null;
            ReportGrant(holder);
            Check(logs[logs.Count-1].Contains("未查到"),"区分授予未生效");
            Check(Hit(100)==100,"回合结束后无效果");
            Check(Reduce(uint.MaxValue,0)==2576980377u && Reduce(uint.MaxValue,40)==858993459u,"大数不溢出");
            Console.WriteLine("PASS 坚守 "+passed+" 项");
        }
    }
}
public static class SteadfastTest { public static void Check()=>BusCombat.Steadfast.RunChecks(); }
'@
Add-Type -TypeDefinition ($source+[Environment]::NewLine+$fixture)
[SteadfastTest]::Check()
if (!$Package) { $Package=$root }
$cfg="$Package/Project_Depersonal/Assets/Resources/Config"
$buff=(Get-Content -Raw -LiteralPath "$cfg/Game/Buff/97264028.txt"|ConvertFrom-Json -AsHashtable).Data.value
$guard=(Get-Content -Raw -LiteralPath "$cfg/Game/Buff/97264005.txt"|ConvertFrom-Json -AsHashtable).Data.value
if($buff.Id -ne 97264028 -or $buff.MaxLayer -ne 1 -or $buff.IconPathReference.Key -cne $guard.IconPathReference.Key -or
   $buff.IconPath -cne $guard.IconPath -or $buff.BuffEffectType -ne 1){throw '状态表或图标引用不符'}
$index=(Get-Content -Raw -LiteralPath "$cfg/InternalConfigure.txt") -replace '(?m)^(\s*)(\d+)(?=\s*:)', '$1"$2"'
$map=($index|ConvertFrom-Json -AsHashtable).ResourceReferenceConfigure.value.ResourceMap
$icon=@($map['1007']|Where-Object Key -eq $buff.IconPathReference.Key)
if($icon.Count -ne 1 -or !(Test-Path -LiteralPath "$cfg/../../$($icon[0].Path)$($icon[0].Ext)")){throw '守护图标未注册或重复'}
$path="$root/resource/status/localization.json"
$translations=Get-Content -Raw -LiteralPath $path|ConvertFrom-Json -AsHashtable
foreach($key in 'Name','Des'){
    $entry=$translations["bus97264.Buff.97264028.$key"]
    if(!$entry.en -or $entry.zh -cne $buff[$key].InputText -or $buff[$key].TarKey -cne "bus97264.Buff.97264028.$key"){throw "双语状态表不符 $key"}
}
if($Package -ne $root){
    $reader=[IO.BinaryReader]::new([IO.File]::OpenRead("$Package/Bus/BusCombat.assets"))
    try{
        $ok=$false
        while($reader.BaseStream.Position -lt $reader.BaseStream.Length){
            $key=$reader.ReadString()
            $size=$reader.ReadInt32()
            if($key -ceq 'BusCombat.localization.json'){
                $ok=[Convert]::ToBase64String($reader.ReadBytes($size)) -ceq [Convert]::ToBase64String([IO.File]::ReadAllBytes($path))
                break
            }
            [void]$reader.BaseStream.Seek($size,'Current')
        }
        if(!$ok){throw '打包状态词库与源工程不一致'}
    }finally{$reader.Dispose()}
    if($CecilPath){
        [void][Reflection.Assembly]::LoadFrom((Get-Item -LiteralPath $CecilPath).FullName)
        $bind=Get-Content -LiteralPath "$Package/Bus/bind.tsv"
        $site=@(Get-Content -LiteralPath "$Package/Bus/transforms.tsv"|Where-Object {$_ -match '\sBusCombat\.Steadfast\sForTarget$'})
        if($site.Count -ne 1 -or !($bind -match '\sMOD\.BattleRuntimeRuleDispatcher\sNotifyActualHpDamage\s') -or
            !($bind -match '\sGame\.BattleRole\sSetDamage\s')){throw '坚守回调未完整登记'}
        $name='Invoke'+($site[0] -split '\s')[0]
        $token=(($bind -match 'CoreHelper\+<CalculationDamage>')[0] -split '\s')[0]
        $pack=[Mono.Cecil.ModuleDefinition]::ReadModule((Get-Item -LiteralPath "$Package/Bus/rules.bytes").FullName)
        try{
            $rules=@($pack.GetType('BusCombat.Gameplay.Rules').Methods|Where-Object Name -Like "Rule${token}_*")
            if(!$rules.Count){throw '未找到伤害规则'}
            foreach($rule in $rules){
                $calls=@($rule.Body.Instructions|Where-Object {$_.OpCode.Name -eq 'call' -and $_.Operand.Name -eq $name})
                if($calls.Count -ne 8){throw "伤害骰位置错误 $($rule.Name)"}
            }
            Write-Output "PASS $($rules.Count) 种组合下的基础骰、伤害加值骰、额外骰及极值检查"
        }finally{$pack.Dispose()}
    }
}
Write-Output 'PASS 坚守单层状态表、守护图标与中英文词库'
