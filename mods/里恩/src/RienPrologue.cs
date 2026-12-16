using System;
using System.IO;
using System.Threading.Tasks;
using Game;
using GamePlayEvent.TimeLine;
using HarmonyLib;
using MOD;
using Newtonsoft.Json;
using UnityEngine;

namespace RienPartner
{
    internal static partial class Rien
    {
        // S950B 是接待前的文字团剧情。S950I1 从进入战场开始，重开只重播后者。
        sealed class PrologueLine {
            public int id { get; set; }
            public string speaker { get; set; }
            public string text { get; set; }
        }
        static PrologueLine[] ReadPrologue(){
            using var stream=typeof(Plugin).Assembly.GetManifestResourceStream("Rien.Roof.S950B.json");
            using var reader=new StreamReader(stream);
            var rows=JsonConvert.DeserializeObject<PrologueLine[]>(reader.ReadToEnd());
            if(rows?.Length!=52)throw new InvalidDataException("S950B 战前对白不完整");
            return rows;
        }
        static BasePlotViewData ProloguePlot(PrologueLine line){
            // 原生 GetNotRichText 会吞掉整句 <时钟语>，只在显示时替换括号。
            var content=RoofText(line.text.Replace('<','＜').Replace('>','＞'));
            if(line.speaker=="旁白")
                return new TextContentNarratorPlotViewData{IsNarrator=true,KeyData=content};
            string portrait=line.speaker switch {
                "里恩"=>"father","良秀"=>"daughter","但丁"=>"manager",
                _=>throw new InvalidDataException("未知战前角色 "+line.speaker)
            };
            bool right=portrait=="father";
            return new RoleDialogData{
                KeyData=content,RoleNameKeyData=RoofText(line.speaker),IsNpc=right,
                RoleDir=right?NpcEachDialogOption.EachData.EDir.Right:NpcEachDialogOption.EachData.EDir.Left,
                HeadSprite=new TextureResourceReference{ReferenceType=ETextureReferenceType.HeadIcon,Key="rien_prologue_"+portrait}
            };
        }

        // 原生对话按图片原尺寸布局。但丁原图 140px，显示时与两张 Wiki 头像同为 70px。
        [HarmonyPatch(typeof(UIAvgDialogElement),nameof(UIAvgDialogElement.Fresh))]
        static class PrologueHead {
            static void Postfix(UIAvgDialogElement __instance,Sprite __1,LocalizationKeyData __2){
                if(reading==null||__2?.InputText!="但丁"||__1==null)return;
                __instance.Image_HeadIconLeft.rectTransform.sizeDelta=new Vector2(70,70);
            }
        }

        sealed class Reading {
            public ModuleRecordData Record;
            public bool Skip;
            public bool Active=>InLobby(Record)&&!BattleHelper.GameOptionIsBreak&&AvgPresenterHelper.IsAvgMode;
        }
        static Reading reading;
        internal static void DrawPrologueSkip(){
            var session=reading;
            if(session==null||session.Skip||!session.Active)return;
            float scale=Mathf.Clamp(Screen.height/900f,.85f,2f);
            var rect=new Rect(Screen.width-156*scale,66*scale,135*scale,39*scale);
            var style=new GUIStyle(GUI.skin.button){fontSize=Mathf.RoundToInt(17*scale)};
            if(GUI.Button(rect,"跳过剧情  [S]",style))session.Skip=true;
        }
        internal static void UpdatePrologue(){
            var session=reading;
            if(session==null||!session.Active)return;
            if(Input.GetKeyDown(KeyCode.S))session.Skip=true;
            // 原生逐字显示和等待点击各有一次等待，均须退出。不能让旧任务在进入战场后继续改 UI。
            if(session.Skip&&MonoSingleton<AvgPresenter>.Instance.IsNeedClickContiue)
                MonoSingleton<AvgPresenter>.Instance.EnableContinueFlag(false);
        }
        static async Task<bool> PlayPrologue(ModuleRecordData record){
            var session=reading=new Reading{Record=record};
            try{
                var rows=ReadPrologue();
                Plugin.RoofLog($"开始接待，战前对白 {rows.Length} 条");
                foreach(var line in rows){
                    if(!session.Active||reading!=session)return false;
                    if(session.Skip)break;
                    await MonoSingleton<AvgPresenter>.Instance.AddAndShowData(ProloguePlot(line));
                }
                Plugin.RoofLog(session.Skip?"跳过战前剧情":"战前剧情结束");
                return reading==session&&session.Active;
            }catch(Exception e){
                Plugin.Warn("战前剧情未能完成 "+e);
                if(session.Active)await PrefabSingleton<UIMsgConfirmPanel>.Instance.ShowExplain("战前剧情加载失败，已返回准备。","确定");
                return false;
            }finally{
                if(reading==session)reading=null;
            }
        }
    }
}
