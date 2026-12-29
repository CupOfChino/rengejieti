#Requires -Version 7.2
# 单独启动 pwsh 运行。用当前游戏的入口解析器与钩子表测试正式 DLL，模拟日志和帧监听，不启动 Unity。
param(
    [string]$Package = (Join-Path $PSScriptRoot '..\..\本地包\更好的法术特效'),
    [string]$Game = 'E:\SteamLibrary\steamapps\common\Depersonalization',
    [string]$Code,
    [string]$Tools = [IO.Path]::GetFullPath("$PSScriptRoot\..\..\..\..\tools-external")
)
$ErrorActionPreference = 'Stop'
if ('ProjectX.Modding.ModHooks' -as [type]) { throw '请在新的 pwsh 进程单独运行 Test-Loader.ps1' }
$Package = (Resolve-Path -LiteralPath $Package).Path
$manifest = Get-Content -LiteralPath "$Package\mod.json" -Raw -Encoding utf8 | ConvertFrom-Json
if ($manifest.id -cne 'cupofchino.BetterSpellVfx' -or $manifest.entryAssembly -cne 'BetterSpellVfx.dll' -or
    $manifest.entryType -cne 'BetterSpellVfx.Entry' -or !$manifest.enabled -or $manifest.dependencies) {
    throw '请传入独立模组成品目录'
}
$base = Join-Path $Game 'Depersonalization-Release_Data\StreamingAssets\HotfixBaseline\pc'
if (!$Code) {
    $Code = $base
    $h = "$env:USERPROFILE\AppData\LocalLow\MeowNature\Depersonalization-Release\HotfixUpdate"
    if (Test-Path -LiteralPath "$h\hotfix_state.json") {
        $state = Get-Content -LiteralPath "$h\hotfix_state.json" -Encoding utf8 -Raw | ConvertFrom-Json
        if ($state.launcherContract -ne 2 -or $state.platform -cne 'pc' -or $state.branch -cne 'release' -or
            $state.codeAssetBuildId -notmatch '^\d+$') { throw '无法识别 PC 正式版热更状态' }
        if ([long]$state.codeAssetBuildId -gt 0) { $Code = "$h\code\pc" }
    }
}

$prior = $env:TEMP,$env:TMP,$env:DOTNET_PROCESSOR_COUNT
try {
    $env:TEMP = $env:TMP = [IO.Directory]::CreateDirectory("$PSScriptRoot\..\..\temp").FullName
    $env:DOTNET_PROCESSOR_COUNT = '1'
    Add-Type -TypeDefinition @'
using System;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;
public class SpellHostProxy : DispatchProxy {
    static Action frame;
    public static int Adds, Removes, Logs;
    protected override object Invoke(MethodInfo method, object[] args) {
        switch (method.Name) {
            case "AddLateUpdateListener":
                if (frame != null || args[0] == null) throw new Exception("重复或空帧监听");
                frame = (Action)args[0]; Adds++; return null;
            case "RemoveLateUpdateListener":
                if (frame == null || frame != (Action)args[0]) throw new Exception("解除的帧监听与登记不符");
                frame = null; Removes++; return null;
            case "Info": Logs++; return null;
            default: throw new Exception("意外的宿主调用 " + method.Name + " " + string.Join(" ",args));
        }
    }
    public static Assembly Load(string file) {
        using (var s = File.OpenRead(file)) return AssemblyLoadContext.Default.LoadFromStream(s);
    }
    public static void Resolve(string[] roots) {
        AssemblyLoadContext.Default.Resolving += (ctx, name) => {
            if (name.Name.StartsWith("System.") || name.Name.EndsWith(".resources")) return null;
            foreach (string root in roots) {
                var path = Path.Combine(root, name.Name + ".dll");
                if (File.Exists(path+".bytes")) return Load(path+".bytes");
                if (File.Exists(path)) return Load(path);
            }
            return null;
        };
    }
}
'@
} finally { $env:TEMP,$env:TMP,$env:DOTNET_PROCESSOR_COUNT = $prior }

[SpellHostProxy]::Resolve(@($Code, "$Tools\Depersonalization\Managed", "$Tools\Depersonalization\UnityApi", "$base\aot_meta"))
# UnityApi 是编译引用，UnityEngine.Object 的判空体为空。卸载前使用游戏附带的实际托管实现。
$null = [SpellHostProxy]::Load("$base\aot_meta\UnityEngine.CoreModule.dll.bytes")
$data = [SpellHostProxy]::Load("$Code\Project.Data.Runtime.dll.bytes")
$runtime = [SpellHostProxy]::Load("$Code\Project.Scripts.Runtime.dll.bytes")
$file = [IO.Path]::Combine($Package, $manifest.entryAssembly)
$assembly = [SpellHostProxy]::Load($file)
$loader = $runtime.GetType('ProjectX.Modding.RuntimeModLoader', $true)
$resolve = $loader.GetMethod('ResolveEntryTypes', [Reflection.BindingFlags]'NonPublic,Public,Static')
$types = $resolve.Invoke($null, @($assembly, $manifest.entryType, $manifest.name, $file))
if ($types.Length -ne 1 -or $types[0].FullName -cne $manifest.entryType) { throw '官方加载器未能解析唯一入口' }
$entry = [Activator]::CreateInstance($types[0])
$hooks = $data.GetType('ProjectX.Modding.ModHooks', $true)
$hooks::TryIndexAssembly($runtime)
if ($hooks::GetRegisteredHooksSnapshot().Count) { throw '存在其他已登记的回调，需在新 pwsh 中单独验证' }
$logger = [Reflection.DispatchProxy]::Create($data.GetType('ProjectX.Modding.IModLogger',$true),[SpellHostProxy])
$hostProxy = [Reflection.DispatchProxy]::Create($data.GetType('ProjectX.Modding.IModHost',$true),[SpellHostProxy])
$paths = [Activator]::CreateInstance($data.GetType('ProjectX.Modding.ModPaths',$true),
    @($Package, $file, '', [IO.Path]::GetDirectoryName($Package), $Game, ''))
$ctor = $data.GetType('ProjectX.Modding.ModContext',$true).GetConstructors() |
    Where-Object { $_.GetParameters().Length -eq 10 }
$ctx = $ctor.Invoke(@($manifest.id,$manifest.name,$manifest.version,$logger,$null,$hostProxy,$paths,$null,$null,$null))
$events = $data.GetType('ProjectX.Modding.ModLifecycleEvents') ?? $runtime.GetType('ProjectX.Modding.ModLifecycleEvents',$true)
function Test-SpellEvents([int]$Count) {
    foreach ($name in 'OnEnterWorld','OnLeaveWorld','OnEnterHall') {
        $callback = $events.GetField($name,[Reflection.BindingFlags]'Static,Public,NonPublic').GetValue($null)
        $listeners = @(${callback}?.GetInvocationList() | Where-Object { $_.Target -eq $entry })
        if ($listeners.Count -ne $Count) { throw "世界事件 $name 的登记数不符" }
    }
}

# 每个槽只允许相应的前置、后置各一份。重复调用 OnLoad 不应造成二次登记。
$expected = @{
    'BattleActiveBehaviorData::RunAfterTargetResolution' = 'BeforeAction','AfterAction'
    'Game.SkillData.MagicSkillData::PlayMagicAnimAndAudio' = 'BeforeCast','AfterCast'
    'MOD.DamageData::Play' = 'BeforeDamage','AfterDamage'
    'GameplayPresentationSync::PlayRolePathFx' = 'BeforePath'
    'MOD.PlayRoleEffectData::Play' = 'BeforeClip'
    'BattleSkillEvent.BattleSkillBaseOption::GetTargets' = $null,'StatusTargets'
    'BattleSkillEvent.BuffChangeOption::Run' = $null,'StatusApplied'
    'MOD.BaseBuffOption::GetTargets' = $null,'StatusTargets'
    'MOD.Buff_BuffChangeOption::OnAction' = $null,'StatusApplied'
}
try {
    $entry.OnLoad($ctx)
    $entry.OnLoad($ctx)
    Test-SpellEvents 1
    $slots = $hooks::GetRegisteredHooksSnapshot()
    if ($slots.Count -ne $expected.Count -or [SpellHostProxy]::Adds -ne 1 -or ![SpellHostProxy]::Logs) {
        throw '官方入口加载或帧监听注册次数不符'
    }
    foreach ($slot in $slots) {
        $target = $slot.TargetSignature.Split('(')[0]
        $wanted = @($expected[$target])
        if (!$expected.ContainsKey($target) -or !$hooks::HasHook($slot.HookId) -or
            $slot.Entries.Count -ne @($wanted | Where-Object { $_ }).Count) {
            throw "钩子目标或数量不符 $target"
        }
        foreach ($item in $slot.Entries) {
            $index = [Array]::IndexOf(@('Prefix','Postfix'), $item.Stage.ToString())
            if ($index -lt 0 -or $item.Owner -cne $manifest.id -or $item.Method.DeclaringType -ne $types[0] -or
                $item.Method.Name -cne $wanted[$index]) { throw "钩子阶段或归属不符 $target" }
        }
        # 无关动作必须原样放行。只调用游戏内置的回调分发器，不运行原版战斗动作。
        [object[]]$arguments = [object[]]::new(11)
        $marker = [object]::new()
        [object]$result = $marker
        if (!$hooks::InvokePrefix($slot.HookId, $null, [ref]$arguments, [ref]$result)) { throw "误拦截 $target" }
        $hooks::InvokePostfix($slot.HookId, $null, $arguments, [ref]$result)
        if (![object]::ReferenceEquals($marker,$result)) { throw "误改返回值 $target" }
        $expected.Remove($target)
    }
} finally {
    $entry.OnUnload()
    $entry.OnUnload()
}
Test-SpellEvents 0
if ($expected.Count -or $hooks::GetRegisteredHooksSnapshot().Count -or [SpellHostProxy]::Removes -ne 1) {
    throw '未覆盖全部目标或卸载后仍有回调'
}
Write-Host "官方入口解析通过，已核对 $($slots.Count) 个原版方法、无关调用放行、三项世界事件、帧监听和重复加载卸载。"
