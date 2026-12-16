using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace BusCombat
{
    // 场景编辑器创建的原有节点只加运动，不加载图片、不重设精灵、材质或摄像机。
    public sealed class SceneMotion : MonoBehaviour
    {
        public struct Drift {
            public float Distance, Frequency, Pulse;
            // 每秒滚动的图高。正值向上，负值向下。相邻两张图在关卡中预先排好。
            public float VerticalWrap;
            public int OverlayOffset;
            public bool Ash,HorizontalOnly,HoldHorizontalDuringCinema;
        }
        static readonly Dictionary<string,Drift> definitions=new();
        static readonly List<SceneMotion> active=new();
        public static void Register(string node,Drift drift)=>definitions[node]=drift;
        public static void Unregister(string node)=>definitions.Remove(node);
        public static int OverlayOrder(SpriteRenderer layer){
            definitions.TryGetValue(layer.gameObject.name,out var drift);
            return layer.sortingOrder+(drift.OverlayOffset>0?drift.OverlayOffset:8);
        }
        public static SpriteRenderer Find(string node){
            for(int i=active.Count-1;i>=0;i--){
                var m=active[i];
                if(m!=null&&m.key==node&&m.isActiveAndEnabled&&m.body!=null&&m.body.sprite!=null)return m.body;
            }
            return null;
        }
        [HarmonyPatch(typeof(CustomSpriteRenderEditor),"Start")]
        static class Initializer {
            static void Postfix(CustomSpriteRenderEditor __instance){
                var obj=__instance.gameObject;
                if(!definitions.TryGetValue(obj.name,out var drift)||obj.GetComponent<SceneMotion>()!=null)return;
                var sr=obj.GetComponent<SpriteRenderer>();
                if(sr==null)return;
                var motion=obj.AddComponent<SceneMotion>();
                motion.key=obj.name;motion.drift=drift;motion.body=sr;
                motion.origin=obj.transform.localPosition;active.Add(motion);
            }
        }
        Drift drift;
        string key;
        Vector3 origin;
        SpriteRenderer body;
        Color color;
        Material dust;
        bool started;
        // 上下接片共享同一个横移时钟。暂停时保持原值，避免两个浮点时间相减造成微小位移。
        static int horizontalFrame=-1;
        static float horizontalTime;
        internal static float DriftTime(float time,float delta,bool hold)=>hold?time:time+delta;
        static float HorizontalTime(){
            if(horizontalFrame!=Time.frameCount){
                horizontalFrame=Time.frameCount;
                horizontalTime=DriftTime(horizontalTime,Time.deltaTime,BusCinema.Playing);
            }
            return horizontalTime;
        }
        void LateUpdate(){
            if(body==null||body.sprite==null)return;
            if(!started){
                started=true;color=body.color;
                if(drift.Ash)CreateAsh();
            }
            if(drift.Distance==0&&drift.VerticalWrap==0)return;
            // 只冻结选中的结构层横移。纵向接片、粒子与雾气继续用场景时钟。
            float clock=drift.HoldHorizontalDuringCinema?HorizontalTime():Time.time;
            float phase=(clock*drift.Frequency+drift.Pulse)*Mathf.PI*2;
            if(drift.HorizontalOnly||drift.VerticalWrap!=0){
                float y=0;
                if(drift.VerticalWrap!=0){
                    float height=body.sprite.rect.height/body.sprite.pixelsPerUnit*transform.localScale.y;
                    y=Mathf.Sign(drift.VerticalWrap)*height*Mathf.Repeat(Time.time*Mathf.Abs(drift.VerticalWrap),1);
                }
                transform.localPosition=origin+new Vector3(drift.Distance*Mathf.Sin(phase),y,0);
                return;
            }
            transform.localPosition=origin+new Vector3(drift.Distance*Mathf.Sin(phase),.035f*Mathf.Cos(phase*.73f),0);
            var c=color;c.a*=.83f+.17f*Mathf.Sin(phase*1.6f);body.color=c;
        }
        void CreateAsh(){
            var shader=Shader.Find("Sprites/Default");
            if(shader==null)return;
            var go=new GameObject("Bus ash");
            go.transform.SetParent(transform,false);
            go.transform.localPosition=new Vector3(0,3.4f/transform.localScale.y,0);
            var ps=go.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;main.maxParticles=88;main.duration=12;main.loop=true;main.prewarm=true;
            main.scalingMode=ParticleSystemScalingMode.Shape;
            main.startLifetime=11;main.startSpeed=0;main.startSize=new ParticleSystem.MinMaxCurve(.009f,.036f);
            main.startRotation=new ParticleSystem.MinMaxCurve(0,6.28f);
            main.startColor=new Color(.055f,.04f,.042f,.8f);
            var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(15/transform.localScale.x,.1f,.01f);
            var speed=ps.velocityOverLifetime;speed.enabled=true;
            speed.x=new ParticleSystem.MinMaxCurve(-.42f,-.08f);
            speed.y=new ParticleSystem.MinMaxCurve(-.95f,-.6f);
            speed.z=new ParticleSystem.MinMaxCurve(0,0);
            var spin=ps.rotationOverLifetime;spin.enabled=true;spin.z=.91f;
            var emission=ps.emission;emission.rateOverTime=8;
            var r=go.GetComponent<ParticleSystemRenderer>();
            dust=new Material(shader);r.sharedMaterial=dust;r.sortingLayerName=body.sortingLayerName;
            r.sortingOrder=OverlayOrder(body)+1;ps.Play();
        }
        void OnDestroy(){active.Remove(this);if(dust!=null)Destroy(dust);}
    }
}
