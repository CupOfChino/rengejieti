// 与 LyricTrack.Sample 同一坐标和时钟。字体只在制作图集时读取一次，播放时不依赖本机字体。
window.BusLyrics={
 async atlas(score,file){
  const face=await new FontFace('BusLyricFace',file).load();
  document.fonts.add(face);
  const c=document.createElement('canvas'),{tile,columns,chars,em}=score;
  c.width=tile*columns;c.height=tile*Math.ceil(chars.length/columns);
  const g=c.getContext('2d');g.font=em+'px BusLyricFace';g.textAlign='center';g.lineJoin='round';
  const m=g.measureText('国'),base=(m.actualBoundingBoxAscent-m.actualBoundingBoxDescent)/2;
  for(let j=0;j<chars.length;j++){
   const x=j%columns*tile,y=Math.floor(j/columns)*tile;
   g.save();g.beginPath();g.rect(x+1,y+1,tile-2,tile-2);g.clip();
   g.translate(x+tile/2,y+tile/2+base);
   g.shadowColor='rgba(255,171,67,.80)';g.shadowBlur=em*.24;g.fillStyle='#ffdda1';
   g.fillText(chars[j],0,0);
   g.shadowColor='rgba(255,213,113,.9)';g.shadowBlur=em*.078;
   g.lineWidth=em*.031;g.strokeStyle='#fff4c8';g.strokeText(chars[j],0,0);
   g.shadowBlur=0;g.fillStyle='#fff9d6';g.fillText(chars[j],0,0);
   g.restore()
  }
  document.fonts.delete(face);return c
 },
 sample(s,seconds,emit,first=0){
  const ease=u=>{u=Math.max(0,Math.min(1,u));return u*u*(3-2*u)};
  const t=seconds+s.offset;
  for(let i=first;i<s.cues.length;i++){
   const l=s.cues[i],age=t-l.start+s.lead;
   if(age<0)break;
   if(t>=l.until)continue;
   const r=l.angle*Math.PI/180,stale=l.until>l.end?ease((t-l.end+.15)/.65):0;
   for(let j=0;j<l.text.length;j++){
    const a=age-j*l.step;
    if(a<=0)break;
    const f=ease(a/.115),leave=ease((t-l.until+.67-.21*j/l.text.length)/.46);
    if(leave>=1)continue;
    const seed=i*9.61+j*3.82,p=seed+t*3.5,dx=(j-(l.text.length-1)*.5)*l.size*1.185;
    const lift=l.size*(.12*(1-f)-.018*Math.sin(p)-.013*Math.sin(2.18*p)+leave*.10);
    const x=l.x+dx*Math.cos(r)+.012*l.size*Math.cos(p*1.34);
    const y=l.y+dx*Math.sin(r)+lift;
    const angle=l.angle*.65+2.2*Math.sin(seed)+1.8*Math.sin(p*.76);
    emit(s.chars.indexOf(l.text[j]),x,y,angle,l.size*(1+.06*(1-f)),f*(1-leave)*(1-.48*stale));
   }
  }
 },
 paint(g,s,atlas,t,first=0){
  if(!atlas?.naturalWidth)return;
  const {tile,columns,em}=s;
  this.sample(s,t,(id,x,y,angle,size,alpha)=>{
   const w=tile*size/em;
   g.save();g.translate(x,y);g.rotate(angle*Math.PI/180);g.globalAlpha*=alpha;
   g.drawImage(atlas,(id%columns)*tile,Math.floor(id/columns)*tile,tile,tile,-w/2,-w/2,w,w);
   g.restore()
  },first)
 }
};
