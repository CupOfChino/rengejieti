using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace RienPartner
{
    // 穿身前只取一帧。刀口两边各自平移，人物和背景共用同一块画面。
    internal sealed class RienRift:RawImage
    {
        internal const float Slope=RienTiming.CutAngle;
        const int Segments=28;
        const float Reach=3.05f,FullOpacity=.12f;
        static readonly float[] Width={0,.032f,.35f,.66f,1f,1.40f};
        static readonly float[] Mask={0,1,1,1,.55f,0};
        Canvas overlay;
        Texture2D scene;
        SpriteRenderer targetBody;
        bool requested,canCover,covered;
        float amount;
        Vector2 screen,crop,entry,exit;
        CutFrame snapshot,current;
        int attackSide;

        // 以靶心为原点，沿刀线、垂直刀线各一身高。取景与显示各投影一次，避免震屏或推镜把靶心带偏。
        readonly struct CutFrame
        {
            internal readonly Vector2 center,along,across;
            internal readonly float height;
            internal CutFrame(Camera camera,Vector3 target,Vector3 blade){
                var p=camera.WorldToScreenPoint(target);
                center=p;
                along=camera.WorldToScreenPoint(target+blade)-p;
                across=new Vector2(-along.y,along.x);
                height=p.z>0?along.magnitude:0;
            }
            internal Vector2 Point(float u,float v)=>center+along*u+across*v;
        }
        internal static RienRift Create(SpriteRenderer target){
            var root=new GameObject("Rien.space",typeof(RectTransform),typeof(Canvas));
            var canvas=root.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.enabled=false;
            var cut=new GameObject("Rien.seam",typeof(RectTransform)).AddComponent<RienRift>();
            cut.transform.SetParent(root.transform,false);
            cut.rectTransform.anchorMin=Vector2.zero;cut.rectTransform.anchorMax=Vector2.one;
            cut.rectTransform.offsetMin=cut.rectTransform.offsetMax=Vector2.zero;
            cut.raycastTarget=false;cut.overlay=canvas;cut.targetBody=target;
            return cut;
        }
        IEnumerator Capture(Camera camera,Vector3 target,Vector3 blade,Vector3 start,float bodyHeight){
            yield return new WaitForEndOfFrame();
            if(overlay==null||camera==null||Screen.width<2||Screen.height<2)yield break;
            snapshot=new CutFrame(camera,target,blade);
            if(snapshot.height<2)yield break;
            // 仅在取到完整人物时接管显示。大体型、出屏、原先已隐藏的目标保留原生显示。
            if(targetBody!=null&&targetBody.isVisible&&!targetBody.forceRenderingOff){
                var bounds=targetBody.bounds;
                Vector2 p=camera.WorldToScreenPoint(bounds.center);
                float margin=snapshot.height*.72f;
                canCover=bounds.size.y<=bodyHeight*1.3f&&bounds.size.x<=bodyHeight&&
                    (p-snapshot.center).magnitude<snapshot.height*.3f&&p.x>=margin&&p.y>=margin&&
                    p.x<=Screen.width-margin&&p.y<=Screen.height-margin;
            }
            entry=camera.WorldToScreenPoint(start);
            screen=new Vector2(Screen.width,Screen.height);
            // 只取两片实际覆盖的矩形。ReadPixels 与 WorldToScreenPoint 都以屏幕左下为原点。
            float Extent(float x,float y)=>Mathf.Abs(x)*(Reach+RienTiming.CutSlide)+Mathf.Abs(y)*Width[Width.Length-1]+2;
            var extent=new Vector2(Extent(snapshot.along.x,snapshot.across.x),Extent(snapshot.along.y,snapshot.across.y));
            var min=Vector2.Max(Vector2.zero,snapshot.center-extent);
            var max=Vector2.Min(screen,snapshot.center+extent);
            int x=Mathf.FloorToInt(min.x),y=Mathf.FloorToInt(min.y);
            int w=Mathf.CeilToInt(max.x)-x,h=Mathf.CeilToInt(max.y)-y;
            if(w<2||h<2)yield break;
            crop=new Vector2(x,y);
            var previous=RenderTexture.active;
            try{
                RenderTexture.active=null;
                scene=new Texture2D(w,h,TextureFormat.RGB24,false){
                    name="Rien.cut-frame",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp
                };
                scene.ReadPixels(new Rect(x,y,w,h),0,0,false);
                scene.Apply(false,true);
                texture=scene;
            }catch(Exception ex){Release();Plugin.Warn("空间斩取景失败 "+ex.Message);}
            finally{RenderTexture.active=previous;}
        }
        // 画面完全接替原位精灵后，遮住裂缝和起手避让区下的原身。只恢复自己隐藏的精灵。
        void Cover(bool active){
            if(!canCover||targetBody==null||covered==active)return;
            if(active&&targetBody.forceRenderingOff)return;
            targetBody.forceRenderingOff=covered=active;
        }
        internal void Paint(Camera camera,Vector3 center,Vector3 actor,Quaternion view,float h,int side,float age,float flashAge){
            var blade=view*Quaternion.Euler(0,0,side*Slope)*Vector3.right*h;
            if(!requested&&flashAge>=-13&&flashAge< -8&&camera!=null&&SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null){
                requested=true;attackSide=side;
                StartCoroutine(Capture(camera,center,blade,actor+view*Vector3.up*(h*.22f),h));
            }
            float previous=amount;
            amount=RienTiming.Separation(age);
            if(camera==null||amount<=0||scene==null||screen.x!=Screen.width||screen.y!=Screen.height){
                overlay.enabled=false;Cover(false);return;
            }
            var next=new CutFrame(camera,center,blade);
            if(next.height<2){overlay.enabled=false;Cover(false);return;}
            Vector2 held=camera.WorldToScreenPoint(actor);
            if(overlay.enabled&&previous==amount&&exit==held&&current.center==next.center&&current.along==next.along)return;
            exit=held;current=next;
            overlay.enabled=true;SetVerticesDirty();Cover(amount>=FullOpacity);
        }
        protected override void OnPopulateMesh(VertexHelper mesh){
            mesh.Clear();
            if(amount<=0||current.height<2||scene==null)return;
            var size=new Vector2(scene.width,scene.height);
            Bank(mesh,size,-1);Bank(mesh,size,1);
        }
        // 在旧画面中避开起手姿势，在当前画面中保留穿出后的里恩。
        static float ClearBody(Vector2 delta,float w,float h){
            float x=delta.x/w,y=delta.y/h;
            return Mathf.Clamp01((x*x+y*y-.8f)*1.55f);
        }
        void Bank(VertexHelper mesh,Vector2 size,int side){
            var shift=RienTiming.CutShift(attackSide,side,amount);
            int start=mesh.currentVertCount,rows=Width.Length;
            // 位移负责复原。只在两幅画面接近重合时过渡透明度，避免半程看见两个敌人。
            float opacity=RienTiming.Ease(amount/FullOpacity);
            for(int i=0;i<=Segments;i++){
                float u=2f*i/Segments-1;
                float taper=1-RienTiming.Ease((Mathf.Abs(u)-.56f)/.44f);
                float along=u*Reach;
                for(int j=0;j<rows;j++){
                    // 透明度只做边缘过渡。每一岸从原切线取到外缘，绝不按透明度拉伸或跨线取样。
                    float across=side*Width[j]*(1-.42f*u*u);
                    var source=snapshot.Point(along-shift.slide,across);
                    var p=current.Point(along,across+shift.gap);
                    var uv=source-crop;
                    float bounds=Mathf.Min(Mathf.Min(uv.x,size.x-uv.x),Mathf.Min(uv.y,size.y-uv.y));
                    float alpha=Mask[j]*taper*opacity*Mathf.Clamp01(bounds/16f);
                    alpha*=ClearBody((source-entry)/snapshot.height,.95f,1.64f)*ClearBody((p-exit)/current.height,.57f,.77f);
                    mesh.AddVert(p-screen*.5f,new Color(1,1,1,alpha),uv/size);
                    if(i==0||j==0)continue;
                    int k=start+i*rows+j;
                    mesh.AddTriangle(k-rows-1,k-rows,k);mesh.AddTriangle(k-rows-1,k,k-1);
                }
            }
        }
        internal void Dispose(){
            StopAllCoroutines();
            if(overlay!=null){overlay.enabled=false;Destroy(overlay.gameObject);}
            Release();
        }
        void Release(){
            Cover(false);
            if(scene==null)return;
            texture=null;Destroy(scene);scene=null;
        }
        protected override void OnDisable(){Cover(false);base.OnDisable();}
        protected override void OnDestroy(){Release();base.OnDestroy();}
    }
}
