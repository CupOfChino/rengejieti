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
        static partial class Aura
        {
            // 5×7 点阵。帧与字符一一对应，字形之间不插值。
            const string Codebook="0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ*+-_!?/#%=:."+Lowercase;
            const string Lowercase="acensuvxz";
            static readonly string[] Dots={
                "0E11131519110E","040C040404040E","0E11010204081F","1E01010E01011E","02060A121F0202",
                "1F101E0101110E","0608101E11110E","1F010204080808","0E11110E11110E","0E11110F01020C",
                "0E11111F111111","1E11111E11111E","0F10101010100F","1E11111111111E","1F10101E10101F",
                "1F10101E101010","0F10101711110F","1111111F111111","0E04040404040E","0702020202120C",
                "11121418141211","1010101010101F","111B1515111111","11191513111111","0E11111111110E",
                "1E11111E101010","0E11111115120D","1E11111E141211","0F10100E01011E","1F040404040404",
                "1111111111110E","11111111110A04","1111111515150A","11110A040A1111","11110A04040404","1F01020408101F",
                "0004150E150400","0004041F040400","0000001F000000","0000000000001F","04040404040004","0E110102040004",
                "01010204081010","0A0A1F0A1F0A0A","19190204081313","00001F001F0000","00040000000400","00000000000004",
                "00000E010F110F","00000F1010100F","00000E111F100E",
                "00001E11111111","00000F100E011E","0000111111110F",
                "00001111110A04","0000110A040A11","00001F0204081F"
            };
            internal const int DisplayWidth=176, DisplayHeight=40;
            const float MessageTime=2.48f;
            internal static string Symbols(int seed,bool clear,int tick)
            {
                var line=new char[7];
                for(int i=0;i<line.Length;i++){
                    int stop=10+i*2;
                    var random=new System.Random(unchecked(seed*127+37*i+Math.Min(stop,tick)*547));
                    if(tick>=stop&&clear)line[i]="_CLEAR_"[i];
                    else if(tick>=stop&&i==2)line[i]=Codebook[random.Next(36,Codebook.Length-Lowercase.Length)];
                    else if(tick>=stop&&(i==3||i==5))line[i]=Lowercase[random.Next(Lowercase.Length)];
                    else if(tick>=stop&&i==6)line[i]=Codebook[random.Next(10)];
                    else if(tick>=stop&&i==1)line[i]=Codebook[random.Next(10,36)];
                    else line[i]=Codebook[random.Next(tick>=stop?36:Codebook.Length)];
                }
                return new string(line);
            }
            internal static void Raster(string line,Color32[] pixels)
            {
                const int w=DisplayWidth, height=DisplayHeight;
                for(int k=0;k<pixels.Length;k++)pixels[k]=new Color32(10,20,34,126);
                for(int i=0;i<7;i++){
                    string glyph=Dots[Codebook.IndexOf(line[i])];
                    for(int row=0;row<7;row++){
                        int bits=Convert.ToInt32(glyph.Substring(row*2,2),16);
                        for(int col=0;col<5;col++)if((bits&(16>>col))!=0){
                            int cx=6+i*24+col*4,cy=height-10-row*4;
                            for(int dy=-4;dy<=7;dy++)for(int dx=-4;dx<=7;dx++){
                                int at=(cy+dy)*w+cx+dx;
                                int u=Math.Max(0,Math.Max(-dx,dx-3)),v=Math.Max(0,Math.Max(-dy,dy-3));
                                int d=u*u+v*v;
                                if(d==0)pixels[at]=new Color32(171,246,255,255);
                                else if(d<=16){
                                    int a=162-9*d;
                                    if(a>pixels[at].b)pixels[at]=new Color32(20,(byte)(a*.52f),(byte)a,(byte)(126+a*.50f));
                                }
                            }
                        }
                    }
                }
            }
            // 结束和下一轮开始可能很近，胸前和头顶分别保留自己的定格时间。
            sealed class Readout {
                public GameObject Root;
                public UnityEngine.UI.RawImage Label;
                public Texture2D Texture;
                public Color32[] Pixels;
                public int Seed,Last=-1;
                public float Born=-1;
                public bool Pending;
                public void Dispose(){ Drop(Root); Drop(Texture); }
                public void Start(){
                    Pending=true;Last=-1;
                    Seed=unchecked(Seed+73+Time.frameCount);
                }
                void Build(){
                    Root=new GameObject("Rien.Terminal",typeof(RectTransform),typeof(Canvas));
                    var canvas=Root.GetComponent<Canvas>();
                    canvas.renderMode=RenderMode.ScreenSpaceOverlay;
                    canvas.sortingLayerName="UI";canvas.sortingOrder=29980;
                    canvas.pixelPerfect=true;
                    Label=new GameObject("Readout",typeof(RectTransform),typeof(UnityEngine.UI.RawImage)).GetComponent<UnityEngine.UI.RawImage>();
                    Label.rectTransform.SetParent(Root.transform,false);
                    Label.raycastTarget=false;
                    Label.rectTransform.anchorMin=Label.rectTransform.anchorMax=Vector2.zero;
                    Texture=new Texture2D(DisplayWidth,DisplayHeight,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
                    Label.texture=Texture;
                    Pixels=new Color32[DisplayWidth*DisplayHeight];
                }
                public void Render(Vector3 point,float h,bool clear){
                    if(!Pending&&Born<0)return;
                    var cam=BattleHelper.BattleCam??Camera.main;
                    if(cam==null)return;
                    Vector3 pos=cam.WorldToScreenPoint(point+Vector3.up*h*(clear?1.19f:.58f));
                    if(pos.z<=0){if(Label!=null)Label.enabled=false;return;}
                    if(Pending){Pending=false;Born=Time.unscaledTime;}
                    float age=Time.unscaledTime-Born;
                    if(age>=MessageTime){if(Label!=null)Label.enabled=false;Born=-1;return;}
                    if(Label==null)Build();
                    Label.enabled=true;
                    // 每个点阵单位落在整屏幕像素上，避免角色相机缩放和后处理把笔画混到一起。
                    float projected=Mathf.Abs(cam.WorldToScreenPoint(point+Vector3.up*h).y-cam.WorldToScreenPoint(point).y);
                    int cell=Mathf.Max(2,Mathf.RoundToInt(projected*(clear?1.24f:1.17f)/41));
                    var rect=Label.rectTransform;
                    rect.anchoredPosition=new Vector2(Mathf.Round(pos.x),Mathf.Round(pos.y));
                    rect.sizeDelta=new Vector2(44*cell,10*cell);
                    Label.color=new Color(1,1,1,Mathf.Clamp01(Mathf.Min(age*12,(MessageTime-age)*3)));
                    int phase=Math.Min(22,(int)(age*16));
                    if(phase==Last)return;
                    Last=phase;
                    Raster(Symbols(Seed,clear,phase),Pixels);
                    Texture.SetPixels32(Pixels);Texture.Apply(false);
                }
            }
            public static void Text(BattleRole role,bool clear){
                var v=Get(role);
                (clear?v.Completed:v.Received).Start();
                Sound.OrderText(clear);
            }
        }
    }
}
