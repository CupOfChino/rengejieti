function engine(rig) {
 const {data,images}=rig,regions=data.skins[0].attachments, tau=Math.PI*2;
 const near=x=>x-360*Math.floor((x+180)/360),lerp=(x,y,t)=>x+(y-x)*t;
 function evalTrack(track,t,k,def){
  if(!track||!track.length||t+0.000002<track[0].time)return def;
  let i=0,j=track.length;
  while(i+1<j){let mid=i+j>>1;if(track[mid].time<=t+0.000002)i=mid;else j=mid}
  let a=track[i],b=track[j];if(!b||k==='name'||a.curve==='stepped')return a[k];
  let f=Math.max(0,Math.min(1,(t-a.time)/(b.time-a.time)));
  return a[k]+(k==='angle'?near(b[k]-a[k]):b[k]-a[k])*f;
 }
 function sample(anim,f){
  let clip=data.animations[anim],t=f/30;
  let p={},sl={};
  for(let b of data.bones){
   let q=p[b.parent]||{x:0,y:0,a:0},tr=clip.bones[b.name]||{};
   let x=b.x+evalTrack(tr.translate,t,'x',0),y=-b.y-evalTrack(tr.translate,t,'y',0),ca=Math.cos(q.a),sa=Math.sin(q.a);
   p[b.name]={x:q.x+x*ca-y*sa,y:q.y+x*sa+y*ca,a:q.a-(b.rotation+evalTrack(tr.rotate,t,'angle',0))*tau/360,z:b.scaleX*evalTrack(tr.scale,t,'x',1)};
  }
  for(let s of data.slots)sl[s.name]=evalTrack(clip.slots[s.name]?.attachment,t,'name',s.attachment||null);
  return {p,sl};
 }
 function render(ctx,state,x,y,scale,side,showBones=false){
  ctx.save(); ctx.translate(x,y);ctx.scale(scale*side,scale);
  for(let o of data.slots){
   let n=state.sl[o.name];if(!n)continue;
   let b=state.p[o.bone],r=regions[o.name][n];ctx.save();ctx.translate(b.x,b.y);ctx.rotate(b.a);ctx.scale(b.z,1);ctx.translate(r.x,-r.y);ctx.rotate(-r.rotation*tau/360);ctx.drawImage(images[n],-r.width/2,-r.height/2,r.width,r.height);ctx.restore();
  }
  if(showBones){
   for(let b of data.bones){
    if(!b.parent||b.parent==='root'||/Img$/.test(b.name))continue;
    let from=state.p[b.parent],to=state.p[b.name];ctx.strokeStyle='#e68c58';ctx.lineWidth=2;ctx.beginPath();ctx.moveTo(from.x,from.y);ctx.lineTo(to.x,to.y);ctx.stroke();ctx.fillStyle='#ffe6ac';ctx.beginPath();ctx.arc(to.x,to.y,3.5,0,tau);ctx.fill();ctx.stroke();
   }
  }
  ctx.restore();
 }
 return {sample,render};
}
module.exports=engine;
