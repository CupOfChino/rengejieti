// 沿屏幕边缘无缝重复的灰度雾带。运行时只需移动 UV，预览与插件共用同一份透明度。
const fs=require('node:fs'),path=require('node:path'),z=require('node:zlib');
const W=1024,H=80,tau=2*Math.PI,raw=Buffer.alloc(H*(1+W*2));
const clamp=v=>Math.min(1,Math.max(0,v));
const fade=x=>x*x*(3-2*x);
function field(u,v,n){
 const x=u*n,y=v*n*.1,i=Math.floor(x),j=Math.floor(y);
 const sample=(a,b)=>{
  const q=Math.sin(((a%n+n)%n)*91.17+b*367.11+n*6.18)*8559.93;
  return q-Math.floor(q)
 };
 const row=y=>sample(i,y)*(1-fade(x-i))+sample(i+1,y)*fade(x-i);
 return row(j)*(1-fade(y-j))+row(j+1)*fade(y-j)
}
for(let y=0;y<H;y++)for(let x=0;x<W;x++){
 const u=(x+.5)/W,v=(y+.5)/H;
 const a=u+.035*(field(u,v,9)-.5)+.009*Math.sin(tau*(v*.7+u*5));
 const b=v+.42*(field(a,v,15)-.5)+.08*Math.sin(tau*(u*9-v*.5));
 const f=.48*field(a,b,11)+.31*field(a,b,23)+.15*field(a,b,47)+.06*field(a,b,91);
 const rim=Math.exp(-Math.pow((b+.36*f-.51)*13,2));
 const body=fade(clamp((f-.31)*2.45));
 const density=(.04+body*(.86+.38*rim)+.13*rim)*fade(clamp((1-v)*1.29));
 const idx=y*(W*2+1)+1+2*x;
 raw[idx]=255;raw[idx+1]=Math.round(clamp(density)*255);
}
function word(v){const b=Buffer.alloc(4);b.writeUInt32BE(v);return b}
function chunk(name,data){
 const body=Buffer.concat([Buffer.from(name),data]);
 return Buffer.concat([word(data.length),body,word(z.crc32(body))])
}
const header=Buffer.concat([word(W),word(H),Buffer.from([8,4,0,0,0])]);
const png=Buffer.concat([Buffer.from('89504e470d0a1a0a','hex'),chunk('IHDR',header),chunk('IDAT',z.deflateSync(raw)),chunk('IEND',Buffer.alloc(0))]);
fs.writeFileSync(path.join(__dirname,'../resource/ui/cinema_edge.png'),png);
