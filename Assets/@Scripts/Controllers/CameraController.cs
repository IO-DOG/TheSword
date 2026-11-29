using Cinemachine;
using DG.Tweening;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using static CameraController;

public class CameraController : MonoBehaviour
{ 
    public enum Exposure
    {
        Default,
        White,
        Black,
    }

    public SpriteRenderer _bg;

    // 픽셀 퍼펙트 카메라 해상도
    static readonly int[] _resolutionX = { 960, 640, 384, 320 };
    static readonly int[] _resolutionY = { 540, 360, 256, 80 };

    /// <summary>그 줌 단계에서 픽셀 퍼펙트 카메라가 고르는 정수 배율 — 화면 크기를 기준 해상도로 나눠 내린 것 중 작은 쪽.</summary>
    public static int ZoomScale(int index, int width, int height)
        => Mathf.Max(1, Mathf.Min(width / _resolutionX[index], height / _resolutionY[index]));

    /// <summary>
    /// 휠 한 칸에 갈 줌 단계 — 배율이 실제로 바뀌는 다음 단계다(없으면 제자리). 1280x720 창은 둘째·셋째 단계가 같은 2배라
    /// 휠 한 칸이 헛돌았다(11-29 — 720/256 = 2.8 이 2 로 내려간다. 설정이 내놓는 가장 작은 창이 그 크기다).
    /// ponytail: 기준 해상도 표는 그대로 둔다 — 256 을 240 으로 낮추면 720p 가 3배가 되지만 1440p·4K 의 연출 줌(셋째 단계)도 한 배씩 가까워진다.
    /// </summary>
    public static int NextZoom(int from, int dir, int width, int height)
    {
        for (int i = from + dir; 0 <= i && i < _resolutionX.Length; i += dir)
            if (ZoomScale(i, width, height) != ZoomScale(from, width, height))
                return i;
        return from;
    }

    //float _angle = 60f; // 원하는 x축 회전 각도
    [HideInInspector]
    public float _scaleMultiplier = 2f;
    float _scrollSpeed = 10f;

    GameObject confinerCollider;
    public static CinemachineTransposer _transposer;
    public static CinemachineVirtualCamera _vCam;
    CinemachineConfiner _confiner;
    BoxCollider _collider;

    float _verExtent;
    float _horzExtent;

    Vector3 _goOriginScale;
    Vector3 _playerOriginScale;

    // 메인 카메라의 픽셀 퍼펙트. 예전에는 매 프레임 두세 번씩 GetComponent 했다.
    PixelPerfectCamera _pixelPerfect;

    // 에디터는 도메인 리로드 없이 플레이를 되풀이한다 — 연출(DirectingManager·StoryDirector)이 지난 플레이의
    // 부서진 가상 카메라를 붙잡지 않게 비운다. 새 카메라의 Awake/Start 가 다시 채운다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        _transposer = null;
        _vCam = null;
    }

    private void Awake()
    {
        Managers.Game.MainCamera = this.transform.parent.GetComponent<Camera>();
        _pixelPerfect = Managers.Game.MainCamera.GetComponent<PixelPerfectCamera>();
        _vCam = GetComponent<CinemachineVirtualCamera>();
    }
    private void Start()
    {
        _scaleMultiplier = 2f;
        _vCam = GetComponent<CinemachineVirtualCamera>();
        //_vCam.Follow = Managers.Game.Player.transform;

        _transposer = _vCam.GetCinemachineComponent<CinemachineTransposer>();

        SetResolution(Managers.Game.ResolutionIdx);
        //_transposer.m_FollowOffset = new Vector3(0f, 10f, -5f);
    }

    void SetResolution(int index)
    {
        if (_pixelPerfect == null)
            return;
        _pixelPerfect.refResolutionX = _resolutionX[index];
        _pixelPerfect.refResolutionY = _resolutionY[index];
    }

    /// <summary>
    /// 연출이 끝났으면 카메라는 반드시 플레이어를 본다.
    ///
    /// 연출들이 Follow 를 보스나 기둥으로 돌려놓고 마지막에 되돌리는데,
    /// 중간에 코루틴이 죽으면 그대로 남는다. 그러면 보스를 잡고 다음 층으로
    /// 넘어가도 카메라가 플레이어를 따라가지 않고 엉뚱한 데 멈춰 있다.
    /// </summary>
    void RestoreFollowToPlayer()
    {
        if (Managers.Game.OnDirect || Managers.Game.OnBattle)
            return;
        if (_vCam == null || Managers.Game.Player == null)
            return;

        Transform player = Managers.Game.Player.transform;
        if (_vCam.Follow != player)
        {
            _vCam.Follow = player;
            _vCam.LookAt = null;
        }
    }

    private void Update()
    {
        RestoreFollowToPlayer();

        if (Managers.Game.OnStaticResolution == true)
        {
            SetResolution(2);
        }
        else if (Managers.Game.OnDirect == true) return;
        else if (Managers.UI.GetPopupCount() == 0 || (Managers.UI.StageNamePopup != null && Managers.UI.GetPopupCount() == 1))
        {
            // 패드는 오른쪽 스틱 위아래가 휠 한 칸씩이다(쥐고 있으면 되풀이).
            float scroll = Input.GetAxis("Mouse ScrollWheel") * _scrollSpeed * Time.deltaTime + GameKeys.Zoom;

            if (scroll != 0)
                Managers.Game.ResolutionIdx = NextZoom(Managers.Game.ResolutionIdx, scroll > 0 ? 1 : -1, Screen.width, Screen.height);

            SetResolution(Managers.Game.ResolutionIdx);
        }
    }

    public void SetCameraTarget(GameObject target)
    {
        GetComponent<CinemachineVirtualCamera>().Follow = target.transform;
        GetComponent<CinemachineVirtualCamera>().LookAt = null;
    }

    //public void ChangeView(float angle, GameObject go)
    //{
    //    _scaleMultiplier = 1 / Mathf.Cos(angle * Mathf.Deg2Rad);
    //    _playerOriginScale = Managers.Game.Player.transform.localScale;
    //    _goOriginScale = go.transform.localScale;

    //    if (go.GetComponent<PlayerController>() != null)
    //        go.transform.localScale = new Vector3(_playerOriginScale.x, _playerOriginScale.y * _scaleMultiplier, _playerOriginScale.z * _scaleMultiplier);
    //    else
    //        go.transform.localScale = new Vector3(_goOriginScale.x, _goOriginScale.y * _scaleMultiplier, _goOriginScale.z);
    //}

    const float TopHeadroom = 0.24f;    // 생성 층 맨 윗줄 위로 남기는 자리(바닥 거리 — 화면에서 62px. 주인공 머리 위 체력바)
    const float BossHeadroom = 0.3f;    // 보스 그림 위로 남기는 자리(머리 위 예측 숫자·층 이름)
    // 생성 층 서쪽으로 남기는 자리. 카메라가 맵 왼쪽 끝에 붙으면 맨 왼쪽 줄이 화면 왼쪽 열쇠 칸 바로 밑에 놓여, 그 줄의 몬스터·아이템이
    // (옆 칸에 선 주인공까지) 열쇠 칸 뒤에 가렸다 — 예측 숫자만 떠 있고 누구와 싸우는지 안 보였다(11-29, 11·49층 몬스터 · 17·67층 물약).
    // 열쇠 칸 오른쪽 끝까지 밀어내는 데 1080p 0.27, 덱 800p 0.31 이 든다(덱은 캔버스 0.74배에 줌은 2배라 가장 크다).
    // 줌을 가장 멀리(960x540) 당겨도 이 값으로 열쇠 칸은 안 걸친다(11-29 전수 조사 — 1080p·덱 800p, 1,312개 2,330자리 열쇠 칸 가림 0).
    // 그 줌에서 남는 것은 왼쪽 위 글자(층 이름 판·배부름 줄) 밑에 맨 윗줄 아이템이 두세 할 걸치는 세 곳뿐이다(1080p 26·81·92층, 알아볼 수 있다).
    // ponytail: 줌마다 다시 계산하지 않는다 — 그 셋을 없애려면 위 여유가 109px(지금의 2.3배)이라 가장 먼 줌의 모든 층 위에 검은 띠가 생긴다.
    const float WestHeadroom = 0.36f;

    public void SetupCameraConfiner()
    {
        // 여기서 터지면 부르는 쪽(포탈 워프)이 통째로 죽어서 플레이어가 새 맵으로
        // 옮겨지지 않는다. 챕터가 바뀌는 20->21층 전환이 정확히 그래서 멈췄다.
        // 못 찾으면 쓰던 경계를 그대로 두고 넘어간다 — 카메라가 조금 어긋날 뿐
        // 게임은 진행된다.
        Data.StageInfoData info;
        if (Managers.Data.StageInfoDic.TryGetValue(Managers.Game.PlayerData.CurStageid, out info) == false)
        {
            Debug.LogWarning($"[Camera] {Managers.Game.PlayerData.CurStageid} 층 정보가 없어 경계를 그대로 둔다");
            return;
        }

        string curDungeonName = $"Dungeon_{info.DungeonID}";
        // 이름으로 찾지 않는다. 같은 챕터 안에서 워프하면 GenerateMap 이 부순(프레임 끝에야 사라지는) 옛 맵에도 같은
        // 이름이 있어 그쪽이 먼저 잡혔고, _bg 가 죽은 바닥 그림을 쥐어 Effects_00 의 떠다니는 알갱이가 예외로 멈췄다.
        GameObject dungeon;
        if (Managers.Game.Maps.TryGetValue(Managers.Game.PlayerData.CurStageid, out dungeon) == false || dungeon == null)
        {
            Debug.LogWarning($"[Camera] {curDungeonName} 을 못 찾아 경계를 그대로 둔다");
            return;
        }

        // 손으로 만든 층은 Decos/BG(바닥 그림)가 범위를 알려 준다.
        // 생성한 층에는 그게 없어서, 예전에는 여기서 멈추고 이전 층의 경계를
        // 그대로 썼다 — 그러면 카메라가 옛 층 범위에 갇혀 플레이어를 못 따라간다.
        // 없으면 벽으로 범위를 잰다. 벽은 어느 층에나 있다.
        Transform bgTr = dungeon.transform.Find("Decos/BG");
        SpriteRenderer bgSr = bgTr != null ? bgTr.GetComponent<SpriteRenderer>() : null;

        Bounds area;
        if (bgSr != null)
        {
            _bg = bgSr;
            area = bgSr.bounds;
        }
        else if (TryWallBounds(dungeon, out area) == false)
        {
            Debug.LogWarning($"[Camera] {curDungeonName} 의 범위를 잴 수 없어 경계를 그대로 둔다");
            return;
        }

        // 생성 층은 범위 위끝이 맨 윗줄 벽의 북쪽 변이라, 둘째 줄에 서면 발에서 화면 위끝까지 125px(1080p)뿐이다 — 주인공 머리가 화면 끝에
        // 붙고 머리 위 체력바가 화면 밖이었다(5·13층은 입구가 그 줄이라 들어서자마자, 11-28). 체력바가 들어올 만큼만 북쪽으로 늘린다.
        // 손수 만든 1~4층은 도입부 연출에 맞춰져 있어 그대로 둔다(생성 층에도 바닥 그림 Decos/BG 가 있다 — 그것으로 가르면 안 된다).
        if (MapBuilder.IsHandAuthored(info.DungeonID) == false)
            area.SetMinMax(area.min + Vector3.left * WestHeadroom, area.max + Vector3.forward * TopHeadroom);

        // 맵 윗변 가까이 선 챕터 보스는 그림 위쪽이 화면 밖으로 잘린다 — 20층 종뿔사슴은 셋째 줄에 서서 뿔·종이 잘리고
        // 얼굴이 화면 맨 윗줄(층 이름 밑)에 걸렸다(11-28 오너 "잘 안 보이고"·"얼굴이 안 보이는 거 같음", 그림의 위 36%).
        // 그림 위끝이 보일 만큼만 범위를 북쪽으로 늘린다. 살아 있는 보스만 — 쓰러뜨린 뒤 다시 오면 늘리지 않는다.
        // 카메라가 60도로 내려다보니 높이 y 는 바닥의 y/√3 만큼 북쪽에 그려진다.
        foreach (MonsterController mc in dungeon.GetComponentsInChildren<MonsterController>(false))
        {
            SpriteRenderer sr = BossArt.IsChapterBoss(mc.id) ? mc.GetComponent<SpriteRenderer>() : null;
            if (sr == null)
                continue;
            float seenZ = sr.bounds.max.z + sr.bounds.max.y / Mathf.Sqrt(3) + BossHeadroom;
            if (seenZ > area.max.z)
                area.SetMinMax(area.min, new Vector3(area.max.x, area.max.y, seenZ));
        }

        if (confinerCollider != null)
            Managers.Resource.Destroy(confinerCollider);
        confinerCollider = new GameObject { name = "Confiner" };
        confinerCollider.transform.Rotate(Define.CAMERA_ANGLE, 0, 0);

        _collider = confinerCollider.AddComponent<BoxCollider>();
        _collider.size = new Vector3(area.size.x, area.size.z * Mathf.Sqrt(3) / 2, Define.CONFINER_HEIGHT);
        _collider.center = new Vector3(0, _collider.size.y, -10);

        // z = center - size. 예전 식 min.z + center.z - TILE/2 는 이것과 (max.z - TILE/2) 만큼 다르다 — 위끝이 z = TILE/2 인
        // 층(손수 만든 1~4층의 바닥 그림, 윗줄이 찬 생성 층)에서는 같은 값이고, 윗줄이 빈 층에서는 빈 만큼 경계가 더 내려갔다:
        // 11·21·26층 2.56, 86층 1.92(카메라가 층 위쪽을 못 따라가고 화면 아래 절반이 비었다), 한 줄 빈 27개 층 0.32.
        confinerCollider.transform.position = new Vector3(
            area.min.x + area.size.x / 2 + Define.TILE_SIZE / 2,
            0,
            area.center.z - area.size.z);

        // Cinemachine Confiner 설정
        _confiner = _vCam.GetComponent<CinemachineConfiner>();
        _confiner.InvalidatePathCache();
        _confiner.m_BoundingVolume = _collider;
    }

    /// <summary>이 층이 벽으로 두르는 범위. 바닥 그림이 없는 생성 층에서 쓴다.</summary>
    static bool TryWallBounds(GameObject map, out Bounds bounds)
    {
        bounds = new Bounds();
        bool found = false;
        foreach (Collider c in map.GetComponentsInChildren<Collider>(false))
        {
            if (c.gameObject.layer != (int)Define.Layer.Wall)
                continue;
            if (found == false)
            {
                bounds = c.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(c.bounds);
            }
        }
        return found;
    }

    public static IEnumerator CoExposure(float time, Exposure exposure)
    {
        // 번쩍임 줄이기: 하얗게 올리는 대신 보통 밝기로 간다 — 그냥 건너뛰면 앞 신호가 어둡게 둔 화면이 "하얗게" 에서도 검은 채 남는다
        if (exposure == Exposure.White && GameSettings.ReduceFlash)
            exposure = Exposure.Default;
        Volume postProcessingVolume = Managers.Game.MainCamera.GetComponent<Volume>();
        ColorAdjustments colorAdjustment;

        if (postProcessingVolume.profile.TryGet<ColorAdjustments>(out colorAdjustment))
        {
            float startExposure = colorAdjustment.postExposure.value;
            float targetExposure;

            // Select Exposure Type
            if (exposure == Exposure.Default)
                targetExposure = Define.POSTPROCESSING_DEFAULT_EXPOSURE;
            else if (exposure == Exposure.White)
                targetExposure = Define.POSTPROCESSING_WHITE_EXPOSURE;
            else
                targetExposure = Define.POSTPROCESSING_BLACK_EXPOSURE;

            float elapsed = 0f; // 경과 시간

            while (elapsed < time)
            {
                elapsed += Time.deltaTime;
                colorAdjustment.postExposure.value = Mathf.Lerp(startExposure, targetExposure, elapsed / time);
                yield return null;
            }

            colorAdjustment.postExposure.value = targetExposure;
        }
    }

    public static IEnumerator WhiteBang(float time)
    {
        if (GameSettings.ReduceFlash)       // 화면 전체가 하얗게 번쩍이는 연출 — 설정으로 끈다
            yield break;
        Volume postProcessingVolume = Managers.Game.MainCamera.GetComponent<Volume>();
        ColorAdjustments colorAdjustment;
        if (postProcessingVolume.profile.TryGet<ColorAdjustments>(out colorAdjustment))
        {
            colorAdjustment.postExposure.value = Define.POSTPROCESSING_WHITE_EXPOSURE;
        }
        yield return new WaitForSeconds(time);
        if (postProcessingVolume.profile.TryGet<ColorAdjustments>(out colorAdjustment))
        {
            colorAdjustment.postExposure.value = Define.POSTPROCESSING_DEFAULT_EXPOSURE;
        }
    }

    public static IEnumerator CoShakeCamera(float time, float force = 1f)
    {
        // 흔들림을 끈 사람(멀미)에게도 같은 시간은 흐른다 — 이 코루틴을 기다리는 쪽의 박자가 어긋나지 않게.
        if (GameSettings.ScreenShake == false)
        {
            yield return new WaitForSeconds(0.1f + time + 0.2f);
            yield break;
        }

        float noiseOffsetX = Random.Range(0f, 80f); // X축 노이즈 시작점
        float noiseOffsetY = Random.Range(0f, 80f); // Y축 노이즈 시작점
        yield return new WaitForSeconds(0.1f);
        Vector3 originalOffset = _transposer.m_FollowOffset;
        float elapsedTime = 0f;
        while (elapsedTime < time)
        {
            elapsedTime += Time.deltaTime;
            Vector3 shakeOffset = new Vector3(
             (Mathf.PerlinNoise(noiseOffsetX, elapsedTime * 8f) - 0.5f) * force * 2f,
             0,//(Mathf.PerlinNoise(noiseOffsetY, elapsedTime * 6.5f) - 0.5f) * force * 2f,
             (Mathf.PerlinNoise(noiseOffsetY, elapsedTime * 8f) - 0.5f) * force * 2f
         );
            _transposer.m_FollowOffset = originalOffset + shakeOffset;
            yield return null;
        }

        Vector3 curOffset = _transposer.m_FollowOffset;
        float resetOffsetTime = 0f;
        float resetDuration = 0.2f;
        while (resetOffsetTime < resetDuration)
        {
            resetOffsetTime += Time.deltaTime;
            _transposer.m_FollowOffset = Vector3.Lerp(curOffset, originalOffset, resetOffsetTime / resetDuration);
            yield return null;
        }

        _transposer.m_FollowOffset = originalOffset;
    }

    Coroutine CoVirtualCameraMove;
    public void StartCoVirtualCameraMove(Vector3 originalOffset, Vector3 targetOffset, float time)
    {
        if (CoVirtualCameraMove != null)
            CoroutineManager.StopCoroutine(CoVirtualCameraMove);
        CoVirtualCameraMove = CoroutineManager.StartCoroutine(VirtualCameraMove(originalOffset, targetOffset, time));
    }

    private IEnumerator VirtualCameraMove(Vector3 originalOffset, Vector3 targetOffset, float time)
    {
        float elapsedTime = 0f;

        Vector3 initOffset = originalOffset;

        while (elapsedTime < time)
        {
            float t = Mathf.Clamp01(elapsedTime / time);
            _transposer.m_FollowOffset = Vector3.Lerp(initOffset, targetOffset, t);
            elapsedTime += Time.deltaTime;
            yield return null;
        }

        _transposer.m_FollowOffset = targetOffset;
    }


}
