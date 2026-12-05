"""The Sword's Ledger: band tally and altar, fullness gauge, run card (ids 470-529).

C# constants: UI_TallyPopup (471-472, 476-479, 485-489, 493-495 - 471/472 shown only in UI_LedgerPopup since 12-04), UI_DemoEndPopup (474),
UI_LedgerPopup (481, 500-508), UI_MenuPopup (500), UI_GameScene (490-492), UI_EndingScene (484, 500-505, 507).
Same rules as battle.py: no newlines, commas or '^'; Korean and English stay inside the glyphs of
both pixel fonts (DNFBitBitv2 SDF, Silver SDF) - no middle dot, em dash, minus sign or multiplication sign.
"""

TEXT = {
    # foretold (sum of the eye's numbers) / paid (HP actually lost) / par (the designed price). Also the run card.
    471: ("예언 {0}  치름 {1}  기준 {2}", "Foretold {0}  Paid {1}  Par {2}",
          "予言 {0}  支払い {1}  基準 {2}", "预言 {0}  付出 {1}  基准 {2}"),
    # what the stars mean (only when the band has a par): {0} = HP limit for two stars, {1} = for three
    # (this band's StarGood / StarGreat of par - per band, from Tools/fun_sim.py [7])
    472: ("★ 통과  ★★ 치름 {0} 이하  ★★★ 치름 {1} 이하", "★ cleared  ★★ paid {0} or less  ★★★ paid {1} or less",
          "★ 突破  ★★ 支払い{0}以下  ★★★ 支払い{1}以下", "★ 通过  ★★ 付出不超过{0}  ★★★ 付出不超过{1}"),
    # altar heading - only the demo's end card since 12-04 (the band tally says 495 instead)
    474: ("제단", "Altar", "祭壇", "祭坛"),
    # {0} = HP paid
    476: ("체력 -{0}", "HP -{0}", "体力 -{0}", "生命 -{0}"),
    477: ("지나간다", "Pass", "通り過ぎる", "离开"),
    # refused: {0} = HP that must remain after paying (AltarReserve / AltarReserveTower)
    478: ("체력이 모자라다: 바친 뒤에도 {0} 이상 남아야 한다", "Not enough HP: at least {0} must remain after the offering",
          "体力が足りない: 捧げた後も{0}以上残す必要がある", "生命不足：献上后须剩余{0}以上"),
    # after buying: {0} = "공격 +3" (feel.py 410/411)
    479: ("받았다: {0}", "Received: {0}", "受け取った: {0}", "获得：{0}"),
    481: ("Enter 계속", "Enter continue", "Enter 続ける", "Enter 继续"),
    484: ("새 기록", "New best", "新記録", "新纪录"),

    # UI_TallyPopup (12-04 - the sword says it in the dialogue box instead of a panel of numbers). Its voice: short and dry.
    # {0}~{1} = the band's floors / {2} = HP paid in the band
    485: ("{0}~{1}층. 치른 피 {2}.", "Floors {0}-{1}. Blood paid: {2}.", "{0}〜{1}階。払った血は{2}。", "第{0}~{1}层。付出的血：{2}。"),
    # after 485: paid against par ({0} = the difference)
    486: ("기준보다 {0} 덜.", "{0} under par.", "基準より{0}少ない。", "比基准少{0}。"),
    487: ("기준보다 {0} 더.", "{0} over par.", "基準より{0}多い。", "比基准多{0}。"),
    488: ("기준 그대로.", "Right on par.", "基準どおり。", "正好是基准。"),
    # appended in gold when this band's score beats the best before it (Records.SubmitBand)
    489: ("지난번보다 낫다.", "Better than last time.", "前よりマシだ。", "比上次强。"),
    # a band with no par (nothing to count): just the floors
    493: ("{0}~{1}층.", "Floors {0}-{1}.", "{0}〜{1}階。", "第{0}~{1}层。"),
    # {0} = trait names of the next five floors (joined in C#)
    494: ("다음 다섯 층엔 {0}.", "Next five floors: {0}.", "次の五階は{0}。", "接下来五层：{0}。"),
    # the altar at the stairs: {0} = price in % of max HP (10 + n(n-1))
    495: ("제단이다. 최대 체력의 {0}%를 바치면 하나를 준다.", "An altar. Offer {0}% of max HP and it grants one.",
          "祭壇だ。最大体力の{0}%を捧げれば一つ授ける。", "是祭坛。献上最大生命的{0}%可换一项。"),

    # UI_GameScene fullness gauge: {0} level now, {1} this floor's par level (ParLevelIn), {2} difference (+2 / -1)
    490: ("Lv {0}  기준 {1} ({2})", "Lv {0}  Par {1} ({2})", "Lv {0}  基準 {1} ({2})", "Lv {0}  基准 {1} ({2})"),
    # from floor 90: the level the sword wants at the throne (StoryDirector.DawnLevel, the dawn ending's gate)
    491: ("왕좌에서 Lv {0}", "At the Throne: Lv {0}", "玉座で Lv {0}", "抵达王座时 Lv {0}"),
    # badge next to the floor name / on the run card. Same words as mode.py 533 (the New Game picker).
    492: ("탑의 법", "Tower's Law", "塔の掟", "塔之法则"),

    # run card (UI_EndingScene) and the menu's ledger (UI_LedgerPopup, UI_MenuPopup row)
    500: ("마검의 장부", "The Sword's Ledger", "魔剣の帳簿", "魔剑的账簿"),
    # {0} HP offered at altars (inside Paid) / {1} healing spilled over max HP (not in the score)
    # "치름" 은 점수와 같은 셈이라 제단 몫이 들어 있다 — 따로 낸 값처럼 읽히지 않게 그 안의 몫이라고 적는다.
    501: ("치름 중 제단 {0}  넘친 회복 {1}", "Paid at altars {0}  Healing wasted {1}",
          "支払いのうち祭壇 {0}  溢れた回復 {1}", "付出中祭坛 {0}  溢出恢复 {1}"),
    # {0} = round(1000 * paid / par)
    502: ("점수 {0}", "Score {0}", "スコア {0}", "分数 {0}"),
    503: ("낮을수록 좋다", "lower is better", "低いほど良い", "越低越好"),
    # {0} = chapter number, followed by its four bands' stars
    504: ("{0}장", "Ch. {0}", "第{0}章", "第{0}章"),
    # {0} = play time h:mm:ss / {1} = times fallen in this run (neither shrinks when a checkpoint is loaded)
    505: ("걸린 시간 {0}  쓰러짐 {1}", "Time {0}  Deaths {1}", "プレイ時間 {0}  倒れた回数 {1}", "用时 {0}  倒下 {1} 次"),
    # UI_LedgerPopup (the menu's mid-run ledger): labels in front of star counts and of the per-band best-stars rows
    506: ("이번 판", "This run", "今回", "本局"),
    507: ("최고", "Best", "ベスト", "最佳"),
    # UI_LedgerPopup: the band still open — {0}-{1} its floors. Followed by 471 with the band's sums so far, the stars it would
    # get if it closed now, and 472 (the thresholds in HP for the par fought so far).
    508: ("{0}~{1}층 지금까지", "Floors {0}-{1} so far", "{0}〜{1}階 ここまで", "第{0}~{1}层 至今"),
}


if __name__ == "__main__":
    # Self-check (as battle.py): ids in the block, no forbidden characters, the placeholders C# passes and no
    # others (a stray {1} makes string.Format throw), KR/EN glyphs exist in both pixel fonts.
    import re
    from pathlib import Path
    font_dir = Path(__file__).resolve().parents[2] / "Assets/@Resources/Font"

    def glyphs(name):
        text = (font_dir / f"{name}.asset").read_text(encoding="utf-8", errors="replace")
        table = text.split("  m_CharacterTable:", 1)[1].split("\n  m_", 1)[0]
        return {int(u) for u in re.findall(r"m_Unicode: (\d+)", table)}

    args = {471: 3, 472: 2, 474: 0, 476: 1, 477: 0, 478: 1, 479: 1, 481: 0, 484: 0,
            485: 3, 486: 1, 487: 1, 488: 0, 489: 0, 493: 2, 494: 1, 495: 1,
            490: 3, 491: 1, 492: 0, 500: 0, 501: 2, 502: 1, 503: 0, 504: 1, 505: 2, 506: 0, 507: 0, 508: 2}
    assert set(args) == set(TEXT), set(args) ^ set(TEXT)
    fonts = {name: glyphs(name) for name in ("Silver SDF", "DNFBitBitv2 SDF")}
    for sid, values in TEXT.items():
        assert 470 <= sid < 530 and len(values) == 4, sid
        for value in values:
            assert value and not set(value) & set(",^\n"), (sid, value)
            assert set(re.findall(r"\{(\d+)\}", value)) == {str(i) for i in range(args[sid])}, (sid, value)
        for value in values[:2]:
            for name, have in fonts.items():
                missing = sorted({c for c in value if ord(c) not in have})
                assert not missing, (sid, name, missing, value)
    print(f"ledger.py: {len(TEXT)} strings OK")
