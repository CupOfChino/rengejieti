'use strict';
// 头绳到辫身沿图集横向采样。弯钩处按发丝走向布线，分叉之后各自走到尖端。
// 每个截面依次列出原画的外缘、分界、内缘，以及受风拉直后的对应坐标。
function maneGrid({l,t,w,h}){
 const sections=[];
 for(let x=l;x<245;x+=10){
   const row=[x,25,x,64,x,108];sections.push([row,row]);
 }
 sections.push(
  [[245,25,245,64,245,108],[245,25,245,64,245,108]],
  [[264,31,266,55,276,83],[264,31,266,56,276,88]],
  [[273,15,280,41,289,63],[275,23,281,46,291,73]],
  [[286,3,294,27,298,46],[291,19,297,39,302,63]],
  [[303,-3,308,20,310,40],[310,18,312,37,314,58]],
  [[321,0,322,22,323,45],[329,17,328,37,326,58]],
  [[343,15,336,34,330,54],[345,19,344,37,339,59]],
  [[359,32,343,50,332,54],[360,21,358,41,350,57]],
  [[364,50,342,64,324,62],[374,24,374,42,365,57]]
 );
 const points=[],triangles=[];
 function row([uv,xy],tip){
   const ids=[];
   for(let j=0;j<uv.length;j+=2){
     const u=(uv[j]-l)/w,v=(uv[j+1]-t)/h;
     if(u<0||v<0||u>1||v>1)throw Error('发梢超出贴图 '+uv);
     ids.push(points.length);points.push([u,v,xy[j],xy[j+1],tip]);
   }
   return ids;
 }
 function join(a,b){
   for(let i=1;i<a.length;i++){
    const p=a[i-1],q=b[i-1],r=b[i],s=a[i];
    const area=(a,b,c)=>{const [x,y]=points[a],[i,j]=points[b],[k,m]=points[c];return (i-x)*(m-y)-(j-y)*(k-x)};
    if(area(p,q,r)>0&&area(p,r,s)>0)triangles.push(p,q,r,r,s,p);
    else if(area(p,q,s)>0&&area(q,r,s)>0)triangles.push(p,q,s,q,r,s);
    else throw Error('发梢截面交叉 '+[p,q,r,s]);
   }
   return b;
 }
 let last=row(sections[0]);
 for(const sec of sections.slice(1))last=join(last,row(sec));
 function lock(pair,tip,rows){for(const sec of rows)pair=join(pair,row(sec,tip))}
 lock(last.slice(0,2),'long_lock',[
   [[364,69,344,73],[389,26,385,45]],
   [[361,85,343,83],[402,25,398,44]],
   [[351,94,341,89],[412,22,408,40]],
   [[341,97,338,91],[418,21,415,36]],
   [[331,97,331,90],[424,19,424,29]]
 ]);
 lock(last.slice(1),'short_lock',[
   [[333,71,320,66],[384,44,376,60]],
   [[321,74,316,67],[394,46,388,61]],
   [[312,74,311,67],[401,44,398,59]],
   [[304,72,304,65],[409,42,408,52]]
 ]);
 // 相邻三角形共享顶点。去掉内部边后，沿两绺发尖的外沿写 Spine hull。
 const boundary=new Map();
 for(let i=0;i<triangles.length;i+=3)for(let j=0;j<3;j++){
   const a=triangles[i+j],b=triangles[i+(j+1)%3];
   if(!boundary.delete(b+'-'+a))boundary.set(a+'-'+b,[a,b]);
 }
 const next=new Map(boundary.values()),order=[];
 let n=0;
 do{order.push(n);n=next.get(n)}while(n!==0&&order.length<=points.length);
 if(order.length!==boundary.size||n!==0)throw Error('发梢边界未闭合');
 const hull=order.length;
 for(let i=0;i<points.length;i++)if(!next.has(i))order.push(i);
 return {points:order.map(i=>points[i]),triangles:triangles.map(i=>order.indexOf(i)),hull};
}
module.exports=maneGrid;
