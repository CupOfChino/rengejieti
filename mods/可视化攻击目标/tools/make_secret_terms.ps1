# 生成私货武器的「关键词」术语（装备面板右边那一栏显示的说明）。
#
# 为什么能做：物品数据里有个 Terms 字段（术语 Id 列表），装备界面的
# MOD_Dynamic_Item.GetAffixPair() 会把里面每条都查出来，名字当标题、描述当正文排在右边。
# 原版自己的「大成功 / 困难成功 / 唯一型装备」就是这么显示的（Game\TermData\31.txt 等）。
# 所以我们把「剑痕」「先发」这些本来要写在效果描述里的长解释挪到这里，
# 描述里只留关键词，面板就不臃肿了。
#
# 用法：pwsh -File tools\make_secret_terms.ps1
#
# 编号：术语是独立的一套编号（TermFactory），和 Item / Buff 不冲突，这里取 880001 起。

param(
  [string]$ModRoot = (Split-Path -Parent $PSScriptRoot)
)

$ErrorActionPreference = 'Stop'
$outDir = Join-Path $ModRoot 'Project_Depersonal\Assets\Resources\Config\Game\TermData'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

# 一条术语。结构照抄原版 Game\TermData\31.txt（基类 TermData，不带枚举字段）。
# TarKey 一律留空 —— 非空的话游戏会去本地化表取文案，把 InputText 顶掉（见 AI协作文档 19.1）。
function New-TermData {
  param([int]$Id, [string]$Name, [string]$Des)
  [ordered]@{
    Data = [ordered]@{
      '__type' = 'BaseSheetData,Assembly-CSharp'
      value    = [ordered]@{
        '__type'       = 'TermData,Assembly-CSharp'
        Id             = $Id
        Name           = [ordered]@{ TarKey = ''; SheetKey = ''; InputText = $Name; Characteristic = $null }
        Des            = [ordered]@{ TarKey = ''; SheetKey = ''; InputText = $Des;  Characteristic = $null }
        EditorSheetKey = $null
      }
    }
  }
}

$terms = @(
  (New-TermData -Id 880001 -Name '<color=#85CCFF>剑痕</color>' -Des "每层使受到的伤害+2%，闪避、运动各-5。每2层使护甲-1。至多10层，不可驱散。`n<color=#EE827B>[受到近战攻击后]</color> 2～4层受到1点固定法术伤害，5～7层受到2点，8层及以上受到3点。整次攻击仅触发1次，可被法术减免。`n<color=#55D8EF>[回合结束时]</color> 层数减半（向下取整），失去的层数转为等量<color=#E76160>【流血】</color>。"),
  (New-TermData -Id 880002 -Name '<color=#F4A07F>先发</color>' -Des "<color=#55D8EF>[战斗开始时]</color> 副手或双手持有「荆棘」时获得先发。改为仅主手持有或卸下后，本场战斗不再生效。`n<color=#55D8EF>[行动轮开始时]</color> 对随机1名敌人施加<color=#F4A07F>【目标锁定】</color>。`n<color=#55D8EF>[回合开始时]</color> 攻击锁定的敌人1次，视为普通成功，无法闪避。仅计算武器基础伤害与目标的护甲、减伤、易伤等效果。`n<color=#A8E96D>[命中时]</color> 敏捷检定成功时，施加<color=#F4A07F>【荆棘】</color>。`n回合结束、目标死亡或战斗结束时，解除标记。"),
  (New-TermData -Id 880003 -Name '<color=#C7ADFF>持握·葬花</color>' -Des "主手：此武器伤害+1，可用<color=#C7ADFF>【二连斩】</color>与<color=#C7ADFF>【横扫】</color>。`n副手：护甲+2，受到的魔法伤害-1。`n另一手空着时视为双手：两侧效果同时生效，此武器施加的负面状态+1层。"),
  (New-TermData -Id 880004 -Name '<color=#F4A07F>持握·荆棘</color>' -Des "主手持有时，此武器伤害+2。战斗开始时副手持有，获得<color=#F4A07F>【先发】</color>。`n另一只手空闲时视为双手持有，同时获得两种效果。`n速度每高于目标100点，此武器伤害+5%。双手持有时改为每高出50点。"),
  (New-TermData -Id 880005 -Name '<color=#F4A07F>荆棘</color>' -Des "<color=#A8E96D>[命中时]</color> 进行1次敏捷检定。成功时，主动攻击施加3层，<color=#F4A07F>【先发】</color>施加1层。大成功时额外施加1层。`n<color=#55D8EF>[下个行动轮开始时]</color> 全部转为等量<color=#8CD6EB>【束缚】</color>。每层使速度-10，速度不会因此低于10。`n<color=#55D8EF>[回合结束时]</color> 移除全部<color=#8CD6EB>【束缚】</color>。"),
  (New-TermData -Id 880006 -Name '<color=#F4A07F>目标锁定</color>' -Des '<color=#F4A07F>荆棘</color>的<color=#F4A07F>【先发】</color>标记。回合开始对标记者打1次，回合结束、目标死亡或战斗结束时解除。'),
  (New-TermData -Id 880007 -Name '<color=#C7ADFF>充能斩</color>' -Des "攻击前掷敏捷，普通成功耗2点充能，困难或大成功耗1点。付得起才加1段。`n击杀敌人回复1点充能。战斗回合开始，充能低于5且精神值大于1时，消耗1点精神值回复1点充能。"),
  (New-TermData -Id 880008 -Name '<color=#F4A07F>三段刺击</color>' -Des "<color=#A8E96D>[命中时]</color> 连刺3次，视为1次命中。`n斗殴检定普通成功、困难成功、大成功时，总伤害分别为原伤害的50%、75%、100%。"),
  (New-TermData -Id 880009 -Name '<color=#AEE9D0>百合未谢</color>' -Des '每个副本限1次。战斗中免除一次死亡，生命值变为50%，并获得1回合伤害免疫。'),
  (New-TermData -Id 880010 -Name '<color=#AEE9D0>法术庇护</color>' -Des '战斗中免疫1次法术伤害。触发后至少间隔2回合才可再次免疫。'),
  (New-TermData -Id 880011 -Name '<color=#AEE9D0>百合花芳香</color>' -Des "行动轮开始：不足5层时，每满2层失去1点生命。达到5层则移除芳香，失去「层数×1%最大生命值＋层数」点生命。`n受到火焰伤害会触发<color=#AEE9D0>【粉尘爆炸】</color>并移除芳香，同阵营每人各受到2×层数点爆炸伤害。"),
  (New-TermData -Id 880012 -Name '<color=#AEE9D0>戒中法术</color>' -Des '装备时习得枯萎术、赤印术、真理之拳与祝福术。'),
  (New-TermData -Id 880013 -Name '<color=#AEE9D0>花环守护</color>' -Des "<color=#DCB5A1>骨折</color>、<color=#FF818C>流血</color>、<color=#9CDA71>中毒</color>、<color=#FF9F62>燃烧</color>可附加，效果被压制。`n每轮开始，从<color=#A3B8ED>昏迷</color>、<color=#9CDA71>中毒</color>、<color=#FF818C>流血</color>、<color=#FF9F62>燃烧</color>、<color=#DCB5A1>骨折</color>、<color=#CE93EC>混乱</color>、<color=#F1AECD>恐惧</color>、<color=#FFCB81>弱点暴露</color>中随机解除1项，按其层数叠<color=#D5A8FF>【花香】</color>。"),
  (New-TermData -Id 880014 -Name '<color=#D5A8FF>花香</color>' -Des "每层使意志检定成功区间+5。至多5层。`n<color=#55D8EF>[解除负面状态时]</color> 「百合花环」每解除1层负面状态，获得1层花香（每次至少1层）。解除无层数上限的状态时，直接获得5层。`n<color=#EE827B>[生命值减少时]</color> 消耗1层。`n<color=#55D8EF>[回合结束时]</color> 战斗或探索中，层数减半（向下取整）。`n<color=#55D8EF>[层数减少时]</color> 以上两种效果每次使层数减少时，恢复1点生命值与1点精神值。`n<color=#BFA4EB>[进出副本时]</color> 移除全部层数。")
)

foreach ($t in $terms) {
  $id = $t.Data.value.Id
  $file = Join-Path $outDir ("$id.txt")
  $json = $t | ConvertTo-Json -Depth 100
  [System.IO.File]::WriteAllText($file, $json, (New-Object System.Text.UTF8Encoding($false)))
  Write-Output ("已生成：{0}  [{1}] {2}" -f $file, $id, $t.Data.value.Name.InputText)
}
