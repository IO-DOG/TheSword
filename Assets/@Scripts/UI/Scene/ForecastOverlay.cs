using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// 맵 위 몬스터마다 "다음에 싸우면 잃을 체력" 을 띄운다 — 마탑의 데미지 표시. 마검의 눈이 보는 값이라
/// 계약(PlayerData.IsContractedSword) 뒤에만 보이고, V 로 끄고 켠다(GameSettings.ShowForecast).
/// 지는 싸움은 빨간 X, 쓰러뜨리면 레벨이 오르면 ★(ForecastUI.LevelUpMark). 색은 지금 체력에 대한 몫이다(ForecastUI.Tone).
///
/// 지금 마시면 넘치는 물약 위에는 실제로 차는 체력을 주황 "+N" 으로 띄운다(툴팁의 넘침과 같은 색). 원형 魔塔 의 유일한
/// 판단거리가 "언제 마시나" 인데 맵에서는 아무 표시가 없어 툴팁을 하나씩 열어야 했다(매직타워 보고서 5-3). 넘치지 않으면 안 띄운다.
///
/// 숫자는 그림이 <b>보이는</b> 윗변 바로 위에 선다. 옆 칸 숫자와 겹치면 한 줄씩 엇갈려 올린다(Follow).
///
/// 값은 BattleForecast 그대로다. 치명 횟수·방어 게이지가 전투 사이에 이어져서 한 번 싸울 때마다 나머지
/// 값이 바뀐다 — 전투·아이템·레벨·층 이동을 알림으로 받아 다음 프레임에 한 번만 다시 잰다.
/// 매 프레임 하는 일은 글자를 몬스터 머리 위로 옮기는 것뿐이다(카메라가 따라가고 줌을 한다).
///
/// 값이 바뀌면 옛 값에서 새 값까지 세어 가고, 곁에 ▼(싸졌다)·▲(비싸졌다)가 떴다 옅어지며 숫자가 초록·빨강에서 제
/// 색으로 돌아온다. 레벨 업·룬·장비·이어지는 치명 횟수로 층의 절반 넘게 값이 싸지는데, 예전에는 숫자가 소리 없이
/// 갈아 끼워져 아무도 몰랐다. 층에 들어설 때·되살아날 때·처음 칠할 때는 세지 않는다. 화면 밖에서 바뀐 것은 보일 때 센다.
///
/// HUD(UI_GameScene) 밑에 붙는다. HUD 가 꺼지면(연출) 같이 꺼지고, 그리는 순서는 HUD·툴팁보다 아래다.
/// </summary>
public class ForecastOverlay : MonoBehaviour
{
    const float FontSize = 24f;
    const float Lift = 4f;          // 그림 윗변에서 띄우는 거리 (캔버스 단위)
    const float Gap = 4f;           // 이웃 숫자 사이 (캔버스 단위)
    const float HudPad = 24f;       // 왼쪽 위 HUD 글자와 숫자 사이 가로 여백 (캔버스 단위)
    const float CountTime = 0.6f;   // 값이 바뀌면 옛 값에서 새 값까지 세는 시간 (실시간)
    const float MarkTime = 1.2f;    // ▼▲ 가 옅어져 사라질 때까지 (실시간)
    // 값이 바뀐 순간의 짧은 소리 — 대사 글자 소리(0.1초)를 빌린다. 음높이가 바뀌어도 딸깍이다.
    const string TickSound = "TextOutput_SFX";

    class Label
    {
        public RectTransform Rect;
        public TextMeshProUGUI Text;
        public MonsterController Monster;
        public ConsumableItem Item;     // 넘치는 물약이면 이것, 몬스터면 null
        public Vector3 Head;        // 몬스터 위치에서 그림의 보이는 윗변 가운데까지
        public float Side;          // 그림 가운데에서 그려진 좌우 끝 중 먼 쪽까지 (월드)
        public Vector2 Size;        // 글자가 차지하는 너비·높이 (캔버스 단위). 글자를 바꿀 때 잰다
        public Vector3 Want;        // 이번 프레임에 서고 싶은 자리 (화면)
        public Vector3 Last;        // 지금 선 자리 (화면) — 그려진 것
        public Vector3 At;          // 이번 프레임에 정한 자리. 다 정한 뒤 달라졌을 때만 Last·Rect 로 옮긴다(먼저 놓인 숫자를 뒤의 것이 밀 수 있다)
        public bool Shown;
        public BattleForecast.Result Result;
        public Color Tone;
        public Price Price;         // 이 몬스터의 값 기억 (Rebuild 가 붙인다)
        public bool Live;           // 세는 중이라 매 프레임 다시 칠한다
        public TextMeshProUGUI Mark;    // 숫자 오른쪽의 ▼▲. 처음 쓸 때 만든다 — 글에 넣으면 사라질 때 숫자가 반 칸 튄다
    }

    // 몬스터마다 마지막으로 칠한 값. 같은 종 셋이 id 를 나눠 쓰니 컨트롤러로 묶는다.
    class Price
    {
        public int Value;               // 지금 값 (Cost)
        public float From;              // 세기 시작하는 값 — 플레이어가 마지막으로 본 것
        public int Dir;                 // -1 싸졌다 ▼, +1 비싸졌다 ▲, 0 바뀐 적 없다
        public float Start = float.NaN; // 세기 시작한 때. NaN 이면 화면 밖이라 보일 때까지 기다린다(Follow)
    }

    const int Unknown = -1;             // ? — 세지 않는다
    const int Fatal = 1000000000;       // X — 어떤 값보다 비싸다 (BattleForecast 의 값은 1e7 아래다)
    static int Cost(BattleForecast.Result r) => r.Ok == false ? Unknown : r.Win == false ? Fatal : r.Damage;
    static bool Numeric(float v) => v >= 0f && v < Fatal;

    readonly Dictionary<MonsterController, Price> _prices = new Dictionary<MonsterController, Price>();
    int _pricedStage = -1;

    readonly List<Label> _labels = new List<Label>();     // 풀. 앞의 _used 개만 쓴다
    readonly List<Label> _placing = new List<Label>();    // Follow 가 왼쪽부터 놓는 순서
    readonly List<MonsterController> _monsters = new List<MonsterController>();
    readonly List<ConsumableItem> _items = new List<ConsumableItem>();
    readonly List<Door> _doors = new List<Door>();
    static readonly Price NoPrice = new Price();    // 물약은 세지 않는다 (Dir 0)
    static readonly Color Spill = new Color32(255, 160, 64, 255);    // UI_CItemInfo 의 넘침 #FFA040
    // 왼쪽부터, 같은 세로줄이면 아래부터. 순서가 프레임마다 뒤집히면 엇갈림이 깜빡인다.
    readonly System.Comparison<Label> _leftFirst = (a, b) =>
    {
        int x = a.Want.x.CompareTo(b.Want.x);
        return x != 0 ? x : a.Want.y.CompareTo(b.Want.y);
    };
    readonly Dictionary<int, BattleForecast.Result> _byId = new Dictionary<int, BattleForecast.Result>();
    int _used;
    Canvas _canvas;
    TMP_FontAsset _font;
    Material _material;
    UI_GameScene _hudScene;
    readonly Rect[] _hud = new Rect[2];     // 왼쪽 위 HUD 가 차지한 자리(층 이름 판, 배부름 줄)
    readonly Rect[] _bottom = new Rect[4];  // 왼쪽 아래 HUD 글자(UI_GameScene.BottomHud — 레벨·치명까지·방패·스킬)
    readonly Rect[] _side = new Rect[6];    // 화면 옆 HUD(UI_GameScene.SideHud — 열쇠 칸 묶음 하나 + 단추 넷) + 층 이름 판의 짙은 왼쪽
    bool _dirty = true;
    bool _visible;
    bool _setting;                  // GameSettings.ShowForecast. PlayerPrefs 를 매 프레임 읽지 않게 들고 있는다

    public static ForecastOverlay Spawn(Transform hud)
    {
        return CodeUI.Stretch(CodeUI.NewRect(hud, nameof(ForecastOverlay))).gameObject.AddComponent<ForecastOverlay>();
    }

    void Awake()
    {
        _canvas = gameObject.AddComponent<Canvas>();
        _canvas.overrideSorting = true;
        _canvas.sortingOrder = -1;
        _canvas.enabled = false;
        _font = CodeUI.NumberFont;
        _material = CodeUI.Outlined(_font, 0.25f);
    }

    void OnEnable()
    {
        _setting = GameSettings.ShowForecast;
        _dirty = true;
        GameEvents.HudRefreshed += MarkDirty;
        GameEvents.Respawned += MarkDirty;
        GameEvents.FloorEntered += OnFloorEntered;
        GameEvents.BattleEnded += OnBattleEnded;
        GameEvents.LevelUp += OnLevelUp;
        GameEvents.ItemPicked += OnItemPicked;
        GameSettings.Changed += OnSettingsChanged;
    }

    void OnDisable()
    {
        GameEvents.HudRefreshed -= MarkDirty;
        GameEvents.Respawned -= MarkDirty;
        GameEvents.FloorEntered -= OnFloorEntered;
        GameEvents.BattleEnded -= OnBattleEnded;
        GameEvents.LevelUp -= OnLevelUp;
        GameEvents.ItemPicked -= OnItemPicked;
        GameSettings.Changed -= OnSettingsChanged;
    }

    void MarkDirty() => _dirty = true;
    void OnFloorEntered(int stage, bool firstVisit) => _dirty = true;
    void OnBattleEnded(int monsterId, bool won) => _dirty = true;
    void OnLevelUp(int level) => _dirty = true;
    void OnItemPicked(int itemId, int heal, int overflow) => _dirty = true;

    void OnSettingsChanged()
    {
        _setting = GameSettings.ShowForecast;
        _dirty = true;
        if (_setting == false)
            _prices.Clear();    // 다시 켜면 처음 칠하는 것이다 — 꺼 둔 사이의 차이를 세지 않는다
    }

    void LateUpdate()
    {
        bool visible = Visible();
        if (visible != _visible)
        {
            _visible = visible;
            _canvas.enabled = visible;
        }
        if (visible == false)
            return;

        if (_dirty)
            Rebuild();
        Follow();

        float now = Time.unscaledTime;
        for (int i = 0; i < _used; i++)
        {
            if (_labels[i].Live)
                Paint(_labels[i], now);
        }
    }

    bool Visible() => _setting && Managers.Game.PlayerData.IsContractedSword && MapInView();

    /// <summary>
    /// 맵 위에 얹는 것(이 숫자·몬스터와 아이템 툴팁)이 서도 되는가. 전투·연출·대화·메뉴 동안, 그리고 창이 떠 있으면
    /// 아니다. 저절로 사라지는 층·보스 이름 위에서는 된다. besideInventory 면 인벤토리 위에서도 된다(툴팁만 쓴다 —
    /// UI_GameScene.CanShowTooltip).
    /// </summary>
    public static bool MapInView(bool besideInventory = false)
    {
        GameManager g = Managers.Game;
        if (g.OnBattle || g.OnDirect || g.OnConversation || g.OnFade || g.IsPlayerDead
            || FightGate.Pending || Managers.UI.IsPaused)
            return false;
        UI_Popup top = Managers.UI.TopPopup;
        return top == null || top is UI_StageNamePopup || top is UI_BossNamePopup
            || (besideInventory && top is UI_InvenPopup);
    }

    void Rebuild()
    {
        _dirty = false;
        _used = 0;
        _byId.Clear();

        GameManager g = Managers.Game;
        int stage = g.PlayerData.CurStageid;
        // 층이 바뀌었으면 처음 칠하는 것이다 — 세지 않는다. 같은 챕터의 층은 맵이 그대로 남아 있어서, 다시 내려온
        // 층의 몬스터가 지난번에 본 값을 쥐고 있다. 되살아나면 씬째 새로 서서 기억이 비어 있다.
        if (stage != _pricedStage)
        {
            _prices.Clear();
            _pricedStage = stage;
        }
        GameObject map;
        if (g.Maps.TryGetValue(stage, out map) && map != null)
        {
            // 컨테이너 이름에 기대지 않는다 — 4층 킹 슬라임은 "BossMonsters" 밑에 있다. 꺼진(잡은) 것은 빠진다.
            map.GetComponentsInChildren(false, _monsters);
            foreach (MonsterController mc in _monsters)
            {
                if (ForecastUI.IsStanding(mc))
                    Show(mc, Forecast(mc.id, stage), g.PlayerData.CurHP);
            }
            map.GetComponentsInChildren(false, _items);
            map.GetComponentsInChildren(false, _doors);
            foreach (ConsumableItem item in _items)
            {
                int gain;
                if (Spills(item, g.PlayerData, out gain))
                    ShowPotion(item, gain);
            }
        }

        for (int i = _used; i < _labels.Count; i++)
        {
            _labels[i].Monster = null;
            _labels[i].Item = null;
            SetShown(_labels[i], false);
        }
    }

    BattleForecast.Result Forecast(int id, int stage)
    {
        BattleForecast.Result r;
        if (_byId.TryGetValue(id, out r) == false)
            _byId[id] = r = BattleForecast.Of(id, stage);
        return r;
    }

    void Show(MonsterController mc, BattleForecast.Result r, float hp)
    {
        Label label = _used < _labels.Count ? _labels[_used] : NewLabel();
        _used++;

        label.Monster = mc;
        label.Item = null;
        label.Head = HeadOf(mc) - mc.transform.position;
        label.Side = SideOf(mc);
        label.Last = new Vector3(float.NaN, 0f, 0f);    // 다음 Follow 에서 반드시 옮긴다

        label.Result = r;
        label.Tone = ForecastUI.Tone(r, hp);
        label.Price = PriceOf(mc, r);
        Paint(label, Time.unscaledTime);
    }

    /// <summary>회복 물약이고 지금 마시면 넘치는가 — gain 은 실제로 차는 체력. 셈은 ConsumableItem.PickUp 과 같다.</summary>
    static bool Spills(ConsumableItem item, GameManager.CurPlayerData p, out int gain)
    {
        gain = 0;
        Data.ConsumableItemData d;
        if (item.id < ConsumableItem.NUM_OF_KEYS || item.id >= ConsumableItem.NUM_OF_POTIONS
            || Managers.Data.ConsumableItemDic.TryGetValue(item.id, out d) == false)
            return false;
        float heal = Mathf.Round(d.Heal * p.MaxHP / 100);
        gain = Mathf.Max(0, Mathf.RoundToInt(Mathf.Min(p.CurHP + heal, p.MaxHP) - p.CurHP));
        return gain < Mathf.RoundToInt(heal);
    }

    void ShowPotion(ConsumableItem item, int gain)
    {
        Label label = _used < _labels.Count ? _labels[_used] : NewLabel();
        _used++;

        label.Monster = null;
        label.Item = item;
        label.Head = HeadOf(item) - item.transform.position;
        label.Side = SideOf(item);
        label.Last = new Vector3(float.NaN, 0f, 0f);
        label.Price = NoPrice;
        label.Live = false;
        string text = "+" + gain;
        if (label.Text.text != text)
        {
            label.Text.text = text;
            label.Size = label.Text.GetPreferredValues();
        }
        label.Text.color = Spill;
        if (label.Mark != null)
            label.Mark.gameObject.SetActive(false);
    }

    // 이 몬스터의 값 기억을 새 값으로 옮긴다. 처음 보는 몬스터면 세지 않는다.
    Price PriceOf(MonsterController mc, BattleForecast.Result r)
    {
        int cost = Cost(r);
        Price p;
        if (_prices.TryGetValue(mc, out p) == false)
        {
            _prices[mc] = p = new Price { Value = cost };
            return p;
        }
        if (cost == p.Value)
            return p;

        // 세던 중에 또 바뀌면 지금 보이는 숫자에서, 화면 밖에서 기다리던 중이면 마지막으로 본 값에서 다시 센다.
        float seen = p.Dir == 0 ? p.Value : float.IsNaN(p.Start) ? p.From : Counted(p, Time.unscaledTime - p.Start);
        p.Value = cost;
        p.From = seen;
        p.Dir = seen == Unknown || cost == Unknown || Mathf.Approximately(seen, cost) ? 0 : cost > seen ? 1 : -1;
        p.Start = float.NaN;
        return p;
    }

    // 세는 중인 숫자. 둘 다 숫자일 때만 센다 — X·? 에서(로) 가는 것은 바로 바뀐다. 빨리 떨어지다 천천히 멎는다.
    static float Counted(Price p, float age)
    {
        if (age >= CountTime || Numeric(p.From) == false || Numeric(p.Value) == false)
            return p.Value;
        float k = age / CountTime;
        return Mathf.Lerp(p.From, p.Value, 1f - (1f - k) * (1f - k));
    }

    /// <summary>
    /// 숫자와 색을 칠한다. 값이 바뀌었으면 옛 값에서 세어 가고, 색은 초록(싸졌다)·빨강(비싸졌다)에서 제 색으로 돌아오며,
    /// 숫자 오른쪽의 ▼▲ 는 다 센 뒤 옅어진다. 화살표가 있어 색을 못 가려도 방향이 읽힌다. ▼▲ 는 두 픽셀 글꼴에 없어
    /// FontFallback 이 얹은 Silver 원본에서 그린다.
    /// </summary>
    void Paint(Label label, float now)
    {
        Price p = label.Price;
        BattleForecast.Result r = label.Result;
        bool waiting = float.IsNaN(p.Start);
        float age = p.Dir == 0 ? MarkTime : waiting ? 0f : now - p.Start;
        label.Live = age < MarkTime && waiting == false;

        string text = ForecastUI.Price(r);
        if (r.Win && age < CountTime && Numeric(p.From))
        {
            int shown = Mathf.RoundToInt(Counted(p, age));
            text = shown > 0 ? "-" + shown : "0";
        }
        text = r.LevelUp ? text + ForecastUI.LevelUpMark : text;
        // 너비는 글이 바뀔 때마다 다시 잰다 — 세는 동안 자릿수가 바뀐다(-105→-95). 겹침(Follow)과 ▼▲ 자리가 이 너비를
        // 쓰는데, 옛 숫자로 잰 채 두면 화살표가 숫자에서 떠 있거나 끝자리를 덮었다.
        if (label.Text.text != text)
        {
            label.Text.text = text;
            label.Size = label.Text.GetPreferredValues();
            if (label.Mark != null)
                label.Mark.rectTransform.anchoredPosition = MarkAt(label.Size);
        }

        bool marked = age < MarkTime;
        Color pulse = p.Dir < 0 ? ForecastUI.Cheaper : ForecastUI.Dearer;
        label.Text.color = marked ? Color.Lerp(pulse, label.Tone, age / CountTime) : label.Tone;
        if (marked)
        {
            TextMeshProUGUI mark = MarkOf(label);
            mark.text = p.Dir < 0 ? "▼" : "▲";
            pulse.a = 1f - Mathf.Clamp01((age - CountTime) / (MarkTime - CountTime));
            mark.color = pulse;
        }
        if (label.Mark != null && label.Mark.gameObject.activeSelf != marked)
            label.Mark.gameObject.SetActive(marked);
    }

    TextMeshProUGUI MarkOf(Label label)
    {
        if (label.Mark == null)
        {
            label.Mark = CodeUI.NewText(label.Rect, "Change", _font, FontSize * 0.8f, Color.white, TextAlignmentOptions.BottomLeft);
            label.Mark.fontSharedMaterial = _material;
            RectTransform rt = label.Mark.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);    // 숫자의 가운데 아래에서, 숫자 너비의 반만큼 오른쪽
            rt.pivot = Vector2.zero;
            rt.sizeDelta = new Vector2(40f, 32f);
            rt.anchoredPosition = MarkAt(label.Size);
        }
        return label.Mark;
    }

    static Vector2 MarkAt(Vector2 size) => new Vector2(size.x * 0.5f + 1f, 0f);
    /// <summary>잴 스프라이트. 챕터 보스는 맵에서 원본과 "한 점 위 판"(BossArt.Breathe)을 번갈아 거는데, 그 판은
    /// 촘촘한 메시를 못 받아(Sprite.OverrideGeometry 가 거부한다) 꼭짓점이 172칸 틀 네 귀퉁이다 — 그 판이 걸린 순간에 재면
    /// 숫자가 머리 위 0.7 유닛(60층)·옆으로 두 배(20층) 떴다(11-21). 보스는 늘 원본 그림으로 잰다.</summary>
    /// <summary>그려진 몸(촘촘한 메시의 꼭짓점이 감싼 화면 사각형) 가운데 화면 안이고 왼쪽 아래 HUD 띠·화면 옆 HUD 밖인 몫(0~1).
    /// 그림이 없으면 몸 가운데 한 점으로 0 또는 1. 옆 HUD 는 12-04 900p 9층 — 열쇠 칸 뒤에 통째로 숨은 사과 둘의 "+0" 이
    /// 열쇠 칸 옆으로 비켜 주인 없이 떠 있었다. 몸 사각형에 10x10 점을 찍어 센다(단추 네모끼리 겹친다).</summary>
    static float Visible(Camera cam, Transform target, Vector3 head, float bandL, float bandR, float bandTop, Rect[] sides, int sideCount)
    {
        SpriteRenderer sr = target.GetComponentInChildren<SpriteRenderer>();
        Sprite sprite = sr != null ? sr.sprite : null;
        Rect body;
        if (sprite != null && sprite.vertices.Length > 0)
        {
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            foreach (Vector2 v in sprite.vertices)
            {
                Vector3 p = cam.WorldToScreenPoint(sr.transform.TransformPoint(v));
                x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y);
            }
            body = Rect.MinMaxRect(x0, y0, x1, y1);
        }
        else
        {
            Vector3 p = cam.WorldToScreenPoint(target.position + head * 0.5f);
            body = new Rect(p.x - 0.5f, p.y - 0.5f, 1f, 1f);
        }
        float area = body.width * body.height;
        if (area <= 0f)
            return 0f;
        // 점을 찍어 센다 — 옆 HUD 단추(워프·마검·가방)는 네모가 서로 겹쳐, 넓이를 하나씩 빼면 겹친 몫을 두 번 뺐다(12-04 덱 60층: 63% 보이는 놈이 47%).
        // ponytail: 단추는 네모로 잰다(그림은 마름모) — 숨기는 쪽으로 조금 기운다. 모자라면 마름모 판정을 더한다.
        const int N = 10;
        Rect band = Rect.MinMaxRect(bandL, 0f, bandR, bandTop);
        int shown = 0;
        for (int u = 0; u < N; u++)
            for (int v = 0; v < N; v++)
            {
                Vector2 p = new Vector2(body.x + (u + 0.5f) * body.width / N, body.y + (v + 0.5f) * body.height / N);
                if (p.x < 0f || p.x > Screen.width || p.y < 0f || p.y > Screen.height)
                    continue;
                if (bandR > bandL && band.Contains(p))
                    continue;
                bool hid = false;
                for (int h = 0; h < sideCount && !hid; h++)
                    hid = sides[h].Contains(p);
                if (!hid)
                    shown++;
            }
        return shown / (float)(N * N);
    }

    static Sprite Drawn(Component c, SpriteRenderer sr)
    {
        Sprite art = c is MonsterController m ? BossArt.Of(m.id) : null;
        return art != null ? art : (sr != null ? sr.sprite : null);
    }

    /// <summary>
    /// 그림이 보이는 윗변 가운데 (월드). 스프라이트 사각형은 위쪽 빈자리까지 품어서(Mob_001_Idle_3 은 사각형 0.86,
    /// 그려진 끝 0.30) 사각형 위에 세우면 숫자가 한 칸 반 위에 떠 윗칸 몬스터의 것으로 읽혔다. 몬스터 시트는
    /// 촘촘한 메시(Tight)라 꼭짓점이 그려진 곳을 감싼다 — 그 가장 높은 점을 쓴다. 꼭짓점이 없으면 사각형 윗변.
    /// ponytail: 다시 잴 때 보이는 프레임 하나로 잰다. 대기 동작의 높이 차는 시트마다 0.02~0.03, Mob_002 만 0.11
    /// 이라 그 숫자만 전투 뒤마다 조금 오르내린다. 거슬리면 시트별 최대값 표를 둔다.
    /// </summary>
    static Vector3 HeadOf(Component mc)
    {
        SpriteRenderer sr = mc.GetComponentInChildren<SpriteRenderer>();
        Sprite sprite = Drawn(mc, sr);
        if (sprite == null)
            return mc.transform.position + Vector3.up * Define.TILE_SIZE;

        float top = sprite.bounds.max.y;
        Vector2[] vertices = sprite.vertices;
        if (vertices.Length > 0)
        {
            top = float.MinValue;
            foreach (Vector2 v in vertices)
                top = Mathf.Max(top, v.y);
        }
        // 높이는 몸집·세로 늘림(MapBuilder.StretchBillboard)이 걸린 트랜스폼으로, 가로는 그림 가운데로.
        Vector3 center = sr.bounds.center;
        return new Vector3(center.x, sr.transform.TransformPoint(new Vector3(0f, top, 0f)).y, center.z);
    }

    /// <summary>그림 가운데에서 그려진 좌우 끝 중 먼 쪽까지(월드) — 그림이 뒤집혀도 숫자가 몸에 얹히지 않는다.
    /// HeadOf 처럼 촘촘한 메시의 꼭짓점으로 잰다.</summary>
    static float SideOf(Component mc)
    {
        SpriteRenderer sr = mc.GetComponentInChildren<SpriteRenderer>();
        Sprite sprite = Drawn(mc, sr);
        if (sprite == null)
            return Define.TILE_SIZE * 0.5f;

        float center = sprite.bounds.center.x, side = 0f;
        foreach (Vector2 v in sprite.vertices)
            side = Mathf.Max(side, Mathf.Abs(v.x - center));
        return side > 0f ? side * Mathf.Abs(sr.transform.lossyScale.x) : Define.TILE_SIZE * 0.5f;
    }

    /// <summary>몬스터 자리에서 본 네모(동쪽으로 x0~x1, 북쪽으로 z0~z1, 월드) 안에 살아 있는 다른 몬스터·주인공·아이템·닫힌 문이 서 있는가.
    /// 몬스터는 걷지 않으니 칸 가운데끼리 잰다. 머리 위 숫자가 그것 위에 얹히는지 보는 데 쓴다 — 바로 북쪽의 몬스터 몸통에(43·87층),
    /// 주인공 가슴에(41층 입구), 열쇠·물약과 그 표지에(60층) 얹혀 누구 값인지 안 읽혔다.</summary>
    bool Stands(MonsterController mc, float x0, float x1, float z0, float z1)
    {
        Vector3 at = mc.transform.position;
        PlayerController player = Managers.Game.Player;
        if (player != null && In(player.transform.position - at, x0, x1, z0, z1))
            return true;
        for (int i = 0; i < _used; i++)
        {
            MonsterController other = _labels[i].Monster;
            if (other == null || other == mc || other.gameObject.activeInHierarchy == false)
                continue;
            if (In(other.transform.position - at, x0, x1, z0, z1))
                return true;
        }
        foreach (ConsumableItem item in _items)
        {
            if (item != null && item.gameObject.activeInHierarchy && In(item.transform.position - at, x0, x1, z0, z1))
                return true;
        }
        // 닫힌 문 — 색 표지(●▲◆)가 문 위에 서 있어 숫자가 그것을 덮으면 어느 열쇠의 문인지 안 보였다(12-03 91층, 관문 몬스터가 문 바로 남쪽).
        // Door 는 경첩 자리라 칸에서 비켜 있다 — 칸 가운데인 타일 루트(부모)로 잰다. 열리면 Door 오브젝트가 꺼진다.
        foreach (Door door in _doors)
        {
            if (door != null && door.gameObject.activeInHierarchy && door.transform.parent != null
                && In(door.transform.parent.position - at, x0, x1, z0, z1))
                return true;
        }
        return false;
    }

    static bool In(Vector3 d, float x0, float x1, float z0, float z1) => d.x > x0 && d.x < x1 && d.z > z0 && d.z < z1;

    /// <summary>
    /// 그림 윗변(head, 월드)이 화면에서 겹쳐 보이는 바닥(높이 floorY)의 z — 카메라가 보는 방향으로 바닥까지 내린 점이다.
    /// 머리 위 숫자는 그 바닥에 선 것 위에 얹힌다. 그림의 높이만으로 재면 모자란다: 큰 그림(날개 달린 놈)은 뿌리째 들려 세워져 있어
    /// (MapBuilder 의 바닥에 앉히기 — 뿌리 y 가 1 가까이) 윗변이 두세 칸 북쪽에 그려진다. 바로 북쪽 한 칸만 보던 때는 두 칸 북쪽에 선
    /// 주인공의 다리·얼굴에 숫자가 얹혔다(11-30 — 11층 "-31", 6·10층 "-14"·"-16").
    /// </summary>
    static float GroundZ(Camera cam, Vector3 head, float floorY)
    {
        Vector3 f = cam.transform.forward;
        return f.y < -0.01f ? head.z + (floorY - head.y) / f.y * f.z : head.z;
    }

    Label NewLabel()
    {
        TextMeshProUGUI text = CodeUI.NewText(transform, "Forecast", _font, FontSize, Color.white, TextAlignmentOptions.Bottom);
        text.fontSharedMaterial = _material;
        RectTransform rt = text.rectTransform;
        rt.pivot = new Vector2(0.5f, 0f);
        rt.sizeDelta = new Vector2(160f, 32f);
        rt.gameObject.SetActive(false);

        Label label = new Label { Rect = rt, Text = text };
        _labels.Add(label);
        return label;
    }

    // 몬스터를 따라간다. 잡혀서 부서졌거나 꺼졌거나 카메라 뒤면 숨긴다. 자리가 그대로면 건드리지 않는다
    // (옮기면 캔버스가 다시 묶인다).
    void Follow()
    {
        Camera cam = Camera.main;
        if (cam == null)
            return;

        float scale = _canvas.rootCanvas.scaleFactor;
        bool started = false;
        PlayerController hero = Managers.Game.Player;
        float floorY = hero != null ? hero.transform.position.y : 0f;     // 바닥 높이 — 주인공은 늘 바닥에 선다(몬스터 뿌리는 들려 있을 수 있다)
        _placing.Clear();
        // 왼쪽 아래 HUD(레벨·치명까지·스킬 룬 돌판과 그 밑 능력치 줄)가 덮는 띠 — 몸이 그 뒤에 숨은 몬스터는 숫자도 숨긴다(12-04 덱 51·94층:
        // 화면 아래끝에 머리끝만 걸친 놈의 숫자가 HUD 위로 올려져 주인 없이 떠 있었다).
        if (_hudScene == null)
            _hudScene = GetComponentInParent<UI_GameScene>();
        int bottoms = _hudScene != null ? _hudScene.BottomHud(_bottom) : 0;
        float bandL = float.MaxValue, bandR = float.MinValue, bandTop = float.MinValue;
        for (int h = 0; h < bottoms; h++)
        {
            bandL = Mathf.Min(bandL, _bottom[h].xMin);
            bandR = Mathf.Max(bandR, _bottom[h].xMax);
            bandTop = Mathf.Max(bandTop, _bottom[h].yMax);
        }
        int sides = _hudScene != null ? _hudScene.SideHud(_side) : 0;
        // 왼쪽 위 층 이름 판도 짙은 왼쪽은 그림을 가린다(12-04 900p 69층 — 판 밑 사과의 "+0" 이 판 아래로 밀려 주인 없이 떴다).
        // ponytail: 판 그림(MainUI_MapNameBG)은 왼쪽에서 오른쪽으로 옅어진다 — 불투명도 0.5 를 넘는 왼쪽 30% 만 네모로 친다.
        int sideButtons = sides;          // 비키기(ClearOfSideHud)는 옆 HUD 만 — 판 밑 숫자는 아래의 TopLeftHud 가 밑으로 내린다
        int huds = _hudScene != null ? _hudScene.TopLeftHud(_hud) : 0;
        if (huds > 0 && sides < _side.Length)
        {
            Rect plate = _hud[0];
            _side[sides++] = new Rect(plate.x, plate.y, plate.width * 0.3f, plate.height);
        }
        for (int i = 0; i < _used; i++)
        {
            Label label = _labels[i];
            MonsterController mc = label.Monster;
            Transform target = mc != null ? mc.transform : label.Item != null ? label.Item.transform : null;
            bool on = target != null && target.gameObject.activeInHierarchy;
            if (on)
            {
                label.Want = cam.WorldToScreenPoint(target.position + label.Head);
                // 그려진 몸이 절반도 안 보이면 숨긴다 — 화면 밖이거나 왼쪽 아래 HUD 띠 뒤인 몫을 뺀다. 화면 아래 가장자리에 머리만 걸친
                // 몬스터는 몸이 안 보이는데 숫자만 떠서 HUD 의 "치명까지" 글자 사이로 비쳐 보였고, 12-04 에 몸 가운데 한 점으로 재던 것이
                // 63층 구석(가운데가 화면 끝에 딱 걸침)·덱 51·94층(머리끝만 HUD 위로)에서 주인 없는 숫자를 남겼다.
                on = label.Want.z > 0f && Visible(cam, target, label.Head, bandL, bandR, bandTop, _side, sides) >= 0.5f;
            }
            SetShown(label, on);
            if (on == false)
                continue;

            // 값이 바뀐 것은 보이는 순간부터 센다 — 화면 밖에서 다 세어 버리면 바뀐 줄 모른다.
            if (label.Price.Dir != 0 && float.IsNaN(label.Price.Start))
            {
                label.Price.Start = Time.unscaledTime;
                label.Live = true;
                started = true;
            }

            // 머리 위 숫자가 얹힐 자리(같은 줄 북쪽, 숫자가 그려지는 바닥까지)에 다른 몬스터·주인공·아이템이 서 있으면 누구 값인지 읽히지 않았다
            // (세로 통로에 줄 선 43·87층). 그때는 제 머리 옆에 세운다 — 오른쪽에, 거기에도 누가 서 있고 왼쪽이 비었으면 왼쪽에
            // (15층: 북쪽에 열쇠, 북동쪽 칸에 주인공 — 오른쪽으로 비킨 "-16" 이 주인공 몸에 얹혔다).
            float tile = Define.TILE_SIZE;
            float depth = mc != null ? Mathf.Max(0f, GroundZ(cam, mc.transform.position + label.Head, floorY) - mc.transform.position.z) : 0f;
            if (mc != null && Stands(mc, -tile * 0.5f, tile * 0.5f, tile * 0.5f, Mathf.Max(tile * 1.5f, depth + tile * 0.5f)))
            {
                // 옆 칸은 같은 줄부터 숫자가 그려지는 데까지 본다 — 바로 동쪽에 선 주인공의 머리 위에도 얹혔다(82층 "-185").
                // 양옆이 다 찼으면 주인공이 없는 쪽으로 — 다른 몬스터·아이템 위는 읽히지만 주인공 몸은 가리지 않는다(60층: 서쪽에 몬스터, 북동쪽에 주인공).
                bool left = Stands(mc, tile * 0.5f, tile * 1.5f, -tile * 0.5f, depth + tile * 0.5f)
                            && (Stands(mc, -tile * 1.5f, -tile * 0.5f, -tile * 0.5f, depth + tile * 0.5f) == false
                                || (hero != null && In(hero.transform.position - mc.transform.position, tile * 0.5f, tile * 1.5f, -tile * 0.5f, depth + tile * 0.5f)));
                float edge = cam.WorldToScreenPoint(mc.transform.position + label.Head + (left ? Vector3.left : Vector3.right) * label.Side).x;
                float room = (label.Size.x * 0.5f + Gap) * scale;
                // 화면 끝의 세로 통로면 밖으로 나간다 — 화면 안에 붙든다(제 몸에 조금 얹힌다).
                label.Want.x = left ? Mathf.Max(edge - room, room) : Mathf.Min(edge + room, Screen.width - room);
                label.Want.y -= label.Size.y * scale;
            }
            else
            {
                label.Want.y += Lift * scale;
            }
            label.Want.z = 0f;
            _placing.Add(label);
        }
        if (started)
            Managers.Sound.Play(Define.Sound.Effect, TickSound);

        // 같은 종 셋이 한 줄로 선다(층마다 앞 세 자리). 숫자가 칸보다 넓으면 옆 숫자에 붙어 "-42 -42 -42" 가
        // 한 덩어리로 읽혔다. 왼쪽부터 놓고, 먼저 놓인 것과 겹치면 그 위로 올린다 — 셋이면 아래·위·아래로 엇갈린다.
        // 줌을 바꾸지 않는 한 순서와 겹침이 그대로라 카메라가 따라가도 흔들리지 않는다.
        _placing.Sort(_leftFirst);
        for (int i = 0; i < _placing.Count; i++)
        {
            Label label = _placing[i];
            Vector3 at = label.Want;
            // 화면 왼쪽·오른쪽 끝에 걸친 몬스터의 숫자가 반쯤 잘렸다("-10" 이 "10" 으로) — 화면 안에 붙든다.
            float half = label.Size.x * 0.5f * scale;
            at.x = Mathf.Clamp(at.x, half, Screen.width - half);
            // 화면 옆 HUD 뒤에 가린 숫자는 먼저 화면 안쪽으로 뺀다 — 그래야 아래의 겹침 풀기가 옮긴 자리로 견준다
            // (비킨 숫자끼리 한 자리에 겹쳤다: 6층 열쇠 칸 옆의 "-9" 와 "+0", 14층 가방 단추 옆의 "-16" 와 "+0").
            ClearOfSideHud(ref at, half, label.Size.y * scale, Gap * scale, sideButtons);
            // 화면 아래쪽에 선 몬스터의 숫자가 왼쪽 아래 HUD 글자("LEVEL", "치명까지" — 12-04 부터 남은 스킬은 룬 돌판 그림)에 얹혔다(35·72·82층) — 그 글자 위로 올린다.
            // 겹침 풀기보다 먼저 해야 올린 자리로 견준다. 두 번 도는 것은 한 글자를 비킨 자리가 옆 글자일 수 있어서다.
            for (int pass = 0; pass < 2; pass++)
            {
                for (int h = 0; h < bottoms; h++)
                {
                    Rect r = _bottom[h];
                    if (at.x + half > r.xMin && at.x - half < r.xMax && at.y < r.yMax && at.y + label.Size.y * scale > r.yMin)
                        at.y = r.yMax + Gap * scale;
                }
            }
            // ponytail: 먼저 놓인 모두와 견준다(n²) — 한 층에 열 남짓이다. 수십이 되면 x 로 정렬돼 있으니 가까운 것만 보면 된다.
            // 올릴 때마다 처음부터 다시 본다. 늘 위로만 가니 끝난다.
            for (int j = 0; j < i; j++)
            {
                Label other = _placing[j];
                if (Overlaps(label, at, other, scale))
                {
                    at.y = other.At.y + (other.Size.y + Gap) * scale;
                    j = -1;
                }
            }
            // 보스는 덩치 2 라(MapBuilder.MonsterBulk) 화면 위쪽에 서면 머리 위 숫자가 화면 밖으로 나갔다 — 위 가장자리 안에 붙든다.
            float free = at.y;
            at.y = Mathf.Min(at.y, Screen.height - label.Size.y * scale);
            // 왼쪽 위 HUD(층 이름·배부름 줄) 글자 위에 숫자가 얹혀 둘 다 안 읽혔다(6·10층) — 그 자리면 HUD 밑으로 내린다(제 몸에 조금 얹힌다).
            for (int h = 0; h < huds; h++)
            {
                Rect r = _hud[h];
                // 옆에 딱 붙어도 한 글로 읽힌다(26층 — 배부름 줄 "(+0)" 바로 옆의 물약 "+0" 이 "(+0)+0") — 가로로 HudPad 만큼 띄운다.
                float pad = HudPad * scale;
                if (at.x + half > r.xMin - pad && at.x - half < r.xMax + pad && at.y + label.Size.y * scale > r.yMin && at.y < r.yMax)
                    at.y = r.yMin - label.Size.y * scale;
            }
            // 위로 올리거나 HUD 밑으로 내린 자리가 화면 옆 HUD 의 높이에 새로 걸렸을 수 있다 — 한 번 더 뺀다.
            // ponytail: 이 두 번째에서 옮겨진 자리는 다른 숫자와 다시 견주지 않는다 — 앞에서 이미 비킨 것이 또 걸리는 드문 경우다.
            ClearOfSideHud(ref at, half, label.Size.y * scale, Gap * scale, sideButtons);
            // 위 끝·HUD 에 막혀 내려온 자리가 먼저 놓인 숫자와 다시 겹칠 수 있다(54층 — 맨 윗줄 물약의 "+0" 과 그 아래 박쥐의 "-89" 가
            // 둘 다 위 끝에 붙어 한 덩어리였다). 그때는 둘 중 아래(남쪽) 것을 밑으로 내린다 — 위의 것이 윗자리를 가져야 누구 값인지 읽힌다.
            // 늘 아래로만 가니 끝난다(guard 는 만일의 맴돌이 막이).
            // ponytail: 밀려 내려간 먼저 놓인 숫자가 또 다른 숫자와 겹치는지는 안 본다 — 위 끝 한 줄의 일이다.
            if (at.y < free)
            {
                for (int j = 0, guard = 0; j < i && guard < 32; j++)
                {
                    Label other = _placing[j];
                    if (Overlaps(label, at, other, scale) == false)
                        continue;
                    guard++;
                    if (label.Want.y >= other.Want.y)
                    {
                        other.At.y = at.y - (other.Size.y + Gap) * scale;
                    }
                    else
                    {
                        at.y = other.At.y - (label.Size.y + Gap) * scale;
                        j = -1;
                    }
                }
            }
            label.At = at;
        }
        // 다 정한 뒤 한 번만 옮긴다 — 놓을 때마다 쓰면 뒤의 숫자에 밀린 것이 프레임마다 두 번 옮겨져 캔버스를 매번 다시 짰다.
        for (int i = 0; i < _placing.Count; i++)
        {
            Label label = _placing[i];
            if ((label.At - label.Last).sqrMagnitude > 0.01f || float.IsNaN(label.Last.x))
            {
                label.Last = label.At;
                label.Rect.position = label.At;
            }
        }
    }

    /// <summary>
    /// 화면 옆 HUD 뒤에 반쯤 가린 숫자를 화면 안쪽으로 뺀다 — 왼쪽 열쇠 칸(60층: 화면 왼쪽 끝 몬스터의 "-65" 가 "-6" 으로 보였다),
    /// 오른쪽 아래 워프·마검·가방 단추(74층: "-185" 가 "85"), 오른쪽 위 설정 단추(9·14·16·18층). 두 번 도는 것은 한 단추를 비킨 자리가
    /// 옆 단추일 수 있어서다.
    /// </summary>
    void ClearOfSideHud(ref Vector3 at, float half, float height, float gap, int sides)
    {
        for (int pass = 0; pass < 2; pass++)
        {
            for (int h = 0; h < sides; h++)
            {
                Rect r = _side[h];
                if (at.x - half < r.xMax && at.x + half > r.xMin && at.y < r.yMax && at.y + height > r.yMin)
                    at.x = r.center.x < Screen.width * 0.5f ? r.xMax + half + gap : r.xMin - half - gap;
            }
        }
        at.x = Mathf.Clamp(at.x, half, Screen.width - half);    // 아주 좁은 창에서 반대쪽 끝을 넘지 않게
    }

    // 둘 다 가운데 아래(피벗 0.5, 0)에 선다. 가로는 글자 너비 + 틈, 세로는 글자 높이로 잰다.
    static bool Overlaps(Label a, Vector3 at, Label b, float scale)
    {
        return Mathf.Abs(at.x - b.At.x) < ((a.Size.x + b.Size.x) * 0.5f + Gap) * scale
            && at.y < b.At.y + b.Size.y * scale
            && b.At.y < at.y + a.Size.y * scale;
    }

    static void SetShown(Label label, bool on)
    {
        if (label.Shown == on)
            return;
        label.Shown = on;
        label.Rect.gameObject.SetActive(on);
    }
}
