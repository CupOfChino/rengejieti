using System;
using System.Collections.Generic;
using Game;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace RienPartner
{
    internal static partial class Rien
    {
        static readonly Func<BattleRole,int,RectTransform> SlotAnchor=
            BindSlotApi<Func<BattleRole,int,RectTransform>>("GetSlotAnchor");
        static readonly List<AimMarker> aimMarkers=new();
        // AddTarget 同步进入 AddTargetAsync，前置捕获本次点击，只有原生选敌完成后才登记。
        static BattleActiveBehaviorData clickedPlan;

#if DEP_CURRENT
        // 提示和战斗日志共用对象池。仅在里恩的拆火提示标题旁显示同一枚绿色警告。
        [HarmonyPatch(typeof(BattleLogElement),nameof(BattleLogElement.SetElement))]
        static class InterceptTip {
            static void Postfix(BattleLogElement __instance,string __1){
                var title=__instance.Text_LogTitle;
                if(title==null)return;
                const string name="RienIntercept";
                var icon=title.transform.Find(name)?.GetComponent<Image>();
                if(clashBadge==null||__1==null||(!__1.Contains("拆火｜")&&!__1.Contains("Intercept |"))){
                    if(icon!=null)icon.enabled=false;
                    return;
                }
                if(icon==null){
                    var go=new GameObject(name,typeof(RectTransform),typeof(Image),typeof(LayoutElement));
                    go.GetComponent<LayoutElement>().ignoreLayout=true;
                    icon=go.GetComponent<Image>();icon.raycastTarget=false;
                    icon.rectTransform.SetParent(title.transform,false);
                }
                icon.sprite=clashBadge;icon.preserveAspect=true;icon.enabled=true;
                var rect=icon.rectTransform;
                float side=title.fontSize;
                int align=(int)title.alignment%3;
                rect.anchorMin=rect.anchorMax=new Vector2(align*.5f,.5f);
                rect.sizeDelta=new Vector2(side,side);
                rect.anchoredPosition=new Vector2(align==2?-title.preferredWidth-side*.8f:
                    title.preferredWidth*(1-align*.5f)+side*.8f,0);
            }
        }
#endif

        static bool AimContext(out BattleRole boss,out BattleRole actor,out RoofBattle roof){
            boss=actor=null;roof=null;
            if(SlotAnchor==null||!BattleHelper.IsInBattle||BattleHelper.GameOptionIsBreak||
               !PrefabSingleton<UIBattlePanel>.HasInstance)return false;
            var panel=PrefabSingleton<UIBattlePanel>.Instance;
            if(panel==null||!panel.IsOpen||panel.IsChangeTeamPos||panel.ShowType!=UIBattlePanel.EShowType.TargetSelect)return false;
            boss=RoofActor();
            if(StateFor(boss) is not {Roof:{Special:false,FinalRound:<0} r} s||
               boss.GetTraitData(ClashTrait)==null||boss.Model==null||boss.Model.Hud==null||
               !boss.Model.Hud.CanSelectTarget||boss.Model.Hud.Button_TargetSelect==null||
               !boss.Model.Hud.Button_TargetSelect.gameObject.activeInHierarchy)return false;
            actor=BattleHelper.BattleHeroInfo;
            if(!Alive(actor)||!actor.IsAlly||actor.IsUnableAct||!Enemy(boss,actor))return false;
#if DEP_CURRENT
            var action=BattleHelper.FightContent.GetLocalActionSelectionBehaviourData(actor)??actor.CurrentBehaviourData;
#else
            var action=actor.CurrentBehaviourData;
#endif
            if(!SinglePull(action))return false;
            bool locked=actor==s.Mistaken&&r.Plans.Exists(a=>a.BattleSkillData?.Id==Daughter);
            if(!RoofRules.CanPull(actor.Data.Speed,boss.Data.Speed,actor==s.Target,locked))return false;
            roof=r;
            return true;
        }

        static bool AvailablePlan(RoofBattle roof,BattleRole boss,BattleRole actor,BattleActiveBehaviorData plan){
            if(!OrdinaryPlan(plan)||plan.IsRunning||plan.ActionFinish||!roof.Plans.Contains(plan))return false;
            int current=EditRoofSlot?.Invoke(actor)??0;
            foreach(var pair in roof.Picks){
                var (owner,index)=pair.Key;
                if(pair.Value.plan!=plan||(owner==actor&&index==current)||!Alive(owner))continue;
                var command=RoofCommand(owner,index);
                if(owner.Data.Speed>=actor.Data.Speed&&SinglePull(command)&&command.Targets.Contains(boss))return false;
            }
            return true;
        }

        // 复用多行动槽的按钮，保留悬停详情。标记跟随牌面，不参与射线检测。
        sealed class AimMarker {
            internal readonly RectTransform Anchor;
            internal readonly BattleActiveBehaviorData Plan;
            readonly Button button;
            readonly GameObject frame;
            internal AimMarker(RectTransform anchor,Button hit,BattleActiveBehaviorData plan,HUDElement hud){
                Anchor=anchor;Plan=plan;button=hit;
                frame=new GameObject("RienSlotTarget",typeof(RectTransform),typeof(LayoutElement),typeof(CanvasGroup));
                frame.GetComponent<LayoutElement>().ignoreLayout=true;
                frame.GetComponent<CanvasGroup>().blocksRaycasts=false;
                var rect=(RectTransform)frame.transform;
                rect.SetParent(anchor,false);
                rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
                rect.offsetMin=rect.offsetMax=Vector2.zero;
                if(hud.Anim_TargetSelect!=null){
                    var template=hud.Anim_TargetSelect;
                    // 外层负责适配，内层 Animator 可照常播放人物的选中动画。
                    var fit=(RectTransform)new GameObject("Target",typeof(RectTransform)).transform;
                    fit.SetParent(rect,false);
                    fit.sizeDelta=rect.rect.size;
                    var mark=UnityEngine.Object.Instantiate(template,fit,false);
                    foreach(var graphic in mark.GetComponentsInChildren<Graphic>(true))graphic.raycastTarget=false;
                    // 人物框按角色尺寸制作，用实际图形范围等比缩放，避免遮住邻槽。
                    mark.gameObject.SetActive(true);
                    var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(fit,mark.transform);
                    float scale=Mathf.Min(rect.rect.width/Mathf.Max(1,bounds.size.x),rect.rect.height/Mathf.Max(1,bounds.size.y))*1.12f;
                    fit.localScale=Vector3.one*scale;
                    fit.anchoredPosition=-(Vector2)bounds.center*scale;
                }
                // 缩小后人物框的细线容易淹没在技能图里，四角额外沿用对抗的绿色。
                foreach(var corner in new[]{Vector2.zero,Vector2.up,Vector2.right,Vector2.one}){
                    Corner(rect,corner,new Vector2(10,2));
                    Corner(rect,corner,new Vector2(2,10));
                }
                button.onClick.AddListener(Click);
            }
            static void Corner(RectTransform parent,Vector2 corner,Vector2 size){
                var edge=new GameObject("Corner",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
                edge.raycastTarget=false;edge.color=new Color32(96,239,94,255);
                var r=edge.rectTransform;
                r.SetParent(parent,false);
                r.anchorMin=r.anchorMax=r.pivot=corner;
                r.anchoredPosition=(corner-new Vector2(.5f,.5f))*4;
                r.sizeDelta=size;
            }
            void Click(){
                if(!AimContext(out var boss,out var actor,out var roof)||!AvailablePlan(roof,boss,actor,Plan))return;
                clickedPlan=Plan;
                try{PrefabSingleton<UIBattlePanel>.Instance.AddTarget(boss);}
                finally{clickedPlan=null;}
            }
            internal void Remove(){
                if(button!=null)button.onClick.RemoveListener(Click);
                if(frame!=null){frame.SetActive(false);UnityEngine.Object.Destroy(frame);}
            }
        }

        static void TrimAim(int count){
            for(int i=aimMarkers.Count-1;i>=count;i--){
                aimMarkers[i].Remove();aimMarkers.RemoveAt(i);
            }
        }
        static void ClearAim()=>TrimAim(0);
        internal static void RefreshAim(){
            FitForestCard();
            if(!AimContext(out var boss,out var actor,out var roof)){ClearAim();return;}
            int visible=0,count=SlotCount?.Invoke(boss)??0;
            for(int i=0;i<count;i++){
                var plan=SlotData?.Invoke(boss,i);
                if(!AvailablePlan(roof,boss,actor,plan))continue;
                var anchor=SlotAnchor(boss,i);
                if(anchor==null||!anchor.gameObject.activeInHierarchy)continue;
                if(visible<aimMarkers.Count&&(aimMarkers[visible].Anchor!=anchor||aimMarkers[visible].Plan!=plan))
                    TrimAim(visible);
                if(visible==aimMarkers.Count){
                    var button=anchor.Find("Button_SkillIcon")?.GetComponent<Button>();
                    if(button==null||!button.isActiveAndEnabled||!button.IsInteractable())continue;
                    aimMarkers.Add(new AimMarker(anchor,button,plan,boss.Model.Hud));
                }
                visible++;
            }
            TrimAim(visible);
        }
    }
}
