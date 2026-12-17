using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using HarmonyLib;
using MOD;
using UnityEngine;
using UnityEngine.UI;

namespace RienPartner
{
    internal static partial class Rien
    {
        static BattleSkillData[] PreviewFurioso(BattleRole role){
            var cards=new BattleSkillData[3];
            for(int i=0;i<cards.Length;i++){
                var card=RoofSkill(role,Replica+i);
                if(card.Config==null)return null;
                cards[i]=card;
            }
            return cards;
        }

        // 新版人类面板默认隐藏特殊技能页。只为屋顶敌方开放，保留原生的翻页与说明。
        [HarmonyPatch(typeof(UINewCharacterInfoPanel),nameof(UINewCharacterInfoPanel.InitSubPanels))]
        static class RoofSkillTab {
            static void Postfix(UINewCharacterInfoPanel __instance){
                if(!IsRoofBoss(__instance.CurRole))return;
                var tabs=__instance.subPanelDatas;
                if(tabs.Exists(p=>p.SubPanelType==ENewCharacterInfoSubPanelType.SpecialSkill))return;
                int skill=tabs.FindIndex(p=>p.SubPanelType==ENewCharacterInfoSubPanelType.Skill);
                tabs.Insert(skill+1,new UINewCharacterInfoSubPanelData(ENewCharacterInfoSubPanelType.SpecialSkill,"特殊技能"));
            }
        }

        [HarmonyPatch]
        static class RoofSkillMoves {
            static MethodBase TargetMethod(){
                var open=typeof(UICharacterSpecailSkillInfoPanel).GetMethod(nameof(UICharacterSpecailSkillInfoPanel.Open));
                return open.GetCustomAttribute<AsyncStateMachineAttribute>().StateMachineType
                    .GetMethod("MoveNext",BindingFlags.Instance|BindingFlags.NonPublic);
            }
            // 瓦伦希娜会替换 FindAll。在面板 AddRange 后、原生统计卡数前只改它自己的临时列表。
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,MethodBase __originalMethod){
                var body=instructions.ToList();
                var add=typeof(List<BattleSkillData>).GetMethod(nameof(List<BattleSkillData>.AddRange));
                int at=body.FindIndex(c=>c.opcode==OpCodes.Callvirt&&Equals(c.operand,add));
                var panel=__originalMethod.DeclaringType.GetField("<>4__this",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
                if(at<0||panel==null){
                    Plugin.Warn("未找到特殊技能页的加载入口");
                    return body;
                }
                body.InsertRange(at+1,new[]{
                    new CodeInstruction(OpCodes.Ldarg_0),new CodeInstruction(OpCodes.Ldfld,panel),
                    new CodeInstruction(OpCodes.Call,typeof(RoofSkillMoves).GetMethod(nameof(Fill),BindingFlags.Static|BindingFlags.NonPublic))
                });
                return body;
            }
#if DEP_CURRENT
            static readonly AccessTools.FieldRef<UICharacterSpecailSkillInfoPage,BattleRole> RuntimeRole=
                AccessTools.FieldRefAccess<UICharacterSpecailSkillInfoPage,BattleRole>("_runtimeRole");
            static void Fill(UICharacterSpecailSkillInfoPage panel){
                BattleRole role=RuntimeRole(panel)??panel.CurRole?.Role;
                if(!IsRoofBoss(role))return;
                var cards=PreviewFurioso(role);
#else
            static void Fill(UICharacterSpecailSkillInfoPanel panel){
                if(!IsRoofBoss(panel.CurRole))return;
                var cards=PreviewFurioso(panel.CurRole);
#endif
                if(cards==null)return;
                panel.battleSkillDatas.Clear();
                panel.battleSkillDatas.AddRange(cards);
            }
        }

        // 原生 Fresh 直接写 Text.text，跳过了框架在 SetLocalization 上的图标和段号处理。
        [HarmonyPatch(typeof(UICharacterSpecailSkillInfoElement),nameof(UICharacterSpecailSkillInfoElement.Fresh))]
        static class RoofSkillText {
            [HarmonyPriority(Priority.Last)]
            static void Postfix(UICharacterSpecailSkillInfoElement __instance,BattleSkillData __0){
                if(__0==null||__0.Id<Replica||__0.Id>Last||!IsRoofBoss(__0.Role))return;
                BusCombat.BusApi.Decorate(__instance.Text_Des);
                BusCombat.BusApi.Decorate(__instance.Text_Des_Detail);
            }
        }

        // 人类详情的技能页只填调查技能。另建展示卡，不把强技写入 AI、可选技能或任何实战槽。
        [HarmonyPatch(typeof(UICharacterDetailPanel),"_UpdateCharacterSkillInfo")]
        static class FuriosoPage {
            const string Key="Rien.Furioso";
            static readonly Color32 Gold=new(239,199,133,255), Ink=new(15,12,13,255),
                Dark=new(46,34,29,255), Selected=new(112,40,34,255);
            static RectTransform Area(Transform parent,string name,float l,float b,float r,float t){
                var node=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
                node.SetParent(parent,false);
                node.anchorMin=new Vector2(l,b);node.anchorMax=new Vector2(r,t);
                node.offsetMin=node.offsetMax=Vector2.zero;
                return node;
            }
            static Image Paint(RectTransform node,Color color){
                var image=node.gameObject.AddComponent<Image>();
                image.color=color;
                return image;
            }
            static Text Label(RectTransform box,Font font,int size,string value){
                var text=box.gameObject.AddComponent<Text>();
                text.font=font;text.fontSize=size;text.supportRichText=true;
                text.color=Gold;text.alignment=TextAnchor.MiddleCenter;text.raycastTarget=false;
                text.resizeTextForBestFit=true;text.resizeTextMinSize=Math.Max(7,size/2);text.resizeTextMaxSize=size;
                text.text=value;
                return text;
            }
            static void Postfix(UICharacterDetailPanel __instance){
                var menu=__instance.Trans_CharacterSkillMenu;
                var old=menu.Find(Key);
                if(old!=null){old.gameObject.SetActive(false);UnityEngine.Object.Destroy(old.gameObject);}
                var role=__instance.CurRole;
                if(!IsRoofBoss(role))return;
                var cards=PreviewFurioso(role);
                if(cards==null)return;
                var root=Area(menu,Key,0,0,1,1);
                root.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;
                try{Build(__instance,root,cards,Mathf.Clamp(StateFor(role)?.Version??0,0,2));}
                catch(Exception e){root.gameObject.SetActive(false);Plugin.Warn("强技页 "+e.Message);}
            }
            static async Task Icon(BattleSkillData card,Image image){
                try{await card.GetIcon(sprite=>{
                    if(image==null||sprite==null)return;
                    image.sprite=sprite;image.enabled=true;
                });}catch(Exception e){Plugin.Warn("强技图标 "+e.Message);}
            }
            static void Build(UICharacterDetailPanel panel,RectTransform root,BattleSkillData[] cards,int selected){
                var template=panel.Text_MonsterSkillDesc;
                int size=Math.Max(10,template.fontSize);
                var font=template.font;
                var page=Area(root,"Cards",0,0,1,1);
                Paint(page,Ink);
                var tabs=new Image[3];
                var title=Label(Area(page,"Title",.025f,.695f,.975f,.793f),font,size+2,"");
                Paint(Area(page,"Rule",.025f,.682f,.975f,.687f),Gold).raycastTarget=false;
                var viewport=Area(page,"Scroll",.035f,.04f,.966f,.655f);
                Paint(viewport,Ink);
                viewport.gameObject.AddComponent<RectMask2D>();
                var rules=Area(viewport,"Description",0,1,1,1);
                rules.pivot=Vector2.up;
                var body=Label(rules,font,size,"");
                body.color=new Color32(238,230,220,255);body.alignment=TextAnchor.UpperLeft;
                body.resizeTextForBestFit=false;body.lineSpacing=1.16f;
                body.horizontalOverflow=HorizontalWrapMode.Wrap;body.verticalOverflow=VerticalWrapMode.Overflow;
                rules.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
                var scroll=viewport.gameObject.AddComponent<ScrollRect>();
                scroll.content=rules;scroll.viewport=viewport;scroll.horizontal=false;
                scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=size*2;
                void Read(int index){
                    var card=cards[index];
                    for(int i=0;i<3;i++)tabs[i].color=i==index?Selected:Dark;
                    title.text=card.Name;
                    string text=Regex.Replace(card.NormalDesc.GetValue(),@"\[\[buff:\d+\]\]","");
                    body.text=Regex.Replace(text,@"\[\[stage:([^\]]+)\]\]","<color=#F9CA75>【$1】</color>");
                    scroll.StopMovement();rules.anchoredPosition=Vector2.zero;
                }
                string[] phases={"Replica","Crescendo","Lacrimosa"};
                for(int i=0;i<3;i++){
                    int index=i;
                    var slot=Area(page,phases[i],.022f+i*.263f,.808f,.278f+i*.263f,.98f);
                    tabs[i]=Paint(slot,Dark);
                    var button=slot.gameObject.AddComponent<Button>();button.targetGraphic=tabs[i];
                    button.onClick.AddListener(()=>Read(index));
                    var image=Paint(Area(slot,"Icon",.02f,.06f,.39f,.94f),Color.white);
                    image.preserveAspect=true;image.enabled=false;image.raycastTarget=false;
                    _=Icon(cards[i],image);
                    Label(Area(slot,"Name",.39f,.05f,.98f,.95f),font,size,"Furioso\n"+phases[i]);
                }
                var toggle=Area(root,"Toggle",.818f,.808f,.98f,.98f);
                var switcher=toggle.gameObject.AddComponent<Button>();switcher.targetGraphic=Paint(toggle,Dark);
                var hint=Label(Area(toggle,"Caption",.02f,.05f,.98f,.95f),font,size,"基础技能");
                switcher.onClick.AddListener(()=>{
                    page.gameObject.SetActive(!page.gameObject.activeSelf);
                    hint.text=page.gameObject.activeSelf?"基础技能":"Furioso";
                });
                Read(selected);
            }
        }
    }
}
