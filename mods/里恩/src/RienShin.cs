using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace RienPartner
{
    internal static partial class Rien
    {
        static partial class Aura
        {
            // 同自定义心的 ShinSequence / ShinPlayer 战斗分支。只共享 SHN2 文件，不加载对方程序集。
            sealed class ShinGlow : IDisposable
            {
                const int Count=180,Fade=10,RepeatFrom=67,Fps=30;
                const float Ppu=48f;
                static ushort[] linear;
                readonly Plane rear=new(148,218,0,107,-1),front=new(62,144,2,81,2);
                BinaryReader reader;
                GameObject root;
                Mesh quad;
                int previous=-1;
                double elapsed;

                static string Locate(){
                    var resources=Sound.ResourceRoot;
                    if(!string.IsNullOrEmpty(resources)){
                        var file=Path.GetFullPath(Path.Combine(resources,"..","..","3801085814","Bus","ShinNative.bytes"));
                        if(File.Exists(file))return file;
                    }
#if DEP_CURRENT
                    // 本地开发映射或跨库安装时，沿用联机补丁对已启用条目的定位方式。
                    foreach(var mod in ProjectX.Modding.RuntimeModLoader.LoadedMods){
                        if(!string.Equals(mod.Id,"cupofchino.XinEditor",StringComparison.OrdinalIgnoreCase)||
                           string.IsNullOrWhiteSpace(mod.SourcePath))continue;
                        string source=Path.GetFullPath(mod.SourcePath);
                        string dir=Directory.Exists(source)?source:Path.GetDirectoryName(source);
                        string file=Path.Combine(dir,"ShinNative.bytes");
                        if(File.Exists(file))return file;
                        file=Path.Combine(dir,"Bus","ShinNative.bytes");
                        if(File.Exists(file))return file;
                    }
#endif
                    return null;
                }
                internal static ShinGlow TryOpen(){
                    var file=Locate();
                    if(file==null)return null;
                    if(!SystemInfo.SupportsTextureFormat(TextureFormat.RGBAHalf))
                        throw new NotSupportedException("缺少半浮点纹理支持");
                    var shader=Shader.Find("Universal Render Pipeline/Particles/Unlit");
                    if(shader==null||!shader.isSupported)shader=Shader.Find("Universal Render Pipeline/Unlit");
                    if(shader==null||!shader.isSupported)throw new NotSupportedException("缺少粒子材质");
                    var glow=new ShinGlow();
                    try{
                        glow.OpenFile(file,shader);
                        return glow;
                    }catch{glow.Dispose();throw;}
                }
                void OpenFile(string file,Shader shader){
                    reader=new BinaryReader(File.OpenRead(file));
                    if(!BitConverter.IsLittleEndian||reader.BaseStream.Length!=4L+(Count+Fade)*(rear.Data.Length+front.Data.Length)||
                       reader.ReadInt32()!=0x324E4853)throw new InvalidDataException("心光格式或长度错误");
                    root=new GameObject("Rien.Shin.Foot");
                    quad=new Mesh{
                        vertices=new[]{new Vector3(-.5f,-.5f),new Vector3(-.5f,.5f),new Vector3(.5f,.5f),new Vector3(.5f,-.5f)},
                        uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right},
                        colors=new[]{Color.white,Color.white,Color.white,Color.white},
                        triangles=new[]{0,1,2,0,2,3}
                    };
                    rear.Create(root.transform,quad,shader);
                    front.Create(root.transform,quad,shader);
                }
                internal void Render(SpriteRenderer anchor,Vector3 feet,Quaternion rotation,Vector3 scale){
                    if(previous>=0)elapsed+=Time.deltaTime;
                    int frame=(int)(elapsed*Fps);
                    if(frame>=Count)frame=RepeatFrom+(frame-Count)%(Count-RepeatFrom);
                    // 常驻版最后十帧读附加的过渡段，随后从第 67 帧续播。
                    if(frame>=Count-Fade)frame+=Fade;
                    if(frame!=previous){
                        long offset=4L+frame*(rear.Data.Length+front.Data.Length);
                        if(reader.BaseStream.Position!=offset)reader.BaseStream.Position=offset;
                        bool convert=QualitySettings.activeColorSpace==ColorSpace.Linear;
                        rear.Upload(reader,convert);
                        front.Upload(reader,convert);
                        previous=frame;
                    }
                    root.transform.SetPositionAndRotation(feet,rotation);
                    // 戴摘面具共用脚点与 0.35 倍心光，呼吸与换武器不改变尺寸。
                    root.transform.localScale=new Vector3(scale.x*.35f,scale.y*.35f,1);
                    var depth=Depth(anchor);
                    int layer=anchor.gameObject.layer;
                    rear.Sort(layer,depth);front.Sort(layer,depth);
                    if(!root.activeSelf)root.SetActive(true);
                }
                internal void Hide(){if(root!=null&&root.activeSelf)root.SetActive(false);}
                public void Dispose(){
                    Hide();
                    Drop(root);root=null;
                    rear.Dispose();front.Dispose();
                    Drop(quad);quad=null;
                    reader?.Dispose();reader=null;
                }

                sealed class Plane : IDisposable
                {
                    internal readonly byte[] Data;
                    readonly int width,height,order;
                    readonly Vector3 offset;
                    MeshRenderer renderer;
                    Material material;
                    Texture2D texture;
                    internal Plane(int w,int h,int x,int y,int order){
                        width=w;height=h;this.order=order;
                        offset=new Vector3(x,y,0)/Ppu;
                        Data=new byte[w*h*8];
                    }
                    internal void Create(Transform parent,Mesh quad,Shader shader){
                        texture=new Texture2D(width,height,TextureFormat.RGBAHalf,false,true){
                            wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
                        material=new Material(shader){renderQueue=(int)RenderQueue.Transparent};
                        if(!material.HasProperty("_SrcBlend")||!material.HasProperty("_DstBlend")||!material.HasProperty("_BaseMap"))
                            throw new NotSupportedException("材质缺少混合参数");
                        material.SetTexture("_BaseMap",texture);
                        material.SetColor("_BaseColor",Color.white);
                        material.SetOverrideTag("RenderType","Transparent");
                        material.SetFloat("_Surface",1);
                        material.SetFloat("_SrcBlend",(float)BlendMode.One);
                        material.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
                        material.SetFloat("_SrcBlendAlpha",(float)BlendMode.One);
                        material.SetFloat("_DstBlendAlpha",(float)BlendMode.OneMinusSrcAlpha);
                        material.SetFloat("_ZWrite",0);
                        material.SetFloat("_Cull",(float)CullMode.Off);
                        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                        var node=new GameObject(order<0?"Rien.Shin.Back":"Rien.Shin.Sparks");
                        node.transform.SetParent(parent,false);
                        node.transform.localPosition=offset;
                        node.transform.localScale=new Vector3(width/Ppu,height/Ppu,1);
                        node.AddComponent<MeshFilter>().sharedMesh=quad;
                        renderer=node.AddComponent<MeshRenderer>();
                        renderer.sharedMaterial=material;
                        renderer.shadowCastingMode=ShadowCastingMode.Off;
                        renderer.receiveShadows=false;
                    }
                    internal void Upload(BinaryReader source,bool convert){
                        for(int i=0;i<Data.Length;){
                            int n=source.Read(Data,i,Data.Length-i);
                            if(n<=0)throw new EndOfStreamException();
                            i+=n;
                        }
                        if(convert){
                            // 采集帧是预乘 Gamma 辐亮度，保留 HDR 与原始 Alpha。
                            if(linear==null){
                                linear=new ushort[0x4c01];
                                for(ushort i=0;i<linear.Length;i++)
                                    linear[i]=Mathf.FloatToHalf(Mathf.GammaToLinearSpace(Mathf.HalfToFloat(i)));
                            }
                            for(int i=0;i<Data.Length;i+=8)
                                for(int k=i;k<i+6;k+=2){
                                    ushort value=linear[Data[k]|(Data[k+1]<<8)];
                                    Data[k]=(byte)value;Data[k+1]=(byte)(value>>8);
                                }
                        }
                        texture.LoadRawTextureData(Data);
                        texture.Apply(false,false);
                    }
                    internal void Sort(int layer,(int layer,int order) depth){
                        renderer.gameObject.layer=layer;
                        renderer.sortingLayerID=depth.layer;
                        renderer.sortingOrder=Mathf.Clamp(depth.order+order,short.MinValue,short.MaxValue);
                    }
                    public void Dispose(){
                        Drop(material);material=null;
                        Drop(texture);texture=null;
                    }
                }
            }
        }
    }
}
