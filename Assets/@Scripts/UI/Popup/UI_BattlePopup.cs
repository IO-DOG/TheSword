using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

public class UI_BattlePopup : UI_Popup
{
    #region Enum
    enum Images
    {
        BGImage,
    }

    enum Objects
    {

    }

    #endregion

    // 스킬 이름 (Tools/ui_text_parts/ui.py). BattleSkills.Kind 순서 — 강타·철벽·흡혈.
    public static readonly int[] SkillTextIds = { 191, 192, 193 };

    // 카드 배율. 카드는 이 창 캔버스의 자식이라 캔버스가 이미 화면 높이(1080 기준)만큼 늘고 준다. 예전에는 여기서
    // 화면 폭·높이를 한 번 더 곱해서(창 모드 8, 전체 화면 4.5) 두 번 커졌다 — 1280x720 창에서는 스킬 막대가 카드
    // 이름을 덮었고, 그보다 큰 창·1440p 이상 전체 화면에서는 카드가 화면을 넘쳐 이름·능력치가 잘렸다. 가로세로를
    // 따로 곱해서 4:3·16:10 에서는 그림이 찌그러졌다. 배율은 하나다 (1080p 전체 화면에서 보던 크기).
    const float CardScale = 4.5f;

    // 건너뛰기가 끝나지 않는 싸움(둘 다 상대를 못 깎는다)을 붙잡고 영영 돌지 않게 하는 마개. 예측(BattleForecast)과 같은 600초.
    const float MaxSkipSeconds = 600f;
    const float HitStopSeconds = 0.07f;         // 치명타 한 대에 전투 시계를 세우는 실시간
    // 치명타 소리(대역): 평타 소리를 낮게 — 무거운 한 대. 치명타에는 카드가 평타 소리를 내지 않는다(UI_PlayerCard.PresentAttack).
    // 효과음 소스가 하나라 높이는 나중에 튼 소리를 따른다 — 평타에 얹으면 같은 높이로 두 번 날 뿐이라 바꿔 낸다.
    // 이름으로 고를 것이 없었다: MainTitle_Impact 는 0.4초에 가장 커지는 2.2초짜리 부풂이라 히트스톱(0.07초)이 끝난 뒤에 울렸고,
    // HeroReady_SFX 는 레벨 업, Defense_SFX 는 막았다는 소리다. 전용 소리(기획 §8 "crit")가 오면 이 두 줄만 바꾼다(높이 1).
    const string CritSound = "HeroAttack0_SFX";
    const float CritPitch = 0.8f;

    BattleStepper _battle;
    bool _ending;
    int _monsterId;
    bool _boss;     // 우두머리(챕터 보스·킹 슬라임)와의 전투인가
    int _stage;
    UI_PlayerCard playerCard = null;
    UI_MonsterCard monsterCard = null;

    bool _skipAllowed;      // 건너뛸 수 있는 싸움이다 — 보스가 아니고 치명 수업을 봤다. 그때그때의 조건은 CanSkip 이 본다
    bool _skipping;         // 끝까지 돌리는 중(돌린 뒤) — 한 대마다의 연출을 끈다
    bool _struck;           // 플레이어가 한 번이라도 때렸다 (LastBattle.FirstHitCrit)
    float _hitStopUntil;    // 이 실시간까지 전투 시계를 세운다 (치명타)

    /// <summary>승부가 났다. 닫히기까지 0.3초가 남아 있어도 이제 아무것도 바꾸지 못한다 (스킬 포함).</summary>
    public bool BattleOver => _ending || _battle == null || _battle.Finished;

    /// <summary>
    /// 지금 전투 시계가 FixedUpdate 한 번에 몇 걸음 도는가. 걸음 수만 늘리므로 결과는 같다 — 예측(BattleForecast)도 같은 시계다.
    ///   봇이 돌면                   봇의 값 (AutoPlayer 가 GameManager.GameSpeed 에 8·16 을 넣는다) — 녹화·검증은 예전 그대로
    ///   사람이면                    설정(GameSettings.BattleSpeed 1·2·4) — 1배를 고르면 1배다(목걸이는 이제 배속을 주지 않는다)
    /// 전투 소리의 높이(SoundManager)도 이것을 따른다.
    /// </summary>
    public static int Speed
    {
        get
        {
            if (GameEvents.IsAutoPlaying)
                return Mathf.Max(1, Managers.Game.GameSpeed);
            // Space 길게 8배속·Tab 건너뛰기는 12-04 오너 "없애" 로 뺐다. 건너뛰기(Skip)는 봇(AutoPlayer.ForceSkipAll)만 쓴다.
            return GameSettings.BattleSpeed;
        }
    }

    /// <summary>건너뛸 수 있는 싸움인가 — 보스가 아니고 치명 수업을 봤다. 봇(AutoPlayer.ForceSkipAll)만 쓴다 — 사람의 Tab 은 12-04 에 뺐다.</summary>
    public bool SkipAllowed => _skipAllowed;

    /// <summary>지금 건너뛸 수 있는가. 건너뛸 수 있는 싸움이고, 아직 승부가 안 났고, 두 카드가 섰고,
    /// 이야기(치명 수업·장면)나 메뉴가 전투를 붙들고 있지 않을 때.</summary>
    public bool CanSkip => _skipAllowed && _skipping == false && BattleOver == false && Managers.Game.OnBattle
        && playerCard != null && monsterCard != null && playerCard.Ready && monsterCard.Ready
        && StoryDirector.HoldsBattle == false && StoryDirector.IsPlaying == false && Managers.UI.IsPaused == false;

    public override bool Init()
    {
        if (base.Init() == false)
            return false;

        #region Bind
        BindImage(typeof(Images));
        BindObject(typeof(Objects));
        #endregion

        GetImage((int)Images.BGImage).sprite = Managers.Game._screenShot2;
        if (Managers.Game._screenShot2 != null)
            HideWorld();

        Managers.Sound.Play(Define.Sound.Effect, "BattleStart_SFX");

        playerCard = Managers.UI.SetBattleCard<UI_PlayerCard>(gameObject.transform, Managers.Game.PlayerData);

        float width = Screen.width;
        float height = Screen.height;
        playerCard.transform.position = new Vector3(width * 0.3f, height * 0.6f, 0);
        playerCard.transform.localScale = new Vector3(CardScale, CardScale, 1);
        //playerCard.Data = Managers.Game.Player.Data;

        for (int i = 0; i < Managers.Game.MonsterData.Count; i++)
        {
            monsterCard = Managers.UI.SetBattleCard<UI_MonsterCard>(gameObject.transform, Managers.Game.MonsterData[i]);

            monsterCard.transform.position = new Vector3(width * 0.7f, height * 0.6f, 0);
            monsterCard.transform.localScale = new Vector3(CardScale, CardScale, 1);
        }

        //monsterCard.Data = Managers.Game.MonsterData;

        Managers.Game.OnBattle = true;
        Managers.Game.OnBattleAction -= BattleEnd;
        Managers.Game.OnBattleAction += BattleEnd;

        _monsterId = Managers.Game.MonsterData[0].id;
        // 챕터 보스(생성 층의 "Boss" 태그)와 킹 슬라임. 분열 슬라임은 보스 연출은 쓰지만 우두머리가 아니다.
        MonsterController fought = Managers.Game.Monster;
        _boss = fought != null && (fought.CompareTag("Boss") || fought is KingSlimeController);
        _stage = Managers.Game.PlayerData.CurStageid;
        // 건너뛰기는 치명 수업(3~4층)을 본 뒤부터 — 그 전에는 한 번에 끝나는 싸움이 수업을 지나쳐 버린다(StoryDirector.WatchCrit).
        // 연출이 달린 싸움(챕터 보스·킹 슬라임·분열 슬라임)은 언제나 끝까지 본다.
        _skipAllowed = fought != null && _boss == false && fought.GetComponent<BossMonsterController>() == null
                       && StoryDirector.MechanicSeen(StoryMechanic.Crit);
        RecordStart();
        _battle = new BattleStepper(Managers.Game.PlayerData, Managers.Game.MonsterData[0],
            Managers.Game.AttackCount, Managers.Game.DefenceCoolTime);
        _battle.OnStrike = OnStrike;
        _battle.OnGuard = player =>
        {
            if (_skipping) return;
            if (player) playerCard.Defence(); else monsterCard.Defence();
        };

        BuildSkillBar();
        return true;
    }

    // 전투 요약(LastBattle)을 새로 적기 시작한다. 예측은 전투 시계를 세우기 전에 — 관문(FightGate)에서 잰 것과 같은 상태로 잰다.
    void RecordStart()
    {
        GameManager.CurPlayerData p = Managers.Game.PlayerData;
        BattleForecast.Result forecast = BattleForecast.Of(_monsterId, _stage);
        LastBattle.Clear();
        LastBattle.MonsterId = _monsterId;
        LastBattle.Boss = _boss;
        LastBattle.Foretold = forecast.Ok ? forecast.Damage : -1;
        LastBattle.ForetoldKills = forecast.Ok && forecast.Kills;
        LastBattle.HpBefore = p.CurHP;
        LastBattle.MaxHp = p.MaxHP;
    }

    void OnStrike(bool player, int damage, bool critical, bool guarded)
    {
        if (player && _struck == false)
        {
            _struck = true;
            LastBattle.FirstHitCrit = critical;
        }
        if (_skipping)
            return;     // 끝까지 돌리는 중 — 숫자·이펙트·소리를 한 대마다 내지 않는다
        if (player && critical)
            Crit();
        UI_BaseCard card = player ? (UI_BaseCard)playerCard : monsterCard;
        card.PresentAttack(player ? _battle.Player : _battle.Monster,
            player ? _battle.Monster : _battle.Player, damage, critical, guarded);
    }

    // 치명타에 무게를 싣는다: 전투 시계를 잠깐 세우고(히트스톱 — 걸음을 미룰 뿐이라 결과는 같다. Time.timeScale 은 안 건드린다),
    // 맞은 카드를 흔들고, 평타 대신 무거운 소리를 낸다. 숫자 1.6배는 DamageFont 가 한다.
    // 플레이어의 치명타만이다 — 마법 특성은 모든 공격이 치명이라(MagicTrait) 몬스터 쪽에 걸면 매 대마다 멈추고 흔들린다.
    // 봇이 돌 때는 세우지 않는다 — 녹화·검증 시간이 예전과 같아야 한다.
    void Crit()
    {
        if (GameEvents.IsAutoPlaying == false)
            _hitStopUntil = Time.unscaledTime + HitStopSeconds;
        monsterCard.Shake();
        Managers.Sound.PlayByGameSpeed(Define.Sound.Effect, CritSound, CritPitch);
    }

    #region 스킬 칸
    // 12-04 오너 "1,2,3 스킬칸도 ai스러우니" → "아직 어색하니 디벨롭해" — 주인공 카드 왼쪽에 세로로 룬 돌판 셋: 칼(강타)·방패(철벽)·하트(흡혈).
    // 맵의 룬과 같은 그림·같은 반짝임이라 따로 그린 단추처럼 안 보인다(카드의 공방 게이지 그림을 다시 쓰던 첫판은 게이지가 셋 더 붙은 것으로 읽혔다).
    // 이 층에 아직 쓸 수 있으면 돌판이 반짝이고, 쓴 것(층마다 한 번)은 멈추고 어두워진다. 글자는 구석의 키(1·2·3, 패드면 X·Y·RB)뿐이고 이름은 올리면 위에 뜬다.
    // 칸을 눌러도 쓴다(11-28 — 마우스만 쥔 사람의 길, 키와 같은 문).
    const float SlotSize = 128f, SlotGap = 0f;      // 룬 돌판 32칸의 4배(그려진 몸은 23x24 라 3배면 카드 옆에서 작았다)
    const float PlatePad = 6f;                      // 돌판 셋 뒤의 어두운 판(카드 그림 배경과 같은 그림) 안쪽 여백
    const float SlotFromCard = 356f;                // 카드 가운데(화면 폭 0.3·높이 0.6)에서 칸 줄 가운데까지 왼쪽으로 — 카드 왼쪽 끝 + 틈 18 + 판 반폭.
                                                    // 판 왼쪽 끝이 화면 왼쪽 열쇠 칸(오른쪽 끝 x≈135@1080)에 안 닿고, 판 아래끝이 그 칸 위끝보다 위다
    const float FrameTime = 0.11f, ShineRest = 1.6f;    // 반짝임 여섯 칸을 돈 뒤 쉬는 시간(맵 룬보다 느긋하게 — 셋이 같이 번쩍이면 시끄럽다)
    public static readonly Color UsedTint = new Color(0.32f, 0.32f, 0.38f, 0.75f);
    static readonly string[] RuneKeys = { "Tilemap_RuneATK", "Tilemap_RuneDEF", "Tilemap_RuneHP" };

    Image[] _skillStones;
    Sprite[][] _skillFrames;
    readonly bool[] _skillPainted = new bool[BattleSkills.Count];   // 칠해 둔 "썼다"
    TextMeshProUGUI _skillName;
    static readonly Sprite[][] s_runeFrames = new Sprite[BattleSkills.Count][];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetRuneFrames() => System.Array.Clear(s_runeFrames, 0, s_runeFrames.Length);

    // 룬 시트(32칸 x 6, 어드레서블에는 텍스처로 올렸다)를 칸마다 오려 낸다. 시트를 복사하지 않고 같은 텍스처를 가리킨다. 없으면 null — 칸은 빈 채로 키만 남는다.
    public static Sprite[] RuneFrames(int skill)
    {
        if (s_runeFrames[skill] != null)
            return s_runeFrames[skill];
        Texture2D sheet = Managers.Resource.Load<Texture2D>(RuneKeys[skill]);
        if (sheet == null)
            return null;
        float side = sheet.height;
        int count = Mathf.Max(1, Mathf.FloorToInt(sheet.width / side));
        var frames = new Sprite[count];
        for (int i = 0; i < count; i++)
        {
            frames[i] = Sprite.Create(sheet, new Rect(i * side, 0f, side, side), new Vector2(0.5f, 0.5f), 100f);
            frames[i].name = $"{sheet.name}_{i}";
        }
        return s_runeFrames[skill] = frames;
    }

    void BuildSkillBar()
    {
        if (BattleSkills.Unlocked == false)
            return;

        TMP_FontAsset font = CodeUI.NumberFont;
        Material outline = CodeUI.Outlined(font, 0.25f);
        float height = SlotSize * BattleSkills.Count + SlotGap * (BattleSkills.Count - 1);
        // 주인공 카드(Init 이 화면 폭 0.3·높이 0.6 에 세운다) 왼쪽
        RectTransform bar = CodeUI.Place(CodeUI.NewRect(transform, "SkillBar"),
            new Vector2(0.3f, 0.6f), new Vector2(0.5f, 0.5f), new Vector2(-SlotFromCard, 0f), new Vector2(SlotSize, height));

        // 카드의 그림 배경(검은 반투명 둥근 판)을 9분할로 늘려 깐다 — 돌판이 맵 위에 떠 있지 않고 카드 곁에 붙은 칸으로 읽힌다
        Image plate = CodeUI.NewImage(bar, "Plate", CodeUI.Sliced(CodeUI.PrefabSprite("UI_PlayerCard", "BattleUI_CharacterBG"), new Vector4(5f, 5f, 5f, 5f)),
            new Color(1f, 1f, 1f, 1f));
        if (plate.sprite != null)
        {
            plate.type = Image.Type.Sliced;
            plate.pixelsPerUnitMultiplier = 0.25f;     // 모서리 점이 돌판과 같은 4배
        }
        else
            plate.color = new Color(0f, 0f, 0f, 0.66f);
        plate.raycastTarget = false;
        CodeUI.Place(plate.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(SlotSize + PlatePad * 2f, height + PlatePad * 2f));

        _skillName = CodeUI.NewText(bar, "Name", CodeUI.ProseFont, 60f, Color.white, TextAlignmentOptions.Bottom);
        _skillName.fontSharedMaterial = CodeUI.Outlined(CodeUI.ProseFont, 0.25f);
        CodeUI.Place(_skillName.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 10f + PlatePad), new Vector2(360f, 70f));
        _skillName.text = "";

        _skillStones = new Image[BattleSkills.Count];
        _skillFrames = new Sprite[BattleSkills.Count][];
        for (int i = 0; i < BattleSkills.Count; i++)
        {
            int skill = i;
            _skillFrames[i] = RuneFrames(i);
            // 누르는 자리는 칸 전체(투명) — 돌판 그림의 빈 모서리를 눌러도 먹게
            Image slot = CodeUI.NewImage(bar, $"Skill{i + 1}", null, new Color(0f, 0f, 0f, 0f));
            CodeUI.Place(slot.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -i * (SlotSize + SlotGap)),
                new Vector2(SlotSize, SlotSize));
            Image stone = CodeUI.NewImage(slot.transform, "Stone", _skillFrames[i]?[0], Color.white);
            stone.raycastTarget = false;
            CodeUI.Stretch(stone.rectTransform);
            stone.enabled = _skillFrames[i] != null;
            _skillStones[i] = stone;

            TextMeshProUGUI key = CodeUI.NewText(slot.transform, "Key", font, 32f, new Color32(240, 210, 138, 255), TextAlignmentOptions.BottomRight);
            key.fontSharedMaterial = outline;
            CodeUI.Place(key.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-6f, 6f), new Vector2(70f, 40f));
            PromptText.Set(key, () => PromptText.SkillKey(skill));

            slot.raycastTarget = true;
            slot.gameObject.BindEvent(() => TryUseSkill(skill));
            slot.gameObject.BindEvent(() => _skillName.text = Managers.GetString(SkillTextIds[skill]), type: Define.UIEvent.PointerEnter);
            slot.gameObject.BindEvent(() => _skillName.text = "", type: Define.UIEvent.PointerExit);

            _skillPainted[i] = !BattleSkills.IsUsed(i);     // 처음 한 번은 반드시 칠한다
        }
        PaintSkills();
    }

    // 누가 썼든(사람 키·봇의 BattleSkills.Use) 여기서 본다. 셋뿐이라 매 프레임 견줘도 싸다.
    // 쓸 수 있는 돌판은 반짝임 여섯 칸을 돌고 쉰다 — 칸마다 박자를 어긋나게. 쓴 것은 첫 칸에 멈춰 어둡다. 전투 배속·멈춤과 상관없이 실제 시간으로 돈다.
    void PaintSkills()
    {
        if (_skillStones == null)
            return;
        for (int i = 0; i < _skillStones.Length; i++)
        {
            bool used = BattleSkills.IsUsed(i);
            Sprite[] frames = _skillFrames[i];
            if (frames != null)
            {
                int frame = 0;
                if (used == false)
                {
                    float cycle = frames.Length * FrameTime + ShineRest;
                    float t = (Time.unscaledTime + i * cycle / BattleSkills.Count) % cycle;
                    frame = Mathf.Min(frames.Length - 1, (int)(t / FrameTime));
                    if (t >= frames.Length * FrameTime)
                        frame = 0;
                }
                if (_skillStones[i].sprite != frames[frame])
                    _skillStones[i].sprite = frames[frame];
            }
            if (used == _skillPainted[i])
                continue;
            _skillPainted[i] = used;
            _skillStones[i].color = used ? UsedTint : Color.white;
        }
    }
    #endregion


    /// <summary>전투 중 액티브 스킬 입력. 1 강타 / 2 철벽 / 3 흡혈.
    ///
    /// 전투는 자동으로 굴러가므로 스킬은 "어디에 끼어드느냐" 가 전부다.
    /// 셋 다 층마다 한 번뿐이라(BattleSkills), 이 싸움에 쓸지 이 층의 더 비싼 싸움에 아낄지가 판단거리가 된다.</summary>
    void Update()
    {
        PaintSkills();
        // 치명타 수업(StoryDirector)이 전투를 세워 두고 말하는 동안은 키도 받지 않는다 — 시계는 멈췄는데 스킬만 들어가면 안 된다.
        if (StoryDirector.HoldsBattle)
        {
            _heldAt = Time.unscaledTime;
            return;
        }
        if (GameKeys.Down(KeyCode.Alpha1))
            TryUseSkill((int)BattleSkills.Kind.Smash);
        else if (GameKeys.Down(KeyCode.Alpha2))
            TryUseSkill((int)BattleSkills.Kind.Guard);
        else if (GameKeys.Down(KeyCode.Alpha3))
            TryUseSkill((int)BattleSkills.Kind.Drain);
    }

    // 스킬 하나를 쓴다 — 키(1·2·3)와 스킬 칸 클릭이 같이 지나는 문. 치명타 수업이 전투를 세워 둔 동안·전투 밖·메뉴가 떠 있는 동안은 받지 않는다.
    float _heldAt = -1f;    // 치명타 수업이 전투를 세워 두던 마지막 순간

    void TryUseSkill(int kind)
    {
        // 수업의 마지막 줄을 스킬 칸 위에서 클릭으로 넘기면, 누름은 대사를 닫고 뗌은 칸의 클릭이 되어 스킬까지 나간다 — 수업이 풀린 직후 0.3초는 받지 않는다
        if (Time.unscaledTime - _heldAt < 0.3f)
            return;
        if (StoryDirector.HoldsBattle || BattleSkills.Unlocked == false || Managers.Game.OnBattle == false || Managers.UI.IsPaused)
            return;
        BattleSkills.Use(kind, playerCard, monsterCard);
    }

    public void RaisePlayerGuard() => _battle?.Guard(true);

    void FixedUpdate()
    {
        // 치명타 수업(StoryDirector)이 말하는 동안 전투 시계를 세운다. 게이지·치명 횟수가 그 자리에 머문다.
        if (StoryDirector.HoldsBattle) return;
        if (_battle == null || _ending || !Managers.Game.OnBattle) return;
        // 카드가 Init(Start)을 마치기 전에는 시계를 돌리지 않는다 — Init 이 특성 객체를 새로 갈아 끼우고(갑옷 껍질·거대 횟수·암살 은신이
        // 처음으로 돌아간다) 죽음 알림(Dead)도 거기서 건다. 빠른 배속에 첫 프레임이 느리면 그 틈에 몇 초가 흘러 실제 값이 예측과 갈리거나,
        // 그 틈에 승부가 나면 경험치도 끝도 없이 OnBattle 이 켜진 채 남았다(11-21 리뷰). 건너뛰기·스킬(CanSkip·BattleSkills.Use)과 같은 문.
        if (playerCard == null || monsterCard == null || playerCard.Ready == false || monsterCard.Ready == false) return;
        // 치명타 히트스톱. 그동안 걸음을 미룰 뿐 — 미룬 걸음은 뒤에 그대로 돈다.
        if (Time.unscaledTime < _hitStopUntil) return;
        int steps = Speed;
        for (int i = 0; i < steps && !_battle.Finished && Time.unscaledTime >= _hitStopUntil; i++)
            _battle.Step(Time.fixedDeltaTime);
        CarryState();
    }

    // 치명 횟수·방어 게이지는 전투 사이에 이어진다(예측도 그 값으로 잰다). 걸음을 돌린 뒤마다 옮겨 적고 게이지를 칠한다.
    void CarryState()
    {
        Managers.Game.AttackCount = _battle.PlayerHits;
        Managers.Game.DefenceCoolTime = _battle.PlayerDefenceTime;
        playerCard.ShowCombatGauges(_battle.PlayerAttackTime, _battle.PlayerAttackPeriod,
            _battle.PlayerDefenceTime, _battle.PlayerDefencePeriod);
        monsterCard.ShowCombatGauges(_battle.MonsterAttackTime, _battle.MonsterAttackPeriod,
            _battle.MonsterDefenceTime, _battle.MonsterDefencePeriod);
    }

    /// <summary>
    /// 이 싸움을 지금 끝까지 돌린다 (봇만 — 사람의 Tab·단추는 12-04 에 뺐다). 같은 전투 시계(BattleStepper)를 같은 걸음(Time.fixedDeltaTime)으로 한 프레임에
    /// 끝까지 — 한 대마다의 연출만 끄고, 쓰러짐은 평소 길을 그대로 탄다: UI_MonsterCard.Dead(경험치·레벨·MonsterActiveDic·보상·
    /// MarkDead)·UI_PlayerCard.Dead(게임오버)가 OnDeadAction 으로 불리고 BattleEnd → CoBattleEnd 가 창을 닫는다. 그래서 끝난 상태
    /// (HP·경험치·레벨·치명 횟수·방어 게이지·죽은 표시·보상)가 끝까지 지켜본 것과 똑같다. 창은 0.3초 뒤 닫힌다.
    /// 건너뛴 뒤에는 스킬도 못 쓴다 — 승부가 났다(BattleOver).
    /// </summary>
    public void Skip()
    {
        if (CanSkip == false)
            return;
        _skipping = true;
        playerCard.Quiet = monsterCard.Quiet = true;
        float dt = Time.fixedDeltaTime;
        int cap = Mathf.CeilToInt(MaxSkipSeconds / dt);
        try
        {
            for (int i = 0; i < cap && _battle.Finished == false; i++)
                _battle.Step(dt);
        }
        finally
        {
            playerCard.Quiet = monsterCard.Quiet = false;
            _skipping = _battle.Finished;   // 못 끝냈으면(마개·예외) 연출을 다시 켜고 평소대로 잇는다
            CarryState();
        }

        if (_skipping == false)
        {
            Debug.LogError($"[Battle] 건너뛰기: 몬스터 {_monsterId} 와의 싸움이 전투 시계 {MaxSkipSeconds}초 안에 끝나지 않았다 — 평소대로 잇는다");
            return;
        }

        LastBattle.Skipped = true;
        playerCard.Refresh();
        monsterCard.Refresh();
    }

    // 전투창은 화면을 불투명한 스크린샷 배경(BGImage)으로 덮는다 — 그동안 월드를 그리지 않는다(cullingMask 0). 한 판의 3분의 1 이
    // 전투라 덱의 GPU·배터리 몫이 크다. 배경이 없으면(스크린샷 실패) 그대로 그린다. 창이 어느 길로 사라지든 되돌린다.
    Camera _hiddenCamera;
    int _hiddenMask;

    void HideWorld()
    {
        _hiddenCamera = Camera.main;
        if (_hiddenCamera == null)
            return;
        _hiddenMask = _hiddenCamera.cullingMask;
        _hiddenCamera.cullingMask = 0;
    }

    void ShowWorld()
    {
        if (_hiddenCamera != null)
            _hiddenCamera.cullingMask = _hiddenMask;
        _hiddenCamera = null;
    }

    void OnDisable() => ShowWorld();

    void OnDestroy()
    {
        ShowWorld();
        _battle?.Dispose();
        // 메뉴에서 다시 시작하거나 타이틀로 나가면 전투가 끝나지 않은 채 파괴된다 — 남은 구독이 다음 전투를 닫으면 안 된다.
        if (Managers.IsAlive && Managers.Game.OnBattleAction != null)
            Managers.Game.OnBattleAction -= BattleEnd;
    }

    public void BattleEnd()
    {
        if (_ending) return;
        _ending = true;
        StartCoroutine(CoBattleEnd(0.3f));
    }

    IEnumerator CoBattleEnd(float time)
    {
        yield return new WaitForSeconds(time);

        Destroy(playerCard.gameObject);
        Destroy(monsterCard.gameObject);

        Managers.Game.OnBattleAction = null;
        if (Managers.Game.GameScene != null)
        {
            Managers.Game.GameScene.SetPlayerInfo();
            Managers.Game.GameScene.Refresh();
        }

        Managers.Game.OnBattle = false;

        ClosePopupUI();

        // 우두머리를 쓰러뜨렸다는 알림은 승부가 난 여기서 낸다. 쓰러진 순간(UI_MonsterCard.Dead)에 내면
        // 거대의 다섯 번째 대 포효가 같은 교환에서 플레이어를 죽여도 이미 나간 뒤였다 — 같이 죽으면
        // 진 것이고(thesword_balance, BattleForecast.Win) 체크포인트가 보스를 되살린다.
        bool won = Managers.Game.IsPlayerDead == false;
        // 전투 요약을 확정한다 — 두 알림을 듣는 쪽(업적·장부)이 LastBattle 에서 읽는다.
        LastBattle.Won = won;
        LastBattle.HpAfter = Managers.Game.PlayerData.CurHP;
        if (won && _boss)
            GameEvents.RaiseBossDefeated(_monsterId, _stage);
        GameEvents.RaiseBattleEnded(_monsterId, won);

        // Game Over Popup
        if (Managers.Game.IsPlayerDead)
        {
            int moveCount = PlayerPrefs.GetInt("DEATHCOUNT", 0);
            moveCount++;
            PlayerPrefs.SetInt("DEATHCOUNT", moveCount);
            Managers.UI.ShowPopupUI<UI_GameOverPopup>();
        }

        // 첫 전투 안내는 이겼을 때만 — 지면 게임오버 창 위에 겹쳐 떴다(12-02 통독). 진 판은 다음에 처음 이길 때 뜬다.
        else if (PlayerPrefs.GetInt("ISFIRSTBATTLE") == 0)
        {
            PlayerPrefs.SetInt("ISFIRSTBATTLE", 1);
            UI_GuidePopup guidePopup = Managers.UI.ShowPopupUI<UI_GuidePopup>();
            guidePopup.SetInfo(Define.GUIDE_BATTLE);
        }
    }
}
