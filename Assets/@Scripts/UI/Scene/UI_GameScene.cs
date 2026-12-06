using Cinemachine;
using DG.Tweening;
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

public class UI_GameScene : UI_Scene
{
    #region Enum
    //enum Buttons
    //{
    //    //ToTitleButton,
    //    PlayConversation,
    //}

    enum GameObjects
    {
        KeyInventory,
        GreenKey,
        YellowKey,
        RedKey,
    }

    enum Texts
    {
        //PlayerNameText,
        PlayerHPText,
        PlayerAttackText,
        PlayerDefenseText,
        PlayerLevelText,
        MainUIMapNameText,
    }

    // MainUIAuxiliaryHPGaugeImage 는 뺐다 — 쓰는 곳이 없는데(HP 는 PlayerHPBarGauge 가 그린다) 묶이지도 않아
    // 씬마다 "Failed to bind" 만 남겼다.
    enum Images
    {
        MainUIEXPGaugeImage,
        MainUIOptionAImage,
        MainUIOptionBImage,
        MainUIInventoryAImage,
        MainUIInventoryBImage,
        MainUISwordAImage,
        MainUISwordBImage,
        MainUIWarpAImage,
        MainUIWarpBImage,
        MainUIStatusHPImage,
        LoadingIllustImage,
    }

    #endregion

    /// <summary>메뉴가 떠 있다. 스택에서 읽는다 — 따로 적어 두던 플래그는 메뉴가 다른 길로 닫히면 켜진 채 남았다.</summary>
    public bool isOpenMenuPopup => Managers.UI.FindPopup<UI_MenuPopup>() != null;
    public bool isOpenInfoPopup = false;

    // 플레이 시간. 매 프레임 PlayerPrefs(윈도우에서는 레지스트리)에 쓰던 것을 모아 두었다가 몇 초에 한 번만 쓴다.
    // 체크포인트(SaveGame)는 PlayerPrefs 의 값을 읽으므로 최대 PlayTimeFlush 초 늦게 적힐 수 있다.
    const float PlayTimeFlush = 5f;
    float _playTime;
    float _playTimeFlushed;

    // 전투 예측(마검의 눈) — 계약 뒤에 M 도감·V 맵 위 숫자. 판마다 처음 한 번 그 두 키를 알려 준다
    // (새 게임이면 GameManager.DeleteGameData 가 지운다 — 다른 ISFIRST* 안내와 같다).
    public const string KeysHintPref = "HINT_FORECAST_KEYS";
    const float HintFade = 0.6f;
    bool _keysHintShown;
    // 클릭 이동(PlayerController·PathMover)도 한 번 알린다 — 5층부터, 앞의 키 안내가 사라진 뒤. 판이 아니라 사람에게 한 번이다.
    const string ClickHintPref = "HINT_CLICK_MOVE";
    const int ClickHintText = 590;  // Tools/ui_text_parts/input.py
    bool _clickHintShown;
    TMP_Text _critText;             // 치명까지 N — 전투 사이에 이어지는 치명 횟수
    TMP_Text _guardText;            // 방패가 올라와 있다 — 다음 한 대를 막는다
    RectTransform _skillRow;        // 이 층에 남은 스킬 — 셋 다 층마다 한 번(BattleSkills). 전투창과 같은 룬 돌판 그림, 쓴 것은 어둡게
    Image[] _skillIcons;
    // 마검의 배부름(기획 L3)과 탑의 법 표시 — 문구는 Tools/ui_text_parts/ledger.py
    public const int FullnessText = 490;    // Lv {0}  기준 {1} ({2})
    public const int ThroneText = 491;      // 왕좌에서 Lv {0}
    public const int TowerText = 492;       // 탑의 법
    TMP_Text _fullnessText;
    TMP_Text _towerBadge;
    CanvasGroup _hint;
    TMP_Text _hintText;
    float _hintUntil;
    int _hintDevice;

    public override bool Init()
    {
        if (base.Init() == false)
            return false;

        // 씬을 다시 올렸다(죽음·다시 시작). 전투 직전 관문이 중간에 끊겼으면 그대로 남아 있다.
        FightGate.Reset();
        _playTime = _playTimeFlushed = PlayerPrefs.GetFloat("PLAYTIME", 0);

        // 워프 창(Tab). 프리팹이 없어 코드로 세우는 창이라 여기서 한 번 붙여 둔다.
        WarpUI.Spawn();

        #region Bind
        //BindButton(typeof(Buttons));
        BindObject(typeof(GameObjects));
        BindText(typeof(Texts));
        BindImage(typeof(Images));
        #endregion

        Managers.UI.UI_GameScene = this;
        #region PointerEnter&PointerExit
        GetImage((int)Images.MainUIOptionAImage).gameObject.BindEvent(() =>
        { GetImage((int)Images.MainUIOptionBImage).gameObject.SetActive(true); }, null, Define.UIEvent.PointerEnter);
        GetImage((int)Images.MainUIOptionAImage).gameObject.BindEvent(() =>
        { GetImage((int)Images.MainUIOptionBImage).gameObject.SetActive(false); }, null, Define.UIEvent.PointerExit);

        GetImage((int)Images.MainUIInventoryAImage).gameObject.BindEvent(() =>
        { GetImage((int)Images.MainUIInventoryBImage).gameObject.SetActive(true); }, null, Define.UIEvent.PointerEnter);
        GetImage((int)Images.MainUIInventoryAImage).gameObject.BindEvent(() =>
        { GetImage((int)Images.MainUIInventoryBImage).gameObject.SetActive(false); }, null, Define.UIEvent.PointerExit);

        GetImage((int)Images.MainUISwordAImage).gameObject.BindEvent(() =>
        { GetImage((int)Images.MainUISwordBImage).gameObject.SetActive(true); }, null, Define.UIEvent.PointerEnter);
        GetImage((int)Images.MainUISwordAImage).gameObject.BindEvent(() =>
        { GetImage((int)Images.MainUISwordBImage).gameObject.SetActive(false); }, null, Define.UIEvent.PointerExit);

        GetImage((int)Images.MainUIWarpAImage).gameObject.BindEvent(() =>
        { GetImage((int)Images.MainUIWarpBImage).gameObject.SetActive(true); }, null, Define.UIEvent.PointerEnter);
        GetImage((int)Images.MainUIWarpAImage).gameObject.BindEvent(() =>
        { GetImage((int)Images.MainUIWarpBImage).gameObject.SetActive(false); }, null, Define.UIEvent.PointerExit);
        #endregion

        #region OffBImage
        GetImage((int)Images.MainUIOptionBImage).gameObject.SetActive(false);
        GetImage((int)Images.MainUIInventoryBImage).gameObject.SetActive(false);
        GetImage((int)Images.MainUISwordBImage).gameObject.SetActive(false);
        GetImage((int)Images.MainUIWarpBImage).gameObject.SetActive(false);
        #endregion

        // 전투 예측(마검의 눈): 맵 위 숫자, 지는 싸움 앞의 확인, 도감(M·마검 단추), 치명·방패 표시.
        ForecastOverlay.Spawn(transform);
        FightGate.Add(FatalFightGuard.Ask, FatalFightGuard.Order);
        GetImage((int)Images.MainUISwordAImage).gameObject.BindEvent(UI_MonsterManualPopup.Toggle);
        BuildCombatState();
        BuildLedgerHud();
        _keysHintShown = PlayerPrefs.GetInt(KeysHintPref, 0) == 1;
        _clickHintShown = PlayerPrefs.GetInt(ClickHintPref, 0) == 1;
        // 언어를 바꾸면 HUD 글자(층 이름·치명 표시)를 다시 칠한다.
        GameSettings.Changed += Refresh;

        Managers.Game.GenerateMap(Managers.Game.PlayerData.CurStageid);
        // 이동 속도·전투 배속은 낀 장비가 정한다(기준 1 에 부츠 배수). 예전에는 여기서 1 로 덮어쓰기만 해서
        // 부츠·목걸이 효과가 씬을 다시 올릴 때마다(이어하기·죽은 뒤) 사라졌다.
        EquipUtility.Apply();
        Managers.Game.MainCamera.GetComponentInChildren<CameraController>().SetupCameraConfiner();

        Managers.Sound.Play(Define.Sound.Effect, "MapTransition_SFX");

        //Managers.Game.PlayerData.CurSword = Define.EQUIP_SOWRD_FIRST;
        //Managers.Game.PlayerData.CurShield = 0;

        Managers.Game.Player._keyInventory = GetObject((int)GameObjects.KeyInventory);

        // 열쇠 칸은 프리팹에서 화면 가운데 기준(-429)으로 놓여 있어, 16:9 보다 좁은 화면(스팀 덱 1280x800)에서는
        // 왼쪽 밖으로 13px 나갔다. 왼쪽 가장자리 기준으로 옮긴다 — 기준 폭(1920)의 절반을 더하니 16:9 에서는 그대로다.
        RectTransform keySlots = GetObject((int)GameObjects.KeyInventory).transform as RectTransform;
        if (keySlots != null && keySlots.anchorMin.x == 0.5f)
        {
            keySlots.anchorMin = keySlots.anchorMax = new Vector2(0f, 0.5f);
            keySlots.anchoredPosition += new Vector2(960f, 0f);
        }

        if (PlayerPrefs.GetInt("ISOPENGREENKEY") == 0)
            GetObject((int)GameObjects.GreenKey).SetActive(false);
        if (PlayerPrefs.GetInt("ISOPENYELLOWKEY") == 0)
            GetObject((int)GameObjects.YellowKey).SetActive(false);
        if (PlayerPrefs.GetInt("ISOPENREDKEY") == 0)
            GetObject((int)GameObjects.RedKey).SetActive(false);

        // 인벤토리·워프·마검 단추는 Refresh 가 정한다(계약했는가, 반지를 꼈는가). 예전의 ISOPENWARPUI·ISOPENPORTAL·
        // ISOPENSWORD·ISOPENCLASSUI 는 1 로 켜 주는 곳이 없어서, 씬을 올릴 때마다 단추를 도로 숨겼다.

        GetImage((int)Images.MainUIOptionAImage).gameObject.BindEvent(() =>
        {
            UI_MenuPopup menu = Managers.UI.FindPopup<UI_MenuPopup>();
            if (menu != null)
                menu.OnClickContinueGameButton();
            else
                TryOpenMenu();
        });
        // I 키와 같은 문 — 죽는 연출 동안(게임오버 배경이 아직 꺼져 있다) 눌리면 인벤토리가 맨 위에 서서 되살아나기 키를 막았다.
        GetImage((int)Images.MainUIInventoryAImage).gameObject.BindEvent(() =>
        {
            if (Managers.UI.FindPopup<UI_InvenPopup>() != null || CanOpenPanel())
                OnClickMainUIInventoryAImage();
        });

        // HUD 에 워프 버튼과 그림은 진작 있었는데 아무 데도 연결돼 있지 않았다.
        GetImage((int)Images.MainUIWarpAImage).gameObject.BindEvent(() =>
        {
            if (WarpUI.Instance != null)
                WarpUI.Instance.Open();
        });

        //GetButton((int)Buttons.PlayConversation).gameObject.BindEvent(() =>
        //{
        //    if (!Managers.Game.OnBattle)
        //    {
        //        Managers.UI.ShowPopupUI<UI_ConversationPopup>();
        //        Managers.Game.CurEventID = Define.EVENT_SWORD_FIRST;
        //    }
        //});

        Refresh();
        Data.MyVector3 loadPos = Managers.Game.PlayerData.CurPosition;

        // 새 게임은 CurPosition 이 (0, 1.5, 0) 이라 늘 스폰 포인트 쪽으로 온다.
        // 그런데 SpawnPoints 는 GenerateMap 이 태그로 긁어 담는 것이라 비어 있을 때가 있고,
        // 예전에는 여기서 IndexOutOfRange 가 나면서 Init 이 통째로 끊겼다 —
        // 플레이어는 원점에 남고 튜토리얼 연출까지 전부 건너뛰어졌다.
        // 실행마다 되기도 하고 안 되기도 한 것이 이것 때문이다.
        if (loadPos.X == 0 && loadPos.Z == 0)
        {
            if (Managers.Game.SpawnPoints != null && Managers.Game.SpawnPoints.Length > 0
                && Managers.Game.SpawnPoints[0] != null)
            {
                Managers.Game.Player.SetPlayerPosition(Managers.Game.SpawnPoints[0].position);
            }
            else
            {
                Debug.LogError("[GameScene] 스폰 포인트가 아직 없다 — 생길 때까지 기다렸다 옮긴다");
                StartCoroutine(CoPlaceAtSpawnWhenReady());
            }
        }
        else
        {
            Vector3 playerPos = new Vector3(loadPos.X, loadPos.Y, loadPos.Z);
            Managers.Game.Player.SetPlayerPosition(playerPos);
        }

        //#region Test
        //Managers.Game.Player.SetPlayerPosition(Managers.Game.SpawnPoints[1].position);
        //Managers.Game.PlayerData.CurStageid = 3;
        //Managers.Game.MainCamera.GetComponentInChildren<CameraController>().SetupCameraConfiner();
        //#endregion

        Managers.Game.OnFadeAction.Invoke(1f);


        if (PlayerPrefs.GetInt("ISFIRST", 1) == 1)
            Managers.Directing.Events.CoPlayTutorial_1();
        else
        {
            Managers.UI.ShowStageNamePopup(1f);
            // 곡은 GenerateMap 이 챕터 곡·조로 이미 틀었다. 예전에는 여기서 Chapter0_BGM 을 조 1 로 다시 틀어
            // 이어하기·죽은 뒤마다 챕터 조를 덮었다. 소리 크기만 설정값으로 되돌린다.
            Managers.Sound.SetBGMVolume(SoundManager.ConfiguredBgmVolume);
        }

        RestoreMagicSwordKey();

        if (GameEvents.RespawnPending)
        {
            GameEvents.RespawnPending = false;
            GameEvents.RaiseRespawned();
        }
        return true;
    }

    /// <summary>
    /// 마검 계약 뒤 3층에 생기는 열쇠를 다시 세운다. 그 열쇠는 계약 연출이 켜는 것이라, 계약 뒤에
    /// 층을 다시 만들면(이어하기·죽은 뒤) 프리팹대로 꺼진 채 나온다. 보스를 만난 뒤에는 저장 지점이
    /// 그 너머라 세우지 않는다.
    ///
    /// 예전에는 이름으로 맵을 찾아 무조건 켰다. 챕터 1~4 에서는 그 맵이 없어 널참조로 Init 끝이
    /// 날아갔고(챕터 경계마다 ISMEETBOSS 가 0 이 된다), 이미 주운 열쇠도 다시 켜져서 불러올 때마다
    /// 열쇠가 하나씩 늘었다. 주웠는지는 계약 때 옮겨 둔 번호로 본다 — 프리팹의 13 은 2층 물약과 겹친다.
    /// </summary>
    void RestoreMagicSwordKey()
    {
        if (PlayerPrefs.GetInt("ISMEETSWORD") != 1 || PlayerPrefs.GetInt("ISMEETBOSS") != 0)
            return;

        Transform key = null;
        foreach (KeyValuePair<int, GameObject> pair in Managers.Game.Maps)
        {
            Data.StageInfoData info;
            if (pair.Value != null && Managers.Data.StageInfoDic.TryGetValue(pair.Key, out info) && info.DungeonID == "00_002")
            {
                key = pair.Value.transform.Find("Items/CItem13");
                break;
            }
        }
        if (key == null)
            return;   // 지금 챕터에는 그 층이 없다

        ConsumableItem item = key.GetComponent<ConsumableItem>();
        if (item != null)
            item._itemIndex_forActive = Define.MAGICAL_SWORD_KEY_INDEX;

        bool alive;
        if (Managers.Data.CItemActiveDic.TryGetValue(Define.MAGICAL_SWORD_KEY_INDEX, out alive) == false)
            Managers.Data.CItemActiveDic[Define.MAGICAL_SWORD_KEY_INDEX] = alive = true;   // 번호를 옮기기 전의 저장

        key.gameObject.SetActive(alive);
        if (alive == false)
            return;
        SpriteRenderer sr = key.GetComponent<SpriteRenderer>();
        if (sr != null)
            sr.enabled = true;
        BoxCollider col = key.GetComponent<BoxCollider>();
        if (col != null)
            col.enabled = true;
    }

    public void Refresh()
    {
        RefreshWarpButton();
        RefreshSwordButton();
        RefreshInventoryButton();
        GetText((int)Texts.MainUIMapNameText).text = Managers.GetString(Managers.Data.StageInfoDic[Managers.Game.PlayerData.CurStageid].DungeonNameScriptID);
        GetText((int)Texts.PlayerLevelText).text = Managers.Game.PlayerData.Level.ToString();
        int level = Managers.Game.PlayerData.Level;
        Managers.Game.PlayerData.Level = Mathf.Max(level, 1);
        level = Mathf.Max(level, 1);

        // 표의 끝 레벨에는 다음 레벨이 없다. 거기서 터지면 HUD 를 다시 칠했다는 알림까지 끊긴다.
        Data.PlayerData next;
        GetImage((int)Images.MainUIEXPGaugeImage).fillAmount = Managers.Data.PlayerDic.TryGetValue(level + 1, out next) && next.NeedExp > 0f
            ? Managers.Game.PlayerData.CurExp / next.NeedExp : 1f;
        float hpRatio = Managers.Game.PlayerData.CurHP / Managers.Game.PlayerData.MaxHP;
        GameObject hpGauge = GameObject.Find("PlayerHPBarGauge");   // 게임오버 연출 중에는 꺼져 있다
        if (hpGauge != null)
            hpGauge.GetComponent<Image>().fillAmount = hpRatio;
        Managers.Game.KeyInventory.ShowKeySlot(Managers.Game.Player._keyInventory);
        SetPlayerInfo();

        GameEvents.RaiseHudRefreshed();
    }

    int _mask = (1 << (int)Define.Layer.Monster | 1 << (int)Define.Layer.CItem);

    private void Update()
    {
        ShowInfo();

        // ESC 설정창
        OnClickESC();

        // M 도감 · V 맵 위 예측 숫자
        OnForecastKeys();

        // Timer
        StartTimer();

        // 치트 키는 에디터와 개발 빌드에서만. 출시 빌드에 F2(공격 +10000)가 그대로 살아 있었다.
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        #region for_test
        if (Input.GetKeyDown(KeyCode.F1))
        {
            Managers.Game.PlayerData.CurExp += 10;
        }
        if (Input.GetKeyDown(KeyCode.F2))
        {
            Managers.Game.PlayerData.Attack += 10000;
        }
        if (Input.GetKeyDown(KeyCode.F3))
        {
            Managers.Game.PlayerData.CurHP -= 10000;
            Refresh();

        }
        if (Input.GetKeyDown(KeyCode.F4))
        {
            Managers.Game.PlayerData.MaxHP += 10000;
            Refresh();
        }
        if (Input.GetKeyDown(KeyCode.F5))
        {
            switch (Managers.Game.PlayerData.MoveSpeed)
            {
                case 1f:
                    Managers.Game.PlayerData.MoveSpeed = 1.5f;
                    Managers.Game.Player.Speed = Managers.Game.PlayerData.MoveSpeed * 5;
                    break;
                case 1.5f:
                    Managers.Game.PlayerData.MoveSpeed = 2f;
                    Managers.Game.Player.Speed = Managers.Game.PlayerData.MoveSpeed * 5;
                    break;
                case 2f:
                    Managers.Game.PlayerData.MoveSpeed = 1f;
                    Managers.Game.Player.Speed = Managers.Game.PlayerData.MoveSpeed * 5;
                    break;
            }

            Debug.Log($"Managers.Game.CurPlayerData.MoveSpeed : {Managers.Game.PlayerData.MoveSpeed}");
        }

        if (Input.GetKeyDown(KeyCode.F6))
        {
            GameObject monsters = GameObject.Find("Monsters");
            if (monsters != null) monsters.gameObject.SetActive(false);
            GameObject pillars = GameObject.Find("Pillars");
            if (pillars != null) pillars.gameObject.SetActive(false);
        }
        if (Input.GetKeyDown(KeyCode.F7))
        {
            if (Managers.Game.PlayerData.CurSword != Define.EQUIP_SOWRD_FIRST)
                Managers.Game.SwapEquip(Define.EQUIP_SOWRD_FIRST);
            else
                Managers.Game.SwapEquip(Define.EQUIP_SOWRD_FIRST + 1);

            Refresh();
            //Managers.Game.SaveGame();
        }
        if (Input.GetKeyDown(KeyCode.F8))
        {
            Debug.Log("move count : " + PlayerPrefs.GetInt("MOVECOUNT"));
            Debug.Log("death count : " + PlayerPrefs.GetInt("DEATHCOUNT"));
            Debug.Log("paly time : " + _playTime);
        }
        #endregion
#endif
    }

    /// <summary>
    /// 맵 위 툴팁(몬스터·아이템 정보)을 세워 둬도 되는가 — 맵 위 숫자와 같은 때에(ForecastOverlay.MapInView), 팝업 스택
    /// 밖의 워프 창이 맵을 가리지 않을 때. 툴팁은 이것이 거짓이 되면 스스로 닫힌다: 몬스터에 마우스를 올린 채 Esc 를
    /// 누르거나 싸우면 설명이 메뉴 단추 사이와 전투창 뒤에 남아 있었다. 덮개가 걷히면 ShowInfo 가 다시 띄운다.
    /// 인벤토리 위에서는 선다 — 오른쪽 판이라 맵 왼쪽이 보이고 그동안도 걷는다. 칼을 갈아 끼우며 비용을 견주는
    /// 자리인데 맵 위 숫자는 창 밑에서 숨으니, 그때 예측을 보는 곳은 툴팁뿐이다.
    /// ponytail: 판 위에서도 그 밑의 몬스터를 짚는다(커서도 돋보기가 된다) — 예전과 같다. 툴팁 캔버스(0)가 판(10~)
    /// 밑이라 판의 클릭은 막지 않는다. 거슬리면 판(Inventory_Frame) 안의 마우스를 뺀다.
    /// 패드로 하면 커서 밑이 아니라 주인공이 바라보는 옆 칸을 가리킨다(Pointed) — 패드로는 물약 회복량·넘침·룬 값을 볼 길이 없었다.
    /// </summary>
    public static bool CanShowTooltip() => MapFree();

    static readonly Collider[] s_pointed = new Collider[8];
    const int PadPointMask = (1 << (int)Define.Layer.Monster) | (1 << (int)Define.Layer.CItem);

    /// <summary>툴팁이 가리키는 것. 마우스면 커서 밑(광선, mask), 패드면 주인공이 바라보는 옆 칸에 선 몬스터·아이템(칸을 겹쳐 본다 —
    /// 카메라 광선은 가운데 선 주인공·키 큰 몬스터 콜라이더에 가린다). screen 은 툴팁을 붙일 화면 자리.</summary>
    public static bool Pointed(int mask, out Collider collider, out Vector3 screen)
    {
        collider = null;
        screen = Input.mousePosition;
        Camera cam = Camera.main;
        if (cam == null)
            return false;
        if (GameKeys.UsingPad == false)
        {
            if (Physics.Raycast(cam.ScreenPointToRay(Input.mousePosition), out RaycastHit hit, 1000.0f, mask) == false)
                return false;
            collider = hit.collider;
            return true;
        }
        PlayerController player = Managers.Game.Player;
        Vector3? cell = player != null ? player.FacingCell() : null;
        if (cell == null)
            return false;
        int count = Physics.OverlapBoxNonAlloc(cell.Value + Vector3.up * 0.5f, new Vector3(0.1f, 0.5f, 0.1f), s_pointed,
            Quaternion.identity, PadPointMask);
        for (int i = 0; i < count && collider == null; i++)
            if (s_pointed[i] != null && s_pointed[i].gameObject.activeInHierarchy && RootInCell(s_pointed[i], cell.Value))
                collider = s_pointed[i];
        screen = cam.WorldToScreenPoint(cell.Value);
        return collider != null;
    }

    /// <summary>패드로 가리킬 때 툴팁이 함께 비켜야 하는 주인공까지의 가로 거리(화면 픽셀, 왼쪽이 음수). fromCenterX 는 가리키는 자리(화면 가운데에서).
    /// 마우스면 0 이다 — 창은 커서 옆에 뜨고 주인공이 어디 있든 상관없다. 걷는 중이면 몸이 지금 있는 자리로 잰다(_cellPos 는 이미 다음 칸이다).
    /// 카메라가 따라오면 몸은 화면의 그 자리에 남는다.</summary>
    public static float PadKeepX(float fromCenterX)
    {
        if (GameKeys.UsingPad == false)
            return 0f;
        Camera cam = Camera.main;
        PlayerController player = Managers.Game.Player;
        if (cam == null || player == null)
            return 0f;
        return cam.WorldToScreenPoint(player.transform.position).x - Screen.width / 2 - fromCenterX;
    }

    // 소비 아이템 콜라이더는 제 칸보다 북쪽으로 0.096 밀려 있어(PlayerController.InNextCell 과 같은 까닭) 남쪽 옆 칸을 보면 그 아래 칸의
    // 물약이 걸렸다 — 몬스터를 옆에서 봐도 그 밑 물약 설명이 떴다. 소비 아이템은 뿌리가 그 칸에 있을 때만 가리킨다.
    static bool RootInCell(Collider c, Vector3 cell)
    {
        if (c.gameObject.layer != (int)Define.Layer.CItem)
            return true;
        ConsumableItem item = Util.Find<ConsumableItem>(c.gameObject);
        if (item == null)
            return true;
        Vector3 d = item.transform.position - cell;
        return Mathf.Abs(d.x) < Define.TILE_SIZE * 0.5f && Mathf.Abs(d.z) < Define.TILE_SIZE * 0.5f;
    }

    /// <summary>맵 위 숫자가 보이고 워프 창이 맵을 덮지 않았다 — 툴팁의 조건에서 장치만 뺀 것. 클릭 걷기(PlayerController)가 쓴다:
    /// 덱의 트랙패드로 누른 걸음이 오른쪽 스틱 줌(패드) 한 번에 끊기면 안 된다.</summary>
    public static bool MapFree() =>
        ForecastOverlay.MapInView(besideInventory: true) && (WarpUI.Instance == null || WarpUI.Instance.IsOpen == false);

    void ShowInfo()
    {
        if (isOpenInfoPopup || CanShowTooltip() == false)
            return;
        // 완주 영상을 찍는 동안(읽는 속도)은 띄우지 않는다 — 에디터의 마우스가 우연히 놓인 자리의 몬스터 설명이 영상에 떴다(11-28 예행 13:15).
        if (StoryUI.ReadPace)
            return;

        if (Pointed(_mask, out Collider pointed, out Vector3 at))
        {
            // 마우스는 커서가 돋보기일 때만(CursorManager 가 같은 광선으로 정한다). 패드는 바라보는 칸이면 된다.
            bool aimed = GameKeys.UsingPad || (Managers.Cursor != null && Managers.Cursor._cursor == CursorType.Search);   // 에디터에서 타이틀 없이 GameScene 을 열면 커서가 없다
            if (pointed.gameObject.layer == (int)Define.Layer.Monster && aimed)
            {
                // 콜라이더가 붙은 오브젝트에 컴포넌트가 없을 수 있다(생성된 층의
                // 몬스터가 그렇다). 문에서 겪은 것과 같은 문제라 같은 방식으로 찾는다.
                MonsterController monster = Util.Find<MonsterController>(pointed.gameObject);
                if (monster == null)
                    return;

                int id = monster.id;

                UI_MonsterInfo monsterInfo = Managers.UI.MakeSubItem<UI_MonsterInfo>(monster.transform);
                Vector3 monsterInfoPos = monsterInfo.gameObject.transform.position;

                isOpenInfoPopup = true;
                monsterInfo.Position = Util.ScreenToWorldCood(at);

            }
            else if (pointed.gameObject.layer == (int)Define.Layer.CItem && aimed)
            {
                ConsumableItem cItem = Util.Find<ConsumableItem>(pointed.gameObject);
                if (cItem == null)
                    return;

                UI_CItemInfo cItemInfo = Managers.UI.MakeSubItem<UI_CItemInfo>(cItem.transform);
                isOpenInfoPopup = true;
                cItemInfo.Position = Util.ScreenToWorldCood(at);

            }
        }
    }

    /// <summary>
    /// 게임 화면의 Esc 는 여기 한 곳에서만 받는다. 맨 위 창에게 먼저 묻고(UI_Popup.OnEscape),
    /// 창이 쓰지 않으면 메뉴를 연다. 창을 대신 걷어내지 않는다 — 가이드·대화·보스방 확인·게임오버 창이
    /// 잠금 플래그를 켠 채 사라져 플레이어가 굳었던 것이 그 때문이다.
    /// </summary>
    void OnClickESC()
    {
        if (GameKeys.Down(KeyCode.Escape) == false)
            return;
        // 죽는 연출이 도는 중이다. 게임오버 창을 걷으면 되살리는 코루틴이 같이 죽는다. 그 위에 뜬 전투 안내
        // (첫 전투에서 죽었다)만은 다른 때처럼 Esc 로 닫는다 — 게임오버 창은 같은 프레임의 키를 받지 않는다.
        if (Managers.Game.IsPlayerDead)
        {
            if (Managers.UI.TopPopup is UI_GuidePopup)
                Managers.UI.EscapeTopPopup();
            return;
        }
        // 워프 창은 팝업 스택 밖의 창이다. 떠 있으면 그것부터 닫는다.
        if (WarpUI.Instance != null && WarpUI.Instance.IsOpen)
        {
            WarpUI.Instance.Close();
            return;
        }
        if (Managers.UI.EscapeTopPopup())
            return;
        TryOpenMenu();
    }

    /// <summary>
    /// 게임 화면 위에 새 창(도감·워프)을 열어도 되는가. 흐름이 캐릭터를 쥐고 있거나(전투·연출·대화·문·계단·
    /// 레버·입력 잠금·전투 직전 관문) 다른 창이 떠 있으면 안 된다 — 저절로 사라지는 층·보스 이름은 괜찮다.
    /// 메뉴(TryOpenMenu)와 달리 전투창 위에서는 열지 않는다.
    /// </summary>
    public static bool CanOpenPanel()
    {
        GameManager g = Managers.Game;
        if (g == null || g.Player == null || g.GameScene == null || g.IsPlayerDead || FightGate.Pending || Managers.UI.IsPaused)
            return false;
        if (g.OnBattle || g.OnDirect || g.OnConversation || g.OnFade || g.OnInteract || g.OnLever || g.OnInputLock)
            return false;
        UI_Popup top = Managers.UI.TopPopup;
        return top == null || top is UI_StageNamePopup || top is UI_BossNamePopup;
    }

    // M 은 도감을 열고 닫는다(UI_MonsterManualPopup 이 계약·열 수 있는가를 본다). V 는 맵 위 숫자를 끄고 켠다.
    // I 는 인벤토리를 열고 닫는다(HUD 가방 단추와 같다 — 단추는 계약 뒤에만 있다). 패드는 Y 라 전투에서는 스킬이다.
    // 계약 뒤 처음으로 손이 비면 두 키를 한 번 알려 준다 — 자동 플레이 중에는 알리지 않고 다음으로 미룬다.
    void OnForecastKeys()
    {
        if (GameKeys.Down(KeyCode.M))
            UI_MonsterManualPopup.Toggle();
        else if (GameKeys.Down(KeyCode.V) && Managers.Game.PlayerData.IsContractedSword && CanOpenPanel())
        {
            GameSettings.ShowForecast = !GameSettings.ShowForecast;
            PlayLog.ForecastToggled();
            ShowHint(Managers.GetString(GameSettings.ShowForecast ? ForecastUI.ForecastOn : ForecastUI.ForecastOff), 1.5f);
        }
        // 전투 중에는 아니다 — 패드 Y 는 I(가방)이자 2(철벽)라, 가방을 연 채 싸움에 들어가 철벽을 쓰면 같은 프레임에 가방이 닫혔다(11-21 리뷰).
        else if (GameKeys.Down(KeyCode.I) && Managers.Game.PlayerData.IsContractedSword && Managers.Game.OnBattle == false
                 && (Managers.UI.FindPopup<UI_InvenPopup>() != null || CanOpenPanel()))
            OnClickMainUIInventoryAImage();

        // 숫자 수업(계약 직후에 이어 붙는다)을 본 뒤에 — 그 대사 도중에 끄고 이어 하면 수업이 다시 뜨는데(StoryDirector.OnSceneLoaded),
        // 이 안내가 먼저 뜨면 수업이 HUD 를 가린 사이 6초가 지나가 버렸다.
        if (_keysHintShown == false && GameEvents.IsAutoPlaying == false
            && Managers.Game.PlayerData.IsContractedSword && StoryDirector.MechanicSeen(StoryMechanic.Forecast)
            && CanOpenPanel() && Managers.UI.TopPopup == null)
        {
            _keysHintShown = true;
            PlayerPrefs.SetInt(KeysHintPref, 1);
            ShowHint(PromptText.Get(ForecastUI.HintKeys), 6f);
        }
        else if (_clickHintShown == false && _keysHintShown && GameEvents.IsAutoPlaying == false && GameKeys.UsingPad == false
            && Managers.Game.PlayerData.CurStageid >= 4 && CanOpenPanel() && Managers.UI.TopPopup == null
            && (_hint == null || _hint.gameObject.activeSelf == false))
        {
            _clickHintShown = true;
            PlayerPrefs.SetInt(ClickHintPref, 1);
            ShowHint(Managers.GetString(ClickHintText), 6f);
        }

        // 알림은 막지 않고 떠 있다가 스스로 옅어진다. 멈춘 시간(메뉴)에도 흐르게 실시간으로 잰다.
        // 띄운 뒤에 장치가 바뀌면 걷는다 — "M: 도감" 이나 "바닥을 누르면" 이 패드를 잡은 사람 앞에 6초 남았다.
        if (_hint != null && _hint.gameObject.activeSelf)
        {
            if (_hintDevice != GameKeys.DeviceVersion)
                _hintUntil = 0f;
            float left = _hintUntil - Time.unscaledTime;
            _hint.alpha = Mathf.Clamp01(left / HintFade);
            if (left <= 0f)
                _hint.gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// 메뉴를 연다(시간이 멈춘다). 창이 떠 있으면 저절로 사라지는 창(전투창·층 이름·보스 이름) 위에서만
    /// 연다 — 가이드·대화·확인 창은 제 손으로 닫혀야 잠금이 풀린다. 연출·문·계단·레버처럼 흐름이
    /// 캐릭터를 쥐고 있을 때도 열지 않는다. 그 사이에 씬을 다시 올리면 도는 중이던 연출이 옛 씬을 만진다.
    /// </summary>
    public bool TryOpenMenu()
    {
        GameManager g = Managers.Game;
        // 되살아나는 중(죽음 창이 체크포인트를 읽고 씬을 다시 세운다)에 열면 옛 씬과 같이 부서져, 창을 내린 채인데 새 층이 멈추지 않았다.
        if (isOpenMenuPopup || g.IsPlayerDead || FightGate.Pending || GameEvents.RespawnPending)
            return false;
        if (g.OnDirect || g.OnConversation || g.OnFade || g.OnInteract || g.OnLever || g.OnInputLock)
            return false;

        UI_Popup top = Managers.UI.TopPopup;
        // 전투 중이면 전투창 위에서만. 전투창이 뜨기 전(화면을 찍는 한 프레임, 보스 등장 연출)에 열면
        // 전투창이 메뉴 위로 올라온다.
        if (g.OnBattle)
        {
            if ((top is UI_BattlePopup) == false)
                return false;
        }
        else if (top != null && (top is UI_StageNamePopup || top is UI_BossNamePopup) == false)
        {
            return false;
        }

        Managers.UI.ShowPopupUI<UI_MenuPopup>();
        return true;
    }

    /// <summary>
    /// �������� �÷��̾� ������ �����ϴ� �Լ�
    /// �÷��̾� ������ �߰��Ǹ� ���Լ� ���� �߰��Ǿ����.
    /// </summary>
    public void SetPlayerInfo()
    {
        //GetText((int)Texts.PlayerNameText).text = "PlayerName";
        GetText((int)Texts.PlayerHPText).text = $"{Managers.Game.PlayerData.CurHP} / {Managers.Game.PlayerData.MaxHP}";
        GetText((int)Texts.PlayerAttackText).text = $"{Managers.Game.PlayerData.Attack}";
        GetText((int)Texts.PlayerDefenseText).text = $"{Managers.Game.PlayerData.Defence}";

        float textWidth = GetText((int)Texts.PlayerHPText).preferredWidth;

        // 이미지의 RectTransform 가져오기
        RectTransform imageRect = GetImage((int)Images.MainUIStatusHPImage).GetComponent<RectTransform>();
        // 이미지의 가로 크기를 텍스트 너비 + 여백으로 설정
        imageRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, textWidth + 30f);

        RefreshCombatState();
        RefreshLedgerHud();
    }

    /// <summary>
    /// 공격·방어 칸 위에 한 줄씩: "치명까지 N" 과 "방패 준비". 둘 다 전투가 끝나도 이어져서 다음 싸움의 값을
    /// 바꾸는데(BattleForecast), 예전에는 어디에도 보이지 않았다. 프리팹을 건드리지 않고 칸 옆에 글자만 세운다.
    /// </summary>
    void BuildCombatState()
    {
        _critText = CombatLabel(GetText((int)Texts.PlayerAttackText), "CritCountText");
        _guardText = CombatLabel(GetText((int)Texts.PlayerDefenseText), "GuardReadyText");
        _guardText.color = new Color32(140, 205, 255, 255);
        BuildSkillRow();
    }

    // 능력치 칸(왼쪽 아래 기준, 2배 그림) 바로 위, 칸 폭 안에 맞춘다 — 옆 칸 위의 글자와 겹치지 않게.
    // 메뉴가 PlayerInfo 를 가리면 같이 가려진다.
    static TMP_Text CombatLabel(TMP_Text value, string name)
    {
        RectTransform box = (RectTransform)value.transform.parent;
        Vector2 size = new Vector2(box.rect.width * box.localScale.x, box.rect.height * box.localScale.y);
        TextMeshProUGUI label = CodeUI.NewText(box.parent, name, CodeUI.NumberFont, 20f, Color.white, TextAlignmentOptions.BottomLeft);
        label.fontSharedMaterial = CodeUI.Outlined(label.font, 0.25f);
        CodeUI.Place(label.rectTransform, Vector2.zero, Vector2.zero,
            box.anchoredPosition + new Vector2(2f, size.y + 2f), new Vector2(size.x, 28f));
        return CodeUI.Fit(label, 12f);
    }

    // 체력 칸 바로 위에 룬 돌판 셋(2배 — 1배는 덱에서 점 몇 개였다. 그려진 몸이 32칸 중 23칸이라 빈 둘레만큼 겹쳐 놓는다). 12-04 오너가 전투창 스킬 칸을 룬 돌판으로 정해 HUD 의 "강타 철벽 흡혈" 글자도 같은 그림으로 맞췄다.
    // 반짝이지 않는다(HUD 가 늘 깜박이면 시끄럽다) — 쓴 것만 어둡다. 그림이 없으면 칸이 비어 있을 뿐이다.
    void BuildSkillRow()
    {
        RectTransform box = (RectTransform)GetText((int)Texts.PlayerHPText).transform.parent;
        Vector2 size = new Vector2(box.rect.width * box.localScale.x, box.rect.height * box.localScale.y);
        const float Icon = 64f, Step = 48f, Sink = 6f;     // Sink: 돌판 아래 빈 줄(2배 4칸)만큼 칸 쪽으로 내린다
        _skillRow = CodeUI.Place(CodeUI.NewRect(box.parent, "SkillsLeft"), Vector2.zero, Vector2.zero,
            box.anchoredPosition + new Vector2(-4f, size.y - Sink), new Vector2(Step * (BattleSkills.Count - 1) + Icon, Icon));
        _skillIcons = new Image[BattleSkills.Count];
        for (int i = 0; i < BattleSkills.Count; i++)
        {
            Sprite[] frames = UI_BattlePopup.RuneFrames(i);
            Image icon = CodeUI.NewImage(_skillRow, $"Skill{i + 1}", frames?[0], Color.white);
            icon.raycastTarget = false;
            icon.enabled = frames != null;
            CodeUI.Place(icon.rectTransform, Vector2.zero, Vector2.zero, new Vector2(i * Step, 0f), new Vector2(Icon, Icon));
            _skillIcons[i] = icon;
        }
    }

    static Rect WorldRect(RectTransform rect)
    {
        var corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
    }

    void RefreshCombatState()
    {
        if (_critText == null)
            return;

        // 둘 다 마검의 눈이 보는 값이다 — 계약 전에는 다른 예측(맵 위 숫자·도감)처럼 숨긴다. 치명 이야기도 계약 뒤의 장면이다.
        bool eye = Managers.Game.PlayerData.IsContractedSword;

        // 1 이면 다음 한 대가 치명타다. 암살(치명만 맞는다)·불사(치명이 아니면 20%)를 앞두고 보는 숫자다.
        int crit = eye ? ForecastUI.HitsToCrit() : 0;
        _critText.gameObject.SetActive(crit > 0);
        if (crit > 0)
        {
            _critText.text = string.Format(Managers.GetString(ForecastUI.CritIn), crit);
            _critText.color = crit == 1 ? new Color32(255, 216, 74, 255) : new Color32(230, 230, 236, 255);
        }

        bool guard = eye && Managers.Game.PlayerData.IsDefence;
        _guardText.gameObject.SetActive(guard);
        if (guard)
            _guardText.text = Managers.GetString(ForecastUI.GuardUp);

        // 이 층에 남은 스킬. 전투창에서만 보이면 "이 층의 어느 싸움에 쓸까" 를 싸우기 전에 셀 수 없다.
        bool skills = BattleSkills.Unlocked;
        _skillRow.gameObject.SetActive(skills);
        if (skills)
        {
            for (int i = 0; i < _skillIcons.Length; i++)
                _skillIcons[i].color = BattleSkills.IsUsed(i) ? UI_BattlePopup.UsedTint : Color.white;
        }
    }

    /// <summary>
    /// 층 이름 밑에 마검의 배부름 — 지금 레벨과 이 층의 기준 레벨(ParLevelIn, 정답 경로가 이 층에 들어설 때의 레벨).
    /// 90층부터는 새벽 결말의 문턱(StoryDirector.DawnLevel)을 한 줄 더 — 숨은 조건이던 것을 보인다.
    /// 탑의 법이면 층 이름 옆에 작은 표시. 층 이름과 같은 자리(형제)에 두어 로딩 삽화(마지막 형제)가 같이 덮는다.
    /// </summary>
    void BuildLedgerHud()
    {
        Transform mapName = GetText((int)Texts.MainUIMapNameText).transform.parent;     // MainUIMapNameBG — 왼쪽 위, 504x84
        _fullnessText = HudLine(mapName, "FullnessText", CodeUI.NumberFont, 24f, new Vector2(24f, -92f), new Vector2(620f, 64f));
        // 판 밖 바닥 위에 선다 — 이야기 글꼴(Silver)은 획이 가늘어 밝은 층에서 묻혔다. 바로 밑 배부름 줄과 같은 숫자 글꼴·테두리로.
        _towerBadge = HudLine(mapName, "TowerBadge", CodeUI.NumberFont, 24f, new Vector2(516f, -24f), new Vector2(280f, 40f));
        _towerBadge.color = new Color32(255, 128, 104, 255);
    }

    static readonly Vector3[] s_corners = new Vector3[4];

    /// <summary>
    /// 왼쪽 위 HUD(층 이름 판, 그 밑 배부름 줄)가 차지하는 화면 자리 — 위에서 아래 순서. 맵 위 예측 숫자가 그 글자에 얹히지 않게
    /// 비키는 데 쓴다(ForecastOverlay). 배부름 줄은 틀(620)이 아니라 실제로 찍힌 글자만큼만 센다.
    /// </summary>
    public int TopLeftHud(Rect[] into)
    {
        int n = 0;
        RectTransform name = GetText((int)Texts.MainUIMapNameText).transform.parent as RectTransform;
        if (name != null && name.gameObject.activeInHierarchy)
        {
            name.GetWorldCorners(s_corners);
            into[n++] = Rect.MinMaxRect(s_corners[0].x, s_corners[0].y, s_corners[2].x, s_corners[2].y);
        }
        if (_fullnessText != null && _fullnessText.gameObject.activeInHierarchy && string.IsNullOrEmpty(_fullnessText.text) == false)
        {
            _fullnessText.rectTransform.GetWorldCorners(s_corners);     // [1] = 왼쪽 위 (글은 TopLeft 정렬)
            float k = _fullnessText.rectTransform.lossyScale.x;
            into[n++] = Rect.MinMaxRect(s_corners[1].x, s_corners[1].y - _fullnessText.renderedHeight * k,
                                        s_corners[1].x + _fullnessText.renderedWidth * k, s_corners[1].y);
        }
        return n;
    }

    /// <summary>
    /// 화면 옆 HUD 가 차지하는 화면 자리 — 왼쪽 열쇠 칸(켜진 것만 묶어서 하나), 오른쪽 아래 워프·마검·가방 단추와 오른쪽 위 설정 단추(켜진 것마다).
    /// 맵 위 예측 숫자가 그 뒤에 가리지 않게 비키는 데 쓴다(ForecastOverlay). into 는 다섯 이상.
    /// </summary>
    public int SideHud(Rect[] into)
    {
        int n = 0;
        Rect keys = default;
        bool any = false;
        for (int id = (int)GameObjects.GreenKey; id <= (int)GameObjects.RedKey; id++)
        {
            GameObject slot = GetObject(id);
            if (slot == null || slot.activeInHierarchy == false || slot.transform is RectTransform == false)
                continue;
            Rect r = ScreenRect((RectTransform)slot.transform);
            keys = any ? Rect.MinMaxRect(Mathf.Min(keys.xMin, r.xMin), Mathf.Min(keys.yMin, r.yMin), Mathf.Max(keys.xMax, r.xMax), Mathf.Max(keys.yMax, r.yMax)) : r;
            any = true;
        }
        if (any && n < into.Length)
            into[n++] = keys;
        // 단추는 보통 그림(A)과 눌린 그림(B)이 같은 자리에 번갈아 켜진다.
        n = AddButton(into, n, Images.MainUIWarpAImage, Images.MainUIWarpBImage);
        n = AddButton(into, n, Images.MainUISwordAImage, Images.MainUISwordBImage);
        n = AddButton(into, n, Images.MainUIInventoryAImage, Images.MainUIInventoryBImage);
        n = AddButton(into, n, Images.MainUIOptionAImage, Images.MainUIOptionBImage);     // 오른쪽 위 설정 단추
        return n;
    }

    /// <summary>
    /// 화면 왼쪽 아래 HUD 의 글자(레벨, "치명까지", 방패 준비)와 남은 스킬 룬 돌판 줄(12-04 — 글자에서 그림으로)이 실제로 찍힌 화면 자리 — 켜진 것마다. 맵 위 예측 숫자가
    /// 그 글자에 얹히지 않게 위로 비키는 데 쓴다(ForecastOverlay). into 는 넷 이상.
    /// </summary>
    public int BottomHud(Rect[] into)
    {
        int n = 0;
        n = AddText(into, n, GetText((int)Texts.PlayerLevelText));
        n = AddText(into, n, _critText);
        n = AddText(into, n, _guardText);
        if (_skillRow != null && _skillRow.gameObject.activeInHierarchy && n < into.Length)
            into[n++] = WorldRect(_skillRow);
        return n;
    }

    static int AddText(Rect[] into, int n, TMP_Text text)
    {
        if (text == null || text.gameObject.activeInHierarchy == false || string.IsNullOrEmpty(text.text) || n >= into.Length)
            return n;
        if (text.textInfo == null || text.textInfo.characterCount == 0)
            return n;
        Bounds b = text.textBounds;     // 틀이 아니라 찍힌 글자만큼(로컬)
        Vector3 lo = text.transform.TransformPoint(b.min), hi = text.transform.TransformPoint(b.max);
        Rect r = Rect.MinMaxRect(Mathf.Min(lo.x, hi.x), Mathf.Min(lo.y, hi.y), Mathf.Max(lo.x, hi.x), Mathf.Max(lo.y, hi.y));
        // 메시가 아직 안 짜인 글은 헛값을 준다 — 화면보다 큰 상자면 버린다(모든 숫자를 밀어 올린다).
        if (r.width <= 0f || r.height <= 0f || r.width > Screen.width || r.height > Screen.height)
            return n;
        into[n++] = r;
        return n;
    }

    int AddButton(Rect[] into, int n, Images a, Images b)
    {
        Image image = GetImage((int)a);
        if (image == null || image.gameObject.activeInHierarchy == false)
            image = GetImage((int)b);
        if (image != null && image.gameObject.activeInHierarchy && n < into.Length)
            into[n++] = ScreenRect(image.rectTransform);
        return n;
    }

    static Rect ScreenRect(RectTransform rt)
    {
        rt.GetWorldCorners(s_corners);
        return Rect.MinMaxRect(s_corners[0].x, s_corners[0].y, s_corners[2].x, s_corners[2].y);
    }

    static TMP_Text HudLine(Transform after, string name, TMP_FontAsset font, float size, Vector2 pos, Vector2 box)
    {
        TextMeshProUGUI text = CodeUI.NewText(after.parent, name, font, size, Color.white, TextAlignmentOptions.TopLeft);
        text.rectTransform.SetSiblingIndex(after.GetSiblingIndex() + 1);
        text.fontSharedMaterial = CodeUI.Outlined(text.font, 0.25f);
        CodeUI.Place(text.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), pos, box);
        return CodeUI.Fit(text, size * 0.5f);
    }

    // 계약 전(마검의 눈이 없다)과 기준이 없는 층(1~4층, ParLevelIn 0)에는 숨긴다.
    void RefreshLedgerHud()
    {
        if (_fullnessText == null)
            return;
        GameManager.CurPlayerData p = Managers.Game.PlayerData;
        bool tower = p.Mode == GameMode.Tower;
        _towerBadge.gameObject.SetActive(tower);
        if (tower)
            _towerBadge.text = Managers.GetString(TowerText);

        Data.StageInfoData info;
        int par = p.IsContractedSword && Managers.Data.StageInfoDic.TryGetValue(p.CurStageid, out info) ? info.ParLevelIn : 0;
        _fullnessText.gameObject.SetActive(par > 0);
        if (par <= 0)
            return;

        // 기준보다 앞서면 초록, 한 레벨 뒤면 노랑, 그보다 뒤면 주황 — 맵 위 숫자와 같은 눈금색.
        int diff = p.Level - par;
        _fullnessText.color = diff >= 0 ? ForecastUI.Safe : diff == -1 ? ForecastUI.Caution : ForecastUI.Danger;
        string text = string.Format(Managers.GetString(FullnessText), p.Level, par, diff.ToString("+0;-0;+0"));
        if (p.CurStageid + 1 >= 90)
        {
            string gate = p.Level >= StoryDirector.DawnLevel ? "#F0D28A" : "#E6E6EC";   // 배가 찼으면 금빛
            text += $"\n<color={gate}>{string.Format(Managers.GetString(ThroneText), StoryDirector.DawnLevel)}</color>";
        }
        _fullnessText.text = text;
    }

    /// <summary>
    /// 막지 않는 알림 한 줄. 화면 위쪽 가운데에 잠깐 떠 있다가 옅어진다(OnForecastKeys 가 옅게 한다).
    /// 틀은 인벤토리 칸 그림을 빌린다 — 없으면 반투명 검정.
    /// </summary>
    void ShowHint(string message, float seconds)
    {
        if (_hint == null)
        {
            Sprite frame = CodeUI.PrefabSprite("UI_InvenPopup", "Inventory_Popup32");
            Image box = CodeUI.NewImage(transform, "ForecastHint", frame, frame != null ? Color.white : new Color(0f, 0f, 0f, 0.7f), true);
            CodeUI.Place(box.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(700f, 64f));
            _hint = box.gameObject.AddComponent<CanvasGroup>();
            _hint.blocksRaycasts = false;
            _hintText = CodeUI.Fit(CodeUI.NewText(box.transform, "Text", CodeUI.ProseFont, 30f, new Color32(240, 210, 138, 255),
                TextAlignmentOptions.Center), 16f);
            CodeUI.Stretch(_hintText.rectTransform);
        }

        _hintText.text = message;
        // 글 길이에 맞춰 틀을 줄인다 (자동 축소 전의 폭 기준).
        RectTransform rt = (RectTransform)_hint.transform;
        rt.sizeDelta = new Vector2(Mathf.Clamp(_hintText.GetPreferredValues(message).x + 64f, 240f, 1200f), rt.sizeDelta.y);
        _hint.alpha = 1f;
        _hint.gameObject.SetActive(true);
        // HUD 맨 위에 두되 층 그림(LoadingIllustImage — 마지막 자식이라 다 덮는다) 밑에 — 위로 올리면 계단 삽화 위에 안내가 남았다.
        Transform illust = GetImage((int)Images.LoadingIllustImage).transform;
        if (illust.parent == _hint.transform.parent)
        {
            int at = illust.GetSiblingIndex(), now = _hint.transform.GetSiblingIndex();
            _hint.transform.SetSiblingIndex(now < at ? at - 1 : at);    // 바로 밑(앞에서 빠지면 한 칸씩 당겨진다)
        }
        else
            _hint.transform.SetAsLastSibling();
        _hintUntil = Time.unscaledTime + seconds;
        _hintDevice = GameKeys.DeviceVersion;
    }

    public void OnClickMainUIInventoryAImage()
    {
        // 열려 있으면 그 창을 닫는다. 예전에는 맨 위 창을 걷었다 — 인벤토리가 맨 위가 아니면 엉뚱한 창이 닫혔다.
        UI_InvenPopup inven = Managers.UI.FindPopup<UI_InvenPopup>();
        if (inven == null)
            Managers.UI.ShowPopupUI<UI_InvenPopup>();
        else
            inven.ClosePopupUI();
    }

    /// <summary>
    /// 스폰 포인트는 GenerateMap 이 태그로 긁어 담는다. 아직 안 담겼으면
    /// 담길 때까지 몇 초 기다렸다 옮긴다. 못 옮기면 플레이어가 던전 밖
    /// 원점에 선 채로 게임이 시작되지 않는다.
    /// </summary>
    System.Collections.IEnumerator CoPlaceAtSpawnWhenReady()
    {
        for (int i = 0; i < 300; i++)
        {
            if (Managers.Game.SpawnPoints != null && Managers.Game.SpawnPoints.Length > 0
                && Managers.Game.SpawnPoints[0] != null && Managers.Game.Player != null)
            {
                Managers.Game.Player.SetPlayerPosition(Managers.Game.SpawnPoints[0].position);
                Debug.Log("[GameScene] 스폰 포인트가 생겨 플레이어를 옮겼다");
                yield break;
            }
            yield return null;
        }
        Debug.LogError("[GameScene] 스폰 포인트를 끝내 못 찾았다");
    }

    public void OffUIInventory()
    {
        GetImage((int)Images.MainUIInventoryAImage).gameObject.SetActive(false);
        GetImage((int)Images.MainUIInventoryBImage).gameObject.SetActive(false);
    }

    public void OnUIInventory()
    {
        PlayerPrefs.SetInt("ISOPENINVENUI", 1);
        GetImage((int)Images.MainUIInventoryAImage).gameObject.SetActive(true);
        GetImage((int)Images.MainUIInventoryBImage).gameObject.SetActive(false);
    }

    public void OffUISword()
    {
        GetImage((int)Images.MainUISwordAImage).gameObject.SetActive(false);
        GetImage((int)Images.MainUISwordBImage).gameObject.SetActive(false);
    }

    /// <summary>워프 버튼은 워프석 반지를 끼고 있을 때만 보인다.</summary>
    public void RefreshWarpButton()
    {
        bool on = EquipUtility.WarpUnlocked;
        GetImage((int)Images.MainUIWarpAImage).gameObject.SetActive(on);
        if (on == false)
            GetImage((int)Images.MainUIWarpBImage).gameObject.SetActive(false);
    }

    /// <summary>인벤토리 단추는 계약 뒤에만 보인다. 계약 여부는 체크포인트마다 PlayerData 에 실린다 — 예전의
    /// ISOPENINVENUI 는 계약 연출이 체크포인트를 쓴 "뒤" 에야 1 이 돼서, 계약 직후 죽거나 불러오면 0 이 되살아나
    /// 단추가 판 끝까지 사라졌다(단축키도 없어 능력치·장비를 다시 볼 길이 없었다).</summary>
    public void RefreshInventoryButton()
    {
        bool on = Managers.Game.PlayerData.IsContractedSword;
        GetImage((int)Images.MainUIInventoryAImage).gameObject.SetActive(on);
        if (on == false)
            GetImage((int)Images.MainUIInventoryBImage).gameObject.SetActive(false);
    }

    /// <summary>마검 단추(몬스터 도감)는 계약 뒤에만 보인다 — 도감은 마검의 눈이다.</summary>
    public void RefreshSwordButton()
    {
        bool on = Managers.Game.PlayerData.IsContractedSword;
        GetImage((int)Images.MainUISwordAImage).gameObject.SetActive(on);
        if (on == false)
            GetImage((int)Images.MainUISwordBImage).gameObject.SetActive(false);
    }

    public void OffUIWarp()
    {
        GetImage((int)Images.MainUIWarpAImage).gameObject.SetActive(false);
        GetImage((int)Images.MainUIWarpBImage).gameObject.SetActive(false);
    }

    public void OffUI()
    {
        OffUIInventory();
        OffUISword();
        OffUIWarp();
    }

    public void OnUI()
    {
        GetImage((int)Images.MainUIOptionAImage).gameObject.SetActive(true);
        GetImage((int)Images.MainUIInventoryAImage).gameObject.SetActive(true);
        GetImage((int)Images.MainUISwordAImage).gameObject.SetActive(true);
        GetImage((int)Images.MainUIWarpAImage).gameObject.SetActive(true);
    }

    // 멈춘 동안(메뉴)은 deltaTime 이 0 이라 세지 않는다.
    public void StartTimer()
    {
        _playTime += Time.deltaTime;
        Managers.Game.PlayTime = _playTime;
        if (_playTime - _playTimeFlushed >= PlayTimeFlush)
            FlushPlayTime();
    }

    void FlushPlayTime()
    {
        _playTimeFlushed = _playTime;
        PlayerPrefs.SetFloat("PLAYTIME", _playTime);
    }

    // 씬을 떠나기 전에 아직 안 적은 몇 초를 적는다.
    void OnDestroy()
    {
        FlushPlayTime();
        GameSettings.Changed -= Refresh;
        FightGate.Remove(FatalFightGuard.Ask);
    }

    /// <summary>
    /// 층을 옮길 때의 삽화 (처음 가는 층·보스방). 보통은 1.2초이고 아무 키·클릭에 곧장 어두워진다 — 곡은 건드리지 않는다.
    /// 예전에는 층마다 4~5초였고, 그동안 곡·효과음을 0 으로 내렸다가 올려서 한 판에 음악이 96번 끊겼다.
    /// chapter(새 챕터에 들어설 때: 5·21·41·61·81층)만 예전 길이(2초 밝아짐, 1~2초, 1초 어두워짐)로 곡을 낮춘다 —
    /// 곡을 되올리는 것은 부른 쪽이다(PortalController 의 FadeInBGM).
    /// 도는 동안 입력 잠금(OnInputLock)을 쥔다. 층을 옮기는 표시(OnInteract)는 부른 쪽이 쥐고 있다 — 워프가 끼어들지 않게.
    /// </summary>
    /// <param name="covered">삽화가 화면을 다 덮은 순간 한 번(챕터 경계의 맵 짓기 — 그 프레임의 멈춤이 가만히 선 그림 뒤로 숨는다).
    /// 넘겨서 다 밝아지지 않았으면 걷히기 직전에 부른다.</param>
    // 짓기가 터져도 삽화는 걷히고 입력 잠금은 풀려야 한다(코루틴이 예외로 끝나면 화면이 가려진 채 남는다).
    static void RunCovered(Action covered)
    {
        try { covered(); }
        catch (Exception e) { Debug.LogException(e); }
    }

    /// <summary>층 그림(로딩 삽화)이 화면을 덮고 있다 — 그 위에 뜨는 것(걸으며 한마디)이 비켜 설 때 본다.</summary>
    public bool IllustCovering
    {
        get
        {
            Image illust = GetImage((int)Images.LoadingIllustImage);
            return illust != null && illust.gameObject.activeInHierarchy && illust.color.a > 0.02f;
        }
    }

    public IEnumerator CoShowLoadingIllust(bool chapter = false, Action covered = null)
    {
        yield return null;
        Managers.Game.OnInputLock = true;

        Image illust = GetImage((int)Images.LoadingIllustImage);
        illust.raycastTarget = true;        // 넘기려고 누른 클릭이 밑의 HUD 단추(인벤토리 등)에 닿지 않게. 끝나면 되돌린다
        illust.color = new Color(0, 0, 0, 1);
        // 1번 그림에는 W A D 화살표가 그려져 있다 — 패드로 하는 사람에게는 2~6번만(쓰지 않는 장치의 글리프).
        illust.sprite = Managers.Resource.Load<Sprite>($"LoadingIllust{UnityEngine.Random.Range(GameKeys.UsingPad ? 2 : 1, 7)}");
        // 정수 Range(1, 2) 는 늘 1 이었다. 1~2초 사이로.
        float fadeIn = chapter ? 2f : 0.4f, hold = chapter ? UnityEngine.Random.Range(1f, 2f) : 0.4f, fadeOut = chapter ? 1f : 0.4f;

        for (float timer = 0f; timer < fadeIn + hold; timer += Time.deltaTime)
        {
            float t = Mathf.Clamp01(timer / fadeIn);
            illust.color = new Color(t, t, t, 1);
            if (chapter)
            {
                Managers.Sound.SetBGMVolume(SoundManager.ConfiguredBgmVolume - t);
                Managers.Sound.SetEffectVolume(PlayerPrefs.GetFloat("CUREFFECTSOUND", 1) * PlayerPrefs.GetFloat("SAVESOUND", 1) - t);
            }
            else if (timer > 0f && GameKeys.AnyDown)     // 계단을 밟은 그 프레임의 키는 치지 않는다
            {
                break;
            }
            if (covered != null && t >= 1f)
            {
                Action now = covered;
                covered = null;
                RunCovered(now);
            }
            yield return null;
        }
        if (covered != null)
            RunCovered(covered);

        // 지금 밝기에서 까맣게. 누르면 남은 밝기만큼 짧아진다.
        float from = illust.color.r;
        for (float timer = 0f; timer < fadeOut * from; timer += Time.deltaTime)
        {
            float t = from - timer / fadeOut;
            illust.color = new Color(t, t, t, 1);
            yield return null;
        }

        Managers.Game.OnInputLock = false;

        // 일러스트 끄기
        illust.color = new Color(1, 1, 1, 0);
        illust.raycastTarget = false;
    }

    /// <summary>
    /// 마검방 들어갈때 삽화 애니 연출
    /// </summary>
    /// <returns></returns>
    public IEnumerator CoShowMagicSwordAni()
    {
        yield return null;
        Managers.Game.OnInputLock = true;
        // 소리끄기
        //Managers.Sound.SetVolume(0);
        // 일러스트 표현
        if (Managers.Game.GameScene == null)
            yield return null;

        GetImage((int)Images.LoadingIllustImage).color = new Color(0, 0, 0, 1);
        GetImage((int)Images.LoadingIllustImage).sprite = Managers.Resource.Load<Sprite>($"ForestIllust");
        GameObject UI_LoadingIllustImage = Managers.Resource.Instantiate($"UI_LoadingIllustImage", gameObject.transform);
        UI_LoadingIllustImage.GetComponent<Image>().sprite = Managers.Resource.Load<Sprite>($"ForestIllust");

        float timer1 = 0f;
        while (timer1 < 2)
        {
            timer1 += Time.deltaTime;
            float t = Mathf.Clamp01(timer1 / 1);
            UI_LoadingIllustImage.GetComponent<Image>().color = new Color(t, t, t, 1);
            //// 소리끄기
            //Managers.Sound.SetVolume(0);
            Managers.Sound.SetBGMVolume(PlayerPrefs.GetFloat("CURBGMSOUND", 1) * PlayerPrefs.GetFloat("SAVESOUND", 1) - t);
            Managers.Sound.SetEffectVolume(PlayerPrefs.GetFloat("CUREFFECTSOUND", 1) * PlayerPrefs.GetFloat("SAVESOUND", 1) - t);

            yield return null;
        }

        GameObject go = Managers.Resource.Instantiate($"UI_LoadingIllustImage", gameObject.transform);
        go.GetComponent<Image>().sprite = Managers.Resource.Load<Sprite>($"ForestColorIllust");
        go.GetComponent<Image>().color = Color.white;

        float timer = 0f;
        float duration = 4f;
        while (timer < duration)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / duration);

            // imageA는 점점 투명해지고, imageB는 점점 불투명해짐
            SetImageAlpha(UI_LoadingIllustImage.GetComponent<Image>(), 1f - t);
            SetImageAlpha(go.GetComponent<Image>(), t);

            yield return null;
        }
        //Image image = Managers.Game.GameScene.ShowLoadingIllust(randValue);
        yield return new WaitForSeconds(1);

        timer = 0f;
        while (timer < duration / 2)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / (duration / 2));
            go.GetComponent<Image>().color = new Color(1 - t, 1 - t, 1 - t, 1);

            yield return null;
        }

        Managers.Game.OnInputLock = false;

        // 일러스트 끄기
        GetImage((int)Images.LoadingIllustImage).color = new Color(1, 1, 1, 0);
        Destroy(go);
        Destroy(UI_LoadingIllustImage);
    }

    /// <summary>
    /// Image의 색상 알파값을 설정하는 헬퍼 함수
    /// </summary>
    private void SetImageAlpha(Image img, float alpha)
    {
        if (img != null)
        {
            Color col = img.color;
            col.a = alpha;
            img.color = col;
        }
    }
}
