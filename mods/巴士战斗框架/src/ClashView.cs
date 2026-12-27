#if DEP_CURRENT
using System;
using System.Text;
using System.Threading.Tasks;
using Game;
using MOD;
using UnityEngine;
using UnityEngine.UI;

namespace BusCombat
{
    internal static class ClashView
    {
        static Font font;
        static RectTransform Panel(Transform parent,string name,float x,float y,float w,float h,Color bg){
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent,false);r.anchorMin=r.anchorMax=new Vector2(.5f,1);
            r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(w,h);
            if(bg.a>0){var image=r.gameObject.AddComponent<Image>();image.color=bg;image.raycastTarget=false;}
            return r;
        }
        static Text Label(Transform parent,float x,float y,float w,float h,int size,Color color){
            var text=Panel(parent,"Clash",x,y,w,h,Color.clear).gameObject.AddComponent<Text>();
            text.raycastTarget=false;text.alignment=TextAnchor.MiddleCenter;text.font=font;
            text.fontSize=size;text.fontStyle=FontStyle.Bold;text.color=color;
            text.resizeTextForBestFit=true;text.resizeTextMinSize=14;text.resizeTextMaxSize=size;
            text.supportRichText=false;
            return text;
        }
        static string Num(double n)=>n.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture);
        static string Faces(ClashRoll roll){
            var s=new StringBuilder();
            foreach(bool heads in roll.Faces)s.Append(heads?"● ":"○ ");
            return s.ToString();
        }
        static string Header(ClashPower a,ClashPower b)=>a.Name+"   "+Num(a.Low(b))+" – "+Num(a.High(b))+"    "+a.Heads+"%";
        static string Break(ClashPower skill,ClashPower other)=>skill.Coin==ClashCoin.Red&&other.Coin==ClashCoin.Sever?
            "红币截除":skill.Coin!=ClashCoin.Normal?"退拼 · 保留攻击":"硬币破碎";
        internal static async Task Show(BattleRole actor,BattleRole target,CoinClash clash,Func<bool> live){
            GameObject ui=null;
            try{
                if(font==null){
                    var fonts=MODToolConfig.Instance?.LocalizationFonts;
                    if(fonts!=null)foreach(var f in fonts)if(f!=null&&f.HasCharacter('拼')){font=f;break;}
                    if(font==null)font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","SimHei","Arial"},40);
                }
                bool swap=!actor.IsAlly;
                var a=swap?clash.Second.Skill:clash.First.Skill;
                var b=swap?clash.First.Skill:clash.Second.Skill;
                ui=new GameObject("BusCombat.Clash",typeof(RectTransform),typeof(Canvas));
                var canvas=ui.GetComponent<Canvas>();
                canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32000;
                var scale=ui.AddComponent<CanvasScaler>();
                scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scale.referenceResolution=new Vector2(1600,900);
                var gold=new Color(1,.82f,.41f);
                var plate=Panel(ui.transform,"Versus",0,-145,1110,158,new Color(.045f,.022f,.026f,.92f));
                foreach(int y in new[]{0,-158})Panel(plate,"Edge",0,y,1110,2,gold);
                var names=new Text[2];var score=new Text[2];var coins=new Text[2];
                for(int j=0;j<2;j++){
                    int sign=j==0?-1:1;
                    var skill=j==0?a:b;
                    var color=skill.Coin==ClashCoin.Sever?new Color(.45f,1,.68f):skill.Coin==ClashCoin.Red?new Color(1,.34f,.27f):gold;
                    var band=Panel(plate,"Skill",sign*317,-35,418,42,j==0?new Color(.53f,.045f,.08f):new Color(.52f,.22f,.04f));
                    names[j]=Label(band,0,-21,400,36,24,Color.white);
                    names[j].text=Header(skill,j==0?b:a);
                    coins[j]=Label(plate,sign*370,-94,310,48,34,color);
                    score[j]=Label(plate,sign*157,-96,138,76,62,gold);
                    Label(plate,sign*370,-132,310,30,19,color).text=
                        (skill.Coin==ClashCoin.Red?"不可摧毁":skill.Coin==ClashCoin.Sever?"截除":"普通")+"　"+Num(skill.Base)+" + "+Num(skill.Face);
                }
                Label(plate,0,-70,130,75,49,gold).text="VS";
                var title=Label(plate,0,-24,192,36,22,gold);
                var banner=Label(plate,0,-133,385,36,22,Color.white);
                int i=0;
                foreach(var round in clash.Rounds){
                    if(!live()||ui==null)return;
                    var left=swap?round.Second:round.First;var right=swap?round.First:round.Second;
                    title.text="第 "+(++i)+" 拼";
                    score[0].text=Num(left.Value);score[1].text=Num(right.Value);
                    coins[0].text=Faces(left);coins[1].text=Faces(right);
                    int won=round.Winner<0?-1:swap?1-round.Winner:round.Winner;
                    score[0].color=won==1?Color.gray:gold;score[1].color=won==0?Color.gray:gold;
                    banner.text=won<0?"平局 · 重投":(won==0?"敌方 "+Break(b,a):"我方 "+Break(a,b));
                    if(i<=12){
                        if(actor.Model!=null)actor.Model.PlayModelAnim(round.Winner==1?"GetHit":"Attack");
                        if(target.Model!=null)target.Model.PlayModelAnim(round.Winner==0?"GetHit":"Attack");
                    }
                    float duration=i==1?.53f:i>10?.09f:.31f;
                    for(float t=0;live()&&t<duration;t+=Mathf.Max(.001f,Time.unscaledDeltaTime)){
                        if(ui==null)return;
                        float k=Mathf.Sin(Mathf.PI*t/duration);
                        score[won==1?1:0].transform.localScale=Vector3.one*(1+.15f*k);
                        await new WaitForEndOfFrame();
                    }
                }
            }catch(Exception e){Debug.LogWarning("[BusClash] 演出中断，保留拼点结果 "+e);}
            finally{
                if(ui!=null)UnityEngine.Object.Destroy(ui);
                if(live()){
                    if(actor.Model!=null)actor.Model.PlayIdle(isFight:true);
                    if(target.Model!=null)target.Model.PlayIdle(isFight:true);
                }
            }
        }
    }
}
#endif
