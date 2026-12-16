// 只读取「脚边修订 05」使用的 Spine 3.8 JSON 子集。
// 无父级旋转、无权重网格，关键帧为线性插值，换附件按阶跃处理。
export const W=800,H=480;
function sample(keys,time){
  if(!keys || time+1e-7<keys[0].time)return null;
  let lo=0,hi=keys.length;
  while(hi-lo>1){
    const mid=(hi+lo)>>1;
    if(keys[mid].time<=time+1e-7)lo=mid;else hi=mid;
  }
  const a=keys[lo],b=keys[hi]??a;
  const t=b===a?0:Math.max(0,(time-a.time)/(b.time-a.time));
  return {a,b,t,at:key=>a[key]+(b[key]-a[key])*t};
}
const byte=(s,i)=>parseInt(s.slice(i*2,i*2+2),16);
function slotColor(keys,time){
  const {a,b,t}=sample(keys,time);
  return [0,1,2,3].map(i=>Math.round(byte(a.color,i)*(1-t)+byte(b.color,i)*t));
}
function raster(out,points,mesh,image,color){
  const {triangles,uvs}=mesh,{alpha,width,height}=image;
  const [red,green,blue,opacity]=color;
  const imax=width-1,jmax=height-1;
  for(let i=0;i<triangles.length;i+=3){
    const a=2*triangles[i],b=2*triangles[i+1],c=2*triangles[i+2];
    const x=points[a],y=points[a+1],x1=points[b],y1=points[b+1],x2=points[c],y2=points[c+1];
    const det=(x1-x)*(y2-y)-(y1-y)*(x2-x);
    if(Math.abs(det)<1e-8)continue;
    const lx=Math.max(0,Math.ceil(Math.min(x,x1,x2)-.5)),rx=Math.min(W-1,Math.floor(Math.max(x,x1,x2)-.5));
    const ty=Math.max(0,Math.ceil(Math.min(y,y1,y2)-.5)),by=Math.min(H-1,Math.floor(Math.max(y,y1,y2)-.5));
    const bx=(y2-y)/det,byy=(x-x2)/det,cx=(y-y1)/det,cy=(x1-x)/det;
    const u=uvs[a]*width-.5,v=uvs[a+1]*height-.5;
    const ub=(uvs[b]-uvs[a])*width,uc=(uvs[c]-uvs[a])*width;
    const vb=(uvs[b+1]-uvs[a+1])*height,vc=(uvs[c+1]-uvs[a+1])*height;
    for(let py=ty;py<=by;py++){
      for(let px=lx;px<=rx;px++){
        const m=bx*(px+.5-x)+byy*(py+.5-y),n=cx*(px+.5-x)+cy*(py+.5-y);
        if(m<0||n<0||m+n>1)continue;
        const fx=Math.min(imax,Math.max(0,u+ub*m+uc*n)),fy=Math.min(jmax,Math.max(0,v+vb*m+vc*n));
        const x0=fx|0,y0=fy|0,base=x0+y0*width,right=base+(x0<imax?1:0),down=y0<jmax?width:0;
        const dx=fx-x0,dy=fy-y0;
        const tex=(alpha[base]*(1-dx)+alpha[right]*dx)*(1-dy)+(alpha[base+down]*(1-dx)+alpha[right+down]*dx)*dy;
        const al=Math.round(tex*opacity/255);
        if(!al)continue;
        const p=4*(py*W+px),remainder=255-al;
        out[p]=Math.round(red*al/255)+Math.round(out[p]*remainder/255);
        out[p+1]=Math.round(green*al/255)+Math.round(out[p+1]*remainder/255);
        out[p+2]=Math.round(blue*al/255)+Math.round(out[p+2]*remainder/255);
        out[p+3]=al+Math.round(out[p+3]*remainder/255);
      }
    }
  }
}
export function prepareRig(rig,images){
  const track=rig.animations.prepare,skin=rig.skins[0].attachments;
  const slots=rig.slots.map(s=>({...s,setup:rig.bones.find(b=>b.name===s.bone)}));
  return (layer,frame,out=new Uint8Array(W*H*4))=>{
    out.fill(0);
    const time=frame/30;
    for(const slot of slots){
      if(slot.name.startsWith('ink_')!==(layer==='front'))continue;
      const timeline=track.slots[slot.name];
      const tex=timeline.attachment?sample(timeline.attachment,time)?.a.name:slot.attachment;
      if(!tex)continue;
      const color=slotColor(timeline.color,time);
      if(!color[3])continue;
      const mesh=skin[slot.name][tex],bone=track.bones[slot.bone];
      const pos=sample(bone.translate,time),scale=sample(bone.scale,time);
      const angle=(sample(bone.rotate,time)?.at('angle')??0)*Math.PI/180;
      const sin=Math.sin(angle),cos=Math.cos(angle);
      const tx=400+(slot.setup.x??0)+pos.at('x'),ty=240-(slot.setup.y??0)-pos.at('y');
      const deformation=sample(track.deform.default[slot.name][tex],time);
      const verts=mesh.vertices,xy=new Float32Array(verts.length);
      const off=i=>deformation?deformation.a.vertices[i]*(1-deformation.t)+deformation.b.vertices[i]*deformation.t:0;
      for(let i=0;i<xy.length;i+=2){
        const x=(verts[i]+off(i))*scale.at('x'),y=(verts[i+1]+off(i+1))*scale.at('y');
        xy[i]=tx+cos*x-sin*y;xy[i+1]=ty-sin*x-cos*y;
      }
      raster(out,xy,mesh,images[tex],color);
    }
    return out;
  };
}
