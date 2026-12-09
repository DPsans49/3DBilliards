using UnityEngine;
using UnityEngine.UI;
// UI

public class HudUI : MonoBehaviour
{
    public Text playerText; // 玩家文本
    public Text messageText; // 报文(

    [Header("字体(留空则用系统雅黑)")]
    public Font customFont;
    Font _font; // 字体
    public Text hintText; // 顶部提示

    // 蓄力条素材
    Image _powerBg; // 蓄力条背景
    Image _powerFill; // 蓄力条的条
    CueController _cue;
    Sprite _white; // 精灵

    // 击球点面板
    public Image hitPanel; // 击球点圆盘
    public Image hitDot; // 红点
    Sprite _circle;

    // 结算界面
    public GameObject gameOverPanel;
    public Text gameOverText;

    void Start()
    {
        Build();
        _cue = GetComponent<CueController>();
    }

    void Update()
    {
        if (_powerFill == null) return;

        bool show = _cue != null && _cue.IsCharging;

        _powerBg.enabled = show;
        _powerFill.enabled = show;

        if (!show) return;

        float c = _cue.Charge;
        _powerFill.fillAmount = c;
        // 渐变?
        _powerFill.color = Color.Lerp(new Color(0.4f, 1f, 0.4f),
                                      new Color(1f, 0.3f, 0.2f), c);
    }

    void Build()
    {
        // 新建画布
        var canvasGO = new GameObject("HUD",
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);

        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        var scaler = canvasGO.GetComponent<CanvasScaler>(); // 控制画布中 UI 元素缩放和像素密度
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        playerText = MakeText(canvasGO.transform, "PlayerText", new Vector2(32f, -28f), 34);
        messageText = MakeText(canvasGO.transform, "MessageText", new Vector2(32f, -78f), 26);

        // 蓄力条相关
        _powerBg = MakeImage(canvasGO.transform, "PowerBg", new Vector2(0f, 40f), new Vector2(520f, 28f), new Color(0f, 0f, 0f, 0.55f));
        _powerFill = MakeImage(canvasGO.transform, "PowerFill", new Vector2(0f, 45f), new Vector2(508f, 18f), new Color(0.4f, 1f, 0.4f));

        _powerFill.type = Image.Type.Filled;
        _powerFill.fillMethod = Image.FillMethod.Horizontal;
        _powerFill.fillAmount = 0f;

        _powerBg.enabled = false; // 先不展示
        _powerFill.enabled = false;

        // 击球点相关
        hitPanel = MakeImage(canvasGO.transform, "HitPanel",
                             new Vector2(0f, 0f), new Vector2(160f, 160f),
                             new Color(0.92f, 0.95f, 0.92f, 0.45f));
        var prt = hitPanel.rectTransform;
        prt.anchorMin = new Vector2(1f, 0f);
        prt.anchorMax = new Vector2(1f, 0f);
        prt.pivot = new Vector2(0.5f, 0.5f);
        prt.anchoredPosition = new Vector2(-110f, 110f);
        hitPanel.sprite = CircleSprite();
        hitPanel.enabled = false;

        hitDot = MakeImage(hitPanel.transform, "HitDot",
                           Vector2.zero, new Vector2(18f, 18f), new Color(1f, 0.25f, 0.2f));
        var drt = hitDot.rectTransform;
        drt.anchorMin = new Vector2(0.5f, 0.5f);
        drt.anchorMax = new Vector2(0.5f, 0.5f);
        drt.pivot = new Vector2(0.5f, 0.5f);
        drt.anchoredPosition = Vector2.zero;
        hitDot.sprite = CircleSprite();

        // 文本提示
        hintText = MakeText(canvasGO.transform, "HintText", new Vector2(0f, 0f), 28);
        var hrt = hintText.rectTransform;
        hrt.anchorMin = new Vector2(0.5f, 1f);
        hrt.anchorMax = new Vector2(0.5f, 1f);
        hrt.pivot = new Vector2(0.5f, 1f);
        hrt.anchoredPosition = new Vector2(0f, -30f);
        hrt.sizeDelta = new Vector2(1200f, 44f);
        hintText.alignment = TextAnchor.UpperCenter;

        // 结算相关
        var dim = MakeImage(canvasGO.transform, "GameOver",
                           Vector2.zero, new Vector2(10f, 10f), new Color(0f, 0f, 0f, 0.65f));
        var drt2 = dim.rectTransform;
        drt2.anchorMin = Vector2.zero;
        drt2.anchorMax = Vector2.one;
        drt2.pivot = new Vector2(0.5f, 0.5f);
        drt2.anchoredPosition = Vector2.zero;
        drt2.sizeDelta = Vector2.zero;

        gameOverPanel = dim.gameObject;

        gameOverText = MakeText(dim.transform, "GameOverText", Vector2.zero, 40);
        var grt = gameOverText.rectTransform;
        grt.anchorMin = new Vector2(0.5f, 0.5f);
        grt.anchorMax = new Vector2(0.5f, 0.5f);
        grt.pivot = new Vector2(0.5f, 0.5f);
        grt.anchoredPosition = Vector2.zero;
        grt.sizeDelta = new Vector2(1600f, 500f);
        gameOverText.alignment = TextAnchor.MiddleCenter;
        gameOverText.verticalOverflow = VerticalWrapMode.Overflow;   // 别让文字被矩形裁掉

        gameOverPanel.SetActive(false);
    }

    Text MakeText(Transform parent, string name, Vector2 pos, int size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        var rt = go.GetComponent<RectTransform>(); // 控制UI大小 设置
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(900f, 120f);

        var t = go.GetComponent<Text>();
        t.font = UiFont();
        t.fontSize = size;
        t.alignment = TextAnchor.UpperLeft;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.color = Color.white;
        t.text = "";
        return t;
    }

    Image MakeImage(Transform parent, string name, Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);

        // 同文本 锚定
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        var img = go.GetComponent<Image>();
        img.sprite = WhiteSprite();
        img.color = color;
        img.raycastTarget = false;

        return img;
    }

    // 展示击球面板
    public void ShowHitPanel(bool on)
    {
        if (hitPanel != null) hitPanel.enabled = on;
        if (hitDot != null) hitDot.enabled = on;
    }

    // 击球点相对偏移
    public void SetHitOffset(Vector2 offset)
    {
        if (hitDot == null || hitPanel == null) return;

        float r = hitPanel.rectTransform.rect.width * 0.5f - 10f;
        hitDot.rectTransform.anchoredPosition = new Vector2(offset.x * r, offset.y * r);
    }

    public void SetHint(string s)
    {
        if (hintText != null) hintText.text = s;
    }

    Sprite WhiteSprite()
    {
        if (_white != null) return _white;

        // 纹理 全白
        var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        var px = new Color32[16];
        for (int i = 0; i < 16; i++) px[i] = new Color32(255, 255, 255, 255);
        tex.SetPixels32(px);
        tex.Apply();

        _white = Sprite.Create(tex, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f));
        return _white;
    }

    Sprite CircleSprite()
    {
        if (_circle != null) return _circle;

        int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        var px = new Color32[n * n];

        float c = (n - 1) * 0.5f;
        float rad = c - 1f;

        // 渲染面板上的球
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(rad - d) * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();

        _circle = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f));
        return _circle;
    }

    Font UiFont()
    {
        if (customFont != null) return customFont;
        if (_font != null) return _font;

        _font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 32);
        if (_font == null)
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        return _font;
    }

    // 结算
    public void ShowGameOver(string message)
    {
        if (gameOverPanel == null)
        {
            Debug.LogWarning("ShowGameOver: gameOverPanel 为空, UI 还没建好");
            return;
        }

        gameOverPanel.SetActive(true);
        gameOverPanel.transform.SetAsLastSibling();   // 盖在其它 UI 之上

        if (gameOverText != null)
            gameOverText.text = message + "\n\n按 P 回放本局   按 R 重新开始";

        Debug.Log("ShowGameOver: " + message);
    }

}
