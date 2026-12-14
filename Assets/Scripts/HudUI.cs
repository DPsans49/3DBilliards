using UnityEngine;
using UnityEngine.UI;
// UI

public class HudUI : MonoBehaviour
{
    [Header("字体(留空则用系统雅黑)")]
    public Font customFont;
    Font _font; // 字体
    public Text hintText; // 顶部提示 (比赛事件 + 操作提示)
    string _eventText = ""; // 比赛事件
    string _controlHint = ""; // 操作提示

    // 蓄力条素材
    Image _powerBg; // 蓄力条背景
    Image _powerFill; // 蓄力条的条
    CueController _cue;
    Sprite _white; // 精灵
    Sprite _stripeSprite; // 花色球的彩色横带 (圆形裁切)

    // 击球点面板
    public Image hitPanel; // 击球点圆盘
    public Image hitDot; // 红点
    Sprite _circle;

    // 结算界面
    public GameObject gameOverPanel;
    public Text gameOverText;

    // 分组后的球带 (一行: 玩家1在左, 玩家2在右)
    MatchController _match; // 只读取分组和轮换状态
    ReplaySystem _replay; // 回放时把球带收起来
    GameObject _groupBand; // 整条球带
    GroupBandSide[] _bandSides; // 左右两侧
    BallMotion[] _ballByNumber; // 按球号索引的球, 惰性获取
    bool _ballLookupReady; // 球是否已经找到
    Sprite[] _numberSprites; // 1-16 号的号码贴图
    bool _bandStateValid; // 上一次刷新后记录的状态是否还有效
    int _bandPottedMask; // 落袋快照 (按球号)
    int _bandPlayer = -1; // 上次的当前玩家
    int _bandP1Group = -1; // 上次的玩家1分组
    bool _bandAiLabels; // 球带当前是否按人机模式显示
    bool _bandAiLabelsReady;
    bool _hintBelowBand; // hint 是否在球带下面
    const float BandIconSize = 52f; // 球带图标直径
    const float BandIconStep = 58f; // 图标 + 6 间距
    const float BandLabelWidth = 128f; // 玩家名宽度 (要放下"台球bot")
    const float BandLabelGap = 16f; // 玩家名和球组间距

    // 一个球图标槽位
    class GroupBandSlot
    {
        public GameObject root;
        public RectTransform rect;
        public Image baseImage; // 圆底: 全色球是彩色, 花色球是白色
        public Image stripe; // 花色球中间的彩色横带
        public Image badge; // 号码图集里的白圆 + 黑号
    }

    // 球带的一侧 (一组球 + 玩家名)
    class GroupBandSide
    {
        public int player; // 1 / 2
        public CanvasGroup group; // 整侧透明度
        public Text label; // 玩家 1 / 玩家 2
        public GroupBandSlot[] slots = new GroupBandSlot[8]; // 7 颗组球 + 8 号
    }

    void Start()
    {
        Build();
        _cue = GetComponent<CueController>();
        _match = GetComponent<MatchController>();
        _replay = GetComponent<ReplaySystem>();
        if (_replay == null) _replay = FindFirstObjectByType<ReplaySystem>();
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

    // 放在 LateUpdate: 所有 Update 之后再读 MatchController, 8 号状态不会慢一帧
    void LateUpdate()
    {
        RefreshGroupBand();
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

        // 分组球带: 顶部居中, 建在结算面板之前, 保证结算面板盖在它上面
        BuildGroupBand(canvasGO.transform);

        // 提示: 球带下面一行, 显示比赛事件 + 操作提示
        hintText = MakeText(canvasGO.transform, "HintText", Vector2.zero, 28);
        var hrt = hintText.rectTransform;
        hrt.anchorMin = new Vector2(0.5f, 1f);
        hrt.anchorMax = new Vector2(0.5f, 1f);
        hrt.pivot = new Vector2(0.5f, 1f);
        hrt.anchoredPosition = new Vector2(0f, -16f); // 没有球带时贴顶
        hrt.sizeDelta = new Vector2(1600f, 44f);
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

    // ---------------- 分组球带 ----------------

    void BuildGroupBand(Transform parent)
    {
        LoadNumberAtlas();

        // 一行布局: [玩家1 球] 玩家1    玩家2 [玩家2 球]
        const float groupW = 8f * BandIconSize + 7f * 6f; // 458
        const float sideW = groupW + BandLabelGap + BandLabelWidth; // 574
        const float margin = 24f;
        const float centerGap = 40f;
        const float bandW = margin * 2f + sideW * 2f + centerGap; // 1236
        const float bandH = 96f;

        var bg = MakeImage(parent, "GroupBand", Vector2.zero, new Vector2(bandW, bandH),
                           new Color(0f, 0f, 0f, 0.40f));
        var rt = bg.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -16f);
        rt.sizeDelta = new Vector2(bandW, bandH);
        _groupBand = bg.gameObject;

        _bandSides = new GroupBandSide[2];
        for (int p = 0; p < 2; p++)
        {
            var side = new GroupBandSide();
            side.player = p + 1;

            var sideGO = new GameObject("Side" + side.player,
                typeof(RectTransform), typeof(CanvasGroup));
            sideGO.transform.SetParent(_groupBand.transform, false);

            var srt = sideGO.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(p == 0 ? 0f : 1f, 0.5f);
            srt.anchorMax = new Vector2(p == 0 ? 0f : 1f, 0.5f);
            srt.pivot = new Vector2(p == 0 ? 0f : 1f, 0.5f);
            srt.anchoredPosition = new Vector2(p == 0 ? margin : -margin, 0f);
            srt.sizeDelta = new Vector2(sideW, BandIconSize);

            side.group = sideGO.GetComponent<CanvasGroup>();
            side.group.blocksRaycasts = false; // 不挡鼠标瞄准
            side.group.interactable = false;

            // 玩家名: 玩家1 在球组右边, 玩家2 在球组左边, 保持对称
            side.label = MakeText(sideGO.transform, "Label", Vector2.zero, 26);
            var lrt = side.label.rectTransform;
            lrt.anchorMin = new Vector2(0f, 0.5f);
            lrt.anchorMax = new Vector2(0f, 0.5f);
            lrt.pivot = new Vector2(0f, 0.5f);
            lrt.anchoredPosition = new Vector2(p == 0 ? groupW + BandLabelGap : 0f, 0f);
            lrt.sizeDelta = new Vector2(BandLabelWidth, 40f);
            side.label.alignment = p == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            side.label.text = "玩家 " + side.player;

            // 8 号放在靠近玩家名的一侧 (里侧); 不可打时球组整体往里挪一格
            for (int i = 0; i < 8; i++)
            {
                float x;
                if (p == 0)
                    x = i < 7 ? BandIconStep * i : 7f * BandIconStep;
                else
                    x = i < 7
                        ? BandLabelWidth + BandLabelGap + BandIconStep + BandIconStep * i
                        : BandLabelWidth + BandLabelGap;
                side.slots[i] = MakeBandSlot(sideGO.transform, i, x);
            }

            _bandSides[p] = side;
        }

        _groupBand.SetActive(false); // 分组前整条隐藏
    }

    GroupBandSlot MakeBandSlot(Transform parent, int index, float x)
    {
        var slot = new GroupBandSlot();

        var go = new GameObject("Slot" + (index + 1), typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0.5f);
        rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(x, 0f);
        rt.sizeDelta = new Vector2(BandIconSize, BandIconSize);
        slot.root = go;
        slot.rect = rt;

        // 圆底: 全色球彩色, 花色球白色; 具体颜色在 ApplySlot 里按球号设置
        slot.baseImage = MakeImage(go.transform, "Ball", Vector2.zero,
            new Vector2(BandIconSize, BandIconSize), Color.white);
        CenterRect(slot.baseImage.rectTransform, new Vector2(BandIconSize, BandIconSize));
        slot.baseImage.sprite = CircleSprite();

        // 花色球中间的彩色横带 (9-15)
        if (index < 7)
        {
            slot.stripe = MakeImage(go.transform, "Stripe", Vector2.zero,
                new Vector2(BandIconSize, BandIconSize), Color.white);
            CenterRect(slot.stripe.rectTransform, new Vector2(BandIconSize, BandIconSize));
            slot.stripe.sprite = StripeSprite();
        }

        // 号码图集: 白圆 + 黑号, 和 3D 球共用 BallNumbers-1.png
        slot.badge = MakeImage(go.transform, "Badge", Vector2.zero,
            new Vector2(32f, 32f), Color.white);
        CenterRect(slot.badge.rectTransform, new Vector2(32f, 32f));

        return slot;
    }

    static void CenterRect(RectTransform rt, Vector2 size)
    {
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = size;
    }

    // 玩家名统一从 MatchController 取, 人机/本地两套文案只维护一份
    void RefreshBandLabels()
    {
        if (_bandSides == null || _match == null) return;

        bool ai = _match.AiMode;
        if (_bandAiLabelsReady && ai == _bandAiLabels) return;

        _bandAiLabelsReady = true;
        _bandAiLabels = ai;

        if (_bandSides[0] != null) _bandSides[0].label.text = _match.PlayerName(1);
        if (_bandSides[1] != null) _bandSides[1].label.text = _match.PlayerName(2);
    }

    // 每帧只刷状态, 不重建 GameObject
    void RefreshGroupBand()
    {
        if (_groupBand == null || _match == null) return;

        CacheBalls();
        RefreshBandLabels();

        bool replaying = _replay != null && _replay.replaying;
        bool show = _match.groupsAssigned && _match.player1Group >= 0
                    && !_match.gameOver && !replaying && _ballLookupReady;

        if (_groupBand.activeSelf != show)
        {
            _groupBand.SetActive(show);
            _bandStateValid = false; // 重新显示时强制刷一次
        }
        SetHintBelowBand(show);
        if (!show) return;

        // 状态快照: 进球 / 换手 / 分组没变就不动 UI
        int mask = 0;
        for (int n = 1; n <= 15; n++)
            if (IsPotted(n)) mask |= 1 << n;

        if (_bandStateValid
            && mask == _bandPottedMask
            && _match.currentPlayer == _bandPlayer
            && _match.player1Group == _bandP1Group)
            return;

        _bandPottedMask = mask;
        _bandPlayer = _match.currentPlayer;
        _bandP1Group = _match.player1Group;
        _bandStateValid = true;

        for (int p = 0; p < 2; p++)
        {
            var side = _bandSides[p];
            int group = side.player == 1 ? _match.player1Group : 1 - _match.player1Group;
            bool current = _match.currentPlayer == side.player;

            // 当前玩家一侧亮, 另一侧压到 0.45
            side.group.alpha = current ? 1f : 0.45f;
            side.label.color = current ? Color.white : new Color(0.78f, 0.78f, 0.78f, 1f);

            bool groupCleared = true;
            for (int i = 0; i < 7; i++)
            {
                int number = group == 0 ? i + 1 : i + 9;
                bool potted = IsPotted(number);
                if (!potted) groupCleared = false;

                ApplySlot(side.slots[i], number);
                SetSlotVisible(side.slots[i], !potted);
            }

            // 8 号: 本组清完才出现, 放在靠近玩家名的里侧
            bool showEight = groupCleared && !IsPotted(8);
            ApplySlot(side.slots[7], 8);
            SetSlotVisible(side.slots[7], showEight);

            // 没 8 号时整组往玩家名方向挪一格, 不留空位
            float groupStart;
            if (side.player == 1)
                groupStart = showEight ? 0f : BandIconStep;
            else
                groupStart = BandLabelWidth + BandLabelGap
                             + (showEight ? BandIconStep : 0f);

            for (int i = 0; i < 7; i++)
                side.slots[i].rect.anchoredPosition =
                    new Vector2(groupStart + BandIconStep * i, 0f);
        }
    }

    // 没有球带时 hint 贴顶; 有球带时让到球带下面
    void SetHintBelowBand(bool below)
    {
        if (_hintBelowBand == below) return;
        _hintBelowBand = below;
        if (hintText == null) return;

        hintText.rectTransform.anchoredPosition =
            new Vector2(0f, below ? -120f : -16f);
    }

    void ApplySlot(GroupBandSlot slot, int number)
    {
        bool stripeBall = number >= 9; // 9-15: 白底 + 彩色中间带
        slot.baseImage.color = stripeBall
            ? new Color(0.95f, 0.95f, 0.93f, 1f)
            : TableBuilder.BallColor(number);

        if (slot.stripe != null)
        {
            slot.stripe.enabled = stripeBall;
            slot.stripe.color = TableBuilder.BallColor(number);
        }

        if (slot.badge != null && _numberSprites != null
            && number > 0 && number < _numberSprites.Length)
            slot.badge.sprite = _numberSprites[number];
    }

    static void SetSlotVisible(GroupBandSlot slot, bool on)
    {
        if (slot.root.activeSelf != on) slot.root.SetActive(on);
    }

    // 球是 TableBuilder 运行时生成的, Start 里不一定拿得到, 所以延迟到需要时再找
    void CacheBalls()
    {
        if (_ballLookupReady) return;

        var balls = _match != null ? _match.Balls : BallMotion.FindAll();
        if (balls == null || balls.Length == 0) return; // 还没生成, 下一帧再试

        _ballByNumber = new BallMotion[16];
        foreach (var b in balls)
            if (b != null && b.number >= 0 && b.number < 16)
                _ballByNumber[b.number] = b;

        _ballLookupReady = true;
    }

    bool IsPotted(int number)
    {
        if (_ballByNumber == null || number < 0 || number >= _ballByNumber.Length) return true;
        var b = _ballByNumber[number];
        return b == null || b.isPotted;
    }

    // 切 BallNumbers-1.png 的 4x4 号码格; 每格中间是号码圆, 四周透明
    void LoadNumberAtlas()
    {
        if (_numberSprites != null) return;

        var atlas = Resources.Load<Texture2D>("images/Balls/BallNumbers-1");
        if (atlas == null)
        {
            Debug.LogWarning("HudUI: 找不到 images/Balls/BallNumbers-1, 球带号码将为空");
            return;
        }

        _numberSprites = new Sprite[17]; // 0 不用, 1-16
        float w = atlas.width;
        float h = atlas.height;
        for (int n = 1; n <= 16; n++)
        {
            // 和 3D 球共用 TableBuilder 的 4x4 格子映射; 只切中间 50% 的号码圆
            var cell = TableBuilder.BallNumberCell(n);
            var rect = new Rect((cell.x + cell.z * 0.25f) * w,
                                (cell.y + cell.w * 0.25f) * h,
                                cell.z * 0.5f * w,
                                cell.w * 0.5f * h);
            var sprite = Sprite.Create(atlas, rect, new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect); // FullRect: 图集不可读也能建 Sprite
            sprite.name = "BallNumber_" + n;
            _numberSprites[n] = sprite;
        }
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
        t.raycastTarget = false;

        // 统一黑描边: 背景亮时文字也能看清 (只加渲染顶点, 不动布局)
        var outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
        float d = Mathf.Clamp(size * 0.04f, 1f, 2.5f);
        outline.effectDistance = new Vector2(d, -d);
        outline.useGraphicAlpha = true;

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

    // 操作提示 (CueController / ReplaySystem 用), 不会清掉比赛事件
    public void SetHint(string s)
    {
        if (_controlHint == s) return;
        _controlHint = s;
        RefreshHint();
    }

    // 比赛事件 (MatchController 用), 单独占 hint 的主信息
    public void SetEventText(string s)
    {
        if (_eventText == s) return;
        _eventText = s;
        RefreshHint();
    }

    void RefreshHint()
    {
        if (hintText == null) return;

        if (string.IsNullOrEmpty(_controlHint))
            hintText.text = _eventText;
        else if (string.IsNullOrEmpty(_eventText))
            hintText.text = _controlHint;
        else
            hintText.text = _eventText + "    " + _controlHint;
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

    // 花色球的彩色横带: 圆形裁切 + 中间一条带, 和 3D 球的 _StripeWidth = 0.55 对齐
    Sprite StripeSprite()
    {
        if (_stripeSprite != null) return _stripeSprite;

        int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        var px = new Color32[n * n];

        float c = (n - 1) * 0.5f;
        float rad = c - 1f;
        float half = n * 0.275f; // 0.55 / 2

        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = x - c;
                float dy = y - c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Min(Mathf.Clamp01(rad - d),
                                    Mathf.Clamp01(half - Mathf.Abs(dy)));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }

        tex.SetPixels32(px);
        tex.Apply();
        _stripeSprite = Sprite.Create(tex, new Rect(0f, 0f, n, n),
            new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        return _stripeSprite;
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
