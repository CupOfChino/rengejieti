// 在工作区用 node prepare.cjs 重建离线角色帧。心光直接共用自定义心的本机数据。
const fs=require('node:fs'),path=require('node:path'),zlib=require('node:zlib'),assert=require('node:assert/strict');
const mods=path.resolve(__dirname,'../../..'),items=process.argv[2]||'E:/SteamLibrary/steamapps/workshop/content/1477070';
const root=(name,s)=>path.join(mods,name,'Project_Depersonal/Assets/Resources',s);
const read=f=>fs.readFileSync(f,'utf8').replace(/^\uFEFF/,'');
const png=bytes=>{assert.equal(bytes.toString('ascii',1,4),'PNG');return 'data:image/png;base64,'+bytes.toString('base64')};
const pack=path.join(items,'3856165907/Bus/RienPartner.assets'),fd=fs.openSync(pack,'r');
const entries=new Map(),head=Buffer.alloc(1024),max=fs.fstatSync(fd).size;
try{
    let at=0;
    while(at<max){
        fs.readSync(fd,head,0,head.length,at);
        let n=0,i=0;
        do{n|=(head[i]&127)<<(7*i)}while(head[i++]&128);
        assert(n>0&&n<1000);
        const k=head.toString('utf8',i,i+n),size=head.readUInt32LE(i+n);
        at+=i+n+4;
        if(/^Rien\.HD\.rien_p_(open_)?idle_\d+\.png$/.test(k)){
            const data=Buffer.alloc(size);assert.equal(fs.readSync(fd,data,0,size,at),size);
            entries.set(k,data);
        }
        at+=size;
    }
    assert.equal(at,max);
}finally{fs.closeSync(fd)}
function poses(mod,id,anim){
    const doc=JSON.parse(read(root(mod,'Config/Game/RoleModel/'+id+'.txt'))).Data.value;
    const clip=doc.AnimationList.find(x=>x.Key===anim);
    assert.equal(clip.IntervalTime,.125);assert.equal(clip.SpriteDatas.length,24);
    return clip.SpriteDatas.map(row=>{
        const key=row.AnimSprite.Key;
        if(mod==='里恩')return png(entries.get('Rien.HD.'+key+'.png'));
        const file='Texture/Charator/'+id+'/'+key+'.png', data=fs.readFileSync(root(mod,file));
        if(mod==='维吉尔'){
            const ally='Texture/Charator/vergilius_guide/'+key.replace('vg945_','vergilius_')+'.png';
            assert(data.equals(fs.readFileSync(root('boss战 瓦伦希娜',ally))));
        }else assert(data.equals(fs.readFileSync(path.join(items,'3845388588/Project_Depersonal/Assets/Resources',file))));
        return png(data);
    });
}
// 比对全部原生帧与循环过渡，防止试演继续显示过时素材。
const live=path.join(items,'3801085814/Bus/ShinNative.bytes'),src=path.join(mods,'自定义心/实验/原版心光');
const packed=read(path.join(src,'本机数据.js')).split('];',1)[0].match(/"[A-Za-z0-9+/=]+"/g);
assert.equal(packed.length,190);
let a=fs.openSync(live,'r'),b=fs.openSync(path.join(src,'ShinNative.bytes'),'r');
try{
    const n=(148*218+62*144)*8,blk=Buffer.alloc(n),local=Buffer.alloc(n);
    for(let f of [a,b]){
        assert.equal(fs.fstatSync(f).size,4+190*n);
        fs.readSync(f,blk,0,4,null);assert.equal(blk.toString('ascii',0,4),'SHN2');
    }
    for(let f=0;f<190;f++){
        assert.equal(fs.readSync(a,blk,0,n,null),n);assert.equal(fs.readSync(b,local,0,n,null),n);
        assert(blk.equals(local)&&blk.equals(zlib.inflateRawSync(Buffer.from(JSON.parse(packed[f]),'base64'))),'心光帧 '+f);
    }
}finally{fs.closeSync(a);fs.closeSync(b)}
const cast={
    guide:poses('维吉尔','vg945_guide','battle_idle'),
    valenna:poses('boss战 瓦伦希娜','valenna_test_model','battle_idle'),
    masked:poses('里恩','rien_partner_model','battle_idle'),
    open:poses('里恩','rien_partner_model','open_battle_idle'),
    ego:png(fs.readFileSync(path.join(mods,'维吉尔/resource/vfx/vergilius/idle/ego-mantle.png')))
};
const output=path.join(__dirname,'战斗帧.js'),content='const fighters='+JSON.stringify(cast)+';\n';
if(!fs.existsSync(output))fs.writeFileSync(output,content,{flag:'wx'});
else if(read(output)!==content)throw Error('请先备份并移出旧战斗帧.js，再生成新版');
console.log('三人 96 张战斗待机图、绽放图集、180 帧心光和 10 帧循环过渡已核实');
