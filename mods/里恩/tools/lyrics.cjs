// 从用户的本地 9-50 存档取句界。汉化文件只做校对，不能用播放器的随机 CSS 作为镜头坐标。
const fs=require('node:fs'),path=require('node:path');
const dest=path.resolve(__dirname,'../resource/屋顶');
const wiki=process.argv[2]||path.resolve(__dirname,'../../../巴士本地wiki/主线战斗9-50 - 边狱公司中文维基 - 灰机wiki.html');
const lang=process.argv[3]||'E:/SteamLibrary/steamapps/common/Limbus Company/LimbusCompany_Data/Lang/LLC_zh-CN/BgmLyrics/BgmLyrics_Saikai.json';
const text=p=>fs.readFileSync(p,'utf8').replace(/^\uFEFF/,'');
const entries=JSON.parse(text(lang)).dataList;
const matches=[...text(wiki).matchAll(/class="subtitle" data-start="([\d.]+)" data-end="([\d.]+)" data-text="([^"]+)"/g)];
// x 以中线为零，y 自顶向下，画高 900。第 4 句参照第一段录像 52 秒，其他句错开深度与方向。
const layout=[
 [76,179,-9,36],[-164,342,6,42],[176,161,4,36],[104,251,8,38],
 [-52,141,3,36],[81,293,-6,40],[-255,177,-8,41],[201,276,6,39],
 [20,146,-3,35],[-186,291,7,42],[204,170,-4,38],[-84,285,-5,38],
 [111,165,5,37],[-133,273,-8,44],[208,153,-4,36],[-88,282,6,39],
 [167,154,5,35],[-77,283,-6,39],[183,151,7,40],[-57,290,3,37],
 [-146,162,-7,43],[-217,283,6,41],[74,147,-5,37],[-59,283,4,40],
 [227,145,-8,42],[-69,284,-5,39],[192,150,7,39],[-202,288,-6,43],
 [119,158,4,39],[-98,294,-4,39],[167,151,7,38],[-116,277,5,38],
 [14,164,-3,43]
];
if(matches.length!==33||entries.length!==matches.length||layout.length!==matches.length)throw Error('请核对 SAIKAI 歌词版本');
const chars=[...new Set(entries.map(e=>e.content).join(''))].join('');
const cues=matches.map(([,start,end,words],i)=>{
 if(entries[i].id!==i||entries[i].content!==words||+end<=+start||i&&+start<=+matches[i-1][1])throw Error('时码或文字不一致 '+i);
 const [x,y,angle,size]=layout[i];
 // 句界由 wiki 给出。相邻句交替时旧字短暂退到暗金；长间奏不让末句悬停几十秒。
 const span=end-start,tail=i===32?0:span<9?1.76:0;
 const until=i===32?+end:+(+start+Math.min(span,9.8)+tail).toFixed(3);
 return {start:+start,end:+end,until,x,y,angle,size,step:Math.min(.079,span*.48/words.length),text:words};
});
// 本地 MP3 在两段录像测得的曲内位置均较旧版记录晚约 0.40 秒。仅调整读表时间。
const track={tile:128,columns:16,em:68,chars,offset:-.4,lead:.148,duration:323.95,cues};
const data='window.RienLyrics='+JSON.stringify(track,null,1)+'\n';
const file=path.join(dest,'飘词.js');
if(fs.existsSync(file)&&text(file)!==data)throw Error('先将旧飘词.js 备份移入模组 temp 再生成，并重新导出字形');
if(!fs.existsSync(file))fs.writeFileSync(file,data,{flag:'wx'});
console.log(cues.length+' 句，'+chars.length+' 个字形');
