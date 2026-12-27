// node tests/check-reception.cjs [维吉尔条目根目录或挂载它的本机框架根目录]
const fs = require('node:fs');
const path = require('node:path');
const assert = require('node:assert/strict');
const source = path.resolve(__dirname, '..');
const root = path.resolve(process.argv[2] || source);
const local = path.join(root, 'Bus/ClashTrial');
const mounted = fs.existsSync(local);
const content = mounted ? local : root;
const assets = path.join(root, 'Project_Depersonal/Assets');
const config = path.join(assets, 'Resources/Config');
const scene = path.join(config, 'GameModules');
const text = file => fs.readFileSync(file, 'utf8').replace(/^\uFEFF/, '');
const table = name => {
    const file = path.join(scene,name+'.txt');
    const raw = text(file);
    assert.equal(raw, text(path.join(source,path.relative(root,file))), name);
    return JSON.parse(raw);
};
const identical = (left,right) => {
    assert.ok(fs.statSync(left).size > 0 && fs.readFileSync(left).equals(fs.readFileSync(right)), left);
};
const main = table('VERGIL945/ModuleForm');
const mod = main.Module.value, record = main.ModuleRecord.value;
assert.equal(mod.ModuleKey, 'VERGIL945');
assert.equal(mod.IsLock, false);
const title = '那一天，突然.....';
assert.equal(mod.IntroduceConfig.Localization_Name.InputText, title);
assert.equal(record.EndingConfig[0].Name.InputText, title);
assert.equal(record.EndingConfig[0].Content, title);
assert.equal(record.ModuleKey, mod.ModuleKey);
assert.deepEqual(record.EndingConfig.map(e=>e.Key), ['VG945_GUIDED_WIN']);
assert.ok(record.EndingConfig[0].ClearText.Datas[0].InputText);
const rooms = mod.Stages.flatMap(s=>s.Rooms);
assert.equal(rooms.length, 1);
assert.equal(rooms[0].IsBornRoom, true);
assert.equal(rooms[0].ModuleKey, mod.ModuleKey);
assert.equal(rooms[0].DataKey, 'VG945DUSTPIT');
const lobby = table('VERGIL945/Room/VG945DUSTPIT');
const arena = table('ZHANDOUCHANGJING/Room/VG945EMPEROR');
const entry = lobby.Room.value, fight = arena.Room.value;
assert.equal(entry.ModuleKey, mod.ModuleKey);
assert.equal(entry.Localization_RoomName.InputText, title+' · 接待准备');
assert.equal(entry.RoomKey, rooms[0].DataKey);
assert.equal(fight.RoomKey, 'VG945EMPEROR');
assert.equal(entry.DefaultBattleScene, fight.RoomKey);
assert.equal(entry.Battlefield.DefaultBattleScene, fight.RoomKey);
assert.match(entry.ResTrigger.DefaultNormalDesc.InputText, /空格/);
const training = [table('VG945TRIAL/ModuleForm'),table('VG945TRIAL/Room/VG945LOBBY'),table('ZHANDOUCHANGJING/Room/VG945ARENA')];
const formal = JSON.stringify([main,lobby,arena]);
assert.doesNotMatch(formal, /VG945TRIAL|VG945LOBBY|VG945ARENA|vg945_arena|887480/);
assert.doesNotMatch(JSON.stringify(training), /VG945_GUIDED_WIN|vg945_duel|VG945EMPEROR/);
const ids = x => new Set(JSON.stringify(x).match(/8874\d{12}/g));
const seen = ids(training);
for(const room of [lobby,arena]){
    const refs = ids(room);
    assert.ok(refs.size > 0);
    for(const id of refs){ assert.ok(!seen.has(id), id); seen.add(id); }
}
const map = JSON.parse(text(path.join(config,'InternalConfigure.txt')).replace(/^(\s*)(\d+):/gm,'$1"$2":')).ResourceReferenceConfigure.value.ResourceMap;
function resource(type,key){
    const matches = map[type].filter(r=>r.Key===key);
    assert.equal(matches.length,1,key);
    const file = path.join(assets, matches[0].Path+matches[0].Ext);
    identical(file,path.join(source,path.relative(root,file)));
    return file;
}
for(const room of [entry,fight]){
    const audio = room.Auido.DefaultAudio;
    assert.deepEqual(audio.AudioReference,{ReferenceType:1,Key:'vg945_duel'});
    assert.ok(audio.Volume>0);
}
const music = resource(1,'vg945_duel');
assert.equal(fs.readFileSync(music).subarray(0,4).toString(),'OggS');
for(const type of [1009,1013,1021]){
    identical(resource(type,'vg945_dustpit'),path.join(content,'resource/vfx/vergilius/field/dustpit.png'));
}
for(const [clip,name] of [['feast','战前吞噬'],['duet','收尾连携']]){
    identical(path.join(content,'resource/vfx/vergilius/reception',clip+'.mp4'),path.join(source,'video/生死局-'+name+'.mp4'));
}
identical(path.join(assets,'Resources/Texture/HeadIcon/vg945_portrait.png'),path.join(source,'Project_Depersonal/Assets/Resources/Texture/HeadIcon/vg945_portrait.png'));
if(root!==source) assert.ok(fs.statSync(path.join(content,'Bus/Vergil945.dll.bytes')).size>0);
console.log(title,'正式剧本、独立试战、战场、结局、配乐、两段短片及头像校验通过',root);
