"""构建 DLL 时把突刺等高速分镜的 PNG 序列转换成稀疏 RGBA 数据，不改工程原件。"""
from pathlib import Path
import io, struct, sys
import numpy as np
from PIL import Image

def encode(path, dst):
    count = 0
    with path.open("rb") as src, dst.open("xb") as out:
        out.write(b'RIF1')
        while header := src.read(4):
            raw = src.read(struct.unpack('<I', header)[0])
            with Image.open(io.BytesIO(raw)) as picture:
                assert picture.size == (480,576)
                pixels = np.asarray(picture.convert("RGBA"))[::-1].copy().reshape(-1,4)
            active = np.flatnonzero(pixels[:,3])
            block = io.BytesIO()
            if len(active):
                edges = np.flatnonzero(np.diff(active)>12)
                for start, end in zip(np.r_[active[0],active[edges+1]],np.r_[active[edges],active[-1]]):
                    block.write(struct.pack('<II', start*4, (end+1-start)*4))
                    block.write(pixels[start:end+1].tobytes())
            out.write(struct.pack('<I',block.tell()))
            out.write(block.getbuffer())
            count += 1
    return count

if __name__=='__main__':
    source=Path(__file__).resolve().parents[1]/'resource/战斗/演出'
    dest=Path(sys.argv[1])
    dest.mkdir(exist_ok=False)
    ids=[1,3,6,8,9,15,20,23,24,29,32,34,36,37]
    print("高速分镜转换",sum(encode(source/f'{i}.bin',dest/f'{i}.bin') for i in ids),"帧")
