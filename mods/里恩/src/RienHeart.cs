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
            static void HeartEffect(View v,SpriteRenderer body,Vector3 basePoint,float height,bool active){
                if(!active){if(v.Glow!=null)v.Glow.enabled=false;return;}
                if(v.Glow==null)v.Glow=Layer(body,"heart",-1);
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
