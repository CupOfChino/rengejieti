// 在 Node 中直接执行离线页的计算代码，无需加载贴图和音轨。
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const read=name=>fs.readFileSync(path.join(__dirname,'../设计/血之洗礼',name),'utf8');
const html=read('决胜对拼.html');
const page=html.split('<script>').at(-1).split('</script>')[0];
new Function(page);
const a=page.indexOf('const {boards,anchors,effects}'),b=page.indexOf('function coins(');
assert(a>=0&&b>a);
const {Battle945,settings,plan}=new Function(read('生死局拼点.js')+'\n'+page.slice(a,b)+
  '\nreturn {Battle945,settings,plan}')();
function duel(lost,opts={},mask=15){
 let p=60;
 const hits=Array.from({length:4},(_,seg)=>({seg,power:p+=(mask&(1<<seg))?(lost===4?1:3):0}));
 return Battle945.heart(hits,lost,opts);
}
assert.deepEqual([0,1,2,3,4].map(n=>duel(n).hp),[0,0,92,247,330]);
assert.equal(duel(4).guard,548);
assert.equal(duel(2).rows[2].spent,471);
assert.equal(duel(2).rows[2].extra,83);
assert.equal(duel(2).rows[1].extra,0);
assert.equal(duel(3,{},0).rows[3].extra,83);
assert.equal(duel(2,{hp:100,max:330}).hp,0);
assert(duel(1,{rescues:1}).hp>0);
assert.equal(duel(0,{max:15,guard:0,rescues:1}).hp,0);
for(let mask=0;mask<16;mask++)for(let lost=0;lost<=4;lost++){
 const result=duel(lost,{max:6000},mask);
 assert.equal(result.rows.filter(r=>r.extra>0).length,4-lost);
 assert(result.rows.every(r=>r.guard>=0&&r.hp>=0));
}
const red=settings(true,true,4,0);
// 维导先连赢两次。双方其余硬币均正面，皇帝最终获胜。
let draw=0;
const alive=plan(red,false,()=>draw++<17?.99:0);
assert.deepEqual(alive.dropped,[5,2]);
assert.equal(alive.impact.hp,92);
assert.deepEqual(alive.attacks.map(a=>[a.j,a.face]),[[1,3],[0,1]]);
const defeat=plan(red,false,()=>0);
assert.equal(defeat.impact.hp,0);
assert.deepEqual(defeat.attacks.map(a=>a.j),[1]);
const win=plan(settings(true,true,4,4),true);
assert.equal(win.impact.guard,548);
assert.deepEqual(win.attacks.map(a=>a.j),[0,1]);
assert.equal(plan(settings(false,false,0,0),true).attacks.length,1);
console.log('决胜试算通过，含 80 组碎币与正反面组合、救援、败退追击和普通币对照。');
