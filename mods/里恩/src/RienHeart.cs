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
            static readonly Sprite[] Flames=new Sprite[20];
            static Sprite Flame(int frame){
                if(Flames[frame]!=null)return Flames[frame];
                using var data=Open("heart"+(frame+1).ToString("00")+".png");
                using var output=new MemoryStream();data.CopyTo(output);
                var t=new Texture2D(2,2,TextureFormat.RGBA32,false);
                ImageConversion.LoadImage(t,output.ToArray(),true);
                t.filterMode=FilterMode.Bilinear;t.wrapMode=TextureWrapMode.Clamp;
                // 测量 20 帧非透明区域。中心横坐标 258，底部在自上第 489 像素附近。
                return Flames[frame]=SpriteOf(t,new Vector2(.5f,1-489f/t.height),456);
            }
            static void HideHeart(View v){
                v.Shin?.Hide();
                if(v.Glow!=null)v.Glow.enabled=false;
            }
            static void ReleaseHeart(View v){
                v.Shin?.Dispose();v.Shin=null;
                if(v.Glow!=null){v.Glow.enabled=false;Drop(v.Glow.gameObject);v.Glow=null;}
                v.UseLegacyHeart=false;
            }
            static void HeartEffect(View v,SpriteRenderer body,Vector3 basePoint,float height,bool active,Transform foot){
                if(v.Stage==null)v.HeartTarget=null;
                if(!active){ReleaseHeart(v);return;}
                // 换手和穿身只隐藏原身。心光与分镜人物层一起走，待机再挂回模型脚点。
                if(!v.Moving&&(!body.enabled||body.forceRenderingOff||!body.gameObject.activeInHierarchy)){
                    HideHeart(v);return;
                }
                var anchor=v.Moving&&v.HeartTarget!=null?v.HeartTarget:body;
                if(!v.UseLegacyHeart){
                    try{
                        v.Shin??=ShinGlow.TryOpen();
                        if(v.Shin!=null){
                            var point=v.Moving||foot==null?basePoint:foot.position;
                            var scale=foot==null?Vector3.one:foot.lossyScale;
                            v.Shin.Render(anchor,point,v.Stage?.Rotation??ScreenRotation(),scale);
                            return;
                        }
                    }catch(Exception error){
                        v.Shin?.Dispose();v.Shin=null;
                        Plugin.Warn("双层心光不可用，使用内置心焰 "+error.Message);
                    }
                    // 同一次状态内只探测一次，资源缺失时不在每帧访问磁盘。
                    v.UseLegacyHeart=true;
                }
                if(v.Glow==null)v.Glow=Layer(body,"heart",-1);
                Sort(v.Glow,Depth(anchor),-1);
                v.Glow.enabled=true;
                v.Glow.transform.position=basePoint;
                v.Glow.transform.localScale=height*new Vector3(1.41f,1.34f,1);
                // 原生 RTECustomAnimConfig 按 ShowCount × 0.1 秒 / AnimSpeed 播放。
                // 自定义心 xin_glow 的两项均为 0.2，20 帧一轮 2 秒。
                v.Glow.sprite=Flame((int)(Time.time*10f)%Flames.Length);
                v.Glow.color=new Color(1,1,1,.85f);
            }
        }
    }
}
