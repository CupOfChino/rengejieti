using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using BattleSkillEvent;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;
using Newtonsoft.Json;
using UnityEngine;
using BusCombat;
using B = BusCombat.BattleStatus;
using Rng = UnityEngine.Random;

namespace RienPartner
{
    internal static partial class Rien
    {
        // 仅在里恩的攻击菜单中过滤原生动作。技能、道具和防守栏均不改动。
        internal static bool ShowAttack(int id,int ready)=>Skill(id)&&(id<Replica||id==ready);

        static class Seal {
            const string Child="Rien.OrderSeal";
            static Sprite sprite;
            static Texture2D Reference(string name){
                using var input=typeof(Rien).Assembly.GetManifestResourceStream("Rien.Show."+name+".png");
                using var raw=new MemoryStream();input.CopyTo(raw);
                var atlas=new Texture2D(2,2,TextureFormat.RGBA32,false);
                ImageConversion.LoadImage(atlas,raw.ToArray());
                atlas.wrapMode=TextureWrapMode.Clamp;
                return atlas;
            }
            static Sprite Finish(Color32[] pixels,int side,int ppu){
                var tex=new Texture2D(side,side,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
                tex.SetPixels32(pixels);tex.Apply(false,true);
                return Sprite.Create(tex,new Rect(0,0,side,side),new Vector2(.5f,.5f),ppu,0,SpriteMeshType.FullRect);
            }
            // 图四中的实体蓝花，按灰色场景底色计算透明度，保留原始的花心和不对称亮边。
            internal static Sprite Target(){
                const int n=76;
                var atlas=Reference("order-target");
                var pixels=new Color32[n*n];
                for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                    Color c=atlas.GetPixel(55+x,atlas.height-96+y);
                    float chroma=Mathf.Max(c.b,c.g)-c.r;
                    float a=Mathf.Clamp01((chroma-.019f)/.86f);
                    if((x-38)*(x-38)+(y-38)*(y-38)<26)a=1;
                    float gray=.516f*(1-a), divisor=Mathf.Max(a,.01f);
                    pixels[y*n+x]=new Color((c.r-gray)/divisor,(c.g-gray)/divisor,(c.b-gray)/divisor,a);
                }
                UnityEngine.Object.Destroy(atlas);
                return Finish(pixels,n,60);
            }
            internal static Sprite Frame(){
                if(sprite!=null)return sprite;
                // 图七上方一瓣未被 UI 遮挡，以它的实际轮廓、明暗和蓝色渐变环绕图标。
                var atlas=Reference("order-petal");
                const int n=144;
                var pixels=new Color32[n*n];
                for(int j=0;j<pixels.Length;j++){
                    float x=j%n-71.5f,y=j/n-71.5f;
                    float radius=Mathf.Sqrt(x*x+y*y);
                    float turn=Mathf.Repeat(Mathf.Atan2(x,y)+Mathf.PI*.2f,Mathf.PI*.4f)-Mathf.PI*.2f;
                    float along=radius*Mathf.Cos(turn), across=radius*Mathf.Sin(turn);
                    float u=105+across*1.02f,v=54+(67-along)*1.12f;
                    if(v>101||v<47||Mathf.Abs(across)>30)continue;
                    Color c=atlas.GetPixelBilinear((u+.5f)/atlas.width,1-(v+.5f)/atlas.height);
                    float alpha=Mathf.Clamp01((c.b-Mathf.Max(c.r,c.g*.62f)-.08f)*1.67f);
                    float edge=Mathf.Clamp01((Mathf.Max(Mathf.Abs(x),Mathf.Abs(y))-37)*.33f);
                    // 花瓣外保留蓝色的光晕，低饱和的背景和技能底纹不参与叠加。
                    c.a=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.17f,.90f,alpha))*edge*Mathf.Clamp01((101-v)*.18f);
                    pixels[j]=c;
                }
                UnityEngine.Object.Destroy(atlas);
                return sprite=Finish(pixels,n,100);
            }
            internal static void Selected(UnityEngine.UI.Image icon,BattleRole role,BattleSkillData skill){
                Tag(icon,icon?.rectTransform,role,skill);
            }
            internal static void Tag(UnityEngine.UI.Image icon,RectTransform border,BattleRole role,BattleSkillData skill){
                bool marked=icon!=null&&skill!=null&&Skill(skill.Id)&&Mine(role)&&Tagged(role,StateFor(role),skill);
                Show(icon,marked);
                if(marked)icon.transform.Find(Child).GetComponent<SealPulse>().Bind(border??icon.rectTransform,Aura.UnlockTier(role));
            }
            internal static void Show(UnityEngine.UI.Image icon,bool marked){
                if(icon==null)return;
                var old=icon.transform.Find(Child);
                if(!marked){if(old!=null)old.gameObject.SetActive(false);return;}
                if(old!=null){old.gameObject.SetActive(true);return;}
                var go=new GameObject(Child,typeof(RectTransform),typeof(UnityEngine.UI.Image));
                go.layer=icon.gameObject.layer;
                var image=go.GetComponent<UnityEngine.UI.Image>();
                go.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout=true;
                image.sprite=Frame();image.raycastTarget=false;image.preserveAspect=true;
                var t=image.rectTransform;
                t.SetParent(icon.transform,false);
                t.anchorMin=t.anchorMax=new Vector2(.5f,.5f);
                t.anchoredPosition=Vector2.zero;
                go.AddComponent<SealPulse>();
            }
        }
        // 标记只动花和解放粒子。边框由框架按技能原色绘制。
        sealed class SealPulse : MonoBehaviour {
            RectTransform box;
            RectTransform flower;
            readonly UnityEngine.UI.Image[] motes=new UnityEngine.UI.Image[6];
            int tier;
            public void Bind(RectTransform border,int stage){
                flower=(RectTransform)transform;
                box=border;
                tier=stage;
                int count=3+tier;
                for(int i=0;i<motes.Length;i++){
                    if(i>=count){if(motes[i]!=null)motes[i].gameObject.SetActive(false);continue;}
                    if(motes[i]==null){
                        var go=new GameObject("Rien.Petal",typeof(RectTransform),typeof(UnityEngine.UI.Image));
                        go.layer=gameObject.layer;
                        var m=motes[i]=go.GetComponent<UnityEngine.UI.Image>();
                        m.raycastTarget=false;
                        m.rectTransform.SetParent(transform,false);
                    }
                    motes[i].gameObject.SetActive(true);
                    motes[i].sprite=Aura.Art(i==0&&tier>0?3+tier:1);
                }
                LateUpdate();
            }
            void LateUpdate(){
                if(!isActiveAndEnabled||box==null)return;
                float time=Time.unscaledTime;
                float wave=.5f+.5f*Mathf.Sin(time*3.4f);
                transform.localScale=Vector3.one*(.96f+wave*.08f);
                transform.localRotation=Quaternion.Euler(0,0,5f*Mathf.Sin(2f*time));
                Rect rect=box.rect;
                float h=rect.height;
                // 选招按整行高度算，花瓣尖端越过上下边线。头顶槽单独按方形图标算。
                var icon=(RectTransform)flower.parent;
                float ratio=Mathf.Abs(box.lossyScale.y)/Mathf.Max(.001f,Mathf.Abs(icon.lossyScale.y));
                float diameter=box==icon?2.04f*icon.rect.height:1.48f*h*ratio;
                flower.sizeDelta=Vector2.one*diameter;
                for(int i=0;i<3+tier;i++){
                    var m=motes[i];
                    float seed=i*2.39996f,t=Mathf.Repeat(time*(.54f+.04f*tier)+i*.38f,1f);
                    bool star=i==0&&tier>0;
                    float a=seed+t*4f;
                    float u=Mathf.Repeat(.19f+i*.618034f+.06f*Mathf.Sin(a)+.08f*t,1f);
                    float y=(i%2==0?rect.yMax:rect.yMin)+h*(.14f+.08f*t-.48f*t*t);
                    var rt=m.rectTransform;
                    rt.position=box.TransformPoint(new Vector3(rect.xMin+u*rect.width,y,0));
                    float size=2f*h*ratio*(star?.28f:.17f+.04f*Mathf.Cos(seed));
                    rt.sizeDelta=new Vector2(size*(star?1f:.65f+.51f*Mathf.Sin(a)),size);
                    rt.rotation=box.rotation*Quaternion.Euler(0,0,(star?12f:95f)*Mathf.Cos(a));
                    m.color=new Color(1,1,1,.92f*Mathf.Sin(t*Mathf.PI));
                }
            }
        }
        [HarmonyPatch(typeof(BattleSkillSelectElement),nameof(BattleSkillSelectElement.Reset))]
        static class RecycleStamp {
            static void Prefix(BattleSkillSelectElement __instance)=>Seal.Show(__instance.Image_CheckSkillIcon,false);
        }
        // HUD 默认只显示前几项。只移动本段武器的显示组件，不调整原生状态的结算顺序。
        [HarmonyPatch(typeof(HUDBuffElement),nameof(HUDBuffElement.UpdateBuffShow),new[]{typeof(BuffData),typeof(UnityEngine.UI.ScrollRect)})]
        static class ShowWeaponFirst {
            static void Postfix(HUDBuffElement __instance,BuffData __0){
                if(__0?.Id is >=886171 and <=886179)__instance.transform.SetAsFirstSibling();
            }
        }
    }
}
