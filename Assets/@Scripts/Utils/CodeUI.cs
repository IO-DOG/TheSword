using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 프리팹 없이 코드로 세우는 창(전투 예측 표시·몬스터 도감·워프)이 같이 쓰는 도구.
///
/// 빌드에서 불러올 수 있는 것은 어드레서블 "PreLoad" 와 그 프리팹이 물고 있는 것뿐이다. 글꼴(TMP)과
/// 창 그림 대부분은 어드레서블이 아니라서, 이미 있는 프리팹에서 이름으로 빌려 온다 — 그래야 그림과
/// 글꼴이 게임의 다른 창과 똑같다. 못 찾으면 null 이고, 부르는 쪽은 그림 없이도 돌아가야 한다.
/// </summary>
public static class CodeUI
{
    public const string NumberFontName = "DNFBitBitv2 SDF";   // HUD·숫자
    public const string ProseFontName = "Silver SDF";         // 이름·설명

    // 글꼴과 창 그림을 물고 있는 프리팹. HUD 에 두 글꼴이 다 있다.
    static readonly string[] FontSources = { "UI_GameScene", "UI_MenuPopup" };

    static readonly Dictionary<string, Object> s_cache = new Dictionary<string, Object>();

    public static TMP_FontAsset NumberFont => Font(NumberFontName);
    public static TMP_FontAsset ProseFont => Font(ProseFontName);

    public static TMP_FontAsset Font(string fontName)
    {
        if (Cached(fontName, out TMP_FontAsset font))
            return font;
        foreach (string key in FontSources)
        {
            GameObject prefab = Managers.Resource.Load<GameObject>(key);
            if (prefab == null)
                continue;
            foreach (TMP_Text text in prefab.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.font != null && text.font.name == fontName)
                    return Remember(fontName, text.font);
            }
        }
        return TMP_Settings.defaultFontAsset;
    }

    /// <summary>프리팹 안의 Image 가 쓰는 스프라이트를 이름으로 빌려 온다.</summary>
    public static Sprite PrefabSprite(string prefabKey, string spriteName)
    {
        string id = prefabKey + "/" + spriteName;
        if (Cached(id, out Sprite sprite))
            return sprite;
        GameObject prefab = Managers.Resource.Load<GameObject>(prefabKey);
        if (prefab == null)
            return null;
        foreach (Image image in prefab.GetComponentsInChildren<Image>(true))
        {
            if (image.sprite != null && image.sprite.name == spriteName)
                return Remember(id, image.sprite);
        }
        return null;
    }

    /// <summary>
    /// 9분할 테두리를 붙인 사본. 메뉴 버튼(240x48) 같은 그림은 테두리가 없어서 늘리면 양 끝의 모서리까지
    /// 늘어난다 — 같은 텍스처에 테두리만 정해 새로 만든다(텍스처는 복사하지 않는다).
    /// </summary>
    public static Sprite Sliced(Sprite source, Vector4 border)
    {
        if (source == null)
            return null;
        string id = source.GetInstanceID() + "/" + border;
        if (Cached(id, out Sprite sprite))
            return sprite;
        sprite = Sprite.Create(source.texture, source.rect, new Vector2(0.5f, 0.5f), source.pixelsPerUnit,
                               0, SpriteMeshType.FullRect, border);
        sprite.name = source.name + "_Sliced";
        return Remember(id, sprite);
    }

    /// <summary>검은 테두리를 두른 글자 재질. 맵 위에서 읽히게 한다. 글꼴마다 하나를 나눠 쓴다(배칭이 깨지지 않게).</summary>
    public static Material Outlined(TMP_FontAsset font, float width)
    {
        string id = "outline/" + font.GetInstanceID() + "/" + width;
        if (Cached(id, out Material material))
            return material;
        material = new Material(font.material) { name = font.name + " Outline" };
        // TMP 테두리는 획 가장자리에 걸쳐 절반이 안으로 먹는다. 픽셀 글꼴은 획이 가늘어 글자 몸이 통째로 테두리색이
        // 됐다 — 타이틀의 "아무 키나 누르세요" 가 흰 글자가 아니라 검은 글자였고, 숫자 글꼴에 섞인 한자(会心·距暴击)는
        // 회색 덩어리였다. 몸을 같은 만큼 부풀려 테두리를 바깥으로만 두른다.
        material.SetFloat(ShaderUtilities.ID_FaceDilate, width);
        material.SetFloat(ShaderUtilities.ID_OutlineWidth, width);
        material.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0f, 0f, 0f, 0.95f));
        return Remember(id, material);
    }

    // 에디터는 도메인 리로드 없이 플레이를 되풀이한다 — 지난 플레이에서 받아 둔 것은 이미 부서졌을 수 있다.
    // 부서진 것은 Cached 가 거르지만, 살아남은 것(코드로 만든 재질·스프라이트)도 새 판에 넘기지 않는다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => s_cache.Clear();

    static bool Cached<T>(string id, out T value) where T : Object
    {
        value = s_cache.TryGetValue(id, out Object found) ? found as T : null;
        return value != null;
    }

    static T Remember<T>(string id, T value) where T : Object
    {
        s_cache[id] = value;
        return value;
    }

    public static RectTransform NewRect(Transform parent, string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    /// <summary>부모 기준 앵커 한 점에 붙인다. pos 는 앵커에서의 거리.</summary>
    public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    /// <summary>
    /// 마우스 옆, 화면 가운데 쪽에 창(frame)을 세우고 화면 밖으로 나가지 않게 붙잡는다. fromCenter 는 화면 가운데에서
    /// 마우스까지의 거리(픽셀), gap 은 마우스와 창 사이(캔버스 단위). frame 은 가운데 앵커·가운데 피벗이어야 한다.
    /// 몬스터·아이템 정보 창이 쓴다 — 예전에는 픽셀을 캔버스 단위로 그대로 써서 1080p 에서 창이 가리키는 몬스터를
    /// 덮었고(960x540 에서는 반대로 멀리 떨어졌다), 위아래로는 마우스 높이 그대로라 윗줄 몬스터의 창은 이름째 잘렸다.
    /// 아래로는 HUD 의 능력치 줄(레벨·공방체와 그 위 "치명까지" 줄, 캔버스 64) 위에서 멈춘다 — 화면 아래쪽 몬스터를 짚으면
    /// 창의 마지막 줄("공격 +k 이면 …")이 HUD 글자에 덮였다(2026-11-11).
    /// 작은 화면(덱 800p·720p)에서는 창을 도감처럼 키운다(PanelScale) — 설명·예측 글자가 8.9px 로 9px 선 아래였다(2026-11-12).
    /// keepX 는 가리키는 자리에서 함께 비워 둘 것까지의 가로 거리(픽셀, 왼쪽이 음수) — 패드로 볼 때 옆 칸에 선 주인공이다(UI_GameScene.PadKeepX).
    /// </summary>
    public static void PlaceBeside(RectTransform frame, Vector2 fromCenter, float gap, float keepX = 0f)
    {
        const float Margin = 8f, HudStrip = 64f, PrefabScale = 2f;    // 정보 창 프리팹의 BGImage 가 2배다
        frame.localScale = Vector3.one * (PrefabScale * PanelScale(frame.rect.size * PrefabScale));
        float scale = frame.GetComponentInParent<Canvas>().rootCanvas.scaleFactor;
        Vector2 half = new Vector2(Screen.width, Screen.height) / (2f * scale);
        Vector2 box = Vector2.Scale(frame.rect.size, frame.localScale) / 2f;
        Vector2 at = fromCenter / scale;
        at.x = BesideX(at.x, gap, box.x, keepX / scale);
        at.x = Mathf.Clamp(at.x, -half.x + box.x + Margin, half.x - box.x - Margin);
        at.y = Mathf.Clamp(at.y, -half.y + box.y + Margin + HudStrip, half.y - box.y - Margin);
        frame.anchoredPosition = at;
    }

    /// <summary>
    /// 옆에 세우는 창의 가운데 가로 자리(화면 가운데에서, 캔버스 단위). at 은 가리키는 자리, keep 은 함께 비워 둘 것까지의 거리(왼쪽이 음수)다.
    /// 창은 화면 가운데 쪽으로 가고, 비워 둘 것이 그쪽에 있으면 그만큼 더 물러난다. 패드는 늘 옆 칸을 가리켜서, 동·서로 보면 창이
    /// 주인공을 덮었다(11-29 — 덱에서 한 칸은 64px 인데 창과의 틈은 59px 라 창 끝이 주인공 가운데를 넘었다. 걸어 다가가면 몬스터 절반까지).
    /// </summary>
    public static float BesideX(float at, float gap, float halfBox, float keep)
    {
        bool left = at >= 0f;
        float reach = gap + halfBox + Mathf.Max(0f, left ? -keep : keep);
        return left ? at - reach : at + reach;
    }

    public static RectTransform Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return rt;
    }

    public static TextMeshProUGUI NewText(Transform parent, string name, TMP_FontAsset font, float size, Color color,
                                       TextAlignmentOptions align = TextAlignmentOptions.Left)
    {
        TextMeshProUGUI text = NewRect(parent, name).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = align;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        return text;
    }

    /// <summary>칸에 넣고 넘치면 글자를 줄인다 (UI_BaseCard.SetName 과 같은 방식).</summary>
    public static TextMeshProUGUI Fit(TextMeshProUGUI text, float minSize)
    {
        text.fontSizeMax = text.fontSize;
        text.fontSizeMin = minSize;
        text.enableAutoSizing = true;
        return text;
    }

    /// <summary>
    /// 밑줄 장식 띠(선 500 + 양 끝 장식, 보스 이름·층 이름 창) 위의 이름을 띠 안으로 줄인다. 글 칸이 438 인데 줄바꿈 없이 넘쳐 그려져서
    /// 긴 이름이 양 끝 장식 밖으로 나갔다(11-23 — 층 이름은 영어 41·한국어 16·일본어 16개, 가장 긴 "Inside the Forest of Demons" 는 68px).
    /// 짧은 이름은 프리팹 크기 그대로다.
    /// </summary>
    public static void FitBand(TMP_Text label, float minSize)
    {
        if (label == null)
            return;
        label.fontSizeMax = label.fontSize;
        label.fontSizeMin = minSize;
        label.enableAutoSizing = true;
        label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 480f);
    }

    /// <summary>
    /// 높이를 1080 에 맞춘 캔버스에 세운 창의 배율. 화면을 넘으면 창째로 줄이고, 작은 화면(Steam Deck 800p·720p)에서는
    /// 남는 자리만큼 키운다 — 거기서는 캔버스가 0.74 배라 24pt 글자가 9px 남짓이었고 창 둘레는 비어 있었다.
    /// 1080p 부터는 키우지 않는다(도트가 정수 배로 남는다). 키워도 화면의 글자는 1080p 때의 크기를 넘지 않는다.
    /// </summary>
    public static float PanelScale(Vector2 size)
    {
        float canvasWidth = 1080f * Screen.width / Mathf.Max(1, Screen.height);
        float fit = Mathf.Min((canvasWidth - 40f) / size.x, 1040f / size.y);
        return Mathf.Min(fit, Mathf.Max(1f, 1080f / Mathf.Max(1, Screen.height)));
    }

    /// <summary>그림 한 장. sliced 면 9분할 테두리를 2배 픽셀로 그린다 — HUD 가 같은 그림을 2배로 쓴다.</summary>
    public static Image NewImage(Transform parent, string name, Sprite sprite, Color color, bool sliced = false)
    {
        Image image = NewRect(parent, name).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        if (sliced && sprite != null && sprite.border != Vector4.zero)
        {
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 0.5f;
        }
        return image;
    }

    /// <summary>빌드 번호 "v1.0.0" (PlayerSettings.bundleVersion). 체험판이면 "v1.0.0 Demo". 제보에 적히는 글이라 어느 화면에서나 같다.</summary>
    public static string VersionText =>
#if DEMO
        "v" + Application.version + " Demo";
#else
        "v" + Application.version;
#endif

    /// <summary>
    /// 화면 오른쪽 아래 구석에 작게 서는 빌드 번호 (타이틀·게임 메뉴). 구석은 칼날 빛에서 멀어 어둡고,
    /// 그래도 밝은 그림 위에서 읽히게 검은 테두리를 두른다. font 는 화면에 이미 있는 글자의 것을 빌린다.
    /// </summary>
    public static TextMeshProUGUI VersionLabel(Transform parent, TMP_FontAsset font)
    {
        // 30 — 24 는 Steam Deck(1280x800)에서 글리프 8.0px 라 9px 기준 아래였다(11-22 잼).
        TextMeshProUGUI label = NewText(parent, "Version", font, 30f, new Color(0.8f, 0.8f, 0.8f), TextAlignmentOptions.BottomRight);
        label.fontSharedMaterial = Outlined(font, 0.3f);
        Place(label.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24f, 16f), new Vector2(400f, 40f));
        label.text = VersionText;
        return label;
    }
}
