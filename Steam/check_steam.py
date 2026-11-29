"""Steam/ 폴더가 게임과 어긋나지 않았는지 본다. 표준 라이브러리만 쓴다.

    python Steam/check_steam.py

- Rich Presence 의 챕터·숲 이름이 ScriptData(300100~300104, 5000~5003)와 같은가 (번체는 게임에 아직 없어 개수만)
- 다섯 언어 파일의 토큰이 같고, {#X_%key%} 가 가리키는 토큰이 있는가
- 탑의 법 이름(Rich Presence …Tower 토큰, ACH_TOWER 이름)이 게임의 규칙 이름(TOWER_ID)과 같은가
- achievements.csv 의 칸이 다 찼고 API 이름이 겹치지 않는가
- 스토어 짧은 설명이 300자 이하인가
- SteamPipe: 본편·데모 스크립트가 GameBuild 가 굽는 폴더(Build/Windows · Build/WindowsDemo)를 올리는가
- SteamHooks.cs 가 생기면: 코드가 부르는 업적·통계·토큰·순위표 이름이 여기 것과 같은가
FAIL 이 하나라도 있으면 종료 코드 1.
"""
import csv, json, re, sys
from pathlib import Path

sys.stdout.reconfigure(errors="replace")      # cp949 콘솔에서 중국어·일본어 값을 찍다 죽지 않게
HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
STATS = {"MAX_FLOOR", "ENDINGS_SEEN", "FIGHTS_WON", "DEATHS"}          # stats.md 와 같아야 한다
LANGS = {"koreana": "ScriptKr", "english": "ScriptEn", "japanese": "ScriptJp", "schinese": "ScriptCn", "tchinese": None}
NAME_IDS = {**{f"#C_{i}": 300100 + i for i in range(5)}, **{f"#F_{i + 1}": 5000 + i for i in range(4)}}
TOWER_ID = 533                                  # 새 게임의 규칙 이름 "탑의 법" (Tools/ui_text_parts/mode.py)
fails = []


def fail(msg): fails.append(msg); print("FAIL", msg)


def tokens(path):
    return dict(re.findall(r'"(#[^"]+)"\s+"([^"]*)"', path.read_text(encoding="utf-8")))


# ---------------------------------------------------------------- Rich Presence
script = {r["id"]: r for r in json.loads((ROOT / "Assets/@Resources/Data/JsonData/ScriptData.json")
                                         .read_text(encoding="utf-8"))["scripts"]}


def ui_text(sid):
    """UI 문구 {언어 칸: 글}. 원본(Tools/ui_text_parts)이 먼저, 없으면 구운 ScriptData. 못 찾으면 None."""
    try:
        sys.path.insert(0, str(ROOT / "Tools"))
        import ui_text as source
        values = source.TEXT.get(sid)
    except Exception as e:      # 다른 작업이 고치는 중인 파일이 깨졌다 — 구운 쪽을 본다
        print(f"WARN Tools/ui_text 를 읽지 못했다 ({e})")
        values = None
    if values:
        return dict(zip(("ScriptKr", "ScriptEn", "ScriptJp", "ScriptCn"), values))
    return script.get(sid)


tower = ui_text(TOWER_ID)
rp = {lang: tokens(HERE / "rich_presence" / f"{lang}.vdf") for lang in LANGS}
before = len(fails)
keys = set(rp["english"])
for lang, column in LANGS.items():
    t = rp[lang]
    if set(t) != keys:
        fail(f"rich_presence/{lang}.vdf 토큰이 english 와 다르다: {sorted(set(t) ^ keys)}")
    for value in t.values():
        for prefix in re.findall(r"\{(#\w+?_)%\w+%\}", value):
            if not any(k.startswith(prefix) for k in t):
                fail(f"rich_presence/{lang}.vdf: {{{prefix}...}} 가 가리키는 토큰이 없다")
    if column:
        for token, sid in NAME_IDS.items():
            if t.get(token) != script[sid][column]:
                fail(f"rich_presence/{lang}.vdf {token}='{t.get(token)}' != ScriptData {sid} '{script[sid][column]}'")
        for token in (k for k in t if k.endswith("Tower")):
            if tower and not t[token].startswith(tower[column] + " "):
                fail(f"rich_presence/{lang}.vdf {token} 가 게임의 규칙 이름 '{tower[column]}'({TOWER_ID})으로 시작하지 않는다")
if tower is None:
    print(f"WARN 규칙 이름 {TOWER_ID} 을 찾지 못했다 — 탑의 법 토큰 대조를 건너뛴다")
if len(fails) == before:
    print("OK  rich_presence", len(keys), "tokens x", len(LANGS), "languages")

# ---------------------------------------------------------------- achievements
with open(HERE / "achievements.csv", encoding="utf-8-sig", newline="") as f:
    rows = list(csv.DictReader(f))
apis = [r["api_name"] for r in rows]
before = len(fails)
if len(set(apis)) != len(apis):
    fail("achievements.csv: API 이름이 겹친다")
for r in rows:
    api = r["api_name"]
    if not re.fullmatch(r"ACH_[A-Z0-9_]+", api) or r["wired"] not in ("yes", "planned") or r["hidden"] not in ("0", "1"):
        fail(f"achievements.csv {api}: api_name/wired/hidden 값")
    if r["progress_stat"] and r["progress_stat"] not in STATS:
        fail(f"achievements.csv {api}: progress_stat {r['progress_stat']} 는 stats.md 에 없다")
    if r["icon_achieved"] != f"icons/{api}.png" or r["icon_unachieved"] != f"icons/{api}_locked.png":
        fail(f"achievements.csv {api}: 아이콘 파일 이름")
    empty = [k for k in r if k.startswith(("name_", "desc_")) and not r[k].strip()]
    if empty:
        fail(f"achievements.csv {api}: 빈 칸 {empty}")
    # 을/를 이 앞 글자의 받침과 맞는가 — 11-19 보스 이름을 바꿀 때 "종뿔사슴를"·"소라을" 이 남았다(11-26).
    # ponytail: 목적격 을/를 만 본다(은/는·이/가 는 "않는다"·"아이" 같은 낱말에 걸린다). "마을" 같은 낱말이 오면 여기서 걸린다.
    for m in re.finditer(r"([가-힣])(을|를)(?![가-힣])", r["name_koreana"] + " " + r["desc_koreana"]):
        if ((ord(m.group(1)) - 0xAC00) % 28 != 0) != (m.group(2) == "을"):
            fail(f"achievements.csv {api}: 조사 '{m.group(0)}' 가 받침과 안 맞는다")
    if api == "ACH_TOWER" and tower:
        for lang, column in LANGS.items():
            if column and tower[column] not in r["name_" + lang]:
                fail(f"achievements.csv ACH_TOWER name_{lang} '{r['name_' + lang]}' 에 게임의 규칙 이름 '{tower[column]}' 이 없다")
# 업적 글에 박힌 숫자 ↔ 해금 코드의 그 줄(상수와 그것을 쓰는 조건). 그 줄을 바꾸면 다섯 언어 설명과 아래 표를 같이 고친다
# (11-30 — 스무 개를 손으로 대조해 다 맞았다). 글자로 찾는 검사라 다른 모양으로 고친 조건은 못 본다.
hooks_cs = (ROOT / "Assets" / "@Scripts" / "Managers" / "Core" / "SteamHooks.cs").read_text(encoding="utf-8-sig")
by_api = {r["api_name"]: r for r in rows}
for pinned, api, said in (
        (("const int NoSpillFloors = 5;", "if (run >= NoSpillFloors)"), "ACH_NO_SPILL",
         {"koreana": "다섯 층", "english": "five floors", "schinese": "5层", "tchinese": "5層", "japanese": "5階"}),
        (("hp <= LastBattle.MaxHp * 0.01f",), "ACH_SLIVER", dict.fromkeys(("koreana", "english", "schinese", "tchinese", "japanese"), "1%")),
        (("ledger.Paid * 2 <= ledger.Par",), "ACH_DAWN_PAR",
         {"koreana": "절반", "english": "half", "schinese": "一半", "tchinese": "一半", "japanese": "半分"}),
        (("const int FloorsPerChapter = 20;", "if (floor % FloorsPerChapter != 0)"), "ACH_BOSS_BARE",
         {"koreana": "20·40·60·80·100층", "english": "20F, 40F, 60F, 80F or 100F", "schinese": "第20、40、60、80或100层",
          "tchinese": "第20、40、60、80或100層", "japanese": "20・40・60・80・100階"})):
    for snippet in pinned:
        if snippet not in hooks_cs:
            fail(f"SteamHooks.cs 에 '{snippet}' 가 없다 — {api} 의 조건이 바뀌었으면 achievements.csv 다섯 언어 설명과 check_steam.py 의 그 표를 같이 고친다")
    for lang, phrase in said.items():
        if api not in by_api or phrase not in by_api[api]["desc_" + lang]:
            fail(f"achievements.csv {api} desc_{lang} 에 '{phrase}' 가 없다(해금 조건: {pinned[0]})")
wired = {r["api_name"] for r in rows if r["wired"] == "yes"}
if len(fails) == before:
    print("OK  achievements", len(rows), "rows,", len(wired), "wired")

# ---------------------------------------------------------------- store 짧은 설명 (## 짧은 설명 뒤 첫 ``` 블록)
for md in sorted((HERE / "store").glob("*.md")):
    m = re.search(r"^## 짧은 설명.*?```[^\n]*\n(.*?)\n```", md.read_text(encoding="utf-8"), re.S | re.M)
    if not m:
        fail(f"store/{md.name}: '## 짧은 설명' 블록이 없다")
    elif len(m.group(1).strip()) > 300:
        fail(f"store/{md.name}: 짧은 설명 {len(m.group(1).strip())}자 > 300")
    else:
        print(f"OK  store/{md.name} 짧은 설명 {len(m.group(1).strip())}자")

# ---------------------------------------------------------------- store AI 공개 (## …AI… 뒤 첫 ```text 블록) — 다섯 언어가 ko 와 같은 줄 수·같은 도구 이름
# 한 언어만 고치고 나머지를 잊으면 스토어 페이지마다 공개가 달라진다(11-27). 줄마다의 뜻은 사람이 본다 — 여기선 줄 수와 이름만.
def ai_lines(md):
    # 제목을 고정하고 그 절 안(다음 ## 전)의 첫 ```text 만 — "AI" 가 든 다른 제목이나 절 밖 블록(Meshy 등)을 잡지 않게(11-27 리뷰)
    m = re.search(r"^## AI 사용 공개[^\n]*\n(?:(?!^## ).)*?^```text\n(.*?)\n```", md.read_text(encoding="utf-8"), re.S | re.M)
    return [l for l in m.group(1).splitlines() if l.strip()] if m else None

ai_ref = ai_lines(HERE / "store" / "ko.md")
for md in sorted((HERE / "store").glob("*.md")):
    got = ai_lines(md)
    if got is None or ai_ref is None:
        fail(f"store/{md.name}: AI 공개 블록이 없다")
    elif len(got) != len(ai_ref):
        fail(f"store/{md.name}: AI 공개 {len(got)}줄 != ko {len(ai_ref)}줄")
    elif any((tool in " ".join(got)) != (tool in " ".join(ai_ref)) for tool in ("Tripo", "Meshy", "Claude")):
        fail(f"store/{md.name}: AI 공개의 도구 이름(Tripo·Meshy·Claude)이 ko 와 다르다")
    else:
        print(f"OK  store/{md.name} AI 공개 {len(got)}줄")

# ---------------------------------------------------------------- SteamPipe 스크립트
for vdf in sorted((HERE / "scripts").glob("app_build_*.vdf")):
    for depot in re.findall(r'"(depot_build_[^"]+\.vdf)"', vdf.read_text(encoding="utf-8")):
        if not (vdf.parent / depot).exists():
            fail(f"scripts/{vdf.name} 가 없는 {depot} 를 가리킨다")
# 본편을 데모 앱에 올리면 본편 전체가 무료로 풀린다 — 두 스크립트가 GameBuild 가 따로 굽는 폴더를 올리는지 본다
game_build = ROOT / "Assets/@Scripts/Editor/GameBuild.cs"
build_code = game_build.read_text(encoding="utf-8") if game_build.exists() else ""
upload_code = (HERE / "scripts" / "upload.ps1").read_text(encoding="utf-8-sig")
for name, const in (("app_build_APPID.vdf", "OutDir"), ("app_build_DEMO_APPID.vdf", "DemoOutDir")):
    m = re.search(rf'const string {const} = "([^"]+)"', build_code)
    if not m:
        fail(f"GameBuild.cs 에 {const} 가 없다")
        continue
    folder = m.group(1).replace("/", "\\")
    root = re.search(r'"ContentRoot"\s+"([^"]+)"', (HERE / "scripts" / name).read_text(encoding="utf-8"))
    if not root or root.group(1) != f"..\\..\\{folder}\\":
        fail(f"scripts/{name} ContentRoot {root.group(1) if root else '(없음)'} != GameBuild.{const} {folder}")
    if f"'{folder}'" not in upload_code:
        fail(f"scripts/upload.ps1 가 GameBuild.{const} 폴더 {folder} 를 보지 않는다")
print("OK  scripts")

# ---------------------------------------------------------------- 코드와 맞추기 (다른 레인이 쓰는 파일 — 읽기만)
hooks = list((ROOT / "Assets/@Scripts").rglob("SteamHooks.cs"))
if not hooks:
    print("WARN SteamHooks.cs 가 아직 없다 — 코드 대조를 건너뛴다")
else:
    code = hooks[0].read_text(encoding="utf-8")
    used = set(re.findall(r'"(ACH_[A-Z0-9_]+)"', code))
    full = used & set(apis)
    # "ACH_BOSS" + floor 처럼 이어 붙여 만드는 이름은 앞부분만 글자로 남는다 — 그 앞부분으로 시작하는 업적은 부른 것으로 친다
    prefixes = {u for u in used - full if any(a.startswith(u) for a in apis)}
    for api in sorted(used - full - prefixes):
        fail(f"SteamHooks.cs 가 부르는 {api} 가 achievements.csv 에 없다")
    for api in sorted(full - wired):
        fail(f"SteamHooks.cs 가 {api} 를 부른다 — achievements.csv 의 wired 를 yes 로")
    for api in sorted(wired - full):
        if not any(api.startswith(p) for p in prefixes):
            print(f"WARN {api} 는 wired=yes 인데 SteamHooks.cs 에 그 이름도, 그 앞부분도 없다")
    for stat in sorted(STATS - set(re.findall(r'"([A-Z_]+)"', code))):
        print(f"WARN 통계 {stat} 가 SteamHooks.cs 에 없다")
    for token in sorted(set(re.findall(r'"(#[A-Za-z0-9_]+)"', code)) - keys):
        fail(f"SteamHooks.cs 의 Rich Presence 토큰 {token} 가 rich_presence 에 없다")
    # 순위표: 코드의 이름과 leaderboards.md 표의 이름이 같아야 한다 (Steamworks 에 그 이름으로 만든다)
    board_doc = HERE / "leaderboards.md"
    documented = set(re.findall(r"^\|\s*`(LB_[A-Z0-9_]+)`", board_doc.read_text(encoding="utf-8"), re.M)) \
        if board_doc.exists() else set()
    boards = set(re.findall(r'"(LB_[A-Z0-9_]+)"', code))
    for board in sorted(boards ^ documented):
        fail(f"순위표 {board} 가 {'SteamHooks.cs' if board in boards else 'leaderboards.md'} 에만 있다")
    print("OK  SteamHooks.cs 대조 끝")

manager = list((ROOT / "Assets/@Scripts").rglob("SteamManager.cs"))
if manager:
    code = manager[0].read_text(encoding="utf-8")
    ids = {}
    for name, script_name in (("GameAppId", "app_build_APPID.vdf"), ("DemoAppId", "app_build_DEMO_APPID.vdf")):
        m = re.search(rf"\b{name}\s*=\s*(\d+)", code)
        app = ids[name] = m.group(1) if m else "?"
        print(f"WARN SteamManager.{name} 가 아직 {app} — README 1절" if app in ("0", "480", "?")
              else f"OK  SteamManager.{name} {app}")
        vdf = re.search(r'"AppID"\s+"(\d+)"', (HERE / "scripts" / script_name).read_text(encoding="utf-8"))
        if vdf and app not in ("0", "?") and vdf.group(1) != app:
            fail(f"scripts/{script_name} AppID {vdf.group(1)} != SteamManager.{name} {app}")
    if ids["GameAppId"] == ids["DemoAppId"] and ids["GameAppId"] not in ("0", "?"):
        fail("SteamManager.GameAppId 와 DemoAppId 가 같다 — 체험판 빌드가 본편으로 다시 켜진다")

sys.exit(1 if fails else 0)
