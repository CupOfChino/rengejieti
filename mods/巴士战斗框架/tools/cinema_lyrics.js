// 终局固定字幕。制作时按整句排版，运行时与分镜共用 Sheet 和放映时钟，不依赖玩家字体。
const CinemaLyrics={
 width:448,height:44,scale:3,
 // 使用与战场同一张句表，按切入点选段。lastUntil 是末句退场的曲内秒数。
 layers(track,{start,lastUntil,art='verse',y=94}){
  const cues=track.cues.filter(c=>c.start>=start&&c.start<lastUntil);
  const at=t=>+(t-start-track.offset-track.lead).toFixed(3);
  const width=this.width*this.scale,height=this.height*this.scale;
  return cues.map((cue,i)=>{
   const last=i===cues.length-1;
   const next=cues[i+1]?.start;
   const lo=at(cue.start),hi=last?+(lastUntil-start).toFixed(3):at(next-cue.end>.03?cue.end:next);
   if(hi<=lo)throw Error('终局歌词句界无效 '+i);
   const key=(t,a)=>[+t.toFixed(3),0,y,this.width,this.height,0,a];
   // 相邻句直接替换，留空的句间停顿按原时码。最后一行在间奏前淡出。
   const keys=[key(lo,1),key(hi-(last?.12:.001),1),key(hi,0)];
   const sheet={width,height,fps:1,loop:true,frames:[[0,0,width,height,1,1+i*(height+2)]]};
   return {art,keys,sheet,text:cue.text}
  })
 },
 async atlas(lines,font){
  const face=await new FontFace('CinemaLine',font).load();
  document.fonts.add(face);
  try{
   const s=this.scale,w=s*this.width,h=s*this.height;
   const tex=document.createElement('canvas');tex.width=w+2;tex.height=(h+2)*lines.length;
   const g=tex.getContext('2d');
   g.font='23px CinemaLine';g.textAlign='center';g.lineJoin='round';
   const m=g.measureText('国'),base=(m.actualBoundingBoxAscent-m.actualBoundingBoxDescent)/2;
   for(const [i,{text}] of lines.entries()){
    g.save();
    g.translate(1+w/2,1+i*(h+2)+h/2);
    g.scale(s,s);
    g.transform(1,0,-.33,1,0,0);
    g.translate(0,base);
    // 保留透明边距，窄暗边使红字在白闪和暖色火墙上仍然可辨。
    const span=this.width-30;
    g.lineWidth=1.95;g.strokeStyle='rgba(26,1,10,.84)';
    g.shadowColor='rgba(0,0,0,.96)';g.shadowBlur=s*2.8;g.shadowOffsetY=s*1.25;
    g.strokeText(text,0,0,span);
    g.shadowOffsetY=0;g.shadowColor='rgba(255,12,45,.53)';g.shadowBlur=s*2.25;
    g.fillStyle='#ff354d';g.fillText(text,0,0,span);
    g.restore()
   }
   return tex
  }finally{document.fonts.delete(face)}
 }
};
if(typeof module!=='undefined')module.exports=CinemaLyrics;
