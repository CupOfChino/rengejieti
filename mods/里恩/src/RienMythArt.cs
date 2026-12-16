using Game;
using HarmonyLib;
using MOD;
using UnityEngine;
using UnityEngine.UI;

namespace RienPartner
{
    // 图鉴左格的名称和角标是 Image_Self 的子节点，只改图像顶点即可保持框线、标签与按钮原位。
    internal sealed class RienMythArt : BaseMeshEffect
    {
        bool projection;
        // 原版 Text_Des 在标题线下方，字号 6。改成拉伸锚点会与原生自适应高度冲突。
        // 保留原版字体、矩形和折行，效果区由原生 Text_Effect 以 6 至 7 号字排版。
        static void Apply(Image image,MythicalItemData item,bool small,Text intro,Text effect=null)
        {
            if(item?.Index is Rien.Staff or Rien.LostOracle){
                if(intro!=null)intro.supportRichText=true;
                if(effect!=null)effect.supportRichText=true;
            }
            if(image==null)return;
            var fit=image.GetComponent<RienMythArt>();
            if(item?.Index is not (Rien.Staff or Rien.LostOracle)){
                if(fit!=null)fit.enabled=false;
                return;
            }
            fit??=image.gameObject.AddComponent<RienMythArt>();
            fit.projection=small;
            fit.enabled=true;
            image.SetVerticesDirty();
        }

        // 横格保留左侧名称和右上角标。大卡保留下方描述和编号，按原图比例居中。
        internal static Rect Bounds(Rect area,Rect art,bool small)
        {
            var center=new Vector2(area.xMin+area.width*(small?.745f:.50f),
                                   area.yMin+area.height*(small?.49f:.528f));
            float scale=Mathf.Min(area.width*(small?.375f:.82f)/art.width,
                                  area.height*(small?.86f:.31f)/art.height);
            return new Rect(center-art.size*(scale*.5f),art.size*scale);
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if(!IsActive()||vh.currentVertCount<4||!(graphic is Image image))return;
            var sprite=image.overrideSprite;
            if(sprite==null||sprite.rect.width<=0||sprite.rect.height<=0)return;
            var dst=Bounds(image.rectTransform.rect,sprite.rect,projection);
            var v=new UIVertex();
            vh.PopulateUIVertex(ref v,0);
            Vector2 min=v.position,max=min;
            for(int i=1;i<vh.currentVertCount;i++){
                vh.PopulateUIVertex(ref v,i);
                min=Vector2.Min(min,v.position);
                max=Vector2.Max(max,v.position);
            }
            if(max.x<=min.x||max.y<=min.y)return;
            for(int i=0;i<vh.currentVertCount;i++){
                vh.PopulateUIVertex(ref v,i);
                v.position.x=dst.xMin+dst.width*(v.position.x-min.x)/(max.x-min.x);
                v.position.y=dst.yMin+dst.height*(v.position.y-min.y)/(max.y-min.y);
                vh.SetUIVertex(v,i);
            }
        }

        [HarmonyPatch(typeof(UICharacterMythicalItemInfoGradeElement),nameof(UICharacterMythicalItemInfoGradeElement.FreshView))]
        static class Grade {
            static void Postfix(UICharacterMythicalItemInfoGradeElement __instance)=>Apply(__instance.Image_Self,__instance.Data,true,__instance.Text_Des);
        }
        [HarmonyPatch(typeof(UICharacterMythicalItemInfoPanel),nameof(UICharacterMythicalItemInfoPanel.FreshMythicalItemView))]
        static class InfoPanel {
            static void Postfix(UICharacterMythicalItemInfoPanel __instance,MythicalItemData __0)=>Apply(__instance.Image_Item,__0,false,__instance.Text_Des,__instance.Text_Effect);
        }
        [HarmonyPatch(typeof(UICharacterMythicalItemInfoElement),nameof(UICharacterMythicalItemInfoElement.SetData))]
        static class InfoCard {
            static void Postfix(UICharacterMythicalItemInfoElement __instance,MythicalItemData __0)=>Apply(__instance.Image_Item,__0,false,__instance.Text_Des,__instance.Text_Effect);
        }
        [HarmonyPatch(typeof(UIMythicalItemElement),nameof(UIMythicalItemElement.SetData))]
        static class Card {
            static void Postfix(UIMythicalItemElement __instance,MythicalItemData __0)=>Apply(__instance.Image_Item,__0,false,__instance.Text_Des,__instance.Text_Effect);
        }
    }
}
