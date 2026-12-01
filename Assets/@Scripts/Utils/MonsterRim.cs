using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 왕좌(81~100층) 몬스터 둘레의 옅은 빛(12-01 오너 "숫자와 상대를 한눈에 연결해야 하는 게임이라, 몬스터 윤곽에만 약한 빛").
/// 횃불에서 먼 통로의 검은 몬스터가 검은 벽 앞에서 윤곽도 안 남고 머리 위 숫자만 떠 있었다(11-30 훑기, 87·93·97~99층).
/// 그림을 한 점씩 상하좌우로 민 사본 넷을 몸 바로 뒤에 가산 재질(MonsterRimMat — 알파 0.5 아래는 자른다)로 그린다.
/// 몸이 깊이를 써서 사본은 몸 밖으로 삐져나온 한 점 둘레만 보인다. 앞을 가린 벽에도 같이 가린다. 조명과 상관없이 같은 밝기다.
/// 그림이 바뀌면(대기 동작) 따라 바꾸고, 몸이 흐려지면(죽는 연출) 같이 흐려진다.
/// </summary>
public class MonsterRim : MonoBehaviour
{
    public const int FirstFloor = 81;
    static readonly Color Tint = new Color(0.62f, 0.66f, 1f, 0.35f);
    static Material s_mat;

    SpriteRenderer _body;
    readonly SpriteRenderer[] _copies = new SpriteRenderer[4];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => s_mat = null;

    /// <summary>MonsterController.Init 이 부른다. 왕좌 층의 생성 몬스터(챕터 보스는 제 빛이 있다)가 아니면 아무것도 안 한다.</summary>
    public static void Attach(MonsterController mc)
    {
        if (mc == null || mc.id < 1000 || (mc.id - 1000) / 8 < FirstFloor || mc.GetComponent<MonsterRim>() != null)
            return;
        if (s_mat == null)
            s_mat = Managers.Resource.Load<Material>("MonsterRimMat");
        SpriteRenderer body = mc.GetComponent<SpriteRenderer>();
        if (s_mat == null || body == null)
            return;     // 재질이 없으면(어드레서블 등록 전) 예전처럼 그냥 둔다
        mc.gameObject.AddComponent<MonsterRim>()._body = body;
    }

    void Start()
    {
        // 죽는 연출(UI_MonsterCard.CoDead)이 몬스터를 통째로 복사한다 — 복사본에는 _body 가 없고(직렬화 안 함) 사본 넷이 하얀 몸 둘레에
        // 그대로 남는다. 1초 뒤 사라지는 하얀 복사본에는 윤곽을 걷는다.
        if (_body == null)
        {
            Transform cloned = transform.Find("Rim");
            if (cloned != null)
                Destroy(cloned.gameObject);
            Destroy(this);
            return;
        }
        // 몸 바로 뒤(카메라에서 먼 쪽) — 몸이 쓴 깊이에 사본의 안쪽이 가린다. 카메라가 없으면 몸과 같은 깊이라 몸 전체가 파랗게 덮이니 달지 않는다.
        Camera cam = Camera.main;
        if (cam == null)
        {
            Destroy(this);
            return;
        }
        Transform rim = new GameObject("Rim").transform;
        rim.SetParent(transform, false);
        rim.position = transform.position + cam.transform.forward * 0.02f;
        float px = _body.sprite != null ? 1f / _body.sprite.pixelsPerUnit : 1f / Define.PPU;
        Vector3[] offsets = { new Vector3(px, 0f, 0f), new Vector3(-px, 0f, 0f), new Vector3(0f, px, 0f), new Vector3(0f, -px, 0f) };
        for (int i = 0; i < _copies.Length; i++)
        {
            SpriteRenderer c = new GameObject("R").AddComponent<SpriteRenderer>();
            c.transform.SetParent(rim, false);
            c.transform.localPosition = offsets[i];
            c.sharedMaterial = s_mat;
            c.shadowCastingMode = ShadowCastingMode.Off;
            c.receiveShadows = false;
            _copies[i] = c;
        }
        LateUpdate();
    }

    void LateUpdate()
    {
        if (_body == null || _copies[0] == null)
            return;
        Color tint = Tint;
        tint.a *= _body.color.a;
        bool on = _body.enabled;
        foreach (SpriteRenderer c in _copies)
        {
            c.enabled = on;
            c.sprite = _body.sprite;
            c.flipX = _body.flipX;
            c.color = tint;
        }
    }
}
