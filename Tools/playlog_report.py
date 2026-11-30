"""플레이 기록(PlayLog.jsonl — Assets/@Scripts/Utils/PlayLog.cs)을 층별 표로 찍는다.

    python Tools/playlog_report.py                       # 이 PC 의 세이브 폴더 것
    python Tools/playlog_report.py a.jsonl b.jsonl ...   # 테스터들이 보내 준 파일

2026-11-30 오너: "본편 테스트에서는 사망 횟수와 함께, 플레이어가 어느 층에서 멈춰서 경로를 다시 생각했는지를 보고 싶다."
한 줄 = 한 사람이 한 층에 머문 한 번(죽어서 입구로 돌아온 것은 같은 줄에 잇는다). "멈춤" 은 싸움·대사·메뉴 밖에서 한 칸에 4초 넘게 선 것.
"""
import collections
import json
import os
import statistics
import sys


def default_path():
    return os.path.join(os.environ.get("USERPROFILE", ""), "AppData", "LocalLow", "CozyByte", "TheSword", "PlayLog.jsonl")


def read(paths):
    rows = []
    for p in paths:
        with open(p, encoding="utf-8") as f:
            for n, line in enumerate(f, 1):
                line = line.strip()
                if not line:
                    continue
                try:
                    r = json.loads(line)
                except json.JSONDecodeError:
                    print(f"  (건너뜀) {p}:{n} — JSON 이 아니다", file=sys.stderr)
                    continue
                r["_file"] = os.path.basename(p)
                rows.append(r)
    return rows


def share(xs):
    """-1(그 층에 없다)을 뺀 것 가운데 1(열었다·켠 채)의 몫. 없으면 '-'."""
    xs = [x for x in xs if x >= 0]
    return f"{100 * sum(xs) / len(xs):3.0f}%" if xs else "   -"


def report(rows, out=print):
    if not rows:
        out("기록이 없다")
        return
    by = collections.defaultdict(list)
    for r in rows:
        by[r["floor"]].append(r)
    runs = {(r["_file"], r["run"]) for r in rows}
    out(f"줄 {len(rows)} · 판 {len(runs)} · 층 {min(by)}~{max(by)} · 죽음 {sum(r['deaths'] for r in rows)}")
    out("")
    out(" 층   줄  머문(가운데)  멈춤 있던 몫  가장 긴 멈춤(가운데/최대)  도감  죽음  금고 연  밸브 연  갈림길 문  켠 채 싸움")
    for f in sorted(by):
        g = by[f]
        med = statistics.median
        out(f"{f:3d} {len(g):4d} {med(r['seconds'] for r in g):9.0f}초 {100 * sum(r['idles'] > 0 for r in g) / len(g):10.0f}% "
            f"{med(r['idleLongest'] for r in g):12.0f}초 /{max(r['idleLongest'] for r in g):4.0f}초 "
            f"{sum(r['manual'] for r in g) / len(g):6.1f} {sum(r['deaths'] for r in g):5d} "
            f"{share([r['vault'] for r in g]):>7} {share([r['valve'] for r in g]):>7} {share([r['fork'] for r in g]):>9} "
            f"{sum(r['litFights'] for r in g) / len(g):9.1f}")
    out("")
    top = sorted(by, key=lambda f: -statistics.mean(r["idleTotal"] for r in by[f]))[:10]
    out("멈춰 선 시간이 긴 층(줄 평균): " + " · ".join(f"{f}층 {statistics.mean(r['idleTotal'] for r in by[f]):.0f}초" for f in top))
    died = sorted(((sum(r["deaths"] for r in g), f) for f, g in by.items()), reverse=True)[:10]
    out("죽음이 많은 층: " + (" · ".join(f"{f}층 {n}" for n, f in died if n) or "없음"))


def _self_check():
    rows = [dict(floor=41, run=1, _file="a", seconds=120.0, idles=2, idleLongest=9.0, idleTotal=14.0, manual=1, deaths=0,
                 vault=0, valve=1, fork=-1, litFights=0),
            dict(floor=41, run=2, _file="b", seconds=80.0, idles=0, idleLongest=0.0, idleTotal=0.0, manual=0, deaths=1,
                 vault=1, valve=0, fork=-1, litFights=2)]
    lines = []
    report(rows, lines.append)
    text = "\n".join(lines)
    assert "줄 2 · 판 2 · 층 41~41 · 죽음 1" in text, text
    assert " 50%" in text and "41층 7초" in text and "41층 1" in text, text
    assert share([-1, -1]).strip() == "-" and share([1, 0, -1]).strip() == "50%"


if __name__ == "__main__":
    _self_check()
    paths = sys.argv[1:] or [default_path()]
    missing = [p for p in paths if not os.path.exists(p)]
    if missing:
        print("파일이 없다: " + ", ".join(missing))
        sys.exit(1)
    report(read(paths))
