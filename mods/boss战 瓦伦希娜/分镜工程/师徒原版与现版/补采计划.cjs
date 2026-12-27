const fs=require('node:fs'),path=require('node:path')
const library='E:/lim/师徒特效高清',dir=library+'/修边'
const plans=JSON.parse(fs.readFileSync(library+'/plan.json','utf8'))
const crop={
  m88b5f2f78c:[340,32,340,32],m2181e86748:[624,32,624,32],
  m0e53b5215f:[544,112,192,112],mdbc8495eca:[228,444,228,192],
  m50d9a885df:[624,32,624,32], m8236ed3c95:[430,92,430,92],m7c61809ba3:[430,116,430,116],
  md11963d0b5:[244,112,244,112], m0e58106598:[236,172,236,172], mb827729986:[212,180,212,180],
  me942330737:[468,100,136,100]
}
const jobs=plans.jobs.filter(j=>j.id!=='ma89aa04f70').map(j=>{
 const [l,t,r,b]=crop[j.id]||[160,184,160,184]
 const width=j.width+l+r,height=j.height+t+b
 return {...j,width,height,centerX:j.centerX+(r-l)/300,centerY:j.centerY+(t-b)/300,viewHeight:height/150}
})
fs.mkdirSync(dir)
fs.writeFileSync(dir+'/plan.json',JSON.stringify({...plans,jobs},null,2),{flag:'wx'})
// 单独编译一份采集器，沿用原项目的着色器设置，只改逐帧读回内存与释放时机。
const cs=fs.readFileSync('E:/lim/五人战斗特效/capture/layer/FxCapture.cs','utf8')
 .replace('class FxCapture {','class DuoPreviewCapture {')
 .replace(/var buf=tex.GetRawTextureData\(\);\s+Buffer.BlockCopy\(buf,0,pix,0,buf.Length\);/,'tex.GetRawTextureData<float>().CopyTo(pix);')
 .replace('for(int y=y0;y<=y1;y++)writer.Write(buf,(y*w+x0)*16,(x1-x0+1)*16);','var row=new byte[(x1-x0+1)*16]; for(int y=y0;y<=y1;y++){Buffer.BlockCopy(pix,(y*w+x0)*16,row,0,row.Length);writer.Write(row);}')
 .replace('if(info.results.Count%6==5){GC.Collect();}','GC.Collect();')
if(!cs.includes('GetRawTextureData<float>().CopyTo'))throw Error('采集器版本变化')
fs.writeFileSync(dir+'/DuoPreviewCapture.cs',cs,{flag:'wx'})
