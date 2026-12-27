using System;
using System.Collections.Generic;
using System.IO;
using BusCombat;
using Game;
using MOD;
using UnityEngine;
using B=BusCombat.BattleStatus;
using M=Vergil945.FieldMotion;
using Object=UnityEngine.Object;

namespace Vergil945
{
    internal static partial class Battle
    {
        // 只登记本模组这次实际发出的血幕。底层可能复用已有 buff，来源字段并不可靠。
        internal static class Field
        {
            static BattleFightContent fight;
            static BattleRole boss;
            static readonly List<Carrier> units=new();
            static readonly Sprite[] frames=new Sprite[39];
            static Texture2D atlas;
            static Group floor;
            static bool failed;
            static float start,nextFloor;

            static Carrier Watch(BattleFightContent f,BattleRole x){
                if(!ReferenceEquals(fight,f)){
                    Clear();fight=f;start=Time.time;
                }
                foreach(var slot in units)if(slot.Role==x)return slot;
                var c=new Carrier(x,units.Count);
                units.Add(c);return c;
            }
            internal static void Shield(BattleFightContent f,BattleRole x){
                if(!Live(f)||!Alive(x)||B.Layers(x,B.BloodBarrierId)<=0)return;
                Watch(f,x).Grant(Time.time-start);
            }
            internal static void Emperor(BattleRole x){
                if(!IsEmperor(x)||!Alive(x))return;
                Watch(x.CurFightContent,x);boss=x;
            }
            internal static void Infested(BattleRole x){
                // 中途加入者可能尚未领过血幕。只登记跟随对象，血幕仍由实际发盾触发。
                if(boss!=null&&Alive(x)&&ReferenceEquals(fight,x.CurFightContent))Watch(fight,x);
            }
            internal static void Clear(BattleFightContent source=null){
                if(source!=null&&!ReferenceEquals(source,fight))return;
                DustPitScene.Clear();
                floor?.Dispose();floor=null;
                foreach(var c in units)c.Dispose();
                units.Clear();
                for(int i=0;i<frames.Length;i++){
                    if(frames[i]!=null)Object.Destroy(frames[i]);
                    frames[i]=null;
                }
                if(atlas!=null)Object.Destroy(atlas);
                atlas=null;fight=null;boss=null;failed=false;nextFloor=0;
            }
            static Sprite Tile(int id){
                if(frames[id]!=null)return frames[id];
                if(atlas==null){
                    string file=Path.Combine(Plugin.Resources,"vfx","vergilius","field","field.png");
                    atlas=new Texture2D(2,2,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                    if(!ImageConversion.LoadImage(atlas,File.ReadAllBytes(file),true)||atlas.width!=1536||atlas.height!=1152)
                        throw new InvalidDataException(file);
                }
                Rect r=id<24?new Rect(id%6*256,896-id/6*256,256,256):
                    id<36?new Rect((id-24)*96,32,96,96):
                    id==M.Trail?new Rect(1152,32,192,96):new Rect(1344+(id-37)*64,48,64,64);
                return frames[id]=Sprite.Create(atlas,r,new Vector2(id==M.Trail?157f/192f:.5f,.5f),r.width,0,SpriteMeshType.FullRect);
            }

            // 一个根节点跟随脚点，子节点全部共享图集。镜头推拉不重置虫群轨迹。
            sealed class Group
            {
                readonly GameObject root;
                sealed class Item {
                    internal SpriteRenderer Sprite;
                    internal Transform Transform;
                    internal int Tile=-1,Order=int.MinValue,Sorting=int.MinValue;
                }
                readonly List<Item> pool=new();
                int used,last;
                readonly int layer;
                internal Group(string name,int layer){
                    root=new GameObject(name){layer=layer};this.layer=layer;
                }
                internal void Begin(Vector3 position,Quaternion rotation,float size){
                    var t=root.transform;t.position=position;t.rotation=rotation;t.localScale=Vector3.one*size;
                    used=0;
                }
                internal void Draw(M.Mark m,int order,float gain=1,int sorting=0){
                    float alpha=m.Alpha*gain;
                    if(alpha<.015f)return;
                    if(used==pool.Count){
                        var go=new GameObject("VG945 · "+used){layer=layer};
                        go.transform.SetParent(root.transform,false);
                        var renderer=go.AddComponent<SpriteRenderer>();
                        if(this==floor)renderer.sortingLayerName="BG";
                        pool.Add(new Item{Sprite=renderer,Transform=go.transform});
                    }
                    var item=pool[used++];
                    var s=item.Sprite;
                    if(used>last)s.enabled=true;
                    if(item.Tile!=m.Tile){s.sprite=Tile(m.Tile);item.Tile=m.Tile;}
                    if(item.Order!=order){s.sortingOrder=order;item.Order=order;}
                    if(this!=floor&&item.Sorting!=sorting){s.sortingLayerID=sorting;item.Sorting=sorting;}
                    s.color=new Color(1,1,1,alpha);
                    var tr=item.Transform;tr.localPosition=new Vector3(m.X,m.Y,0);
                    tr.localRotation=Quaternion.Euler(0,0,m.Degrees);
                    tr.localScale=Vector3.one*m.Width;
                }
                internal void End(){
                    for(int i=used;i<last;i++)pool[i].Sprite.enabled=false;
                    last=used;
                }
                internal void Hide(){used=0;End();}
                internal void Dispose(){if(root!=null){root.SetActive(false);Object.Destroy(root);}}
            }

            sealed class Carrier
            {
                internal readonly BattleRole Role;
                readonly float offset;
                Group group;
                SpriteRenderer body;
                int shield,pests,fromCount,nowCount;
                float birth=-10,hit=-10,broken=-10,change=-10;
                bool granted;
                internal Carrier(BattleRole role,int slot){Role=role;offset=(slot*.381966f+.11f)%1;}
                internal void Grant(float time){granted=true;birth=time;broken=-10;}
                internal void Dispose(){group?.Dispose();group=null;body=null;}
                internal void Tick(float t,Quaternion view){
                    var model=Role.Model;
                    var next=model==null?null:model.SpriteRender;
                    if(next!=body){Dispose();body=next;}
                    bool defense=Role==boss;
                    int value=granted?B.Layers(Role,B.BloodBarrierId):0;
                    if(value<shield)hit=t;
                    if(value<=0&&granted){granted=false;broken=t;}
                    shield=value;
                    if(defense){
                        // 仅读取已建立的虫甲。Carapace() 会预结算下一轮，渲染时不能调用。
                        if(States.TryGetValue(fight,out var roles)&&roles.TryGetValue(Role,out var state)&&state.Shell is {} shell)
                            pests=M.Pests(pests,shell.Pests,shell.Closed);
                    }else pests=boss==null?0:B.Layers(Role,EmperorRules.Swarm);
                    int n=M.Count(pests,defense);
                    if(n!=nowCount){fromCount=nowCount;nowCount=n;change=t;}
                    float fade=granted?0:Mathf.Clamp01((t-broken)/M.FadeTime);
                    float step=Mathf.Clamp01((t-change)/M.BreakTime);
                    int count=step>=1?n:Math.Max(fromCount,n);
                    // 分镜与绽放待机会临时关闭原始 SpriteRenderer，但仍共用角色脚点。
                    if(body==null||!body.gameObject.activeInHierarchy||fade>=1&&count==0){
                        group?.Hide();return;
                    }
                    group??=new Group(defense?"VG945 · 防御害虫":"VG945 · 血幕与攻击害虫",body.gameObject.layer);
                    float h=Mathf.Clamp(body.transform.TransformVector(Vector3.up*.86f).magnitude,.4f,2.2f);
                    group.Begin(model.transform.position,view,h);
                    int order=body.sortingOrder,layer=body.sortingLayerID;
                    if(fade<1){
                        group.Draw(M.Veil(t,offset,t-birth,t-hit,fade),order+2,1,layer);
                        for(int i=0;i<6;i++)group.Draw(M.Droplet(i,t,offset,fade),order+3,1,layer);
                    }
                    float weight=defense&&!body.enabled?.42f:1;
                    for(int i=0;i<count;i++){
                        float scatter=i>=n?step:0;
                        float gain=i>=fromCount?step:1;
                        M.Fly(i,t,defense,offset*6.28f,scatter,out var bug,out var streak,out var spark,out bool front);
                        int z=order+(front?3:-3);
                        gain*=weight*(front?1:.72f);
                        group.Draw(streak,z-1,gain,layer);
                        group.Draw(bug,z,gain,layer);
                        group.Draw(spark,z+1,gain,layer);
                    }
                    group.End();
                }
            }

            internal static void Tick(){
                if(fight==null)return;
                if(!Live(fight)){Clear();return;}
                if(failed)return;
                try{
                    var camera=CurrentGame.BattleCam;
                    if(camera==null||!camera.isActiveAndEnabled)return;
                    float t=Time.time-start;
                    if(boss!=null){
                        DustPitScene.Tick(fight);
                        if(t>=nextFloor&&DustPitScene.Floor(out var center,out var rotation,out var width)){
                            nextFloor=t+1f/30;
                            floor??=new Group("VG945 · 地面爬虫",0);
                            floor.Begin(center,rotation,width);
                            for(int i=0;i<M.GroundCount;i++)floor.Draw(M.Ground(i,t),-16);
                            floor.End();
                        }
                    }
                    for(int i=units.Count-1;i>=0;i--){
                        var c=units[i];var x=c.Role;
                        if(!Alive(x)||!ReferenceEquals(x.CurFightContent,fight)){
                            c.Dispose();units.RemoveAt(i);continue;
                        }
                        c.Tick(t,camera.transform.rotation);
                    }
                }catch(Exception e){
                    var f=fight;Clear();fight=f;failed=true;
                    Debug.LogWarning("[VG945] 战场效果停用，保留战斗结算。"+e.Message);
                }
            }
        }
    }
}
