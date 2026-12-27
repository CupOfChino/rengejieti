using System;
using System.IO;
using Game;
using MOD;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Vergil945
{
    // 只持有本战的背景层。原生房间的精灵、镜头和退出时的恢复逻辑都不改动。
    internal static class DustPitScene
    {
        static BattleFightContent owner;
        static GameObject stage;
        static Texture2D texture;
        static Sprite sprite;
        static float width;
        static bool failed;

        internal static bool Floor(out Vector3 center,out Quaternion rotation,out float worldWidth){
            bool ready=stage!=null&&sprite!=null&&width>0;
            center=ready?stage.transform.position:Vector3.zero;
            rotation=ready?stage.transform.rotation:Quaternion.identity;
            worldWidth=ready?width:0;
            return ready;
        }

        internal static void Tick(BattleFightContent fight){
            if(!Battle.Live(fight)||!Battle.Coins(fight)||Battle.Trial(fight)){Clear();return;}
            if(!ReferenceEquals(owner,fight)){Clear();owner=fight;}
            if(failed||stage!=null)return;
            var cam=CurrentGame.BattleCam;
            if(cam==null||!cam.isActiveAndEnabled||cam.aspect<=0||fight.CurWaveEnemies==null)return;
            foreach(var enemy in fight.CurWaveEnemies){
                if(enemy?.Data?.ConfigId!=Rules.Emperor||enemy.Model==null)continue;
                var view=cam.transform;
                float depth=Vector3.Dot(enemy.Model.transform.position-view.position,view.forward);
                if(depth<=cam.nearClipPlane||depth>=cam.farClipPlane)return;
                float h=2f*(cam.orthographic?cam.orthographicSize:
                    depth*Mathf.Tan(cam.fieldOfView*.5f*Mathf.Deg2Rad));
                if(h<=0)return;
                try{
                    // 只在入场时取景。按变身分镜最远 0.72 倍及移向助战的偏移量留边。
                    // 地面虫共享同一世界平面，推拉与震屏期间都不重新定位或缩放。
                    var file=Path.Combine(Plugin.Resources,"vfx","vergilius","field","dustpit.png");
                    var bytes=File.ReadAllBytes(file);
                    texture=new Texture2D(2,2,TextureFormat.RGBA32,false){
                        filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                    if(!ImageConversion.LoadImage(texture,bytes,true))throw new InvalidDataException(file);
                    float ratio=(float)texture.width/texture.height;
                    width=h*Mathf.Max(cam.aspect/.72f+.7f,ratio*(1f/.72f+.28f));
                    sprite=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),
                        new Vector2(.5f,.5f),texture.width/width,0,SpriteMeshType.FullRect);
                    stage=new GameObject("VG945 Dust Pit");
                    stage.transform.position=view.position+view.forward*depth;
                    stage.transform.rotation=view.rotation;
                    var renderer=stage.AddComponent<SpriteRenderer>();
                    renderer.sortingLayerName="BG";
                    renderer.sortingOrder=-17;
                    renderer.sprite=sprite;
                }catch(Exception ex){
                    Clear();owner=fight;failed=true;
                    Debug.LogWarning("[VG945] 战场背景加载失败，保留原房间背景。"+ex.Message);
                }
                return;
            }
        }

        internal static void Clear(){
            if(stage!=null){stage.SetActive(false);Object.Destroy(stage);}
            if(sprite!=null)Object.Destroy(sprite);
            if(texture!=null)Object.Destroy(texture);
            stage=null;sprite=null;texture=null;owner=null;width=0;failed=false;
        }
    }
}
