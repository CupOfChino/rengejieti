"""检查框架、旧状态表和两个角色的状态图标和双语描述。只读，不启动游戏。"""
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


def status_rules(label, text):
    """比较两种语言的时机和数值，忽略图标编号及富文本色值。"""
    timings = {
        "引爆时": ("On Burst", "FFA15E"), "命中时": ("On Hit", "A8E96D"),
        "暴击时": ("On Critical", "B3F26E"), "受到攻击时": ("When Attacked", "EE827B"),
        "回合开始时": ("Turn Start", "55D8EF"), "回合结束时": ("Turn End", "55D8EF"),
        "受到致命伤害时": ("On Lethal Damage", "EE827B"), "战斗结束时": ("Battle End", "BFA4EB"),
    }
    text = TOKEN.sub("", text)
    tags = []
    for tag in re.findall(r"\[([^]]+)\]", text):
        rule = next(((en, color) for zh, (en, color) in timings.items() if tag in (zh, en)), None)
        if not rule or f"<color=#{rule[1]}>[{tag}]</color>" not in text:
            raise ValueError(f"{label} 时机名称或颜色不符 [{tag}]")
        tags.append(rule[0])
    plain = re.sub(r"(?i)\bonce\b|一次", "1", re.sub(r"<[^>]+>", "", text))
    return tags, Counter(re.findall(r"\d+(?:\.\d+)?%?", plain))


def check_status_text(bus, items, cases):
    """按表内 TarKey 核对公共状态。旧表沿用自己的状态编号、名称和词条键。"""
    legacy = (885132, 885134, 885148, 885153, 885336, 885333, 885337, 885205, 885339, 885131)
    old_ids = dict(enumerate(legacy, 97264001))
    bg = items / "3810876729" if items else MODS / "自定义播放战斗背景和BGM"
    shared = {}
    for root, ids, name, key in (
        (bus, range(97264001, 97264033), "BusCombat", "BusCombat.localization.json"),
        (bg, legacy, "CustomBattleBg", "CustomBattleBg.Status.localization.json"),
    ):
        if root == bg and items and not root.exists():
            continue  # 单独核对框架和两个角色的分发包
        words = parse((root / "resource/status/localization.json").read_bytes())
        if items and parse(packed(root / f"Bus/{name}.assets", {key})[key]) != words:
            raise ValueError(f"{name} 内外状态词库不同")
        for number in ids:
            row = parse((root / CONFIG / f"Game/Buff/{number}.txt").read_bytes())["Data"]["value"]
            field = row["Des"]
            pair = words[field["TarKey"]]
            if row["Id"] != number or field["InputText"] != pair["zh"] or not pair["en"].strip():
                raise ValueError(f"{number} 双语状态表不符")
            if root == bus and number in old_ids:
                shared[old_ids[number]] = {
                    lang: re.sub(r"\[\[buff:(\d+)\]\]", lambda m: f"[[buff:{old_ids.get(int(m[1]), m[1])}]]", text)
                    for lang, text in pair.items()
                }
            if root == bg and shared[number] != pair:
                raise ValueError(f"{number} 旧版状态描述未同步")
            if Counter(tokens(pair["zh"])) != Counter(tokens(pair["en"])):
                raise ValueError(f"{number} 中英文图标不一致")
            if status_rules(number, pair["zh"]) != status_rules(number, pair["en"]):
                raise ValueError(f"{number} 中英文时机或数值不一致")
            for lang, text in pair.items():
                if re.search(r"[\u2063\u2064]|武器伤害骰\+|由剧本决定|最多|清空|清除全部层数", text):
                    raise ValueError(f"{number} {lang} 仍有旧版状态写法")
                if tokens(text):
                    cases.append([name, f"{number}.{lang}", text, ",".join(tokens(text))])


def audit(items, game, emit=False):
    roots = {mod: (items / number if items else MODS / mod) for mod, number in IDS.items()}
    errors, cases = [], []
    check_status_text(roots[BUS], items, cases)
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
