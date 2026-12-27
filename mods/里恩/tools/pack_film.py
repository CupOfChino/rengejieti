"""原稿只在制作时缩采样一次。构建只核对和分块，不再改动成品像素。"""
from pathlib import Path
import io, json, math, shutil, struct, sys
from PIL import Image

SHARED = (9,10,11,12)
PART_LIMIT = 2*1024**2
# 与 RienMoves.OfficialKey、pack_official.mjs 一致。只有能用于收尾的段需要完整尾帧。
FINISH = dict(S1=2,S2=2,S3=3,S4=3,S5=2,S6=3,S7=2,S8=3,S9=3,S10=1)

def play_until(key,move):
    _,group,number=key.split('-')
    return move['end'] if int(number)==FINISH[group] else move['join']

# 每个颜色通道就近取 5 的倍数，最多改变 2 级。透明度单独保留，避免光晕出现色带。
COLOR_TABLE = [5*round(i/5) for i in range(256)]*3 + list(range(256))

def film_width(master):
    # 宽高取原稿的 2/3，宽度取最近的 5 的倍数以保持 5:3 画幅。
    return 5*round(master*2/15)

def layout(index, clip, ready=False):
    # 与 bake.mjs 的 filmWidth 和 RienRender 的 fxPivot 一致，11/12 从墨焰的脚点取景。
    zoom = clip.get('zoom',1)*(1.16 if index in (1,6,24,34,36) else 1)
    width = 360 if ready else film_width(20*math.ceil(56*zoom))
    layers = 2 if ready else 3 if index in (0,4) else 1 if index in (11,12) else 2
    x = 520 if index == 11 else 426 if index == 12 else clip['x']
    y = 369 if ready else clip['y']-93*(1-1/zoom)
    return width, width*3//5, layers, x/800, y/480

def pack_layers(sheets, spec):
    """先按原坐标缩整层，再裁透明边。不能缩放已裁边的小图或堆叠的整张图集。"""
    width,height,layers,px,py = spec
    ax,ay = int(px*width),int(py*height)
    parts=[]
    for sheet in sheets:
        if (sheet.mode!='RGBA' or sheet.height*5!=sheet.width*3 or
                film_width(sheet.width)!=width):
            raise ValueError(f'需要对应的高清原稿，实际 {sheet.size} {sheet.mode}')
        # Pillow 对 RGBA 自动采用预乘透明度重采样，避免透明区颜色渗入细刃。
        layer=sheet.resize((width,height),Image.Resampling.LANCZOS)
        l,t,r,b=layer.getbbox() or (ax,ay,ax+1,ay+1)
        l,t=max(0,min(l,ax)-2),max(0,min(t,ay)-2)
        r,b=min(width,max(r,ax+1)+2),min(height,max(b,ay+1)+2)
        crop=layer.crop((l,t,r,b))
        tile=crop.point(COLOR_TABLE)
        if tile.getchannel('A').tobytes()!=crop.getchannel('A').tobytes():
            raise ValueError('减色改变了透明度')
        parts.append((l,height-b,tile))
    if len(parts)!=layers:raise ValueError('分镜层数不符')
    atlas=Image.new('RGBA',(max(p.width for _,_,p in parts),sum(p.height for _,_,p in parts)))
    cursor=atlas.height
    rects=bytearray()
    for x,y,tile in parts:
        cursor-=tile.height
        atlas.paste(tile,(0,cursor))
        rects.extend(struct.pack('<4H',x,y,*tile.size))
    encoded=io.BytesIO()
    atlas.save(encoded,format='PNG',compress_level=4)
    with Image.open(encoded) as check:
        if check.tobytes()!=atlas.tobytes():
            raise ValueError('成品 PNG 回读不一致')
    return rects+encoded.getbuffer()

def encode(path, dst, spec, expected):
    width,height,layers,_,_ = spec
    count = 0
    with path.open("rb") as src, dst.open("xb") as out:
        out.write(struct.pack('<4s4H',b'RIF2',width,height,layers,expected))
        while header := src.read(4):
            raw = src.read(struct.unpack('<I', header)[0])
            with Image.open(io.BytesIO(raw)) as picture:
                if picture.height*5!=picture.width*3*layers or picture.mode!='RGBA':
                    raise ValueError(f'{path.name} 第 {count} 帧格式不符 {picture.size} {picture.mode}')
                if path.suffix=='.frames':
                    # 共用墨焰沿用原版前后层及 PNG 字节，仅补 RIF2 定位信息。
                    if picture.size!=(width,height*2) or layers!=2:
                        raise ValueError(f'{path.name} 需要 360×432 的双层底焰')
                    picture.load()
                    data=struct.pack('<4H',0,0,width,height)*2+raw
                else:
                    h=picture.height//layers
                    data=pack_layers((picture.crop((0,j*h,picture.width,(j+1)*h))
                                      for j in reversed(range(layers))),spec)
            out.write(struct.pack('<I',len(data)))
            out.write(data)
            count += 1
        if count!=expected:raise ValueError(f'{path.name} 帧数 {count} != {expected}')
    return count

def films(source,partial=False):
    sequence=json.loads((source/'sequence.json').read_text('utf-8-sig'))
    for i,clip in enumerate(sequence):
        # 完整构建只带共用换手、换面和准备。制作目录仍可单独烘焙旧工程任一分镜。
        if not partial and i not in SHARED:continue
        yield clip['filename'],layout(i,clip),clip['count']+clip.get('inkFrames',0)
    yield 'ready-mask.frames',layout(12,sequence[12],True),133

def official_files(source):
    """检查 pack_official.mjs 的共享图层索引。每块按实际引用区间去重，允许不同帧引用同一 PNG。"""
    expected={f'{i}.bin' for i in SHARED}|{'999.bin'}
    if {p.name for p in source.glob('*.bin')}!=expected:
        raise ValueError('演出目录应只保留 9 至 12 号共用分镜及官方音轨 999.bin')
    folder=source/'官方图层'
    index=folder/'official-index.part'
    doc=json.loads(index.read_text('utf-8-sig'))
    moves,sheets=doc['moves'],doc['sheets']
    names={f'{form}-S{w}-{n}' for form in (1347,1348) for w in range(1,11)
           for n in ((1,) if w==10 else (1,2,3))}
    if doc['version']!=1 or moves.keys()!=names or not 0<index.stat().st_size<=PART_LIMIT:
        raise ValueError(f'{index} 需要两个阶段各 28 段官方攻击')
    if not names<=json.loads((source/'999.bin').read_text('utf-8-sig')).keys():
        raise ValueError('官方音轨缺少攻击段')
    blocks=[folder/f'official-{i}.part' for i in range(doc['parts'])]
    if not blocks or set(folder.glob('*.part'))!={index,*blocks}:
        raise ValueError(f'{folder} 分块编号不连续或存在多余分块')
    used={e['id'] for m in moves.values() for e in m['art']+m['layers']}
    if sheets.keys()!=used:
        raise ValueError(f'官方贴图与动作引用不一致 {used ^ sheets.keys()}')
    # 每个共享图层取覆盖全部引用所需的最长前缀。原片本身按右开区间采样。
    original,required={},{}
    for key,move in moves.items():
        stop=play_until(key,move)
        for e in move['layers']:
            name=e['id']
            duration=min(move['end'],e['end'])-e['t']
            reachable=min(stop,e['end'])-e['t']
            original[name]=max(original.get(name,0),math.ceil(30*duration-1e-5)-1)
            required[name]=max(required.get(name,0),math.floor(30*(reachable+2e-6)))
    for name,limit in original.items():
        count=min(limit,required[name])
        if count<=0 or len(sheets[name])!=count:
            raise ValueError(f'官方图层 {name} 应保留 {count} 帧，实际 {len(sheets[name])} 帧')
    spans=[set() for _ in blocks]
    for sheet,frames in sheets.items():
        if not any(frames):raise ValueError(f'空图层 {sheet}')
        for row in frames:
            if row==[]:continue
            part,pos,size,x,y,w,h=row
            if not 0<=part<len(blocks) or min(w,h)<=0 or size<45:
                raise ValueError(f'无效图层位置 {sheet} {row}')
            spans[part].add((pos,size,w,h))
    for path,entries in zip(blocks,spans):
        length=path.stat().st_size
        if not 0<length<=PART_LIMIT:raise ValueError(f'{path} 空块或超过 2 MiB')
        with path.open('rb') as f:
            for pos,size,w,h in sorted(entries):
                if f.tell()!=pos or pos+size>length:
                    raise ValueError(f'{path} 图层区间不连续或越界 {pos}+{size}')
                if f.read(24)!=b'\x89PNG\r\n\x1a\n\0\0\0\rIHDR'+struct.pack('>II',w,h):
                    raise ValueError(f'{path} 图层尺寸不符 {pos}')
                f.seek(pos+size-12)
                if f.read(12)!=b'\0\0\0\0IEND\xaeB`\x82':
                    raise ValueError(f'{path} 图层结束位置错误 {pos}')
            if f.tell()!=length:raise ValueError(f'{path} 存在未引用字节')
    return doc,[index,*blocks]

def verify(path,spec,count):
    width,height,layers,px,py=spec
    with path.open('rb') as f:
        assert f.read(12)==struct.pack('<4s4H',b'RIF2',width,height,layers,count),path
        for i in range(count):
            size=struct.unpack('<I',f.read(4))[0]
            end=f.tell()+size
            rects=[struct.unpack('<4H',f.read(8)) for _ in range(layers)]
            if path.suffix=='.frames':
                # ReadyFlame 复用同一对全幅精灵，缓存命中时不再读取裁剪信息。
                assert rects==[(0,0,width,height)]*2,(path,i,rects)
            for x,y,w,h in rects:
                assert 0<=x<=px*width<=x+w<=width and 0<=y<=(1-py)*height<=y+h<=height,(path,i)
            assert f.read(16)==b'\x89PNG\r\n\x1a\n\0\0\0\rIHDR',(path,i)
            assert struct.unpack('>II',f.read(8))==(max(t[2] for t in rects),sum(t[3] for t in rects))
            assert end>f.tell()+12
            f.seek(end-12)
            assert f.read(12)==b'\0\0\0\0IEND\xaeB`\x82',(path,i)
        assert f.tell()==f.seek(0,2),path

def split_large(path,dest,limit=PART_LIMIT):
    """工坊按资源名一次读入整项。让每个资源只容纳若干完整帧，主文件保留随机访问索引。"""
    if path.stat().st_size<=limit:return
    part=0
    data=bytearray()
    def flush():
        with (dest/f'{path.name}.{part}.part').open('xb') as chunk:
            chunk.write(data)
        data.clear()
    with path.open('rb') as src,(dest/path.name).open('xb') as index:
        magic,w,h,rows,n=struct.unpack('<4s4H',src.read(12))
        assert magic==b'RIF2'
        index.write(struct.pack('<4s4H',b'RIX2',w,h,rows,n))
        for i in range(n):
            size=struct.unpack('<I',src.read(4))[0]
            if data and len(data)+size>limit:
                flush()
                part+=1
            index.write(struct.pack('<HII',part,len(data),size))
            block=src.read(size)
            if len(block)!=size:raise ValueError(path)
            data.extend(block)
        flush()

def collect(source,dest,partial=False):
    if not partial and (source/'ready-open.frames').exists():
        raise ValueError('两种形态共用 ready-mask.frames，请将旧的 ready-open.frames 移出演出目录')
    files=[] if partial else official_files(source)[1]
    dest.mkdir(exist_ok=False)
    total=0
    for name,spec,count in films(source,partial):
        path=source/name
        if partial and not path.is_file(): continue
        with path.open('rb') as f: packed=f.read(4)==b'RIF2'
        if not packed:
            if not partial:raise ValueError(f'{name} 尚未按高清规格整理，请先从烘焙目录生成 RIF2')
            encode(path,dest/name,spec,count)
            path=dest/name
        verify(path,spec,count)
        if not partial:split_large(path,dest)
        total+=count
    # 构建入口从输出目录根收集 *.part，999.bin 等小资源直接取演出根目录。
    for path in files:shutil.copyfile(path,dest/path.name)
    return total

if __name__=='__main__':
    source=Path(sys.argv[2]) if len(sys.argv)>2 else Path(__file__).resolve().parents[1]/'resource/战斗/演出'
    print("制作分镜核对" if len(sys.argv)>2 else "官方图层核对通过，共用分镜",
          collect(source,Path(sys.argv[1]),len(sys.argv)>2),"帧")
