"""检查三份源码或工坊包的状态图标和双语描述。只读，不启动游戏。"""
import argparse
import io
import json
import re
import struct
import sys
from collections import Counter
from pathlib import Path

from PIL import Image

MODS = Path(__file__).resolve().parents[2]
BUS, RIEN, VAL = "巴士战斗框架", "里恩", "boss战 瓦伦希娜"
IDS = {BUS: "3854908953", RIEN: "3856165907", VAL: "3845388588"}
NATIVE = {101, 103, 104, 113, 128, 656}  # 原版直接引用及借用的原版图标
GAME = Path("E:/SteamLibrary/steamapps/common/Depersonalization")
TOKEN = re.compile(r"\[\[(?:buff:([1-9]\d{0,9})|stage:(I|II|III|IV|V|IX))\]\]")
CONFIG = "Project_Depersonal/Assets/Resources/Config"


def parse(raw):
    return json.loads(re.sub(r'([,{]\s*)(-?\d+)\s*:', r'\1"\2":', raw.decode("utf-8-sig")))


def packed(path, wanted):
    """只读 .NET BinaryWriter 封包中的指定资源，跳过声音和分镜。"""
    result = {}
    with path.open("rb") as stream:
        limit = path.stat().st_size
        while stream.tell() < limit:
            size = 0
            for shift in range(0, 35, 7):
                byte = stream.read(1)[0]
                size |= (byte & 127) << shift
                if byte < 128:
                    break
            if not 0 < size <= 4096:
                raise ValueError(f"{path} 资源名称长度错误")
            key = stream.read(size).decode("utf-8")
            length, = struct.unpack("<i", stream.read(4))
            if not 0 <= length <= limit - stream.tell():
                raise ValueError(f"{path} 资源越界 {key}")
            if key in wanted:
                if key in result:
                    raise ValueError(f"重复资源 {key}")
                result[key] = stream.read(length)
            else:
                stream.seek(length, 1)
    if wanted - result.keys():
        raise ValueError(f"{path} 缺少 {wanted - result.keys()}")
    return result


def check_png(data, name):
    with Image.open(io.BytesIO(data)) as image:
        image.load()
        if image.format != "PNG" or not image.convert("RGBA").getbbox():
            raise ValueError(f"{name} 为空图或格式错误")


def strings(obj):
    if isinstance(obj, dict):
        if isinstance(obj.get("InputText"), str):
            yield obj.get("TarKey") or "", obj["InputText"]
        for value in obj.values():
            yield from strings(value)
    elif isinstance(obj, list):
        for value in obj:
            yield from strings(value)


def tokens(s):
    return [match[1] or "stage_" + match[2] for match in TOKEN.finditer(s)]


def audit(items, game, emit=False):
    roots = {mod: (items / number if items else MODS / mod) for mod, number in IDS.items()}
    errors, cases = [], []
    report = []
    known, registered = {}, {}
    native = set()
    stream = game / "Depersonalization-Release_Data/StreamingAssets"
    catalog = (stream / "aa/catalog.bin").read_bytes().lower()
    for n in NATIVE:
        # 原版 ES3 的正文可能含有非 JSON 转义，只读取原生字段 IconPath。
        row = (stream / f"Game/Buff/{n}.txt").read_text(encoding="utf-8-sig")
        key = re.search(r'"IconPath"\s*:\s*"([^"]+)"', row)[1].split("/")[-1]
        if not key or key.lower().encode() not in catalog:
            raise ValueError(f"原版状态 {n} 图标不在资源目录中")
        native.add(key)
    del catalog
    heart = (items / "3801085814" if items else MODS / "自定义心") / CONFIG
    mapping = parse((heart / "InternalConfigure.txt").read_bytes())
    icon = next(row for row in mapping["ResourceReferenceConfigure"]["value"]["ResourceMap"]["1007"]
                if row["Key"] == "xin_icon")
    check_png((heart.parent.parent / (icon["Path"] + icon["Ext"])).read_bytes(), "xin_icon")
    for mod, root in roots.items():
        config = root / CONFIG
        mapping = parse((config / "InternalConfigure.txt").read_bytes())
        icons = mapping["ResourceReferenceConfigure"]["value"]["ResourceMap"]["1007"]
        paths = {}
        for row in icons:
            key = row["Key"]
            path = config.parent.parent / (row["Path"] + row["Ext"])
            if key in paths and paths[key] != path:
                errors.append(f"{mod} 同一个图标键指向多张图片 {key}")
            paths[key] = path
        for key, path in paths.items():
            check_png(path.read_bytes(), path)
        files = sorted((config / "Game/Buff").glob("*.txt"))
        if not files:
            raise ValueError(f"{mod} 缺少 Buff 表")
        for file in files:
            row = parse(file.read_bytes())["Data"]["value"]
            number = int(row["Id"])
            if number in known or number != int(file.stem):
                errors.append(f"{mod} 状态编号冲突或与文件名不符 {number}")
            known[number] = mod
            ref = row["IconPathReference"]
            key = ref["Key"]
            if row.get("IconPath") and row["IconPath"].split("/")[-1] != key:
                errors.append(f"{mod} {number} 旧路径和图标键不符")
            if ref["ReferenceType"] == 1007 and (key in native or (mod == VAL and key == "xin_icon")):
                continue
            if ref["ReferenceType"] != 1007 or key not in paths:
                errors.append(f"{mod} {number} 缺少本模组的 1007 索引 {key}")
                continue
            path = paths[key]
            if key in registered and registered[key] != mod:
                errors.append(f"{mod} {number} 图标键与其他模组重名 {key}")
            registered[key] = mod
            check_png(path.read_bytes(), path)
        report.append(f"{mod} 状态 {len(files)} 图标键 {len(paths)}")
    if items:
        stages = {f"BusCombat.stage_{s}.png" for s in ("I", "II", "III", "IV", "V", "IX")}
        for key, data in packed(roots[BUS] / "Bus/BusCombat.assets", stages).items():
            check_png(data, key)
        report.append("框架 6 枚段号图已解码")
    for mod in (RIEN, VAL):
        root = roots[mod]
        if mod == RIEN:
            primary = parse((root / "resource/屋顶/战斗文本.json").read_bytes())
            merged = {}
            if items:
                if (root / "Bus/RienPartner.Local.rienpath").exists():
                    errors.append("里恩存在开发路径覆盖，当前订阅不能作为独立包验收")
                merged = parse(packed(root / "Bus/RienPartner.assets", {"Rien.Text.json"})["Rien.Text.json"])
            merged.update(primary)
            loc = {"rien.partner." + k: v for k, v in merged.items()}
        else:
            primary = parse((root / "resource/localization.json").read_bytes())
            if items:
                embedded = parse(packed(root / "Bus/ValennaBattle.assets", {"ValennaBattle.Localization.json"})["ValennaBattle.Localization.json"])
                if embedded != primary:
                    errors.append("瓦伦希娜内外双语词库不同")
            loc = {k: [v["zh"], v["en"]] for k, v in primary.items()}

        def inspect(label, value):
            if re.search(r"\[\[\s*(buff|stage)\b", TOKEN.sub("", value), flags=re.I):
                errors.append(f"{mod} {label} 图标标记不完整")
            ids = tokens(value)
            if not ids:
                return []
            for t in ids:
                if t.isdigit() and int(t) not in known and int(t) not in NATIVE:
                    errors.append(f"{mod} {label} 未找到状态 {t}")
            cases.append([mod, label, value, ",".join(ids)])
            return ids

        by_table, raw_counts, inspected = Counter(), Counter(), Counter()
        referenced = {k for k, pair in loc.items() if any(tokens(text) for text in pair)}
        for file in sorted((root / CONFIG / "Game").glob("*/*.txt")):
            raw = file.read_bytes()
            if b'"InputText"' not in raw and b"[[" not in raw:
                continue
            raw_counts.update(tokens(raw.decode("utf-8-sig")))
            for key, text in strings(parse(raw)):
                ids = inspect(str(file.relative_to(root / CONFIG)), text)
                inspected.update(ids)
                if key in referenced and ids != tokens(loc[key][0]):
                    errors.append(f"{mod} {key} 表与中文图标不一致")
                if not ids:
                    continue
                by_table[file.parent.name] += 1
                if key not in referenced:
                    errors.append(f"{mod} {file.name} 词库缺少 {key} 或丢失了图标")
        if raw_counts != inspected:
            errors.append(f"{mod} 存在未检查的表内标记 {raw_counts - inspected}")
        seen = Counter()
        total = 0
        for key, (zh, en) in loc.items():
            a = inspect(key + ".zh", zh)
            b = inspect(key + ".en", en)
            if a or b:
                total += 1
                seen.update(a)
                if Counter(a) != Counter(b):
                    errors.append(f"{mod} {key} 中英文引用不同 {a} / {b}")
        report.append(f"{mod} 有图标的表字段 {dict(by_table)}，双语词条 {total}，中文共 {sum(seen.values())} 枚")
        report.append(f"自有、公共、原版、段号引用 " + str(dict(Counter(
            known.get(int(t), '原版') if t.isdigit() else '段号' for t in seen.elements()))))
    if errors:
        for error in errors:
            print(error, file=sys.stderr)
        raise ValueError(f"共发现 {len(errors)} 项需要核对")
    if emit:
        print(json.dumps(cases, ensure_ascii=False))
    else:
        print("\n".join(report))
        print(f"共 {len(cases)} 段可供离线排版。原版图标核对表与资源目录，实际显示仍需实机检查。")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--items", type=Path, help="包含框架、两个角色及自定义心的工坊目录")
    parser.add_argument("--emit", action="store_true", help="输出离线排版用例 JSON")
    parser.add_argument("--game", type=Path, default=GAME)
    args = parser.parse_args()
    audit(args.items, args.game, args.emit)
