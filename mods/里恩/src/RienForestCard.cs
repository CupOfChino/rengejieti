using System.Threading.Tasks;
using Game;
using Game.SkillData;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace RienPartner
{
    internal static partial class Rien
    {
        static BattleSkillSelectElement forestRow;
        static CanvasGroup forestGroup;
        static Button forestButton;
        static float rowAlpha;
        static bool rowRaycasts,addedGroup;

#if DEP_CURRENT
        // 选敌时原生 HUD 可能只收到 Attack 标记，既没有技能 ID 也没有技能名。
        // 只跟随对决中良秀实际装备的卡，切换到确认牌或撤销时归还原图。
        sealed class ForestSlot {
            Image bound;
            Sprite prior;
            Image editor;
            public void Clear(){
                if(bound!=null&&bound.overrideSprite==forestAction)bound.overrideSprite=prior;
                bound=null;prior=null;
                if(editor!=null){editor.gameObject.SetActive(false);Object.Destroy(editor.gameObject);}
                editor=null;
            }
            public void Refresh(DuelBoard duel,BattleFightContent fight){
                var role=duel.Lead;
                var hud=role.Model?.Hud;
                var action=fight.GetLocalActionSelectionBehaviourData(role)??role.CurrentBehaviourData;
                if(hud==null||forestAction==null||action==null||
                   (action.BattleSkillData?.Id!=RoofRules.Forest&&
                    (string.IsNullOrEmpty(duel.Menu[0].SourceKey)||action.BattleSkillDataSourceKey!=duel.Menu[0].SourceKey))){
                    Clear();return;
                }
                var anchor=SlotAnchor?.Invoke(role,0);
                var icon=anchor!=null&&anchor.gameObject.activeInHierarchy?
                    anchor.Find("Image_SkillIcon")?.GetComponent<Image>():null;
                if(icon==null)icon=hud.Image_SkillIcon;
                if(bound!=icon){
                    Clear();
                    bound=icon;
                }
                if(icon!=null&&icon.overrideSprite!=forestAction){
                    prior=icon.overrideSprite==icon.sprite?null:icon.overrideSprite;
                    icon.overrideSprite=forestAction;
                }
                // 编辑行动牌与已选技能牌是两棵独立的 UI。保留原牌的动画和点击区域。
                var hint=hud.Trans_EditorAction;
                bool editing=hint!=null&&hint.gameObject.activeInHierarchy&&
                    (icon==null||!icon.gameObject.activeInHierarchy);
                if(editor!=null)editor.enabled=editing;
                if(!editing||editor!=null)return;
                var go=new GameObject("RienForestAction",typeof(RectTransform),typeof(LayoutElement),typeof(Image));
                go.layer=hint.gameObject.layer;
                go.GetComponent<LayoutElement>().ignoreLayout=true;
                editor=go.GetComponent<Image>();
                editor.raycastTarget=false;editor.preserveAspect=true;editor.sprite=forestAction;
                var rect=editor.rectTransform;
                rect.SetParent(hint,false);
                rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);
                rect.anchoredPosition=Vector2.zero;
                float side=icon!=null?icon.rectTransform.rect.width:0;
                rect.sizeDelta=Vector2.one*(side>0?side:100);
            }
        }
#endif

        // 原生行仍负责选技、可用性和键盘输入。卡固定在攻击列表视口内，无需拖动一条空行。
        static void ShowForestCard(BattleSkillSelectElement row){
            if(forestPortrait==null||Board is not {} duel||row.SkillData!=duel.Menu[0]||row.Button_Click==null)return;
            var scroll=row.GetComponentInParent<ScrollRect>(true);
            if(scroll==null)return;
            HideForestCard();
            var viewport=scroll.viewport!=null?scroll.viewport:(RectTransform)scroll.transform;
            var go=new GameObject("RienForestCard",typeof(RectTransform),typeof(LayoutElement),typeof(Image),typeof(Button));
            go.GetComponent<LayoutElement>().ignoreLayout=true;
            var art=go.GetComponent<Image>();
            art.sprite=forestPortrait;
            art.preserveAspect=true;
            art.rectTransform.SetParent(viewport,false);
            art.rectTransform.anchorMin=art.rectTransform.anchorMax=art.rectTransform.pivot=new Vector2(.5f,.5f);
            art.rectTransform.anchoredPosition=Vector2.zero;
            forestButton=go.GetComponent<Button>();
            forestButton.targetGraphic=art;
            forestButton.navigation=new Navigation{mode=Navigation.Mode.None};
            var colors=forestButton.colors;
            colors.normalColor=new Color(.94f,.92f,.9f);
            colors.highlightedColor=Color.white;
            colors.pressedColor=new Color(1,.73f,.46f);
            forestButton.colors=colors;
            forestButton.onClick.AddListener(()=>{
                if(Board==duel&&row==forestRow&&row.isActiveAndEnabled&&row.SkillData==duel.Menu[0]&&
                   row.Button_Click.IsInteractable())row.Button_Click.onClick.Invoke();
            });
            forestRow=row;
            forestGroup=row.GetComponent<CanvasGroup>();
            addedGroup=forestGroup==null;
            if(addedGroup)forestGroup=row.gameObject.AddComponent<CanvasGroup>();
            rowAlpha=forestGroup.alpha;rowRaycasts=forestGroup.blocksRaycasts;
            forestGroup.alpha=0;forestGroup.blocksRaycasts=false;
            FitForestCard();
        }
        static void FitForestCard(){
            if(forestButton==null)return;
            if(forestRow==null||Board==null){HideForestCard();return;}
            var rect=(RectTransform)forestButton.transform;
            var area=((RectTransform)rect.parent).rect;
            var size=forestPortrait.rect.size;
            float scale=Mathf.Min(area.width/size.x,area.height/size.y)*.96f;
            rect.sizeDelta=size*Mathf.Clamp(scale,0,1);
            forestButton.gameObject.SetActive(forestRow.gameObject.activeInHierarchy);
            forestButton.interactable=forestRow.Button_Click.IsInteractable();
        }
        static void HideForestCard(){
            if(forestButton!=null){
                forestButton.gameObject.SetActive(false);
                Object.Destroy(forestButton.gameObject);
            }
            if(forestGroup!=null){
                forestGroup.alpha=rowAlpha;forestGroup.blocksRaycasts=rowRaycasts;
                if(addedGroup)Object.Destroy(forestGroup);
            }
            forestRow=null;forestGroup=null;forestButton=null;
        }
#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleSkillSelectElement),"Reset")]
        static class ResetForestRow {
            static void Prefix(BattleSkillSelectElement __instance){
                if(forestRow==__instance)HideForestCard();
            }
        }
#endif
        // 部分版本会自动选择唯一敌人。仅在原生选技完成后仍等待选敌时补一次，不代按下令。
        static async Task EquipForest(Task selection,UIBattlePanel panel,DuelBoard duel){
            await selection;
            if(Board!=duel||panel==null||panel.ShowType!=UIBattlePanel.EShowType.TargetSelect||
               BattleHelper.BattleHeroInfo!=duel.Lead||duel.Confirmed())return;
#if DEP_CURRENT
            var action=BattleHelper.FightContent.GetLocalActionSelectionBehaviourData(duel.Lead)??duel.Lead.CurrentBehaviourData;
#else
            var action=duel.Lead.CurrentBehaviourData;
#endif
            if(action?.BattleSkillData==duel.Menu[0]&&action.Targets?.Count==0&&duel.Boss.Model?.Hud?.CanSelectTarget==true)
                panel.AddTarget(duel.Boss);
        }

        // 多行动槽读取技能实例，正式版原生 HUD 则读取显示快照。将边框和近景作为一张透明图交给两者。
        [HarmonyPatch(typeof(BattleSkillData),nameof(BattleSkillData.GetIcon),new[]{typeof(UnityAction<Sprite>)})]
        static class ForestSkillIcon {
            static bool Prefix(BattleSkillData __instance,UnityAction<Sprite> __0,ref Task __result){
                if(forestAction==null||__instance.Id!=RoofRules.Forest||Board==null)return true;
                __0?.Invoke(forestAction);__result=Task.CompletedTask;
                return false;
            }
        }
#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleSkillData),nameof(BattleSkillData.GetDisplayIcon))]
        static class ForestHudIcon {
            static bool Prefix(BattleHudSkillIconDisplayData __0,ref Task<Sprite> __result){
                if(forestAction==null||__0?.SkillId!=RoofRules.Forest||Board==null)return true;
                __result=Task.FromResult(forestAction);
                return false;
            }
        }
#endif
    }
}
