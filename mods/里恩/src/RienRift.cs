using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace RienPartner
{
    // 参考本地葬花的 BladeScreenRift。只在穿身前取一帧，在刀线两侧沿刃反向采样。
    internal sealed class RienRift:RawImage
    {
        internal const float Slope=RienTiming.CutAngle;
        const int Segments=28;
        // 以一个角色的屏幕身高为单位。两侧各滑开 0.46，裂口延伸到敌人身后的场景。
        const float Slide=.46f,Spread=.065f;
        static readonly float[] Width={.074f,.106f,.35f,.66f,1f,1.40f};
        static readonly float[] Mask={0,1,1,.92f,.55f,0};
        Canvas overlay;
        RenderTexture scene;
        bool sampled,requested;
        float height,amount;
        Vector2 origin,tangent,entry,exit;
        int slideDirection=1;
        internal static RienRift Create(){
            var root=new GameObject("Rien.space",typeof(RectTransform),typeof(Canvas));
            var canvas=root.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.enabled=false;
            var cut=new GameObject("Rien.seam",typeof(RectTransform)).AddComponent<RienRift>();
            cut.transform.SetParent(root.transform,false);
            cut.rectTransform.anchorMin=Vector2.zero;cut.rectTransform.anchorMax=Vector2.one;
            cut.rectTransform.offsetMin=cut.rectTransform.offsetMax=Vector2.zero;
            cut.raycastTarget=false;cut.overlay=canvas;
            return cut;
        }
        IEnumerator Capture(){
            yield return new WaitForEndOfFrame();
            if(overlay==null||Screen.width<2||Screen.height<2)yield break;
            try{
                scene=new RenderTexture(Screen.width,Screen.height,0,RenderTextureFormat.ARGB32){
                    name="Rien.cut-frame",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp
                };
                ScreenCapture.CaptureScreenshotIntoRenderTexture(scene);
                texture=scene;sampled=scene.IsCreated();
            }catch(Exception ex){Plugin.Warn("空间斩取景失败 "+ex.Message);}
        }
        internal void Paint(Camera camera,Vector3 center,Vector3 actor,Quaternion view,float h,int side,float age,float flashAge){
            // side 为出手侧，Bank 的 side 为刀线两岸。镜像时既要翻转斜率，也要翻转沿刃采样的方向。
            slideDirection=side>0?-1:1;
            if(!requested&&flashAge>=-13&&flashAge< -8&&camera!=null&&SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null){
                // 取整幅战斗画面，保留背景、目标与周围景物的相对位置。
                entry=camera.WorldToScreenPoint(actor+view*Vector3.up*(h*.22f));
                requested=true;StartCoroutine(Capture());
            }
            float previous=amount;
            amount=RienTiming.Separation(age);
            if(camera==null||!sampled||amount<=0||scene==null||scene.width!=Screen.width||scene.height!=Screen.height){
                overlay.enabled=false;return;
            }
            var c=camera.WorldToScreenPoint(center);
            if(c.z<=0){overlay.enabled=false;return;}
            var end=camera.WorldToScreenPoint(center+view*Quaternion.Euler(0,0,side*Slope)*Vector3.right*h);
            Vector2 held=camera.WorldToScreenPoint(actor);
            if(overlay.enabled&&previous==amount&&exit==held&&origin==(Vector2)c&&tangent==((Vector2)(end-c)).normalized&&Mathf.Approximately(height,(end-c).magnitude))return;
            exit=held;
            origin=c;tangent=((Vector2)(end-c)).normalized;
            height=(end-c).magnitude;
            if(height<2){overlay.enabled=false;return;}
            overlay.enabled=true;SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper mesh){
            mesh.Clear();
            if(amount<=0||height<2)return;
            var screen=new Vector2(Screen.width,Screen.height);
            Bank(mesh,screen,-1);Bank(mesh,screen,1);
        }
        // 在旧画面中避开起手姿势，在当前画面中保留穿出后的里恩。
        static float ClearBody(Vector2 delta,float w,float h){
            float x=delta.x/w,y=delta.y/h;
            return Mathf.Clamp01((x*x+y*y-.8f)*1.55f);
        }
        void Bank(VertexHelper mesh,Vector2 screen,int side){
            var normal=new Vector2(-tangent.y,tangent.x)*side;
            int start=mesh.currentVertCount,rows=Width.Length;
            // 位移负责复原。只在两幅画面接近重合时过渡透明度，避免半程看见两个敌人。
            float opacity=RienTiming.Ease(amount/.12f);
            for(int i=0;i<=Segments;i++){
                float u=2f*i/Segments-1;
                float taper=1-RienTiming.Ease((Mathf.Abs(u)-.56f)/.44f);
                Vector2 line=origin+tangent*(slideDirection*u*height*3.05f);
                for(int j=0;j<rows;j++){
                    float weight=Mask[j]*taper;
                    // 刃中给银白高光留出宽度，向刀尖收窄，避免截面盖住刃脊。
                    float width=j<2?Width[j]*Mathf.Max(.1f,1-1.15f*u*u):Width[j]*(1-.42f*u*u);
                    Vector2 p=line+normal*(height*width);
                    Vector2 uv=p+(tangent*(slideDirection*side*Slide)+normal*Spread)*(height*weight*amount);
                    float bounds=Mathf.Min(Mathf.Min(uv.x,screen.x-uv.x),Mathf.Min(uv.y,screen.y-uv.y));
                    float alpha=weight*opacity*Mathf.Clamp01(bounds/16f);
                    alpha*=ClearBody((uv-entry)/height,.80f,1.64f)*ClearBody((p-exit)/height,.57f,.77f);
                    mesh.AddVert(p-screen*.5f,new Color(1,1,1,alpha),uv/screen);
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
            if(scene==null)return;
            texture=null;scene.Release();Destroy(scene);scene=null;
        }
        protected override void OnDestroy(){Release();base.OnDestroy();}
    }
}
