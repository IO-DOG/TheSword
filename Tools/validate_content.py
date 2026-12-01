"""생성된 100층 콘텐츠 검증 (Unity 없이 실행 가능).

Assets/@Scripts/Editor/ContentValidator.cs 와 같은 검사를 파이썬으로 수행한다.
Unity 에디터가 프로젝트를 점유 중이어도 돌릴 수 있다.

    python validate_content.py
"""

import collections
import json
import os
import re
import sys
import tempfile

import bestiary
import generate_content as G
import ui_text
from layout_gen import (check_behind_boss, check_structure, check_variety, STAIRS_UP,
                        SAME_FLOOR_MAX, SAME_FLOOR_MEAN)

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, ".."))
JSOND = os.path.join(ROOT, "Assets", "@Resources", "Data", "JsonData")
ASSETS = os.path.join(ROOT, "Assets")
DECO_DIR = os.path.join(ASSETS, "@Resources", "Maps", "Deco")
TILE = 0.32                     # MapDecoSetup.TileSize — 장식 좌표 -> 칸

EXPECTED_FLOORS = 100
NUM_OF_KEYS = 3
KEY_COLOR = ("초록", "노랑", "빨강")

# 손수 만든 도입부. 프리팹을 그대로 쓰므로 CSV 는 세이브 인덱스 계산용일 뿐이다.
# 구조(계단/스폰/벽 타일)를 생성 규칙으로 재단하면 안 된다 — 예컨대 00_002 는
# 마검 이벤트용 막다른 방이라 위층 계단이 아예 없는 게 정상이다.
HAND_AUTHORED = {"00_000", "00_001", "00_002", "00_003"}
# 챕터 보스 5 + 손수 만든 킹슬라임(00_003) 1
EXPECTED_BOSS_FLOORS = 6

# Define.ObjectType
VOID, FLOOR, WALL, CITEM, EITEM, DOOR, PORTAL, MONSTER, BOSS, SPAWN, LEVER, PILLAR = range(12)
DUNGEON_BOSS = 2  # Define.DungeonType.Boss

# MonsterClassData 의 i 번째 행 = Define.Trait i. 이름은 30000+i, 설명은 30010+i 를
# 가리킨다 — 예전에는 한 칸 밀려서 "없음" 이 "비스트", 갑옷이 설명 문구를 이름으로 썼다.
TRAIT_NAME_BASE, TRAIT_DESC_BASE = 30000, 30010
# 몬스터 그림은 두 애니메이터에 상태로 있어야 한다. 없는 상태를 재생하면 경고만
# 찍히고 그림이 안 나온다.
CONTROLLERS = ("Animations/MonsterAnimations/MonsterAnim.controller",
               "Animations/UIMonsterAnimations/UIMonsterAnimController.controller")

errors, warnings = [], []


def load(name, key):
    with open(os.path.join(JSOND, name + ".json"), encoding="utf-8") as f:
        return json.load(f)[key]


def controller_states(rel):
    """애니메이터 컨트롤러의 상태 이름 (AnimatorState 는 클래스 id 1102)."""
    with open(os.path.join(ROOT, "Assets", "@Resources", rel), encoding="utf-8") as f:
        blocks = f.read().split("--- !u!")
    return {line.split(":", 1)[1].strip() for b in blocks if b.startswith("1102 ")
            for line in b.splitlines() if line.strip().startswith("m_Name:")}


def check_scripts(stages, monsters, classes, equips, events, scripts):
    """화면에 뜨는 문자열이 있는가 — 몬스터·층 이름, 특성, 장비, 대사.

    생성한 행(층 이름·생성 몬스터·특성·도감)은 네 언어가 다 차야 하고, 영어·일본어·
    중국어 칸에 한글이 있으면 <b>오류</b>다. 스토리 도감이 없어도 bestiary.py 의 내장
    문구가 네 언어를 다 채우므로, 한글이 남았다면 번역 파일에 한국어가 들어간 것이다.
    (도감이 없다는 것 자체는 경고로만 알린다.)
    손으로 쓴 행의 일본어·중국어 빈칸은 <b>경고</b>다 — 번역이 들어오는 중이라
    오류로 두면 트리 전체가 실패한다. 한국어·영어가 비면 오류다.
    """
    refs, generated = {}, set()
    for mid, m in monsters.items():
        for field in ("MonsterNameId", "MonsterDescId"):
            refs[m[field]] = f"몬스터 {mid} {field}"
            if mid >= 100:
                generated.add(m[field])
    for s in stages.values():
        refs[s["DungeonNameScriptID"]] = f"{s['DungeonID']} 층 이름"
        if s["DungeonID"] not in HAND_AUTHORED:
            generated.add(s["DungeonNameScriptID"])
    for c in classes:
        for field in ("ClassName", "ClassDesc"):
            refs[c[field]] = f"특성 {c['id']} {field}"
            generated.add(c[field])
    for e in equips:
        for field, what in (("NameId", "이름"), ("DescId", "설명")):
            refs[e[field]] = f"장비 {e['id']} {what}"
            # 아래에서 0 은 "문자열 없음" 으로 건너뛰는데, 그래도 되는 장비는 0 번("-", 안 낀
            # 칸의 자리표)뿐이다. 처음 쥐는 블레이드(9)가 0 을 가리킨 채 통과하고 있었다.
            if e[field] <= 0 and e["id"] != 0:
                errors.append(f"장비 {e['id']}({e['Name']}) {what}: ScriptData id 가 {e[field]}"
                              " — 인벤토리에 뜨면 빈칸이다")
        if e["id"] in (G.BOOK_EQUIP_ID, G.RING_EQUIP_ID):
            generated.update((e["NameId"], e["DescId"]))
    for e in events:
        refs[e["ScriptID"]] = f"대사 {e['id']}"

    pending = []
    for sid, where in sorted(refs.items()):
        if sid <= 0:
            continue                        # 0 = 문자열 없음 (0 번 장비, 빈 몬스터 행, 이모티콘 대사)
        row = scripts.get(sid)
        if row is None:
            errors.append(f"{where}: ScriptData {sid} 없음")
            continue
        empty = [lang for lang, col in zip(bestiary.LANGS, bestiary.COLUMNS)
                 if not (row.get(col) or "").strip()]
        if sid in generated or "kr" in empty or "en" in empty:
            if empty:
                errors.append(f"{where}: ScriptData {sid} 의 {'/'.join(empty)} 가 비었다")
        elif empty:
            pending.append(sid)
        if sid in generated:
            korean = [lang for lang, col in zip(bestiary.LANGS[1:], bestiary.COLUMNS[1:])
                      if bestiary.has_hangul(row.get(col))]
            if korean:
                errors.append(f"{where}: ScriptData {sid} 의 {'/'.join(korean)} 에 한글이 있다")
    # 다른 몬스터가 같은 이름을 달면 도감에 같은 이름이 스탯만 다르게 뜬다.
    # 같은 챕터·같은 그림은 같은 종이라 층마다 같은 이름이 맞다.
    kinds = collections.defaultdict(set)
    for mid, m in monsters.items():
        if mid >= 100:
            kind = f"챕터 {m['Chapter']} {m['IdleAnimStr']}" if mid >= G.MOB_ID_BASE else f"보스 {mid}"
            row = scripts.get(m["MonsterNameId"]) or {}
            for col in bestiary.COLUMNS:
                if (row.get(col) or "").strip():
                    kinds[col, row[col].strip()].add(kind)
    for (col, name), ks in sorted(kinds.items()):
        if len(ks) > 1:
            errors.append(f"{col} '{name}' 을 다른 몬스터가 같이 쓴다: {', '.join(sorted(ks)[:3])}")
    if pending:
        warnings.append(f"손으로 쓴 문자열 {len(pending)}건의 일본어·중국어가 비었다 "
                        f"(예: {', '.join(map(str, pending[:6]))}) — 번역 대기")
    _, missing = bestiary.tables()
    if missing:
        warnings.append("스토리 도감이 없어 생성 문구는 내장 문구다: "
                        + ", ".join(f"story_{lang}.json" for lang in missing))


def check_ui_text(scripts):
    """Tools/ui_text_parts 의 문구가 ScriptData 와 GeneratedUiText.cs 에 구워졌는가.

    문구만 고치고 generate_content --write 를 안 돌리면 화면이 빈칸이나 옛 문구로 뜬다 —
    191~202(전투 스킬·인벤토리 능력치)가 빠지고 261 이 옛 범례(LV+)로 남은 채 통과했다.
    생성기와 <b>같은 함수로</b> 다시 구워 대조한다. 형식을 여기 또 적으면 두 벌이 된다.
    """
    rows = [dict(r) for r in scripts.values()]
    ui_text.append_rows(rows)
    stale = sorted(r["id"] for r in rows if scripts.get(r["id"]) != r)
    if stale:
        errors.append(f"ScriptData 가 Tools/ui_text_parts 보다 옛것이다 {len(stale)}건 "
                      f"(예: {', '.join(map(str, stale[:8]))}) — generate_content.py --write")
    # 패드로 하는 동안은 키보드 글자를 보이지 않는다(Steam Deck Verified) — 키 이름이 든 안내는 패드 짝이 있어야
    # GameKeys.PromptId 가 갈아 끼운다(Tools/ui_text_parts/pad.py 의 TWIN). 마우스 안내(590)는 C# 이 패드일 때 안 띄운다.
    keyish = re.compile(r"\b(Enter|Esc|ESC|Tab|Space|WASD|W/S|Shift)\b|any key|arrow keys|아무 키|방향키|何かキー|方向キー|任意键|方向键")
    lonely = sorted(sid for sid, values in ui_text.TEXT.items()
                    if any(keyish.search(v) for v in values) and sid not in ui_text.TWIN)
    if lonely:
        errors.append(f"키 이름이 든 안내에 패드 짝이 없다: {lonely} — Tools/ui_text_parts/pad.py 의 TWIN")
    with tempfile.TemporaryDirectory() as tmp:
        os.makedirs(os.path.join(tmp, "Assets", "@Scripts", "Data"))
        ui_text.emit_bootstrap(tmp)
        with open(os.path.join(tmp, "Assets", "@Scripts", "Data", "GeneratedUiText.cs"), encoding="utf-8") as f:
            want = f.read()
    with open(os.path.join(ASSETS, "@Scripts", "Data", "GeneratedUiText.cs"), encoding="utf-8") as f:
        if f.read() != want:
            errors.append("GeneratedUiText.cs 가 Tools/ui_text_parts 보다 옛것이다 "
                          "(어드레서블 전 타이틀 문구) — generate_content.py --write")


def address_guid(address):
    """어드레서블 주소 -> 에셋 guid. 주소는 파일 이름과 다를 수 있다 (MapDecoSetup.FindByAddress)."""
    path = os.path.join(ASSETS, "AddressableAssetsData", "AssetGroups", "Prefabs.asset")
    with open(path, encoding="utf-8") as f:
        m = re.search(r"m_GUID: (\w+)\s+m_Address: " + re.escape(address) + r"\s", f.read())
    return m.group(1) if m else None


_GIMMICK_CELLS = None


def gimmick_cells(floor, grid):
    """그 층(1부터)에서 바닥 장식을 얹지 않는 칸 — MapDecoSetup.Build 가 "CUR" 로 표시하는 것과 같다
    (물살·균열 두 칸·화로 칸·빈 바닥인 얼음 칸). 굽는 쪽과 같은 것을 읽게 GeneratedGimmicks.cs 를 그대로 읽는다."""
    global _GIMMICK_CELLS
    if _GIMMICK_CELLS is None:
        path = os.path.join(G.ROOT, "Assets", "@Scripts", "Data", "GeneratedGimmicks.cs")
        src = open(path, encoding="utf-8").read() if os.path.exists(path) else ""
        table = collections.defaultdict(set)
        for name in ("Currents", "Rifts", "Furnaces", "Ice"):
            m = re.search(r" %s = new .*?\n    \{\n(.*?)\n    \};" % name, src, re.S)
            for line in (m.group(1).splitlines() if m else ()):
                f = re.match(r"\s*\{ (\d+), (.*) \},?$", line)
                if not f:
                    continue
                nums = [int(v) for v in re.findall(r"-?\d+(?:\.\d+)?", f.group(2)) if "." not in v]
                fl = int(f.group(1))
                if name == "Currents":
                    table[fl] |= {("any", nums[i], nums[i + 1]) for i in range(0, len(nums), 3)}
                elif name == "Rifts":
                    table[fl] |= {("any", nums[0], nums[1]), ("any", nums[2], nums[3])}
                elif name == "Furnaces":
                    table[fl].add(("any", nums[0], nums[1]))
                else:
                    table[fl] |= {("floor", nums[i], nums[i + 1]) for i in range(0, len(nums), 2)}
        _GIMMICK_CELLS = table
    return {(x, y) for k, x, y in _GIMMICK_CELLS.get(floor, ())
            if k == "any" or (y < len(grid) and x < len(grid[y]) and grid[y][x] == "1")}


FURNACE_FLOORS_MIN = 12     # 41·43·45·46·49·50·51·52·55·57·59 + 60층 보스 방(11-30 '금고냐 밸브냐')
FURNACE_LOCKED_MIN = 11     # 그 가운데 밸브가 열쇠 문 뒤인 층 — 금고 층 10 + 60층. 52층만 예전처럼 길목 파수꾼이다


def check_gimmick_levers():
    """물살·화로 층마다 레버(12)가 꼭 하나인가 — FloorCurrents·FloorFurnace 는 층의 첫 레버를 수문·밸브로 잡고 그 위에 표지를 세운다(11-26).
    레버가 둘이면 표지와 켜짐 상태가 엉뚱한 레버에 붙는다(11-27 리뷰). (층, 레버 수) 를 돌려준다."""
    path = os.path.join(G.ROOT, "Assets", "@Scripts", "Data", "GeneratedGimmicks.cs")
    src = open(path, encoding="utf-8").read() if os.path.exists(path) else ""
    floors = set()
    for name in ("Currents", "Furnaces"):
        m = re.search(r" %s = new .*?\n    \{\n(.*?)\n    \};" % name, src, re.S)
        floors |= {int(f) for f in re.findall(r"^\s*\{ (\d+),", m.group(1), re.M)} if m else set()
    out = []
    for floor in sorted(floors):
        did = f"{(floor - 1) // 20:02d}_{(floor - 1) % 20:03d}"
        with open(os.path.join(G.STREAM, f"Dungeon_{did}.csv"), encoding="utf-8-sig") as f:
            n = sum(c.strip().rstrip("~") == "12" for line in f for c in line.split(","))
        if n != 1:
            out.append((floor, n))
    return out


def check_map_archive(json_path=None, archive_dir=None):
    """지금 MapData 의 세이브 옮기기 보관본(K1, SaveMigration.Archive)이 있고 내용이 같은가. 없으면 까닭 한 줄, 있으면 None.
    빌드(GameBuild)가 굽기 전에 만들므로 지도를 다시 뽑은 뒤 첫 빌드 전에는 없는 게 정상이다 — 그래서 경고다(빌드가 만든 파일을 커밋한다)."""
    import gzip
    import hashlib
    json_path = json_path or os.path.join(JSOND, "MapData.json")
    archive_dir = archive_dir or os.path.normpath(os.path.join(G.STREAM, "..", "MapDataArchive"))
    raw = open(json_path, "rb").read()
    raw = raw[3:] if raw.startswith(b"\xef\xbb\xbf") else raw   # C# File.ReadAllText 가 BOM 을 떼고 해시한다
    path = os.path.join(archive_dir, f"MapData_{hashlib.sha256(raw).hexdigest()[:16].upper()}.json.gz")
    if not os.path.exists(path):
        return f"지금 지도의 세이브 옮기기 보관본이 없다({os.path.basename(path)}) — 다음 빌드가 만든다, 그 파일을 커밋한다(K1)"
    try:
        same = gzip.open(path).read() == raw
    except (OSError, EOFError):            # 반쯤 받은·충돌 난 .gz — C# Archive 는 이름이 있으면 건너뛰어 저절로 안 고쳐진다
        return f"{os.path.basename(path)} 이 깨졌다(gzip 을 못 연다) — 지우고 다시 빌드"
    if not same:
        return f"{os.path.basename(path)} 내용이 지금 MapData 와 다르다 — 지우고 다시 빌드"
    return None


def check_furnace_guards():
    """화로 층마다 (층, 까닭).
    밸브가 열쇠 문 뒤인 층('금고냐 밸브냐', 11-30): 밸브가 문 뒤 막다른 칸이고 그 색 열쇠가 파수꾼 뒤 막다른 칸에 하나, 둘 다 화로 방 몬스터를
    안 지나고 닿는가(gimmicks.check_furnace_lock). 그 밖: 화로 방 몬스터를 막은 채 그 칸을 막으면 밸브(12)에 못 가는 몬스터 가운데
    곁길(관문·정예 아님)이 없으면 걸린다."""
    import fun_sim
    import gimmicks
    world = fun_sim.World()
    out = []
    # 화로가 들어간 층 수 — 생성기는 화로가 안 들어가면 화로 없이 조용히 넘어간다(11-26 리뷰). 11층 밑으로 줄면 멈춘다.
    # ponytail: 하한 하나로만 막는다 — 생성 규칙을 바꿔 층이 바뀌면 이 수와 CLAUDE.md 화로 절을 같이 고친다.
    if len(world.furnaces) < FURNACE_FLOORS_MIN:
        out.append((0, f"화로가 {len(world.furnaces)}층뿐이다(하한 {FURNACE_FLOORS_MIN}) — 생성기가 화로를 못 넣은 층이 늘었다"))
    locked = sum(1 for f in world.furnaces if "vv" in world.specs[f] or "vvboss" in world.specs[f])
    if locked < FURNACE_LOCKED_MIN:
        out.append((0, f"밸브가 열쇠 문 뒤인 화로 층이 {locked}개뿐이다(하한 {FURNACE_LOCKED_MIN})"))
    for floor in sorted(world.furnaces):
        spec = world.specs[floor]
        hot_ids = set(world.furnaces[floor][1])
        if "vv" in spec or "vvboss" in spec:
            did = f"{(floor - 1) // 20:02d}_{(floor - 1) % 20:03d}"
            with open(os.path.join(G.STREAM, f"Dungeon_{did}.csv"), encoding="utf-8-sig") as f:
                grid = [[c.strip() for c in line.split(",")] for line in f.read().splitlines()]
            elite = f"M_{spec['fork']:03d}" if spec.get("fork") else None
            out += [(floor, why) for why in gimmicks.check_furnace_lock(grid, hot_ids, elite)]
            continue
        side = {s[0] for r in spec["regions"] for s in r["side"]}
        forced = {m for r in spec["regions"] for m in r["forced"]}
        did = f"{(floor - 1) // 20:02d}_{(floor - 1) % 20:03d}"
        with open(os.path.join(G.STREAM, f"Dungeon_{did}.csv"), encoding="utf-8-sig") as f:
            grid = [[c.strip() for c in line.split(",")] for line in f.read().splitlines()]
        cells = {(x, y): v.rstrip("~") for y, row in enumerate(grid) for x, v in enumerate(row)}
        lever = next((c for c, v in cells.items() if v == "12"), None)
        if lever is None:
            out.append((floor, "레버(12)가 없다"))
            continue
        hot = {c for c, v in cells.items() if v.startswith("M_") and int(v[2:]) in hot_ids}
        start = gimmicks._spawn(grid)
        cut = {int(v[2:]) for c, v in cells.items() if v.startswith("M_") and c not in hot
               and lever not in gimmicks._flood(grid, start, blocked={c} | hot)}
        if not cut & side:
            out.append((floor, f"막는 몬스터 {sorted(cut)} 가운데 곁길이 없다(관문 {sorted(cut & forced)}) — 끄는 값이 걸음뿐이다"))
    return out


def check_deco(did, grid, godray, point_light):
    """장식 프리팹이 <b>지금</b> 격자로 구워졌는가. MapDecoSetup.Build 는 에디터에서만 돈다.

    생성기가 격자를 다시 뽑아도 장식은 옛 격자대로 남는다 — 40층 빛기둥(위층 계단 표시)이
    옛 계단 자리에 서 있었다. BuildOne 이 고르는 자리와 대조한다: 빛기둥은 위층 계단(14)
    위, 나머지(불·소품·광원)는 길에 면한 벽이나 벽에 붙은 바닥. 그림만 틀리고 길은 안
    막으므로(콜라이더 없음) 경고다.
    바닥에 선 것(화로·바닥 소품)은 방 칸에만 — 폭 한 칸 길(통로·꺾인 모퉁이·기둥 옆 틈)과 문·계단 바로 옆은 아니다
    (MapDecoSetup.IsRoomEdge). 점광원은 벽 횃불 앞 칸으로 비켜 서므로 이 규칙에서 뺀다.
    """
    path = os.path.join(DECO_DIR, f"Deco_{did}.prefab")
    if not os.path.exists(path):
        warnings.append(f"{did}: 장식 프리팹 없음 — 에디터를 닫고 MapDecoSetup.Build")
        return
    cells = {(x, y): v for y, row in enumerate(grid) for x, v in enumerate(row)}

    def kind(c):                    # MapDecoSetup.IsWall / IsOpen
        v = cells.get(c, "")
        return "wall" if v.startswith("W") else "void" if v in ("", "0") else "open"

    def touches(c, k):
        x, y = c
        return any(kind(n) == k for n in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)))

    def gate(c):                    # 문 3~8 · 계단 14~16
        v = cells.get(c, "")
        return v.isdigit() and (3 <= int(v) <= 8 or 14 <= int(v) <= 16)

    def room_edge(c):               # MapDecoSetup.IsRoomEdge — 2x2 로 트인 덩어리에 드는 칸, 문·계단 옆 아님
        x, y = c
        in_room = any(all(kind((x + dx + i, y + dy + j)) == "open" for i in (0, 1) for j in (0, 1))
                      for dx in (-1, 0) for dy in (-1, 0))
        return in_room and not any(gate(n) for n in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)))

    chap, idx = (int(v) for v in did.split("_"))
    gimmick = gimmick_cells(chap * 20 + idx + 1, grid)
    rays, astray, in_way, on_gimmick = set(), 0, 0, 0
    with open(path, encoding="utf-8") as f:
        blocks = f.read().split("--- !u!")
    for b in blocks:
        if not b.startswith("1001 "):           # PrefabInstance — 장식 하나
            continue
        src = re.search(r"m_SourcePrefab: \{fileID: \d+, guid: (\w+)", b).group(1)
        pos = dict(re.findall(r"m_LocalPosition\.([xz])\s+value: (\S+)", b))
        c = (round(float(pos.get("x", 0)) / TILE), round(-float(pos.get("z", 0)) / TILE))
        if src == godray:
            rays.add(c)
        elif not (kind(c) == "wall" and touches(c, "open") or kind(c) == "open" and touches(c, "wall")):
            astray += 1
        elif kind(c) == "open" and src != point_light and not room_edge(c):
            in_way += 1
        elif kind(c) == "open" and src != point_light and c in gimmick:
            on_gimmick += 1
    stairs = {c for c, v in cells.items() if v == STAIRS_UP}
    if rays != stairs or astray or in_way or on_gimmick:
        warnings.append(f"{did}: 장식이 옛 격자로 구워졌다 (빛기둥 {sorted(rays)}, 위층 계단 {sorted(stairs)}, "
                        f"자리 밖 장식 {astray}개, 통로·문 앞에 선 장식 {in_way}개, 기믹 칸 위 장식 {on_gimmick}개) — 에디터를 닫고 MapDecoSetup.Build")


def check_traits(classes, monsters):
    """특성 id = MonsterClassData 행 번호 = Define.Trait. 아이콘·이름이 그 줄을 따라간다."""
    ids = sorted(c["id"] for c in classes)
    if ids != list(range(len(ids))):
        errors.append(f"MonsterClassData id 가 0 부터 이어지지 않는다: {ids}")
    for c in classes:
        i = c["id"]
        want = (TRAIT_NAME_BASE + i, TRAIT_DESC_BASE + i, f"BattleUI_AbilityIcon{i}")
        have = (c["ClassName"], c["ClassDesc"], c["AbilityImage"])
        if have != want:
            errors.append(f"MonsterClassData {i}: {have} (기대 {want})")
    for mid, m in monsters.items():
        if m["Ability"] not in ids:
            errors.append(f"몬스터 {mid}: MonsterClassData 에 없는 특성 {m['Ability']}")


def check_grants(stages, maps, monsters, equips):
    """같은 장비를 두 번 주지 않는가 — 바닥에 놓인 것 + 몬스터가 떨구는 것.

    손수 만든 층의 몬스터 id 는 CSV 와 프리팹이 같다. 킹 슬라임은 CSV 에 B_00
    자리표로만 있고 분열 셋은 연출이 띄우므로 따로 센다.
    """
    source = collections.defaultdict(list)
    for sid, m in maps.items():
        did = stages[sid]["DungeonID"] if sid in stages else str(sid)
        for o in m["Objects"]:
            t, oid = o["ObjectType"], o["Id"]
            if t == EITEM:
                source[oid].append(f"{did} 바닥")
            elif t == MONSTER or (t == BOSS and did not in HAND_AUTHORED):
                if oid in monsters and monsters[oid]["RewardItem"] > 0:
                    source[monsters[oid]["RewardItem"]].append(f"{did} 몬스터 {oid}")
    for mid in (G.HANDMADE_BOSS_ID,) + tuple(G.SPLIT_SLIME_IDS):
        if monsters[mid]["RewardItem"] > 0:
            source[monsters[mid]["RewardItem"]].append(f"00_003 몬스터 {mid}")
    names = {e["id"]: e["Name"] for e in equips}
    for eid, where in sorted(source.items()):
        if len(where) > 1:
            errors.append(f"장비 {eid}({names.get(eid, '?')}) 를 {len(where)}번 준다: "
                          + ", ".join(where[:4]))
        if eid not in names:
            errors.append(f"없는 장비 {eid}: {where[0]}")


def shipped_ptable(players):
    return {lv: dict(need_exp=p["NeedExp"], total_exp=p["TotalExp"], atk=p["Attack"],
                     dfn=p["Defence"], hp=p["MaxHP"], aspd=p["AttackSpeed"],
                     dspd=p["DefenceSpeed"], crit=p["Critical"], crit_atk=p["CriticalAttack"],
                     mspd=p["MoveSpeed"]) for lv, p in players.items()}


def as_run(monsters):
    """출고 몬스터 표 -> simulate_run 이 받는 목록 (층·자리는 id 에서 되짚는다)."""
    run = []
    for mid, m in monsters.items():
        if mid >= G.MOB_ID_BASE:
            floor, order = divmod(mid - G.MOB_ID_BASE, 8)
            run.append(dict(m, _floor=floor, _boss=False, _order=order, _fork=order == G.FORK_SLOT))
        elif G.BOSS_ID_BASE <= mid < G.BOSS_ID_BASE + len(G.CHAPTER_THEMES):
            run.append(dict(m, _floor=(mid - G.BOSS_ID_BASE + 1) * G.FLOORS_PER_CHAPTER,
                            _boss=True))
    return run


def boss_furnace_muls():
    """보스 방 화로의 공격 배율 {보스 id: 배율} — GeneratedGimmicks.cs 의 Furnaces 가운데 보스 id 만(지금 60층 902, x1.21).
    생성기는 일반 표의 완주·제단 문턱·나쁜 선택을 이 화로를 켠 채로 잰다(`lit_table`). 안 켜고 재면 60층이 쉬워져
    나쁜 선택의 죽는 층이 늦게 나온다(물약 71층·곁길 78층 — 생성기는 68·70층)."""
    path = os.path.join(G.ROOT, "Assets", "@Scripts", "Data", "GeneratedGimmicks.cs")
    src = open(path, encoding="utf-8").read() if os.path.exists(path) else ""
    out = {}
    for mul, ids in re.findall(r"\{ \d+, \(-?\d+, -?\d+, ([\d.]+)f, new\[\] \{ ([\d, ]*) \}\) \}", src):
        for i in ids.split(","):
            if G.BOSS_ID_BASE <= int(i) < G.BOSS_ID_BASE + len(G.CHAPTER_THEMES):
                out[int(i)] = float(mul)
    for floor in G.BOSS_FURNACE_FLOORS:     # 못 읽으면 끈 채로 재는 옛 셈으로 조용히 돌아간다 — 그러지 않게 멈춘다
        boss = G.BOSS_ID_BASE + floor // G.FLOORS_PER_CHAPTER - 1
        if boss not in out:
            errors.append(f"GeneratedGimmicks.Furnaces 에서 {floor}층 보스({boss}) 화로를 못 읽었다")
    return out


def normal_run(monsters):
    """일반 표를 simulate_run 목록으로 — 보스 방 화로는 켠 채로(생성기의 sim 과 같다)."""
    return G.lit_table(as_run(monsters), boss_furnace_muls())


def bad_route_deaths(players, monsters, stages):
    """나쁜 선택(generate_content.BAD_ROUTES)마다 죽는 층(완주면 None)과 곁길에 여유가 생기는 층("slack").
    생성기 [7/7] 과 같은 셈을 출고 데이터로 한다(1초 안) — rules_check 가 CLAUDE.md 의 '나쁜 선택' 표와 대조한다."""
    ptable = shipped_ptable(players)
    start, err = G.simulate_handmade(ptable)
    if err:
        return None
    run = normal_run(monsters)
    reserve = {sid + 1: s.get("AltarReserve", 0) for sid, s in stages.items()}
    out = {}
    for name, kwargs, _, _ in G.BAD_ROUTES:
        ok, _, err = G.simulate_run(ptable, run, start, verbose=False, reserve=reserve, **kwargs)
        out[name] = None if ok else int(re.match(r"(\d+)층", err).group(1))
    out["slack"] = G.optional_slack(ptable, run, start)
    return out


def check_level_headroom(players, monsters):
    """출고 데이터로 5~100층을 완주시켜 마지막 레벨을 얻고, 레벨 표가 넉넉한지.

    CurExp 세터가 PlayerDic[Level+1] 을 읽는다. 생성기와 같은 시뮬레이터를 쓰되
    표는 게임이 읽는 JSON 에서 만든다.
    """
    ptable = shipped_ptable(players)
    start, err = G.simulate_handmade(ptable)
    if err:
        errors.append(f"도입부 시뮬레이션 실패: {err}")
        return None
    run = normal_run(monsters)
    ok, log, err = G.simulate_run(ptable, run, start, verbose=False)
    if not ok:
        errors.append(f"출고 데이터로 완주하지 못한다: {err}")
        return None
    final = log[-1]["exit_level"]
    if max(players) < final + G.LEVEL_HEADROOM:
        errors.append(f"PlayerData 최대 레벨 {max(players)} — 완주 레벨 {final} 보다 "
                      f"{G.LEVEL_HEADROOM} 이상 커야 한다 (CurExp 세터가 Level+1 을 읽는다)")
    return final


# 탑의 법 표에서 달라도 되는 것은 싸움의 값뿐이다. 나머지가 다르면 같은 MapData 위에서
# 다른 몬스터가 된다(이름·그림·특성·경험치·떨구는 것).
TOWER_SAME = ("Chapter", "Ability", "Name", "RewardExp", "RewardItem", "IdleAnimStr",
              "AttackAnimStr", "BattleParticleAttack", "BattleParticleHit", "Shadow",
              "MonsterNameId", "MonsterDescId", "Critical", "CriticalAttack")


def check_tower(players, monsters):
    """MonsterData_Tower.json — 같은 줄, 같은 모양, 그리고 보이는 대로 마시면 완주한다."""
    path = os.path.join(JSOND, G.TOWER_TABLE + ".json")
    if not os.path.exists(path):
        errors.append(f"{G.TOWER_TABLE}.json 없음 — generate_content.py --write")
        return None
    tower = {m["id"]: m for m in load(G.TOWER_TABLE, "creatures")}
    if set(tower) != set(monsters):
        errors.append(f"탑의 법 표의 몬스터 id 가 MonsterData 와 다르다 "
                      f"({len(set(tower) ^ set(monsters))}개)")
        return None
    for mid, m in monsters.items():
        diff = [k for k in TOWER_SAME if tower[mid].get(k) != m.get(k)]
        if diff:
            errors.append(f"탑의 법 몬스터 {mid}: {', '.join(diff)} 가 기본 표와 다르다")
            return None
    for name, table in (("MonsterData", monsters), (G.TOWER_TABLE, tower)):
        missing = [mid for mid in table if mid >= 100 and "ParLoss" not in table[mid]]
        if missing:
            errors.append(f"{name}: 생성 몬스터 {len(missing)}종에 ParLoss 가 없다 (예: {missing[0]})")
    ptable = shipped_ptable(players)
    start, err = G.simulate_handmade(ptable)
    if err:
        return None
    ok, log, err = G.simulate_run(ptable, as_run(tower), start, verbose=False, greedy=True, extras=False)
    if not ok:
        errors.append(f"탑의 법: 물약을 보이는 대로 마셔도 완주하지 못한다 — {err}")
        return None
    return G.chapter_lows(log)


def check_consumables(items, scripts):
    """룬 줄이 C# 의 ConsumableItem.NUM_OF_RUNES 안에 드는가, 이름·설명이 있는가.

    크기 룬(12~)은 생성기가 늘리고 C# 상수는 사람이 늘린다 — 둘이 어긋나면 NUM_OF_RUNES 밖의
    룬이 물약도 룬도 아닌 것으로 주워져 아무 일도 안 일어난다.
    """
    with open(os.path.join(ASSETS, "@Scripts", "Item", "ConsumableItem.cs"), encoding="utf-8-sig") as f:
        src = f.read()
    consts = {}
    for name in ("NUM_OF_KEYS", "NUM_OF_POTIONS", "NUM_OF_RUNES"):
        expr = re.search(rf"const int {name}\s*=\s*([^;]+);", src).group(1)
        # "NUM_OF_POTIONS + 3 + 8" 꼴 — 앞 상수와 정수의 합만 읽는다.
        consts[name] = sum(consts[t.strip()] if t.strip() in consts else int(t) for t in expr.split("+"))
    for iid, it in sorted(items.items()):
        gains = [it["AttackUp"], it["DefenceUp"], it["HPUp"]]
        if iid >= consts["NUM_OF_POTIONS"]:
            if iid >= consts["NUM_OF_RUNES"]:
                errors.append(f"소비 아이템 {iid}: ConsumableItem.NUM_OF_RUNES({consts['NUM_OF_RUNES']}) 밖이다"
                              " — 주워도 아무 일이 없다")
            if it["Heal"] or sum(1 for g in gains if g > 0) != 1:
                errors.append(f"소비 아이템 {iid}: 룬은 공격·방어·체력 중 하나만 올려야 한다 {gains}")
        for field in ("ScriptNameId", "ScriptDescriptionId"):
            row = scripts.get(it[field])
            if row is None or not all((row.get(c) or "").strip() for c in bestiary.COLUMNS):
                errors.append(f"소비 아이템 {iid} {field}: ScriptData {it[field]} 가 없거나 빈 언어가 있다")
    return consts["NUM_OF_RUNES"] - consts["NUM_OF_POTIONS"]


def check_stage_extra(stages, players, monsters):
    """기준 레벨·제단 열. 제단은 띠의 마지막 층 계단에만 있다 (generate_content.altar_at).

    문턱(AltarReserve / 탑의 법 AltarReserveTower)은 출고 표로 다시 잰다 — 그 HP 를 남기고 다음 층
    입구(체크포인트)에 서도 보이는 대로 마시면 100층까지 가야 한다. 모자라면 그 입구에서 영영 갇힌다.
    몬스터 표만 다시 뽑고 StageInfoData 를 안 쓰면 여기서 걸린다."""
    for sid, s in sorted(stages.items()):
        floor = sid + 1
        want = G.altar_at(floor)
        have = (s.get("AltarAtk", 0), s.get("AltarDef", 0))
        if (want or (0, 0)) != have:
            errors.append(f"{s['DungeonID']}: 제단 {have} (기대 {want})")
        if floor > G.HANDMADE_FLOORS and not 0 < s.get("ParLevelIn", 0) <= s.get("ParLevelOut", 0):
            errors.append(f"{s['DungeonID']}: 기준 레벨 {s.get('ParLevelIn')}→{s.get('ParLevelOut')}")
        stars = tuple(s.get(k, 0) for k in ("StarGreat", "StarGood", "StarGreatTower", "StarGoodTower"))
        if stars != tuple(G.star_extra(floor).values()):
            errors.append(f"{s['DungeonID']}: 별 문턱 {stars} (기대 {tuple(G.star_extra(floor).values())}) — "
                          "generate_content.py --write")

    ptable = shipped_ptable(players)
    start, err = G.simulate_handmade(ptable)
    ok, log, _ = G.simulate_run(ptable, normal_run(monsters), start, verbose=False) if not err else (False, None, None)
    if not ok:
        return                      # check_level_headroom 이 이미 알렸다
    # 일반 표는 덤을 챙기는 경로로, 탑의 법은 덤 없이 보장한다(generate_content.check_tower).
    tables = [("AltarReserve", monsters, True)]
    if os.path.exists(os.path.join(JSOND, G.TOWER_TABLE + ".json")):
        tables.append(("AltarReserveTower", {m["id"]: m for m in load(G.TOWER_TABLE, "creatures")}, False))
    for col, table, extras in tables:
        run = normal_run(table) if extras else as_run(table)   # 일반 표만 덤을 세고, 일반 표만 보스 화로를 켜고 잰다(생성기 sim/sim_tower)
        for sid, s in sorted(stages.items()):
            floor, pct = sid + 1, s.get(col, 0)
            if not G.altar_at(floor):
                if pct:
                    errors.append(f"{s['DungeonID']}: 제단이 없는데 {col} {pct}")
                continue
            if pct <= 0:
                errors.append(f"{s['DungeonID']}: {col} 가 없다")
                continue
            ok, _, err = G.simulate_run(ptable, run, G.altar_entry(ptable, log, floor, pct),
                                        verbose=False, greedy=True, first=floor + 1, extras=extras)
            if not ok:
                errors.append(f"{s['DungeonID']}: 제단에서 {col} {pct:.0f}% 를 남기고 올라가면 {err}")


def prefab_names():
    names = set()
    for dirpath, _, files in os.walk(ASSETS):
        for fn in files:
            if fn.endswith(".prefab"):
                names.add(fn[:-7])
    return names


def main():
    stages = {s["id"]: s for s in load("StageInfoData", "stageInfos")}
    monsters = {m["id"]: m for m in load("MonsterData", "creatures")}
    players = {p["id"]: p for p in load("PlayerData", "creatures")}
    items = {i["id"]: i for i in load("ConsumableItemData", "consumableItems")}
    maps = {m["Key"]: m for m in load("MapData", "maps")}
    classes = load("MonsterClassData", "monsterClasses")
    equips = load("EquipData", "equips")
    scripts = {s["id"]: s for s in load("ScriptData", "scripts")}
    prefabs = prefab_names()
    godray = address_guid("Deco_GodRay")
    point_light = address_guid("Deco_PointLight")
    if godray is None:
        warnings.append("어드레서블 주소 'Deco_GodRay' 가 없다 — 장식을 다시 구워도 계단 빛기둥이 빠진다")
    tower = dict(doors=[0] * NUM_OF_KEYS, keys=[0] * NUM_OF_KEYS,
                 vaults=[0] * NUM_OF_KEYS, spares=[0] * NUM_OF_KEYS)

    # ---- 스테이지 그래프
    if len(stages) != EXPECTED_FLOORS:
        errors.append(f"스테이지 수 {len(stages)} (기대 {EXPECTED_FLOORS})")

    boss_floors = 0
    for sid, s in sorted(stages.items()):
        if s["ATK"] <= 0 or s["DEF"] <= 0:
            errors.append(f"{s['DungeonID']}: ATK/DEF 계수가 0 -> 몬스터 스탯이 0 이 된다")
        if s["EXP"] <= 0:
            errors.append(f"{s['DungeonID']}: EXP 계수 0")
        if s["Type"] == DUNGEON_BOSS:
            boss_floors += 1
        if sid < EXPECTED_FLOORS - 1 and s["DungeonID"] not in HAND_AUTHORED:
            nxt = stages.get(sid + 1)
            if s["UpStage"] in ("-", "", None):
                errors.append(f"{s['DungeonID']}: 위층 연결 없음")
            elif nxt is None or nxt["DungeonID"] != s["UpStage"]:
                errors.append(f"{s['DungeonID']}: 위층 {s['UpStage']} 불일치")
    if boss_floors != EXPECTED_BOSS_FLOORS:
        errors.append(f"보스 층 {boss_floors}개 (기대 {EXPECTED_BOSS_FLOORS})")

    # 도입부에서 생성 구간으로 넘어가는 이음매는 반드시 확인한다.
    if stages[3]["UpStage"] != "00_004":
        errors.append("00_003(킹슬라임)에서 5층으로 올라가는 연결이 끊겼다")
    if stages[4]["DownStage"] != "00_003":
        errors.append("5층에서 4층으로 내려가는 연결이 끊겼다")

    # ---- 층 데이터
    layouts = {}
    for sid, s in sorted(stages.items()):
        did = s["DungeonID"]
        m = maps.get(sid)
        if m is None or not m.get("Objects"):
            errors.append(f"{did}: MapData 없음")
            continue

        # 손수 만든 층은 프리팹이 실물이다. CSV 구조로 판정하지 않는다.
        if did in HAND_AUTHORED:
            continue

        with open(os.path.join(G.STREAM, f"Dungeon_{did}.csv"), encoding="utf-8-sig") as f:
            grid = [[c.strip() for c in line.split(",")] for line in f.read().splitlines()]
        check_deco(did, grid, godray, point_light)
        layouts[did] = grid
        # 눈에 이상한 구조 — 통로 한가운데 선 문, 아무것도 없는 막다른 칸, 닿지 않는 바닥.
        for why, x, y in check_structure(grid):
            errors.append(f"{did}: ({x}, {y}) {why}")

        # 완주 계산은 층의 몹과 큰 물약을 보스 <b>앞에서</b> 쓴다. 보스 뒤에 있으면 체크포인트
        # (층 입구)에서 빈사로 보스 앞에 선 사람은 영영 못 넘는다.
        if s["Type"] == DUNGEON_BOSS:
            for cell, what in check_behind_boss(grid, (G.POTION_BY_HEAL[G.BOSS_FLOOR_POTIONS[0]],)):
                errors.append(f"{did}: {what} " + (f"{cell} 가 보스 뒤다" if cell else "가 없다")
                              + " — 완주 계산은 보스 앞에서 쓴다")

        n = dict(floor=0, spawn=0, up=0, down=0, mob=0, potion=0)
        keys, doors = [0] * NUM_OF_KEYS, [0] * NUM_OF_KEYS
        for o in m["Objects"]:
            t, oid = o["ObjectType"], o["Id"]
            if t == FLOOR:
                n["floor"] += 1
            elif t == SPAWN:
                n["spawn"] += 1
            elif t == DOOR:
                doors[(oid - 3) % NUM_OF_KEYS] += 1
            elif t == PORTAL:
                if oid == 14:
                    n["up"] += 1
                elif oid == 15:
                    n["down"] += 1
            elif t in (MONSTER, BOSS):
                n["mob"] += 1
                if oid not in monsters:
                    errors.append(f"{did}: 없는 몬스터 ID {oid}")
            elif t == CITEM:
                if oid not in items:
                    errors.append(f"{did}: 없는 아이템 ID {oid}")
                elif oid < NUM_OF_KEYS:
                    keys[oid] += 1
                else:
                    n["potion"] += 1
            elif t == WALL:
                key = f"Tilemap_C00_W{oid:02d}"
                if key not in prefabs:
                    errors.append(f"{did}: 벽 프리팹 없음 '{key}'")

        if n["floor"] == 0:
            errors.append(f"{did}: 바닥 타일 없음")
        if n["spawn"] == 0:
            errors.append(f"{did}: 스폰 포인트 없음")
        if n["mob"] == 0:
            errors.append(f"{did}: 몬스터 없음")
        if n["up"] == 0 and sid < EXPECTED_FLOORS - 1:
            errors.append(f"{did}: 위층 계단(14) 없음")
        if n["down"] == 0 and sid > 0:
            errors.append(f"{did}: 아래층 계단(15) 없음 -> 아랫층에서 못 올라온다")
        # 열쇠는 <b>탑 전체에서 모자라다</b>. 예전에는 층마다 문:열쇠가 1:1 이라
        # "문 > 열쇠면 진행 불가" 로 충분했는데, 지금은 큰길 문 셋(색깔별 하나)
        # 말고 <b>금고 문</b>이 더 붙는 층이 있다. 금고는 앞 층에서 들고 온
        # 여분으로만 열리고 안 열어도 진행은 된다. 그래서 층 단위로 볼 것은
        # "큰길 몫이 있는가" 와 "금고가 층당 하나를 넘지 않는가" 다.
        for c in range(NUM_OF_KEYS):
            if c == 1 and G.fork_of(sid + 1) == "short" and doors[c] and keys[c] == 0:
                continue        # 갈림길 short 층(지도 v2) — 노랑 큰길 열쇠가 없다. 들고 온 노랑으로 열거나 정예 길로 돈다
            if doors[c] and keys[c] == 0:
                errors.append(f"{did}: {KEY_COLOR[c]} 문 {doors[c]}개인데 "
                              f"그 색 열쇠가 없다 -> 진행 불가")
            elif doors[c] > keys[c] + 1:
                errors.append(f"{did}: {KEY_COLOR[c]} 문 {doors[c]}개 / 열쇠 "
                              f"{keys[c]}개 -> 층당 금고가 둘 이상이다")
        tower["doors"] = [a + b for a, b in zip(tower["doors"], doors)]
        tower["keys"] = [a + b for a, b in zip(tower["keys"], keys)]
        # 큰길 몫(색깔별 하나씩)을 뺀 나머지 = 실제로 고를 수 있는 부분.
        # 전체 비율은 큰길 1:1 에 희석돼 늘 90%대로 보인다 — 볼 것은 이쪽이다.
        tower["vaults"] = [a + max(0, b - 1) for a, b in zip(tower["vaults"], doors)]
        mains = [1, 0 if G.fork_of(sid + 1) == "short" else 1, 1]   # 갈림길 short 층은 노랑 큰길 몫이 없다
        tower["spares"] = [a + max(0, b - m) for a, b, m in zip(tower["spares"], keys, mains)]

    # ---- 층끼리 닮음 — 같은 지도가 되풀이되면 96층이 한 층처럼 보인다(옛 생성기: 거울상까지 같은 층 한 쌍)
    if layouts:
        mean, pairs = check_variety(layouts)
        for sim, a, b in pairs:
            if sim <= SAME_FLOOR_MAX:
                break
            errors.append(f"{a} 와 {b} 의 바닥이 {sim:.0%} 같다 (문턱 {SAME_FLOOR_MAX:.0%}, 거울 포함)")
        if mean > SAME_FLOOR_MEAN:
            errors.append(f"층끼리 닮음 평균 {mean:.2f} 이 문턱 {SAME_FLOOR_MEAN} 을 넘는다")

    # ---- 화로 밸브는 곁길 파수꾼 뒤다(11-26 오너 "화로는 옮겨") — 밸브를 막는 몬스터 가운데 관문도 갈림길 정예도 아닌 놈이
    # 하나는 있어야 "먼저 끌까" 가 판단이 된다. 첫 시도에선 옮겨 세운 파수꾼이 큰길에 서서 넷째 관문이 됐다(12층 중 9층).
    # 관문/곁길은 fun_sim.floor_spec 의 표지를 그대로 쓴다(갈림길 층의 격자 손질까지 한 곳에서).
    for floor, why in check_furnace_guards():
        errors.append(f"{floor}층 화로 밸브: {why}")
    for floor, n in check_gimmick_levers():
        errors.append(f"{floor}층: 물살·화로 층인데 레버가 {n}개 — 수문·밸브 표지가 첫 레버에 붙는다(하나여야 한다)")
    why = check_map_archive()
    if why:
        warnings.insert(0, why)            # 경고는 앞 10건만 찍힌다 — 지도를 다시 뽑은 직후엔 장식 경고가 쌓여 이것이 묻혔다

    # ---- 공통 프리팹
    # 문은 색x방향 여섯 종이 다 있어야 한다 — 하나라도 없으면 BuildDoor 가
    # 폴백을 쓰고, 그 문만 그림이 어긋난다.
    for key in ("Tilemap_1", "Tilemap_14", "Tilemap_15",
                "Tilemap_3", "Tilemap_4", "Tilemap_5",
                "Tilemap_6", "Tilemap_7", "Tilemap_8",
                "Monster", "BossMonster", "ConsumableItem"):
        if key not in prefabs:
            errors.append(f"공통 프리팹 없음 '{key}'")

    # ---- 레벨 테이블 · 문자열 · 특성 · 장비 · 룬 · 탑의 법
    final_level = check_level_headroom(players, monsters)
    check_scripts(stages, monsters, classes, equips, load("EventData", "events"), scripts)
    check_ui_text(scripts)
    check_traits(classes, monsters)
    check_grants(stages, maps, monsters, equips)
    runes = check_consumables(items, scripts)
    check_stage_extra(stages, players, monsters)
    tower_lows = check_tower(players, monsters)

    # ---- 몬스터 그림은 맵·전투창 두 애니메이터에 상태가 있어야 한다
    for rel in CONTROLLERS:
        states = controller_states(rel)
        for mid, mon in monsters.items():
            if mid < 100:
                continue  # 기존 몬스터는 손대지 않았다 (킹 슬라임은 Boss_C0_* 를 쓴다)
            for field in ("IdleAnimStr", "AttackAnimStr"):
                if mon[field] not in states:
                    errors.append(f"몬스터 {mid}: {os.path.basename(rel)} 에 "
                                  f"'{mon[field]}' 상태가 없다")

    # 탑 전체의 결핍. 이것이 0 이면 "어느 문을 열까" 가 질문이 아니게 된다.
    # <b>오류가 아니라 경고다.</b> 여기는 산출물이 깨졌는지 보는 곳이고,
    # 결핍은 설계 값이라 generate_content 의 [6/7] 이 하드 게이트로 막는다.
    # 여기서 오류로 올리면 아직 --write 를 안 돌린 트리가 통째로 실패한다.
    if sum(tower["keys"]) >= sum(tower["doors"]):
        warnings.append(f"열쇠 {sum(tower['keys'])} >= 문 {sum(tower['doors'])} "
                        "-> 탑 전체에서 모자라지 않다 (generate_content --write 필요)")

    print("===== TheSword 100층 콘텐츠 검증 =====")
    print("  문:열쇠 " + " / ".join(
        f"{KEY_COLOR[c]} {tower['doors'][c]}:{tower['keys'][c]}"
        for c in range(NUM_OF_KEYS) if tower["doors"][c]))
    if sum(tower["vaults"]):
        print("  그중 고를 수 있는 몫(금고:여분 열쇠) " + " / ".join(
            f"{KEY_COLOR[c]} {tower['vaults'][c]}:{tower['spares'][c]}"
            f"({round(100 * tower['spares'][c] / tower['vaults'][c])}%)"
            for c in range(NUM_OF_KEYS) if tower["vaults"][c]))
    for w in warnings[:10]:
        print("  [경고]", w)
    if len(warnings) > 10:
        print(f"  ... 경고 외 {len(warnings) - 10}건")
    if errors:
        for e in errors[:40]:
            print("  [오류]", e)
        if len(errors) > 40:
            print(f"  ... 오류 외 {len(errors) - 40}건")
        print(f"  실패: 오류 {len(errors)}건")
        return 1
    print(f"  통과 — 스테이지 {len(stages)}층, 맵 {len(maps)}개, 몬스터 {len(monsters)}종, "
          f"완주 레벨 {final_level} / 레벨 표 {max(players)} (경고 {len(warnings)}건)")
    print(f"         룬 {runes}종(계단 3 + 크기 {runes - 3}) · 탑의 법 표 완주, 챕터별 최저 HP {tower_lows}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
