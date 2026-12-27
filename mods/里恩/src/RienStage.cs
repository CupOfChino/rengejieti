using System.Collections.Generic;
using System.Threading.Tasks;
using BusCombat;
using Game;
using UnityEngine;

namespace RienPartner
{
    internal static partial class Rien
    {
        static partial class Aura
        {
            // 连段的舞台固定在首击时的地面。目标受击、浮空或切换不同尺寸的精灵时不重取脚点。
            sealed class Stage
            {
                readonly Dictionary<BattleRole,Vector3> ground=new();
                readonly SpriteRenderer actor;
                readonly bool hidden;
                internal readonly float Height;
                internal readonly Vector3 Offset;
                internal readonly Quaternion Rotation;
                internal readonly bool Finale;
                internal readonly RienMoves.InkMix Ink=new();
                internal Vector3 LastFoot;
                SpriteRenderer held;
                Texture2D texture;
                float heldSince;
                internal ReadAhead Next;
                // 换手预先解码的首姿交给下一段继续使用，避免交接帧重新上传三轨贴图。
                internal OfficialLayer[] Incoming;
                internal OfficialLayer[] TakeIncoming(){
                    var ready=Incoming;Incoming=null;return ready;
                }
                internal readonly OfficialParts Blocks=new();
                ImpactMotion response;
                readonly BattleRole owner;
                internal ImpactMotion ResponseFor(BattleRole y,bool create=false){
                    if(response!=null&&!response.Owns(y)){response.Restore();response=null;}
                    if(create&&response==null&&y.Model!=null)response=new ImpactMotion(y);
                    return response;
                }
                internal void Fade(float alpha){
                    if(held==null)return;
                    var c=held.color;held.color=new Color(c.r,c.g,c.b,alpha*actor.color.a);
                }
                internal void Prepare(int clip){
                    Next?.Dispose();Next=null;
                    if(clip is 9 or 10 or 11 or 12){
                        Next=new ReadAhead(Meta(clip).filename,RienMoves.StartFrame(clip));
                        return;
                    }
                    try{
                        var first=ActionOf(clip,Unmasked(owner),Finale).Pose(0,0);
                        if(first!=null)Blocks.Prepare(Book.sheets[first.id][0][0]);
                    }catch(System.Exception e){Plugin.Warn("官方动作预读 "+e.Message);}
                }
                internal Stage(BattleRole x,SpriteRenderer body,bool finale){
                    owner=x;Finale=finale;
                    actor=body;hidden=body.forceRenderingOff;
                    LastFoot=Foot(body);
                    Height=body.bounds.size.y;Offset=x.Model.transform.position-LastFoot;
                    Rotation=ScreenRotation();
                }
                internal Vector3 Ground(BattleRole y,SpriteRenderer target){
                    if(!ground.TryGetValue(y,out var p))ground[y]=p=Foot(target);
                    return p;
                }
                internal int Side(BattleRole y,SpriteRenderer target,Vector3 right)=>
                    RienMoves.Side(Vector3.Dot(LastFoot-Ground(y,target),right),PositionSide(actor,null,right));
                internal void Keep(SpriteRenderer person,Texture2D tex){
                    Release();
                    person.transform.SetParent(null,true);
                    held=person;texture=tex;heldSince=Time.time;
                }
                internal async Task Settle(BattleRole x,CombatMotion.Actor motion,int frames){
                    var pose=held;
                    if(pose==null||frames<=0)return;
                    var color=pose.color;
                    while(pose!=null&&pose==held&&actor!=null&&(motion==null||motion.IsCurrent)&&
                          BattleHelper.IsInBattle&&!BattleHelper.GameOptionIsBreak&&Alive(x)){
                        float progress=(Time.time-heldSince)*RienTiming.AttackRate/frames;
                        if(progress>=1)break;
                        pose.color=new Color(color.r,color.g,color.b,color.a*RienTiming.SettleAlpha(progress));
                        await Task.Yield();
                    }
                }
                internal void Release(){
                    if(Incoming!=null){
                        foreach(var layer in Incoming)layer?.Dispose();
                        Incoming=null;
                    }
                    if(held!=null){
                        held.gameObject.SetActive(false);Drop(held.sprite);Drop(held.gameObject);
                    }
                    Drop(texture);held=null;texture=null;
                }
                internal bool Hidden=>hidden;
                internal void Close(){
                    Next?.Dispose();Next=null;
                    response?.Restore();response=null;Blocks.Dispose();
                    Release();
                    if(actor!=null)actor.forceRenderingOff=hidden;
                }
            }
            internal static void BeginSequence(BattleRole x,int opening,bool finale){
                var body=Body(x);
                if(body==null||body.sprite==null||body.bounds.size.y<.01f)return;
                var view=Get(x);
                view.Stage?.Close();view.Stage=new Stage(x,body,finale);
                if(opening>=0)view.Stage.Prepare(opening);
            }
            internal static void PinTarget(BattleRole x,BattleRole y){
                var target=Body(y);
                if(target!=null&&target.sprite!=null&&Views.TryGetValue(x,out var v))v.Stage?.Ground(y,target);
            }
            internal static void EndSequence(BattleRole x){
                if(!Views.TryGetValue(x,out var view))return;
                view.Stage?.Close();view.Stage=null;view.Moving=false;
            }
            internal static Task SettleThrust(BattleRole x,CombatMotion.Actor motion,int last){
                if(!RienTiming.Pierce(last)||!Views.TryGetValue(x,out var view)||view.Stage==null)return Task.CompletedTask;
                return view.Stage.Settle(x,motion,Meta(last).inkFrames);
            }
            static float StartX(int id,ClipInfo meta)=>RienTiming.Position(id,meta.track,meta.x,0);
        }
    }
}
