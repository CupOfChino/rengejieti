using System.Collections.Generic;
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
                internal Vector3 LastFoot;
                SpriteRenderer held;
                Texture2D texture;
                internal ReadAhead Next;
                internal void Prepare(int clip){
                    Next?.Dispose();
                    Next=new ReadAhead(Meta(clip).filename,RienMoves.StartFrame(clip));
                }
                internal Stage(BattleRole x,SpriteRenderer body){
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
                    held=person;texture=tex;
                }
                internal void Release(){
                    if(held!=null){
                        held.gameObject.SetActive(false);Drop(held.sprite);Drop(held.gameObject);
                    }
                    Drop(texture);held=null;texture=null;
                }
                internal bool Hidden=>hidden;
                internal void Close(){
                    Next?.Dispose();Next=null;
                    Release();
                    if(actor!=null)actor.forceRenderingOff=hidden;
                }
            }
            internal static void BeginSequence(BattleRole x,int opening){
                var body=Body(x);
                if(body==null||body.sprite==null||body.bounds.size.y<.01f)return;
                var view=Get(x);
                view.Stage?.Close();view.Stage=new Stage(x,body);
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
            static float StartX(int id,ClipInfo meta)=>RienTiming.Position(id,meta.track,meta.x,0);
        }
    }
}
