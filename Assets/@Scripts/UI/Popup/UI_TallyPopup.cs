using DG.Tweening;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 띠 결산 (기획 L2·L6). 띠(다섯 층)의 마지막 층 위 계단을 처음 오를 때 SwordLedger.CoCloseBand 가 띄우고, 계단은 이 창이
/// 닫힐 때까지 기다린다. 12-04 오너 "결산 팝업이 너무 ai 스럽다" — 숫자 표를 늘어놓은 남색 평판 대신 **마검이 말한다**: 화면 아래
/// 대화 상자(대화창 틀·마검 초상·이름)에 두세 줄 — 치른 피와 기준과의 차이, 받은 별, 다음 다섯 층의 특성(처음 나오는 것은 금빛).
/// 문턱·예언·점수 표는 메뉴의 장부(UI_LedgerPopup)에 있다. 그 층에 제단이 있으면 같은 상자 안에 선택지 셋(공격·방어·지나간다)이 선다 —
/// 값과 거절은 SwordLedger.Altar 가 generate_content 와 같은 식으로 잰다.
///
/// 처음 골라 둔 것은 "지나간다" 라서 Enter·Space·Esc·Tab·창 밖 클릭은 전부 그냥 넘어간다. 위아래(좌우도)로 고르고 Enter 로 받는다.
/// 마우스는 창이 뜨고 ClickDelay 뒤부터 받고, 골라 둔 줄을 눌러야 받는다(다른 줄을 누르면 고르기만) — 계단을 두 번 눌러
/// 빨리 걷던 두 번째 누름(PlayerController.DoubleClickTime)이 창에 떨어져 체력을 바치거나 제단을 지나치지 않게.
/// 고를 것이 없으면(제단이 없는 층, 체력이 모자라 못 사는 때, 받은 뒤) 몇 초 뒤 스스로 닫힌다. 봇은 늘 지나간다.
/// 프리팹 없이 세운다 — 상자·화살표·초상은 대화창(UI_ConversationPopup)·바크(UI_StoryBark)와 같은 그림이다.
/// </summary>
public class UI_TallyPopup : UI_Popup
{
    // 문구 (Tools/ui_text_parts/ledger.py). 471·472 는 장부 창·판 카드가 쓴다.
    public const int TotalsText = 471;      // 예언 {0}  치름 {1}  기준 {2}
    public const int StarsLegend = 472;
    const int PriceText = 476;              // 체력 -{0}
    const int PassText = 477;
    const int RefuseText = 478;             // 체력이 모자라다: 바친 뒤에도 {0} 이상 남아야 한다
    const int BoughtText = 479;             // 받았다: {0}
    const int SayPaid = 485;                // {0}~{1}층. 치른 피 {2}.
    const int SayUnder = 486, SayOver = 487, SayEven = 488;    // 기준보다 {0} 덜 / 더 / 기준 그대로
    const int SayBest = 489;                // 지난번보다 낫다.
    const int SayBand = 493;                // {0}~{1}층. (기준이 없던 띠)
    const int SayNext = 494;                // 다음 다섯 층엔 {0}.
    const int SayAltar = 495;               // 제단이다. 최대 체력의 {0}%를 바치면 하나를 준다.
    const int SwordName = 4018;             // 에고소드 (GeneratedStory.Speakers 의 sword)

    const float Width = 1240f, Pad = 30f, TextLeft = 200f, ChoiceHeight = 58f;
    const float AutoClose = 3.5f;           // 고를 것이 없으면 이만큼(실시간 초) 뒤 스스로 닫힌다 — 바크(UI_StoryBark)와 같은 머묾
    const float BotClose = 0.3f;
    const float InputDelay = 0.15f;         // 계단을 밟은 그 순간의 입력은 받지 않는다
    const float ClickDelay = 0.4f;          // 마우스는 더 — 두 번 누름(0.35초)의 두 번째가 지나가도록
    const int Pass = 2;                     // 줄: 0 공격 · 1 방어 · 2 지나간다

    static readonly Color Gold = new Color32(240, 210, 138, 255);
    static readonly Color Soft = new Color32(150, 150, 160, 255);
    static readonly Color Ink = Color.white;
    static readonly Color Warn = new Color32(255, 150, 60, 255);

    int _stage;
    bool _choosing;                         // 제단 앞에서 고르는 중 (아직 받지도 지나가지도 않았다)
    int _cursor = Pass;
    readonly bool[] _enabled = new bool[3];
    readonly Image[] _marks = new Image[3];
    readonly TextMeshProUGUI[] _labels = new TextMeshProUGUI[3];
    readonly string[] _gains = new string[3];
    TextMeshProUGUI _altarDesc;
    float _opened, _closeAt = float.MaxValue;
    Vector2 _openMouse;                     // 창이 뜰 때의 마우스 — 가만히 있던 커서가 단추를 고르지 않게
    bool _closing;

    bool ClickReady => Time.unscaledTime - _opened >= ClickDelay;

    /// <summary>창을 띄운다. 닫히면(파괴되면) 부른 쪽의 기다림이 끝난다.</summary>
    public static UI_TallyPopup Show(int stageId, int stars, int foretold, int paid, int par, int score = 0, int best = 0)
    {
        UI_TallyPopup popup = new GameObject(nameof(UI_TallyPopup), typeof(RectTransform)).AddComponent<UI_TallyPopup>();
        Managers.UI.PushPopup(popup);
        try
        {
            popup.Init();
            popup.Build(stageId, stars, foretold, paid, par, score, best);
        }
        catch
        {
            // 반쯤 지은 창을 스택에 남기지 않는다 — 부른 쪽(SwordLedger.CoCloseBand)은 예외를 삼키고 계단을 잇는데, 남은 창이
            // 맨 위에 서서 Enter·Esc 를 먹고 메뉴를 막았다(12-01 통독 리뷰).
            Managers.UI.ClosePopupUI(popup);
            throw;
        }
        return popup;
    }

    public override bool Init()
    {
        if (base.Init() == false)
            return false;
        // 도감과 같다 — 높이를 1080 에 맞춰 어느 화면비에서도 창이 세로로 들어가게 하고, 첫 프레임부터 맞게 다시 켠다.
        CanvasScaler scaler = GetComponent<CanvasScaler>();
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        scaler.enabled = false;
        scaler.enabled = true;
        return true;
    }

    /// <summary>★★☆ — 받은 별은 금빛, 못 받은 자리는 어둡게. 0(기준이 없던 띠)은 "-". 판 카드도 쓴다.</summary>
    public static string StarText(int stars)
    {
        if (stars <= 0)
            return "-";
        stars = Mathf.Min(stars, 3);
        return $"<color=#F0D28A>{new string('★', stars)}</color><color=#5A6272>{new string('☆', 3 - stars)}</color>";
    }

    #region 그리기
    // 대화 상자 하나: 왼쪽에 마검 초상, 위에 이름, 그 밑에 줄들, 제단이면 선택지. 위에서부터 y 를 내려 가며 세우고 끝에 상자 높이를 정한다.
    void Build(int stageId, int stars, int foretold, int paid, int par, int score, int best)
    {
        _stage = stageId;
        _opened = Time.unscaledTime;
        _openMouse = Input.mousePosition;
        int band = stageId / SwordLedger.BandFloors;
        int from = band * SwordLedger.BandFloors + 1, to = from + SwordLedger.BandFloors - 1;
        Managers.Sound.Play(Define.Sound.Effect, "SettingMenuUI_SFX");

        // 맵은 그대로 보인다 — 보이지 않는 막이 창 밖 클릭을 받는다(지나간다).
        Image catcher = CodeUI.NewImage(transform, "Catcher", null, new Color(0f, 0f, 0f, 0f));
        CodeUI.Stretch(catcher.rectTransform);
        catcher.raycastTarget = true;
        catcher.gameObject.BindEvent(() =>
        {
            if (ClickReady)
                Close();
        });

        Sprite frame = StoryUI.SpriteOf("UI_ConversationPopup", "EntireObject/CoversationBox");
        Image box = CodeUI.NewImage(transform, "Box", frame, frame != null ? Color.white : new Color(0f, 0f, 0f, 0.85f));
        box.raycastTarget = true;           // 상자 안을 눌러도 지나가지 않게 가린다
        RectTransform root = box.rectTransform;

        Image portrait = CodeUI.NewImage(root, "Portrait", Managers.Resource.Load<Sprite>("MagicalSword"), Color.white);
        portrait.preserveAspect = true;
        portrait.enabled = portrait.sprite != null;
        CodeUI.Place(portrait.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -36f), new Vector2(140f, 140f));

        float y = -26f;
        TextMeshProUGUI name = Line(root, "Name", 34f, Gold, ref y, 44f);
        name.text = Managers.GetString(SwordName);
        if (stars > 0)
        {
            TextMeshProUGUI starText = CodeUI.NewText(root, "Stars", CodeUI.NumberFont, 46f, Gold, TextAlignmentOptions.Right);
            CodeUI.Place(starText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-Pad - 10f, -22f), new Vector2(260f, 52f));
            starText.text = StarText(stars);
        }

        // 띠 합은 기준이 있는 싸움만 센다 — 기준이 없으면(자료가 0) 셀 것도 별도 없다.
        string said;
        if (par > 0)
        {
            int diff = paid - par;
            said = string.Format(Managers.GetString(SayPaid), from, to, paid) + " "
                 + (diff < 0 ? string.Format(Managers.GetString(SayUnder), -diff)
                    : diff > 0 ? string.Format(Managers.GetString(SayOver), diff) : Managers.GetString(SayEven));
            if (score > 0 && best > 0 && score < best)      // 띠 기록(Records.SubmitBand) — 점수는 낮을수록 좋다
                said += " <color=#FFD24A>" + Managers.GetString(SayBest) + "</color>";
        }
        else
            said = string.Format(Managers.GetString(SayBand), from, to);
        Line(root, "Said", 42f, Ink, ref y, 56f).text = said;

        string next = NextTraits(band);
        if (next.Length > 0)
            Line(root, "Next", 36f, Ink, ref y, 50f).text = string.Format(Managers.GetString(SayNext), next);

        if (SwordLedger.Altar(stageId, out SwordLedger.AltarOffer offer))
            y = BuildAltar(root, offer, y);
        if (_choosing == false)             // 제단이 없거나 못 사면 고를 것이 없다 — 거절한 까닭까지 읽을 만큼 두고 닫힌다
            _closeAt = _opened + AutoClose;
        y -= 26f;

        // 대화창(UI_ConversationPopup)의 상자 자리 — 화면 아래 가운데.
        CodeUI.Place(root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(Width, Mathf.Max(-y, 200f)));
        CanvasGroup fade = root.gameObject.AddComponent<CanvasGroup>();
        fade.alpha = 0f;
        fade.DOFade(1f, 0.15f).SetUpdate(true).SetLink(gameObject);
        Paint();
    }

    float BuildAltar(RectTransform root, SwordLedger.AltarOffer offer, float y)
    {
        _choosing = offer.Sells;            // 못 사면 줄은 보이되(값을 알게) 고르지는 않는다
        y -= 6f;
        _altarDesc = Line(root, "Altar", 36f, Ink, ref y, 50f);
        _altarDesc.text = string.Format(Managers.GetString(SayAltar), offer.Percent.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture));   // 쉼표 소수 지역에서 "10,5%" 가 되지 않게

        _enabled[0] = offer.Sells && offer.Atk > 0f;
        _enabled[1] = offer.Sells && offer.Def > 0f;
        _enabled[Pass] = true;
        _gains[0] = string.Format(Managers.GetString(ForecastUI.AtkUp), Mathf.RoundToInt(offer.Atk));
        _gains[1] = string.Format(Managers.GetString(ForecastUI.DefUp), Mathf.RoundToInt(offer.Def));
        _gains[Pass] = Managers.GetString(PassText);
        string price = $"  <color=#{ColorUtility.ToHtmlStringRGB(ForecastUI.Danger)}>{string.Format(Managers.GetString(PriceText), offer.Price)}</color>";
        y -= 4f;
        for (int i = 0; i < 3; i++)
        {
            Choice(root, i, y, i == Pass ? _gains[i] : _gains[i] + price);
            y -= ChoiceHeight;
        }

        if (offer.Sells == false)
            Line(root, "Refused", 32f, Warn, ref y, 46f).text = string.Format(Managers.GetString(RefuseText), offer.Keep);
        return y;
    }

    // 선택지 한 줄 — 대화창 선택지처럼 골라 둔 줄 앞에 화살표. 단추 그림은 없다.
    void Choice(Transform root, int index, float top, string label)
    {
        TextMeshProUGUI text = CodeUI.NewText(root, $"Choice{index}", CodeUI.ProseFont, 38f, Ink, TextAlignmentOptions.MidlineLeft);
        CodeUI.Place(text.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(TextLeft + 56f, top), new Vector2(Width - TextLeft - 56f - Pad, ChoiceHeight));
        CodeUI.Fit(text, 20f).text = label;
        text.raycastTarget = true;
        _labels[index] = text;

        Sprite arrow = StoryUI.SpriteOf("UI_ConversationPopup", "EntireObject/CoversationBox/ConversationArrow");
        Image mark = CodeUI.NewImage(text.transform, "Mark", arrow, arrow != null ? Color.white : Gold);
        CodeUI.Place(mark.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-46f, 0f), new Vector2(34f, 34f));
        mark.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f);     // 아래를 가리키던 화살표를 옆으로
        _marks[index] = mark;

        // 마우스를 움직여 올렸을 때만 고른다. 창이 뜬 자리에 커서가 있던 줄이 골라지면 Enter 가 체력을 바쳤다.
        text.gameObject.BindEvent(() =>
        {
            if ((Vector2)Input.mousePosition != _openMouse)
                Select(index);
        }, type: Define.UIEvent.PointerEnter);
        // 골라 둔 줄이 아니면 고르기만 한다 — 커서가 놓여 있던 줄을 한 번 눌러 체력을 바치지 않게. 못 고르는 줄은 Pick 이 "안 된다" 소리를 낸다.
        text.gameObject.BindEvent(() =>
        {
            if (ClickReady == false)
                return;
            if (index != _cursor && _enabled[index])
                Select(index);
            else
                Pick(index);
        });
    }

    TextMeshProUGUI Line(Transform root, string name, float size, Color color, ref float y, float height)
    {
        TextMeshProUGUI text = CodeUI.NewText(root, name, CodeUI.ProseFont, size, color, TextAlignmentOptions.MidlineLeft);
        CodeUI.Place(text.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(TextLeft, y), new Vector2(Width - TextLeft - Pad, height));
        y -= height;
        return CodeUI.Fit(text, size * 0.5f);
    }

    /// <summary>
    /// 다음 띠(다섯 층)에 서는 특성 이름. 몬스터 id 는 1000 + 층·8 + 자리, 보스는 900 + 챕터(generate_content 의 약속 —
    /// MonsterTint 도 같은 셈으로 층을 되짚는다). 이 띠까지 한 번도 안 나온 특성은 금빛 — 새 규칙이 온다. 없으면 "".
    /// </summary>
    static string NextTraits(int band)
    {
        int first = (band + 1) * SwordLedger.BandFloors + 1;
        List<int> seen = Traits(1, first - 1), next = Traits(first, first + SwordLedger.BandFloors - 1);
        if (next.Count > 1)
            next.Remove(0);                 // "없음" 은 다른 특성이 있으면 빼고 센다
        List<string> names = new List<string>(next.Count);
        foreach (int ability in next)
        {
            if (Managers.Data.MonsterClassDic.TryGetValue(ability, out Data.MonsterClassData trait) == false)
                continue;
            string name = Managers.GetString(trait.ClassName);
            names.Add(seen.Contains(ability) ? name : $"<color=#E8C170>{name}</color>");
        }
        return string.Join(" / ", names);
    }

    static List<int> Traits(int fromFloor, int toFloor)
    {
        List<int> found = new List<int>();
        for (int floor = fromFloor; floor <= toFloor; floor++)
        {
            for (int k = 0; k <= 8; k++)
            {
                int id = k < 8 ? 1000 + floor * 8 + k : floor % 20 == 0 ? 900 + floor / 20 - 1 : -1;
                if (Managers.Data.MonsterDic.TryGetValue(id, out Data.MonsterData md) && found.Contains(md.Ability) == false)
                    found.Add(md.Ability);
            }
        }
        return found;
    }
    #endregion

    #region 고르기
    void Update()
    {
        if (_closing)
            return;
        float t = Time.unscaledTime - _opened;
        if (GameEvents.IsAutoPlaying)       // 봇은 늘 지나간다 — 녹화에 잠깐 비친다
        {
            if (t >= (StoryUI.ReadPace ? 4f : BotClose))    // 읽는 속도(완주 영상)면 결산을 읽을 만큼
                Close();
            return;
        }
        // 사람이 못 보는 동안은 저절로 닫히는 시계(제단 없는 결산)만 세운다 — 창을 내렸다(알트탭)·Steam 오버레이·다른 창이 위에 있다.
        // 결산이 떠 있으면 메뉴가 안 열려(TryOpenMenu) 알트탭한 사이에 결산이 저절로 닫히고 그 뒤에 메뉴가 열렸다 — 돌아온 사람은
        // 결산을 못 봤다(12-01). 이제는 돌아와도 결산이 그대로 있다. 대사 자동 넘김(StoryUI.AutoRead)과 같은 조건, 에디터는 늘 앞으로 본다.
        // 입력은 막지 않는다 — 오버레이 표시가 남아 버려도 Enter·Tab·클릭으로 닫힌다(막으면 계단이 결산을 영영 기다렸다, 리뷰 지적).
        bool top = Managers.UI.TopPopup == this;
        bool away = Application.isEditor == false && (Application.isFocused == false || SteamManager.OverlayActive);
        if ((away || top == false) && _closeAt < float.MaxValue)
            _closeAt += Time.unscaledDeltaTime;
        if (top == false || t < InputDelay)
            return;

        bool enter = GameKeys.Down(KeyCode.Return) || GameKeys.Down(KeyCode.KeypadEnter) || GameKeys.Down(KeyCode.Space);
        if (_choosing == false)
        {
            if (enter || GameKeys.Down(KeyCode.Tab) || (Input.GetMouseButtonDown(0) && ClickReady) || Time.unscaledTime >= _closeAt)
                Close();
            return;
        }
        if (GameKeys.Nav(KeyCode.W) || GameKeys.Nav(KeyCode.UpArrow) || GameKeys.Nav(KeyCode.A) || GameKeys.Nav(KeyCode.LeftArrow))
            Move(-1);
        else if (GameKeys.Nav(KeyCode.S) || GameKeys.Nav(KeyCode.DownArrow) || GameKeys.Nav(KeyCode.D) || GameKeys.Nav(KeyCode.RightArrow))
            Move(1);
        else if (enter)
            Pick(_cursor);
        else if (GameKeys.Down(KeyCode.Tab))
            Close();
    }

    // Esc 는 씬 UI 가 여기로 넘겨준다 — 언제나 지나간다.
    public override bool OnEscape()
    {
        Close();
        return true;
    }

    void Move(int dir)
    {
        for (int i = _cursor + dir; i >= 0 && i < 3; i += dir)
        {
            if (_enabled[i])
            {
                Select(i);
                return;
            }
        }
    }

    void Select(int index)
    {
        if (_choosing == false || _enabled[index] == false || index == _cursor)
            return;
        _cursor = index;
        Managers.Sound.Play(Define.Sound.Effect, "ButtonUI_Choice_SFX");
        Paint();
    }

    void Pick(int index)
    {
        if (_choosing == false || _closing)
            return;
        if (index == Pass)
        {
            Close();
            return;
        }
        if (_enabled[index] == false || SwordLedger.BuyAltar(_stage, index == 0) == false)
        {
            Managers.Sound.Play(Define.Sound.Effect, "ButtonUI_No_SFX");
            return;
        }

        // 받았다. 한 번 들를 때 하나 — 단추를 거두고 받은 것을 보인 뒤, 누르거나 몇 초 뒤 닫힌다.
        _choosing = false;
        for (int i = 0; i < 3; i++)
        {
            _enabled[i] = false;
            _labels[i].gameObject.SetActive(false);
        }
        _altarDesc.text = string.Format(Managers.GetString(BoughtText), _gains[index]);
        _altarDesc.color = Gold;
        _closeAt = Time.unscaledTime + AutoClose;
        Paint();
    }

    // 골라 둔 줄 앞에만 화살표, 그 줄은 금빛. 못 고르는 줄은 흐리게.
    void Paint()
    {
        for (int i = 0; i < 3; i++)
        {
            if (_labels[i] == null)
                continue;
            bool on = _choosing && i == _cursor;
            _marks[i].enabled = on;
            _labels[i].color = on ? Gold : _enabled[i] || _choosing == false && i == Pass ? Ink : Soft;
        }
    }

    void Close()
    {
        if (_closing)
            return;
        _closing = true;
        Managers.Sound.Play(Define.Sound.Effect, "SettingMenuUI_Back_SFX");
        ClosePopupUI();
    }
    #endregion
}
