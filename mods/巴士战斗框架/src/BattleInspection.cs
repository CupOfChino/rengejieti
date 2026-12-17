using System;
using System.Collections.Generic;
using Unity.Cinemachine;
using Game;
#if BUS_GAME_EVENTS
using BattleHelper = BusCombat.Gameplay.LocalBattle;
#else
using HarmonyLib;
#endif
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("BusTest1212")]
namespace BusCombat
{
    // 偏移以原生画面的半宽、高为单位。限制视窗四边，缩回一倍时中心自然归零。
    internal sealed class ViewWindow
    {
        internal float Scale=1,Goal=1,X,Y;
        internal void Wheel(float delta){
            Goal=Math.Min(2f,Math.Max(1f,Goal+delta*.125f));
        }
        internal void Step(float seconds,float dx,float dy){
            float weight=1f-(float)Math.Exp(-22*Math.Max(0,seconds));
            Scale+=(Goal-Scale)*weight;
            if(Math.Abs(Goal-Scale)<.001f)Scale=Goal;
            float edge=1f-1f/Scale;
            X=Math.Min(edge,Math.Max(-edge,X-2*dx/Scale));
            Y=Math.Min(edge,Math.Max(-edge,Y-2*dy/Scale));
        }
        internal void Clear(){Scale=Goal=1;X=Y=0;}
    }

    // 只叠加到本帧的正交输出，不改虚拟相机、关卡默认尺寸、跟随目标或技能运镜。
    internal static class BattleInspection
    {
        static readonly ViewWindow view=new();
        static readonly List<RaycastResult> hits=new();
        static Camera cam;
        static BattleFightContent battle;
        static bool applied,dragging,hooked;
        static Vector3 original,shot;
        static float originalSize,shotSize;
        static Vector2 pointer;
        static int blockedFrame=-1;
        static bool Idle(BattleFightContent f){
            if(f==null||f.CurrentPhase!=EFightPhase.ActionStage||f.IsFightOver||
               f.CurrentResult!=EFightResult.None||f.BattlePerformPause||
#if !BUS_GAME_EVENTS
               BusCinema.Playing||
#endif
               !BattleHelper.IsInBattle||BattleHelper.GameOptionIsBreak||!PrefabSingleton<UIBattlePanel>.HasInstance)return false;
            var ui=PrefabSingleton<UIBattlePanel>.Instance;
            if(!ui.IsOpen||ui.ShowType!=UIBattlePanel.EShowType.ActionShow||ui.IsInNovelState||
               ui.IsInBattleEnhanceSelect||ui.IsBattleActionRunning||ui.IsUsingItem||
               !ui.Trans_SelectAction.gameObject.activeInHierarchy||ui.Trans_BattleLog.gameObject.activeInHierarchy)return false;
            var top=PrefabSingleton<UIRoot>.HasInstance?PrefabSingleton<UIRoot>.Instance.CurrentPanel:null;
            return top==null||top==ui.gameObject;
        }
        // 只在滚轮或左键按下时检查射线。背景装饰图不截获镜头操作。
        static bool OverControl(Vector2 point){
            var es=EventSystem.current;
            if(es==null)return false;
            hits.Clear();
            try{
                es.RaycastAll(new PointerEventData(es){position=point},hits);
                foreach(var hit in hits){
                    var go=hit.gameObject;
                    if(go==null)continue;
                    if(go.GetComponentInParent<Selectable>()!=null||
                       ExecuteEvents.GetEventHandler<IScrollHandler>(go)!=null||
                       ExecuteEvents.GetEventHandler<IDragHandler>(go)!=null||
                       ExecuteEvents.GetEventHandler<IPointerClickHandler>(go)!=null||
                       ExecuteEvents.GetEventHandler<IPointerDownHandler>(go)!=null)return true;
                }
                return false;
            }finally{hits.Clear();}
        }
        internal static void Update(){
            bool active=battle!=null;
            if(blockedFrame==Time.frameCount||!active&&!BattleHelper.IsInBattle)return;
            float wheel=Input.mouseScrollDelta.y;
            if(!active&&wheel<=0)return;
            var fight=BattleHelper.FightContent;
            if(!Application.isFocused||!Idle(fight)||active&&(cam==null||battle!=fight||cam!=BattleHelper.BattleCam)){
                if(active)Reset();
                return;
            }
            var camera=BattleHelper.BattleCam;
            if(camera==null||!camera.orthographic){if(active)Reset();return;}
            Vector2 p=Input.mousePosition;
            bool down=Input.GetMouseButtonDown(0);
            bool inside=p.x>=0&&p.x<Screen.width&&p.y>=0&&p.y<Screen.height;
            if((wheel!=0||down)&&inside&&!OverControl(p)){
                if(wheel!=0)view.Wheel(wheel);
                if(down&&view.Scale>1){dragging=true;pointer=p;}
            }
            if(!active&&view.Goal==1)return;
            if(!active){
                cam=camera;battle=fight;
                if(cam.TryGetComponent<CinemachineBrain>(out var brain)&&brain.isActiveAndEnabled){
                    CinemachineCore.CameraUpdatedEvent.AddListener(AfterBrain);hooked=true;
                }
            }
            if(!Input.GetMouseButton(0)||!inside)dragging=false;
            var delta=dragging?p-pointer:Vector2.zero;
            pointer=p;
            view.Step(Time.unscaledDeltaTime,delta.x/Math.Max(1,Screen.width),delta.y/Math.Max(1,Screen.height));
            if(view.Scale==1&&view.Goal==1)Reset();
        }
        static void AfterBrain(CinemachineBrain brain){
            if(brain.OutputCamera==cam)Apply();
        }
        internal static void LateUpdate(){
            if(battle!=null&&!hooked)Apply();
        }
        static void Apply(){
            if(cam==null||battle!=BattleHelper.FightContent||!Idle(battle)){Reset();return;}
            Restore();
            if(!cam.orthographic)return;
            var t=cam.transform;
            original=t.position;originalSize=cam.orthographicSize;
            shotSize=originalSize/view.Scale;
            shot=original+originalSize*(view.X*cam.aspect*t.right+view.Y*t.up);
            t.position=shot;cam.orthographicSize=shotSize;
            applied=true;
            FollowActors();
        }
        // 原生 HUD 可能早于 Cinemachine 的最终输出更新。用最终投影刷新同一个 HUD，
        // 血条、状态与多槽牌子仍由原生父节点带动，保留编辑和结算阶段的显隐规则。
        static void FollowActors(){
#if BUS_GAME_EVENTS || DEP_CURRENT
            if(battle==null||cam==null||battle!=BattleHelper.FightContent)return;
            var allies=battle.Allies;
            var enemies=battle.CurWaveEnemies;
            if(allies!=null)foreach(var actor in allies)Follow(actor);
            if(enemies!=null)foreach(var actor in enemies)Follow(actor);
#endif
        }
#if BUS_GAME_EVENTS || DEP_CURRENT
        static void Follow(BattleRole actor){
            var hud=actor?.Model?.Hud;
            if(hud!=null&&hud.gameObject.activeInHierarchy&&hud.Model==actor.Model)hud.FollowRolePos();
        }
#endif
        static void Restore(){
            if(!applied)return;
            applied=false;
            if(cam==null)return;
            if(cam.transform.position.Equals(shot))cam.transform.position=original;
            if(cam.orthographicSize.Equals(shotSize))cam.orthographicSize=originalSize;
        }
        internal static void Reset(){
            blockedFrame=Time.frameCount;
            if(hooked){CinemachineCore.CameraUpdatedEvent.RemoveListener(AfterBrain);hooked=false;}
            bool moved=applied;
            Restore();
            if(moved)FollowActors();
            view.Clear();dragging=false;cam=null;battle=null;
        }
#if !BUS_GAME_EVENTS
        [HarmonyPatch(typeof(UIBattlePanel),"_OnClickActionTypeButton")]
        static class Choose {static void Prefix()=>Reset();}
        [HarmonyPatch(typeof(UIBattlePanel),"_OnNextPhaseButtonClicked")]
        static class Order {static void Prefix()=>Reset();}
        [HarmonyPatch(typeof(UIBattlePanel),nameof(UIBattlePanel.SwitchToShow))]
        static class Switch {
            static void Prefix(UIBattlePanel.EShowType __0){
                if(__0!=UIBattlePanel.EShowType.ActionShow)Reset();
            }
        }
        [HarmonyPatch(typeof(BattleFightContent),nameof(BattleFightContent.EnterPhase))]
        static class Phase {static void Prefix()=>Reset();}
        [HarmonyPatch(typeof(BattleFightContent),nameof(BattleFightContent.UninstallOnRestart))]
        static class Retry {static void Prefix()=>Reset();}
#endif
    }
}
