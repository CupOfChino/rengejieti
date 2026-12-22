#Requires -Version 7.2
# 独立 PowerShell 进程中检查真实保护与接待入口。只替代游戏对象和播放端，不向游戏目录写入文件。
$ErrorActionPreference='Stop'
$mod=Split-Path -Parent $PSScriptRoot
$bus=Get-Content -Raw -LiteralPath "$mod/../巴士战斗框架/src/BattleMedia.cs"
$scene=Get-Content -Raw -LiteralPath "$mod/src/ValennaBattleScene.cs"
$plugin=Get-Content -Raw -LiteralPath "$mod/src/ValennaPlugin.cs"
$route=Get-Content -Raw -LiteralPath "$mod/src/ValennaBossEncounter.cs"
if($route -notmatch 'using var media = ValennaBattleScene\.OpenReception\(\);\s*var completion = await fight\.EnterAndCaptureCompletion' -or
   $plugin -notmatch 'ValennaBattleScene\.ProtectReception\(\);\s*ReceptionCinema\.TryEnter\(' -or
   (Get-Content -Raw -LiteralPath "$mod/src/ValennaHunt.cs") -notmatch 'ValennaBattleScene\.ReleaseReception\(fight\)' -or
   (Get-Content -Raw -LiteralPath "$mod/src/ReceptionCinema.cs") -notmatch 'ValennaBattleScene\.MediaDenied'){
    throw '需复查接待战的申请、卸载和片尾入口'
}
$code=$scene.Substring($scene.IndexOf('private const string Owner'),$scene.IndexOf('private const string Action')-$scene.IndexOf('private const string Owner'))
$methods=$scene.Substring($scene.IndexOf('private static ReceptionMedia _media;'))
$methods=$methods.Substring(0,$methods.IndexOf('internal static void ClearReceptionWindow()'))
$prefix=[regex]::Match($plugin,'(?s)class BattleSetup\s*\{\s*#if DEP_CURRENT\s*(?://[^\r\n]*\s*)?\[HarmonyPriority\(Priority.First\).*?(private static void Prefix\(EBuffTriggerType __0\).*?\})').Groups[1].Value
if(!$prefix){throw '缺少优先于领域的战前保护'}
$pre=@'
#define DEP_CURRENT
#pragma warning disable 0649
using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using HarmonyLib;
using Game;
using BusCombat;
namespace HarmonyLib {
 class HarmonyPatch : Attribute {}
 static class AccessTools { public static MethodInfo Method(Type type,string name)=>type.GetMethod(name); }
}
namespace BusCombat { static class BusPlugin { public static void LogError(string msg)=>throw new Exception(msg); } }
namespace Game {
 public class BattleFightContent {
  public bool IsFightOver, IsRestartBattleBreak, IsGiveUpBattleBreak;
  public void UnInstall(){} public void UninstallOnRestart(){}
 }
 class ModuleRecordData {}
 enum EBuffTriggerType { BeforeBattleStart, BattleStart }
 static class BattleHelper { internal static ModuleRecordData Record=new(); internal static BattleFightContent FightContent; }
}
'@
$test=@'
public static class ValennaBattleScene {
 const string Action="test";
 static void AttachBackground(){}
 static class DomainApi {
  public static int Calls;
  public static bool PlayBgm(string id,string scene,string action) {
   if(!BattleMedia.Allows(BattleHelper.FightContent,id)) throw new Exception("播放标识不匹配");
   Calls++; return true;
  }
  public static bool PlayVisual(string id,string scene,string action)=>PlayBgm(id,scene,action);
  public static bool PlayBackground(string id,string scene,string action)=>PlayBgm(id,scene,action);
 }
 static class ValennaReceptionMusic {
  public static bool Active;
  public static void Begin(BattleFightContent f,string path){Active=true;}
  public static void EndFor(BattleFightContent f){Active=false;}
 }
 static int checks;
 static void Check(bool ok,string name){if(!ok) throw new Exception(name);checks++;}
 public static int Run(){
  _assets=".";
  var fight=BattleHelper.FightContent=new BattleFightContent();
  int starts=0;
  BattleMedia.ProtectionStarted+=f=>starts++;
  Prefix(EBuffTriggerType.BattleStart);
  Play();
  Check(BattleMedia.Allows(fight,null) && DomainApi.Calls==1 && starts==0,"普通伙伴战");
  using(var full=OpenReception()){
   BattleHelper.FightContent=null;
   ProtectReception();
   Check(starts==0,"尚未入战");
   BattleHelper.FightContent=fight;
   PlayOpening(fight);
   Check(ValennaReceptionMusic.Active && starts==1 && PlayIntroVisual(),"开场曲前取得保护");
   Prefix(EBuffTriggerType.BeforeBattleStart);
   Prefix(EBuffTriggerType.BattleStart);
   PlayFullMusic(); Play();
   Check(starts==1 && DomainApi.Calls==3 && !BattleMedia.Allows(fight,null),"二阶段沿用保护，伙伴装填不换景");
   ReleaseReception(new BattleFightContent());
   Check(!BattleMedia.Allows(fight,null),"忽略其他战斗的退出");
   ReleaseReception(fight);
   ProtectReception();
   Check(BattleMedia.Allows(fight,null) && !ValennaReceptionMusic.Active,"卸载后不重抢");
   Prefix(EBuffTriggerType.BeforeBattleStart);
   Check(starts==2 && !BattleMedia.Allows(fight,null),"重开复用战斗对象");
  }
  Check(BattleMedia.Allows(fight,null),"结束释放");
  try{
   using var direct=OpenReception();
   Prefix(EBuffTriggerType.BattleStart);
   Check(starts==3 && !BattleMedia.Allows(fight,null),"直接接待从首个战斗回调开始保护");
   PlayFullMusic();
   Check(DomainApi.Calls==4,"直接接待播放长版");
   throw new OperationCanceledException();
  }catch(OperationCanceledException){}
  Check(BattleMedia.Allows(fight,null),"取消释放");
  using(var other=BattleMedia.Protect(fight,"other")){
   using var blocked=OpenReception();
   ProtectReception(); PlayOpening(fight); PlayFullMusic();
   Check(MediaDenied && !PlayIntroVisual() && !ValennaReceptionMusic.Active && DomainApi.Calls==4,"他方持有时不接管");
   ReleaseReception(fight);
   Check(MediaDenied && !BattleMedia.Allows(fight,Owner),"不误释放他方且片尾不抢播");
  }
  var old=OpenReception(); ProtectReception();
  using(var next=OpenReception()){
   ProtectReception(); old.Dispose();
   Check(!BattleMedia.Allows(fight,null),"旧接待异步退出不影响新接待");
   CloseReception();
   Check(BattleMedia.Allows(fight,null),"插件卸载");
  }
  return checks;
 }
'@
# 两个条件块分别由原文件中的 #endif 闭合，在截取边界补齐。
$parts=@($pre,$bus.Substring($bus.IndexOf('namespace BusCombat')),$test,$code,$prefix,'#if DEP_CURRENT',$methods,'#endif','}')
Add-Type -TypeDefinition ($parts -join [Environment]::NewLine)
Write-Host "接待保护通过 $([ValennaBattleScene]::Run()) 项内存检查。"
