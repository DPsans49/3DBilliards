using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// 开始游戏主菜单 + 设置 + 教程.
// 场景是运行时生成的, 所以这里也用 RuntimeInitializeOnLoadMethod 自举,
// 不去手改 SampleScene.unity, 也不依赖场景里预先摆好的 Canvas.
[DefaultExecutionOrder(200)]
public class MainMenuUI : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (FindFirstObjectByType<MainMenuUI>() != null) return;

        var go = new GameObject("MainMenu");
        go.AddComponent<MainMenuUI>();
    }

    const string PrefPrefix = "Billiards.Menu.";
    static string Pref(string key) => PrefPrefix + key;

    // ---- 配色: 直角、灰白按钮, 不用圆角卡片 ----
    static readonly Color PanelColor = new Color(0.045f, 0.052f, 0.065f, 0.95f);
    static readonly Color PausePanelColor = new Color(0.045f, 0.052f, 0.065f, 0.88f);
    static readonly Color TextColor = new Color(0.95f, 0.95f, 0.95f, 1f);
    static readonly Color BodyColor = new Color(0.84f, 0.85f, 0.86f, 1f);
    static readonly Color MutedColor = new Color(0.62f, 0.63f, 0.65f, 1f);
    static readonly Color ButtonFill = new Color(0.84f, 0.85f, 0.86f, 1f);
    static readonly Color ButtonTextColor = new Color(0.07f, 0.07f, 0.08f, 1f);
    static readonly Color SlotColor = new Color(0.14f, 0.15f, 0.17f, 1f);
    static readonly Color LineColor = new Color(0.48f, 0.49f, 0.51f, 1f);

    TimeOfDay _tod;
    CameraRig _rig;
    CueController _cue;
    MatchController _match;
    ReplaySystem _replay;
    HudUI _hud;
    GameObject _hudCanvas;

    Font _font;
    Sprite _checkSprite;
    Sprite _whiteSprite;

    GameObject _menuRoot;
    GameObject _settingsRoot;
    GameObject _tutorialRoot;
    GameObject _pauseRoot;
    GameObject _modeRoot;
    GameObject _dim;

    // 电脑对手 / 对局模式
    BilliardAI _ai;
    bool _aiMode;
    Button _continueButton; // 模式选择里的“继续游戏”, 按需显示/隐藏
    Text _continueModeText; // 提示“继续游戏”对应的是哪个模式
    RectTransform _aiButtonRect;
    RectTransform _localButtonRect;
    RectTransform _backButtonRect;
    Vector2 _aiButtonBasePos;
    Vector2 _localButtonBasePos;
    Vector2 _backButtonBasePos;
    const float ModeButtonsContinueShift = 118f; // 出现“继续游戏”时下面按钮整体下移的距离

    Slider _lookSlider;
    Text _lookValue;
    Slider _flySlider;
    Text _flyValue;

    Toggle _fixedSunToggle;
    Slider _hourSlider;
    Text _hourValue;
    Toggle _followSystemToggle;
    Slider _timeSpeedSlider;
    Text _timeSpeedValue;

    Toggle _cloudToggle;
    Slider _cloudCoverageSlider;
    Text _cloudCoverageValue;
    Slider _cloudStrengthSlider;
    Text _cloudStrengthValue;
    Slider _cloudScaleSlider;
    Text _cloudScaleValue;
    Slider _cloudDriftSlider;
    Text _cloudDriftValue;

    Slider _moonSlider;
    Text _moonValue;
    Slider _lampSlider;
    Text _lampValue;
    Slider _sunScaleSlider;
    Text _sunScaleValue;
    Slider _ambientScaleSlider;
    Text _ambientScaleValue;

    Toggle _rememberToggle;

    bool _settingsFromPause;
    bool _remember = true;
    bool _dirty;

    void Start()
    {
        _tod = FindFirstObjectByType<TimeOfDay>();
        _rig = FindFirstObjectByType<CameraRig>();
        _cue = FindFirstObjectByType<CueController>();
        _match = FindFirstObjectByType<MatchController>();
        _replay = FindFirstObjectByType<ReplaySystem>();
        _hud = FindFirstObjectByType<HudUI>();

        // 电脑对手由 MatchController 运行时挂上; 兜底: 找不到就自己补一个
        _ai = _match != null ? _match.GetComponent<BilliardAI>() : FindFirstObjectByType<BilliardAI>();
        if (_ai == null && _match != null)
            _ai = _match.gameObject.AddComponent<BilliardAI>();

        // 有存档就先覆盖场景默认值, 再建 UI
        _remember = PlayerPrefs.GetInt(Pref("remember"), 1) == 1;
        if (_remember) LoadSavedSettings();

        // 用 HUD 上已经配好的中文字体; 拿不到就退回系统雅黑, 绝不能用默认 Arial(中文会变方块)
        if (_hud != null)
        {
            _font = _hud.customFont;

            var hudCanvas = _hud.transform.Find("HUD");
            if (hudCanvas != null) _hudCanvas = hudCanvas.gameObject;
        }

        if (_font == null)
            _font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Noto Sans CJK SC" }, 30);

        if (_font == null)
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        EnsureEventSystem();
        BuildUI();

        ShowMainMenu(true);
    }

    void Update()
    {
        SyncTimeUI();
        HandleEscape();
    }

    void SyncTimeUI()
    {
        // 跟随系统时间 / 自动推进时, 设置页里的“固定时间”只负责显示当前时间
        if (_tod == null || _settingsRoot == null || !_settingsRoot.activeSelf) return;
        if (!_tod.useSystemClock && !_tod.autoAdvance) return;
        if (_hourSlider == null) return;

        if (Mathf.Abs(_hourSlider.value - _tod.hour) > 0.001f)
        {
            _hourSlider.SetValueWithoutNotify(_tod.hour);
            if (_hourValue != null) _hourValue.text = FormatHour(_tod.hour);
        }
    }

    void HandleEscape()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        // 回放中 Esc 归 ReplaySystem 管; 它退出回放的那一帧也不要再开暂停
        if (_replay != null)
        {
            if (_replay.isActiveAndEnabled && _replay.replaying) return;
            if (_replay.escapeFrame == Time.frameCount) return;
        }

        if (!kb.escapeKey.wasPressedThisFrame) return;

        if (_settingsRoot != null && _settingsRoot.activeSelf)
        {
            BackFromSettings();
            return;
        }

        if (_tutorialRoot != null && _tutorialRoot.activeSelf)
        {
            BackToMainMenu();
            return;
        }

        // 模式选择界面: Esc 回主菜单, 不打开暂停
        if (_modeRoot != null && _modeRoot.activeSelf)
        {
            BackFromModeMenu();
            return;
        }

        if (_pauseRoot != null && _pauseRoot.activeSelf)
        {
            BeginGameplay();
            return;
        }

        if (_menuRoot != null && _menuRoot.activeSelf) return;

        if (_pauseRoot != null) OpenPauseMenu();
    }

    // 新 Input System 下 uGUI 必须用 InputSystemUIInputModule, 场景里没有 EventSystem 就自己建一个
    static void EnsureEventSystem()
    {
        var es = FindFirstObjectByType<EventSystem>();

        if (es == null)
        {
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            var module = go.GetComponent<InputSystemUIInputModule>();
            if (module != null) module.AssignDefaultActions();
            return;
        }

        if (es.GetComponent<InputSystemUIInputModule>() == null)
        {
            var module = es.gameObject.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }
    }

    // ---------------- 构建 UI ----------------

    void BuildUI()
    {
        var canvasGO = new GameObject("MainMenuCanvas",
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);

        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;   // 盖住 HudUI 的 Canvas

        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // 半透明压暗层: 既能看清背后的场景, 又挡住所有点击
        var dim = MakeImage(canvasGO.transform, "Dim", Vector2.zero, Vector2.zero,
            new Color(0f, 0f, 0f, 0.62f));
        Stretch(dim.rectTransform);
        dim.raycastTarget = true;
        _dim = dim.gameObject;

        _menuRoot = new GameObject("Menu", typeof(RectTransform));
        _menuRoot.transform.SetParent(canvasGO.transform, false);
        Stretch(_menuRoot.GetComponent<RectTransform>());
        BuildMainMenu(_menuRoot.transform);

        _settingsRoot = new GameObject("Settings", typeof(RectTransform));
        _settingsRoot.transform.SetParent(canvasGO.transform, false);
        Stretch(_settingsRoot.GetComponent<RectTransform>());
        BuildSettings(_settingsRoot.transform);

        _tutorialRoot = new GameObject("Tutorial", typeof(RectTransform));
        _tutorialRoot.transform.SetParent(canvasGO.transform, false);
        Stretch(_tutorialRoot.GetComponent<RectTransform>());
        BuildTutorial(_tutorialRoot.transform);

        _pauseRoot = new GameObject("Pause", typeof(RectTransform));
        _pauseRoot.transform.SetParent(canvasGO.transform, false);
        Stretch(_pauseRoot.GetComponent<RectTransform>());
        BuildPauseMenu(_pauseRoot.transform);

        // 开始游戏后的模式选择
        _modeRoot = new GameObject("ModeSelect", typeof(RectTransform));
        _modeRoot.transform.SetParent(canvasGO.transform, false);
        Stretch(_modeRoot.GetComponent<RectTransform>());
        BuildModeMenu(_modeRoot.transform);

        _settingsRoot.SetActive(false);
        _tutorialRoot.SetActive(false);
        _pauseRoot.SetActive(false);
        _modeRoot.SetActive(false);
    }

    void BuildMainMenu(Transform parent)
    {
        // 不用卡片, 标题和按钮直接放在压暗的场景上; 按钮一律直角
        var title = MakeText(parent, "Title", "3D 台球", 68, TextAnchor.MiddleCenter,
            TextColor, FontStyle.Bold);
        SetRect(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, 205f), new Vector2(600f, 100f));
        AddShadow(title, 3f);

        var start = MakeButton(parent, "开始游戏", new Vector2(0f, 78f), new Vector2(340f, 66f));
        start.onClick.AddListener(OpenModeMenu);

        var settings = MakeButton(parent, "设置", new Vector2(0f, -6f), new Vector2(340f, 66f));
        settings.onClick.AddListener(OpenSettingsFromMain);

        var tutorial = MakeButton(parent, "教程", new Vector2(0f, -90f), new Vector2(340f, 66f));
        tutorial.onClick.AddListener(OpenTutorial);

        var quit = MakeButton(parent, "退出", new Vector2(0f, -174f), new Vector2(340f, 66f));
        quit.onClick.AddListener(QuitGame);
    }

    void BuildSettings(Transform parent)
    {
        // 设置窗口拉高到几乎占满屏幕, 左右各留 120px
        var card = MakePanel(parent, "SettingsCard", new Vector2(1680f, 1000f), PanelColor);

        var title = MakeText(card, "Title", "设置", 54, TextAnchor.MiddleCenter,
            TextColor, FontStyle.Bold);
        SetRect(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(600f, 64f));

        var subtitle = MakeText(card, "Subtitle", "所有调整立即生效", 20,
            TextAnchor.MiddleCenter, MutedColor);
        SetRect(subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -128f), new Vector2(600f, 30f));

        MakeSectionHeader(card, "操作", 120f, 220f);
        MakeSectionHeader(card, "时间", 120f, 384f);
        MakeSectionHeader(card, "灯光", 120f, 672f);
        MakeSectionHeader(card, "云", 880f, 220f);
        MakeSectionHeader(card, "亮度", 880f, 570f);

        // ---- 左列: 操作 ----
        var lookRow = MakeRow(card, "Row_LookSensitivity", 120f, 260f);
        AddRowLabel(lookRow, "转向灵敏度");
        _lookSlider = MakeSlider(lookRow, 200f, 340f, 0.05f, 1f,
            _rig != null ? _rig.lookSensitivity : 0.25f, out _lookValue);
        _lookSlider.onValueChanged.AddListener(OnLookSensitivityChanged);

        var flyRow = MakeRow(card, "Row_FlySpeed", 120f, 322f);
        AddRowLabel(flyRow, "自由飞行速度");
        _flySlider = MakeSlider(flyRow, 200f, 340f, 0.25f, 5f,
            _rig != null ? _rig.flySpeed : 1.25f, out _flyValue);
        _flySlider.onValueChanged.AddListener(OnFlySpeedChanged);

        // ---- 左列: 时间 ----
        var sunRow = MakeRow(card, "Row_FixedSun", 120f, 424f);
        _fixedSunToggle = MakeToggle(sunRow, "固定太阳", IsSunFixed());
        _fixedSunToggle.onValueChanged.AddListener(OnFixedSunChanged);

        var hourRow = MakeRow(card, "Row_FixedHour", 120f, 486f);
        AddRowLabel(hourRow, "固定时间");
        _hourSlider = MakeSlider(hourRow, 200f, 340f, 0f, 24f,
            _tod != null ? _tod.hour : 17f, out _hourValue, null);
        _hourValue.text = FormatHour(_hourSlider.value);
        _hourSlider.onValueChanged.AddListener(OnHourChanged);

        var followRow = MakeRow(card, "Row_FollowSystem", 120f, 548f);
        _followSystemToggle = MakeToggle(followRow, "跟随系统时间",
            _tod != null && _tod.useSystemClock);
        _followSystemToggle.onValueChanged.AddListener(OnFollowSystemChanged);

        var speedRow = MakeRow(card, "Row_TimeSpeed", 120f, 610f);
        AddRowLabel(speedRow, "游戏内时间流速");
        _timeSpeedSlider = MakeSlider(speedRow, 200f, 340f, 0.1f, 10f,
            _tod != null ? _tod.minutesPerSecond : 1f, out _timeSpeedValue, "0.0");
        _timeSpeedSlider.onValueChanged.AddListener(OnTimeSpeedChanged);

        // ---- 左列: 灯光 ----
        var moonRow = MakeRow(card, "Row_Moon", 120f, 734f);
        AddRowLabel(moonRow, "月光强度");
        _moonSlider = MakeSlider(moonRow, 200f, 340f, 0f, 1f,
            _tod != null ? _tod.moonIntensity : 0.45f, out _moonValue);
        _moonSlider.onValueChanged.AddListener(OnMoonChanged);

        var lampRow = MakeRow(card, "Row_Lamp", 120f, 796f);
        AddRowLabel(lampRow, "路灯强度");
        _lampSlider = MakeSlider(lampRow, 200f, 340f, 0f, 5f,
            _tod != null ? _tod.lampIntensity : 2.2f, out _lampValue);
        _lampSlider.onValueChanged.AddListener(OnLampChanged);

        // ---- 右列: 云 ----
        var cloudRow = MakeRow(card, "Row_Clouds", 880f, 260f);
        _cloudToggle = MakeToggle(cloudRow, "生成云", _tod == null || _tod.enableClouds);
        _cloudToggle.onValueChanged.AddListener(OnCloudsChanged);

        var covRow = MakeRow(card, "Row_CloudCoverage", 880f, 322f);
        AddRowLabel(covRow, "云量");
        _cloudCoverageSlider = MakeSlider(covRow, 200f, 340f, 0f, 1f,
            _tod != null ? _tod.cloudCoverage : 0.52f, out _cloudCoverageValue);
        _cloudCoverageSlider.onValueChanged.AddListener(OnCloudCoverageChanged);

        var strRow = MakeRow(card, "Row_CloudStrength", 880f, 384f);
        AddRowLabel(strRow, "云强度");
        _cloudStrengthSlider = MakeSlider(strRow, 200f, 340f, 0f, 1f,
            _tod != null ? _tod.cloudStrength : 1f, out _cloudStrengthValue);
        _cloudStrengthSlider.onValueChanged.AddListener(OnCloudStrengthChanged);

        var scaleRow = MakeRow(card, "Row_CloudScale", 880f, 446f);
        AddRowLabel(scaleRow, "云尺度");
        _cloudScaleSlider = MakeSlider(scaleRow, 200f, 340f, 0.05f, 2f,
            _tod != null ? _tod.cloudScale : 0.35f, out _cloudScaleValue);
        _cloudScaleSlider.onValueChanged.AddListener(OnCloudScaleChanged);

        var driftRow = MakeRow(card, "Row_CloudDrift", 880f, 508f);
        AddRowLabel(driftRow, "云漂移速度");
        _cloudDriftSlider = MakeSlider(driftRow, 200f, 340f, 0f, 0.2f,
            _tod != null ? _tod.cloudDriftSpeed : 0.03f, out _cloudDriftValue, "0.000");
        _cloudDriftSlider.onValueChanged.AddListener(OnCloudDriftChanged);

        // ---- 右列: 亮度 ----
        var sunScaleRow = MakeRow(card, "Row_SunScale", 880f, 610f);
        AddRowLabel(sunScaleRow, "太阳亮度");
        _sunScaleSlider = MakeSlider(sunScaleRow, 200f, 340f, 0.5f, 1.5f,
            _tod != null ? _tod.sunIntensityScale : 1f, out _sunScaleValue);
        _sunScaleSlider.onValueChanged.AddListener(OnSunScaleChanged);

        var ambientRow = MakeRow(card, "Row_AmbientScale", 880f, 672f);
        AddRowLabel(ambientRow, "环境光强度");
        _ambientScaleSlider = MakeSlider(ambientRow, 200f, 340f, 0.5f, 1.5f,
            _tod != null ? _tod.ambientScale : 1f, out _ambientScaleValue);
        _ambientScaleSlider.onValueChanged.AddListener(OnAmbientScaleChanged);

        // ---- 底部: 记住设置 ----
        var rememberRow = MakeRow(card, "Row_Remember", 120f, 900f);
        rememberRow.sizeDelta = new Vector2(520f, 56f);
        _rememberToggle = MakeToggle(rememberRow, "记住设置", _remember);
        _rememberToggle.onValueChanged.AddListener(OnRememberChanged);

        var back = MakeButton(card, "返回", Vector2.zero, new Vector2(280f, 62f));
        SetRect(back.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 56f), new Vector2(280f, 62f));
        back.onClick.AddListener(BackFromSettings);

        RefreshSettingStates();
    }

    void BuildTutorial(Transform parent)
    {
        var card = MakePanel(parent, "TutorialCard", new Vector2(1500f, 900f), PanelColor);

        var title = MakeText(card, "Title", "操作教程", 50, TextAnchor.MiddleCenter,
            TextColor, FontStyle.Bold);
        SetRect(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(600f, 64f));

        const string leftText =
            "【视角】\n" +
            "· 按住鼠标右键拖动：转动视角 / 击球方向\n" +
            "· 按住右键时：显示瞄准线\n" +
            "· Tab：进入 / 退出自由观察模式\n" +
            "· 自由观察：WASD 平移，空格上升，左 Ctrl 下降\n" +
            "· 自由观察：按住左 Shift 加速\n" +
            "\n" +
            "【击球】\n" +
            "· 按住鼠标左键：蓄力，松开击球\n" +
            "· 蓄力条：屏幕下方\n" +
            "· 击球点：拖动屏幕右下圆盘里的红点\n" +
            "· 白球落袋：移动鼠标选择位置，左键放置";

        const string rightText =
            "【对局】\n" +
            "· 游戏中按 Esc：暂停 / 继续游戏\n" +
            "· 结算后按 P：回放本局\n" +
            "· 回放中按 P 或 Esc：退出回放\n" +
            "· 回放中按 R：重新开始\n" +
            "· 对局结束后按 R：重新开始\n" +
            "\n" +
            "【注意】\n" +
            "· 观察模式下不能击球，按 Tab 返回\n" +
            "· 回放中不能切换观察模式\n";

        var left = MakeText(card, "Left", leftText, 22, TextAnchor.UpperLeft, BodyColor);
        left.lineSpacing = 1.3f;
        SetRect(left.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, 1f), new Vector2(110f, -150f), new Vector2(600f, 600f));

        var right = MakeText(card, "Right", rightText, 22, TextAnchor.UpperLeft, BodyColor);
        right.lineSpacing = 1.3f;
        SetRect(right.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, 1f), new Vector2(790f, -150f), new Vector2(600f, 600f));

        var back = MakeButton(card, "返回主菜单", Vector2.zero, new Vector2(280f, 62f));
        SetRect(back.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 50f), new Vector2(280f, 62f));
        back.onClick.AddListener(BackToMainMenu);
    }

    void BuildPauseMenu(Transform parent)
    {
        var card = MakePanel(parent, "PauseCard", new Vector2(640f, 660f), PausePanelColor);

        var title = MakeText(card, "Title", "暂停", 54, TextAnchor.MiddleCenter,
            TextColor, FontStyle.Bold);
        SetRect(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, 245f), new Vector2(600f, 70f));

        var resume = MakeButton(card, "回到游戏", new Vector2(0f, 140f), new Vector2(320f, 66f));
        resume.onClick.AddListener(ResumeGame);

        var restart = MakeButton(card, "重开本局", new Vector2(0f, 50f), new Vector2(320f, 66f));
        restart.onClick.AddListener(RestartCurrentGame);

        var settings = MakeButton(card, "设置", new Vector2(0f, -40f), new Vector2(320f, 66f));
        settings.onClick.AddListener(OpenSettingsFromPause);

        var main = MakeButton(card, "回到主界面", new Vector2(0f, -130f), new Vector2(320f, 66f));
        main.onClick.AddListener(ReturnToMainMenu);

        var hint = MakeText(card, "Hint", "按 Esc 继续游戏", 18,
            TextAnchor.MiddleCenter, MutedColor);
        SetRect(hint.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -270f), new Vector2(600f, 30f));
    }

    // 模式选择: 继续游戏 / 人机对战 / 本地双人 / 返回
    void BuildModeMenu(Transform parent)
    {
        var card = MakePanel(parent, "ModeCard", new Vector2(780f, 760f), PanelColor);

        var title = MakeText(card, "Title", "选择模式", 54, TextAnchor.MiddleCenter,
            TextColor, FontStyle.Bold);
        SetRect(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, 280f), new Vector2(600f, 70f));

        var subtitle = MakeText(card, "Subtitle",
            "人机对战: 你执玩家, 电脑执台球bot\n本地双人: 同一台电脑轮流击球",
            22, TextAnchor.MiddleCenter, MutedColor);
        SetRect(subtitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, 200f), new Vector2(680f, 80f));

        var cont = MakeButton(card, "继续游戏", new Vector2(0f, 70f), new Vector2(380f, 70f));
        cont.onClick.AddListener(ContinueGame);
        _continueButton = cont;
        cont.gameObject.SetActive(false);

        // 继续游戏上面的一行小字: 说明这次继续的是哪种模式
        _continueModeText = MakeText(card, "ContinueModeText", "", 22,
            TextAnchor.MiddleCenter, BodyColor);
        SetRect(_continueModeText.rectTransform, new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 136f), new Vector2(680f, 30f));
        _continueModeText.gameObject.SetActive(false);

        // 没有“继续游戏”时, 这三个按钮靠近副标题; 出现继续时整体下移
        var ai = MakeButton(card, "人机对战", new Vector2(0f, 100f), new Vector2(380f, 70f));
        ai.onClick.AddListener(StartGameWithAi);
        _aiButtonRect = ai.GetComponent<RectTransform>();
        _aiButtonBasePos = _aiButtonRect.anchoredPosition;

        var local = MakeButton(card, "本地双人", new Vector2(0f, 10f), new Vector2(380f, 70f));
        local.onClick.AddListener(StartGameLocal);
        _localButtonRect = local.GetComponent<RectTransform>();
        _localButtonBasePos = _localButtonRect.anchoredPosition;

        var back = MakeButton(card, "返回主菜单", new Vector2(0f, -88f), new Vector2(380f, 62f));
        back.onClick.AddListener(BackFromModeMenu);
        _backButtonRect = back.GetComponent<RectTransform>();
        _backButtonBasePos = _backButtonRect.anchoredPosition;

        var hint = MakeText(card, "Hint", "按 Esc 也可以返回主菜单", 18,
            TextAnchor.MiddleCenter, MutedColor);
        SetRect(hint.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -300f), new Vector2(600f, 30f));
    }

    void MakeSectionHeader(Transform parent, string text, float x, float y)
    {
        var header = MakeText(parent, "Header_" + text, text, 20, TextAnchor.MiddleLeft, MutedColor);
        SetRect(header.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(680f, 28f));
    }

    RectTransform MakeRow(Transform parent, string name, float x, float y)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(680f, 56f);
        return rt;
    }

    void AddRowLabel(RectTransform row, string label)
    {
        var text = MakeText(row, "Label", label, 24, TextAnchor.MiddleLeft, TextColor);
        SetRect(text.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f),
            new Vector2(0f, 0.5f), Vector2.zero, new Vector2(190f, 0f));
    }

    Slider MakeSlider(RectTransform row, float x, float width, float min, float max,
                      float value, out Text valueText, string format = "0.00")
    {
        var go = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
        go.transform.SetParent(row, false);

        var rt = go.GetComponent<RectTransform>();
        SetRect(rt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(x, 0f), new Vector2(width, 34f));

        // 透明的整行点击区: 滑条只有 10px 高, 直接点轨道太难点
        var hit = MakeImage(go.transform, "HitArea", Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0f));
        Stretch(hit.rectTransform);
        hit.raycastTarget = true;

        var bg = MakeImage(go.transform, "Background", Vector2.zero, Vector2.zero, SlotColor);
        SetRect(bg.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 10f));
        bg.raycastTarget = true;

        var fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(go.transform, false);
        var fillAreaRect = fillArea.GetComponent<RectTransform>();
        SetRect(fillAreaRect, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-16f, 10f));

        var fill = MakeImage(fillArea.transform, "Fill", Vector2.zero, Vector2.zero, ButtonFill);
        Stretch(fill.rectTransform);

        var slideArea = new GameObject("Handle Slide Area", typeof(RectTransform));
        slideArea.transform.SetParent(go.transform, false);
        var slideAreaRect = slideArea.GetComponent<RectTransform>();
        SetRect(slideAreaRect, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-20f, 0f));

        var handle = MakeImage(slideArea.transform, "Handle", Vector2.zero, new Vector2(18f, 18f),
            Color.white);
        handle.raycastTarget = true;
        SetRect(handle.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 18f));

        var slider = go.GetComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = min;
        slider.maxValue = max;
        slider.wholeNumbers = false;
        slider.value = Mathf.Clamp(value, min, max);

        valueText = MakeText(row, "Value", "0.00", 22, TextAnchor.MiddleRight, MutedColor);
        SetRect(valueText.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(1f, 0.5f), Vector2.zero, new Vector2(120f, 40f));
        valueText.text = format != null ? slider.value.ToString(format) : slider.value.ToString();

        return slider;
    }

    Toggle MakeToggle(RectTransform row, string label, bool isOn)
    {
        // 整行都能点
        var hit = MakeImage(row, "HitArea", Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0f));
        Stretch(hit.rectTransform);
        hit.raycastTarget = true;

        // 直角方框: 外圈亮边 + 内圈深色, 打开时显示白色对勾
        var box = MakeImage(row, "Box", Vector2.zero, new Vector2(26f, 26f), LineColor);
        SetRect(box.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f), Vector2.zero, new Vector2(26f, 26f));
        box.raycastTarget = true;

        var inner = MakeImage(box.transform, "Inner", Vector2.zero, Vector2.zero, SlotColor);
        Stretch(inner.rectTransform);
        inner.rectTransform.offsetMin = new Vector2(2f, 2f);
        inner.rectTransform.offsetMax = new Vector2(-2f, -2f);

        var check = MakeImage(box.transform, "Check", Vector2.zero, Vector2.zero, TextColor);
        Stretch(check.rectTransform);
        check.rectTransform.offsetMin = new Vector2(5f, 5f);
        check.rectTransform.offsetMax = new Vector2(-5f, -5f);
        check.sprite = CheckSprite();

        var text = MakeText(row, "Label", label, 24, TextAnchor.MiddleLeft, TextColor);
        SetRect(text.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f), new Vector2(40f, 0f),
            new Vector2(Mathf.Max(120f, row.sizeDelta.x - 48f), 40f));
        text.raycastTarget = true;   // 点文字也能切换

        var toggle = row.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = box;
        toggle.graphic = check;
        toggle.toggleTransition = Toggle.ToggleTransition.None;
        toggle.isOn = isOn;

        return toggle;
    }

    Button MakeButton(Transform parent, string label, Vector2 pos, Vector2 size)
    {
        var go = new GameObject("Button_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        var rt = go.GetComponent<RectTransform>();
        SetRect(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            pos, size);

        var img = go.GetComponent<Image>();
        img.sprite = WhiteSprite();
        img.type = Image.Type.Simple;
        img.color = Color.white;
        img.raycastTarget = true;

        var btn = go.GetComponent<Button>();
        btn.targetGraphic = img;

        var colors = btn.colors;
        colors.normalColor = ButtonFill;
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.62f, 0.63f, 0.65f, 1f);
        colors.selectedColor = ButtonFill;
        colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.06f;
        btn.colors = colors;

        var text = MakeText(go.transform, "Label", label, 28, TextAnchor.MiddleCenter,
            ButtonTextColor, FontStyle.Normal);
        Stretch(text.rectTransform);

        return btn;
    }

    // ---------------- 菜单行为 ----------------

    void ShowMainMenu(bool placeCamera)
    {
        if (placeCamera) PlaceMenuCamera();

        _menuRoot.SetActive(true);
        _settingsRoot.SetActive(false);
        if (_tutorialRoot != null) _tutorialRoot.SetActive(false);
        if (_pauseRoot != null) _pauseRoot.SetActive(false);
        if (_modeRoot != null) _modeRoot.SetActive(false);
        if (_dim != null) _dim.SetActive(true);
        _settingsFromPause = false;
        PauseGame();
    }

    void PauseGame()
    {
        Time.timeScale = 0f;

        // 暂停时 AI 一起停, 避免它的计时器/状态机继续走
        if (_ai != null) _ai.SetAiEnabled(false);

        // 先取消蓄力/击球点拖动, 否则暂停期间松开左键, 恢复后会立刻打出一杆
        if (_cue != null) _cue.CancelInteraction();

        if (_rig != null) _rig.enabled = false;
        if (_cue != null) _cue.enabled = false;
        if (_match != null) _match.enabled = false;
        if (_replay != null) _replay.enabled = false;

        if (_hudCanvas != null) _hudCanvas.SetActive(false);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void OpenPauseMenu()
    {
        _settingsFromPause = false;
        _menuRoot.SetActive(false);
        _settingsRoot.SetActive(false);
        if (_tutorialRoot != null) _tutorialRoot.SetActive(false);
        if (_pauseRoot != null) _pauseRoot.SetActive(true);
        if (_dim != null) _dim.SetActive(true);
        PauseGame();
    }

    void OpenSettingsFromMain()
    {
        OpenSettings(false);
    }

    void OpenSettingsFromPause()
    {
        OpenSettings(true);
    }

    void OpenSettings(bool fromPause)
    {
        _settingsFromPause = fromPause;
        SyncSettingsUI();

        _menuRoot.SetActive(false);
        if (_pauseRoot != null) _pauseRoot.SetActive(false);
        if (_tutorialRoot != null) _tutorialRoot.SetActive(false);
        _settingsRoot.SetActive(true);
        if (_dim != null) _dim.SetActive(true);
        PauseGame();
    }

    void OpenTutorial()
    {
        _settingsFromPause = false;
        _menuRoot.SetActive(false);
        _settingsRoot.SetActive(false);
        if (_pauseRoot != null) _pauseRoot.SetActive(false);
        if (_tutorialRoot != null) _tutorialRoot.SetActive(true);
        if (_dim != null) _dim.SetActive(true);
        PauseGame();
    }

    void BackFromSettings()
    {
        SaveIfDirty();
        _settingsRoot.SetActive(false);

        if (_settingsFromPause)
        {
            _settingsFromPause = false;
            if (_pauseRoot != null) _pauseRoot.SetActive(true);
            if (_dim != null) _dim.SetActive(true);
            PauseGame();
        }
        else
        {
            ShowMainMenu(false);
        }
    }

    void BackToMainMenu()
    {
        SaveIfDirty();
        ShowMainMenu(false);
    }

    void ReturnToMainMenu()
    {
        // 回到开头那个主菜单; 相机切回菜单机位, 当前对局仍停在后台
        SaveIfDirty();
        ShowMainMenu(true);
    }

    void ResumeGame()
    {
        BeginGameplay();
    }

    // 暂停菜单“重开本局”: 保持当前模式, 用完整重置入口原地开新局
    void RestartCurrentGame()
    {
        if (_match == null) return;

        // 先停掉旧 AI/托管状态; 新局由 BeginGameplay 按 _aiMode 重新启用
        if (_ai != null) _ai.SetAiEnabled(false);

        _match.RestartGame();
        BeginGameplay();
    }

    // 模式选择“继续游戏”: 不重开, 只恢复当前这一局
    void ContinueGame()
    {
        if (_match == null || !_match.MatchInProgress)
        {
            RefreshContinueButton();
            return;
        }

        if (_modeRoot != null) _modeRoot.SetActive(false);
        BeginGameplay();
    }

    // “继续游戏”只在已开局且尚未结束时显示; 初始空闲、已结束都隐藏
    void RefreshContinueButton()
    {
        bool show = _match != null && _match.MatchInProgress;

        // 模式文字必须取自 MainMenuUI._aiMode: 暂停时 AI 被禁用, BilliardAI 自己不知道模式了
        if (_continueModeText != null)
        {
            if (show)
                _continueModeText.text = "进行中的对局: " + (_aiMode ? "人机对战" : "本地双人");
            _continueModeText.gameObject.SetActive(show);
        }

        if (_continueButton != null)
            _continueButton.gameObject.SetActive(show);

        // 没有继续游戏时下面按钮贴近副标题; 有继续时给按钮和模式提示腾出位置
        float shift = show ? ModeButtonsContinueShift : 0f;
        if (_aiButtonRect != null)
            _aiButtonRect.anchoredPosition = _aiButtonBasePos - new Vector2(0f, shift);
        if (_localButtonRect != null)
            _localButtonRect.anchoredPosition = _localButtonBasePos - new Vector2(0f, shift);
        if (_backButtonRect != null)
            _backButtonRect.anchoredPosition = _backButtonBasePos - new Vector2(0f, shift);
    }

    // 主菜单"开始游戏" -> 先进模式选择
    void OpenModeMenu()
    {
        SaveIfDirty();

        _menuRoot.SetActive(false);
        _settingsRoot.SetActive(false);
        if (_tutorialRoot != null) _tutorialRoot.SetActive(false);
        if (_pauseRoot != null) _pauseRoot.SetActive(false);
        if (_modeRoot != null) _modeRoot.SetActive(true);
        if (_dim != null) _dim.SetActive(true);
        _settingsFromPause = false;
        PauseGame();
        RefreshContinueButton();
    }

    void StartGameWithAi()
    {
        StartGame(true);
    }

    void StartGameLocal()
    {
        StartGame(false);
    }

    void StartGame(bool aiMode)
    {
        _aiMode = aiMode;

        if (_modeRoot != null) _modeRoot.SetActive(false);

        // 先关掉旧模式的 AI/托管, 避免观察状态和上一局一起被带进新局
        if (_ai != null) _ai.SetAiEnabled(false);

        // 不管当前是空闲、对局进行中还是已结束, 点模式按钮都完整新开一局;
        // 新模式由 BeginGameplay() 按 _aiMode 启用
        if (_match != null) _match.RestartGame();

        BeginGameplay();
    }

    void BackFromModeMenu()
    {
        if (_modeRoot != null) _modeRoot.SetActive(false);
        ShowMainMenu(false);
    }

    void BeginGameplay()
    {
        SaveIfDirty();

        _menuRoot.SetActive(false);
        _settingsRoot.SetActive(false);
        if (_tutorialRoot != null) _tutorialRoot.SetActive(false);
        if (_pauseRoot != null) _pauseRoot.SetActive(false);
        if (_modeRoot != null) _modeRoot.SetActive(false);
        if (_dim != null) _dim.SetActive(false);
        _settingsFromPause = false;

        Time.timeScale = 1f;

        if (_rig != null) _rig.enabled = true;
        if (_match != null) _match.enabled = true;
        if (_replay != null) _replay.enabled = true;

        // 暂停时 AI 被停掉了, 恢复时按当前模式重新启用
        if (_ai != null) _ai.SetAiEnabled(_aiMode);

        if (_hudCanvas != null) _hudCanvas.SetActive(true);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // 延后一帧再开球杆: 否则按钮这次按下的左键会被 CueController 当成蓄力
        StartCoroutine(EnableCueNextFrame());
    }

    IEnumerator EnableCueNextFrame()
    {
        yield return null;

        // 恢复的那一帧如果又打开了某个菜单, 不要把球杆重新打开
        if (_menuRoot != null && _menuRoot.activeSelf) yield break;
        if (_settingsRoot != null && _settingsRoot.activeSelf) yield break;
        if (_tutorialRoot != null && _tutorialRoot.activeSelf) yield break;
        if (_pauseRoot != null && _pauseRoot.activeSelf) yield break;
        if (Time.timeScale <= 0f) yield break;

        if (_cue != null) _cue.enabled = true;
    }

    void QuitGame()
    {
        SaveIfDirty();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void PlaceMenuCamera()
    {
        var cam = Camera.main;
        if (cam == null) return;

        Vector3 target = new Vector3(0f, 0.90f, 0f);
        Vector3 pos = new Vector3(2.2f, 2.7f, -3.6f);

        cam.transform.position = pos;
        cam.transform.rotation = Quaternion.LookRotation(target - pos, Vector3.up);
    }

    // ---------------- 设置 -> 后台字段 ----------------

    bool IsSunFixed()
    {
        return _tod == null || (!_tod.useSystemClock && !_tod.autoAdvance);
    }

    void SyncSettingsUI()
    {
        if (_rig != null)
        {
            SetSlider(_lookSlider, _lookValue, _rig.lookSensitivity, "0.00");
            SetSlider(_flySlider, _flyValue, _rig.flySpeed, "0.00");
        }

        if (_tod != null)
        {
            SetToggle(_fixedSunToggle, IsSunFixed());
            SetSlider(_hourSlider, _hourValue, _tod.hour, null);
            SetToggle(_followSystemToggle, _tod.useSystemClock);
            SetSlider(_timeSpeedSlider, _timeSpeedValue, _tod.minutesPerSecond, "0.0");

            SetToggle(_cloudToggle, _tod.enableClouds);
            SetSlider(_cloudCoverageSlider, _cloudCoverageValue, _tod.cloudCoverage, "0.00");
            SetSlider(_cloudStrengthSlider, _cloudStrengthValue, _tod.cloudStrength, "0.00");
            SetSlider(_cloudScaleSlider, _cloudScaleValue, _tod.cloudScale, "0.00");
            SetSlider(_cloudDriftSlider, _cloudDriftValue, _tod.cloudDriftSpeed, "0.000");

            SetSlider(_moonSlider, _moonValue, _tod.moonIntensity, "0.00");
            SetSlider(_lampSlider, _lampValue, _tod.lampIntensity, "0.00");
            SetSlider(_sunScaleSlider, _sunScaleValue, _tod.sunIntensityScale, "0.00");
            SetSlider(_ambientScaleSlider, _ambientScaleValue, _tod.ambientScale, "0.00");
        }

        SetToggle(_rememberToggle, _remember);
        RefreshSettingStates();
    }

    static void SetSlider(Slider slider, Text label, float value, string format)
    {
        if (slider != null) slider.SetValueWithoutNotify(value);
        if (label != null) label.text = format == null ? FormatHour(value) : value.ToString(format);
    }

    static void SetToggle(Toggle toggle, bool isOn)
    {
        if (toggle != null) toggle.SetIsOnWithoutNotify(isOn);
    }

    void RefreshSettingStates()
    {
        if (_tod == null) return;

        bool fixedSun = !_tod.useSystemClock && !_tod.autoAdvance;
        bool followSystem = _tod.useSystemClock;

        if (fixedSun) SetToggle(_followSystemToggle, false);

        if (_hourSlider != null) _hourSlider.interactable = fixedSun;
        if (_followSystemToggle != null) _followSystemToggle.interactable = !fixedSun;
        if (_timeSpeedSlider != null) _timeSpeedSlider.interactable = !fixedSun && !followSystem;

        bool clouds = _tod.enableClouds;
        if (_cloudCoverageSlider != null) _cloudCoverageSlider.interactable = clouds;
        if (_cloudStrengthSlider != null) _cloudStrengthSlider.interactable = clouds;
        if (_cloudScaleSlider != null) _cloudScaleSlider.interactable = clouds;
        if (_cloudDriftSlider != null) _cloudDriftSlider.interactable = clouds;
    }

    void OnLookSensitivityChanged(float value)
    {
        if (_rig != null) _rig.lookSensitivity = value;
        if (_lookValue != null) _lookValue.text = value.ToString("0.00");
        MarkDirty();
    }

    void OnFlySpeedChanged(float value)
    {
        if (_rig != null) _rig.flySpeed = value;
        if (_flyValue != null) _flyValue.text = value.ToString("0.00");
        MarkDirty();
    }

    void OnFixedSunChanged(bool isOn)
    {
        if (_tod == null) return;

        if (isOn)
        {
            _tod.useSystemClock = false;
            _tod.autoAdvance = false;
            if (_hourSlider != null) _tod.hour = _hourSlider.value;
        }
        else
        {
            // 关掉固定太阳后默认让时间自己走; 想跟本机时钟就再打开“跟随系统时间”
            _tod.useSystemClock = false;
            _tod.autoAdvance = true;
        }

        SetToggle(_followSystemToggle, false);
        RefreshSettingStates();
        MarkDirty();
    }

    void OnHourChanged(float value)
    {
        if (_tod != null) _tod.hour = value;
        if (_hourValue != null) _hourValue.text = FormatHour(value);
        MarkDirty();
    }

    void OnFollowSystemChanged(bool isOn)
    {
        if (_tod == null) return;

        if (isOn)
        {
            _tod.useSystemClock = true;
            _tod.autoAdvance = false;
        }
        else
        {
            _tod.useSystemClock = false;
            _tod.autoAdvance = true;
        }

        RefreshSettingStates();
        MarkDirty();
    }

    void OnTimeSpeedChanged(float value)
    {
        if (_tod != null) _tod.minutesPerSecond = value;
        if (_timeSpeedValue != null) _timeSpeedValue.text = value.ToString("0.0");
        MarkDirty();
    }

    void OnCloudsChanged(bool isOn)
    {
        if (_tod != null) _tod.enableClouds = isOn;
        RefreshSettingStates();
        MarkDirty();
    }

    void OnCloudCoverageChanged(float value)
    {
        if (_tod != null) _tod.cloudCoverage = value;
        if (_cloudCoverageValue != null) _cloudCoverageValue.text = value.ToString("0.00");
        MarkDirty();
    }

    void OnCloudStrengthChanged(float value)
    {
        if (_tod != null) _tod.cloudStrength = value;
        if (_cloudStrengthValue != null) _cloudStrengthValue.text = value.ToString("0.00");
        MarkDirty();
    }

    void OnCloudScaleChanged(float value)
    {
        if (_tod != null) _tod.cloudScale = value;
        if (_cloudScaleValue != null) _cloudScaleValue.text = value.ToString("0.00");
        MarkDirty();
    }

    void OnCloudDriftChanged(float value)
    {
        if (_tod != null) _tod.cloudDriftSpeed = value;
        if (_cloudDriftValue != null) _cloudDriftValue.text = value.ToString("0.000");
        MarkDirty();
    }

    void OnMoonChanged(float value)
    {
        if (_tod != null) _tod.moonIntensity = value;
        if (_moonValue != null) _moonValue.text = value.ToString("0.00");
        MarkDirty();
    }

    void OnLampChanged(float value)
    {
        if (_tod != null) _tod.lampIntensity = value;
        if (_lampValue != null) _lampValue.text = value.ToString("0.00");
        MarkDirty();
    }

    void OnSunScaleChanged(float value)
    {
        if (_tod != null) _tod.sunIntensityScale = value;
        if (_sunScaleValue != null) _sunScaleValue.text = value.ToString("0.00");
        MarkDirty();
    }

    void OnAmbientScaleChanged(float value)
    {
        if (_tod != null) _tod.ambientScale = value;
        if (_ambientScaleValue != null) _ambientScaleValue.text = value.ToString("0.00");
        MarkDirty();
    }

    void OnRememberChanged(bool isOn)
    {
        _remember = isOn;
        _dirty = false;

        if (isOn)
        {
            SaveSettings();
        }
        else
        {
            PlayerPrefs.SetInt(Pref("remember"), 0);
            PlayerPrefs.Save();
        }
    }

    // ---------------- PlayerPrefs ----------------

    void MarkDirty()
    {
        if (_remember) _dirty = true;
    }

    void SaveIfDirty()
    {
        if (!_dirty) return;
        _dirty = false;
        if (_remember) SaveSettings();
    }

    void SaveSettings()
    {
        PlayerPrefs.SetInt(Pref("remember"), 1);

        if (_rig != null)
        {
            PlayerPrefs.SetFloat(Pref("lookSensitivity"), _rig.lookSensitivity);
            PlayerPrefs.SetFloat(Pref("flySpeed"), _rig.flySpeed);
        }

        if (_tod != null)
        {
            PlayerPrefs.SetInt(Pref("fixedSun"), IsSunFixed() ? 1 : 0);
            PlayerPrefs.SetFloat(Pref("hour"), _tod.hour);
            PlayerPrefs.SetInt(Pref("followSystem"), _tod.useSystemClock ? 1 : 0);
            PlayerPrefs.SetFloat(Pref("minutesPerSecond"), _tod.minutesPerSecond);

            PlayerPrefs.SetInt(Pref("clouds"), _tod.enableClouds ? 1 : 0);
            PlayerPrefs.SetFloat(Pref("cloudCoverage"), _tod.cloudCoverage);
            PlayerPrefs.SetFloat(Pref("cloudStrength"), _tod.cloudStrength);
            PlayerPrefs.SetFloat(Pref("cloudScale"), _tod.cloudScale);
            PlayerPrefs.SetFloat(Pref("cloudDrift"), _tod.cloudDriftSpeed);

            PlayerPrefs.SetFloat(Pref("moonIntensity"), _tod.moonIntensity);
            PlayerPrefs.SetFloat(Pref("lampIntensity"), _tod.lampIntensity);
            PlayerPrefs.SetFloat(Pref("sunIntensityScale"), _tod.sunIntensityScale);
            PlayerPrefs.SetFloat(Pref("ambientScale"), _tod.ambientScale);
        }

        PlayerPrefs.Save();
    }

    void LoadSavedSettings()
    {
        if (_rig != null)
        {
            _rig.lookSensitivity = Mathf.Clamp(
                PlayerPrefs.GetFloat(Pref("lookSensitivity"), _rig.lookSensitivity), 0.05f, 1f);
            _rig.flySpeed = Mathf.Clamp(
                PlayerPrefs.GetFloat(Pref("flySpeed"), _rig.flySpeed), 0.25f, 5f);
        }

        if (_tod == null) return;

        bool fixedSun = PlayerPrefs.GetInt(Pref("fixedSun"), IsSunFixed() ? 1 : 0) == 1;
        bool followSystem = PlayerPrefs.GetInt(Pref("followSystem"),
            _tod.useSystemClock ? 1 : 0) == 1;

        _tod.hour = Mathf.Clamp(PlayerPrefs.GetFloat(Pref("hour"), _tod.hour), 0f, 24f);
        _tod.minutesPerSecond = Mathf.Clamp(
            PlayerPrefs.GetFloat(Pref("minutesPerSecond"), _tod.minutesPerSecond), 0.1f, 10f);

        if (fixedSun)
        {
            _tod.useSystemClock = false;
            _tod.autoAdvance = false;
        }
        else if (followSystem)
        {
            _tod.useSystemClock = true;
            _tod.autoAdvance = false;
        }
        else
        {
            _tod.useSystemClock = false;
            _tod.autoAdvance = true;
        }

        _tod.enableClouds = PlayerPrefs.GetInt(Pref("clouds"), _tod.enableClouds ? 1 : 0) == 1;
        _tod.cloudCoverage = Mathf.Clamp(
            PlayerPrefs.GetFloat(Pref("cloudCoverage"), _tod.cloudCoverage), 0f, 1f);
        _tod.cloudStrength = Mathf.Clamp(
            PlayerPrefs.GetFloat(Pref("cloudStrength"), _tod.cloudStrength), 0f, 1f);
        _tod.cloudScale = Mathf.Clamp(
            PlayerPrefs.GetFloat(Pref("cloudScale"), _tod.cloudScale), 0.05f, 2f);
        _tod.cloudDriftSpeed = Mathf.Clamp(
            PlayerPrefs.GetFloat(Pref("cloudDrift"), _tod.cloudDriftSpeed), 0f, 0.2f);

        _tod.moonIntensity = Mathf.Clamp(
            PlayerPrefs.GetFloat(Pref("moonIntensity"), _tod.moonIntensity), 0f, 1f);
        _tod.lampIntensity = Mathf.Clamp(
            PlayerPrefs.GetFloat(Pref("lampIntensity"), _tod.lampIntensity), 0f, 5f);
        _tod.sunIntensityScale = Mathf.Clamp(
            PlayerPrefs.GetFloat(Pref("sunIntensityScale"), _tod.sunIntensityScale), 0.5f, 1.5f);
        _tod.ambientScale = Mathf.Clamp(
            PlayerPrefs.GetFloat(Pref("ambientScale"), _tod.ambientScale), 0.5f, 1.5f);
    }

    void OnApplicationQuit()
    {
        SaveIfDirty();
    }

    void OnDestroy()
    {
        SaveIfDirty();
    }

    // ---------------- UI 小工具 ----------------

    static string FormatHour(float hour)
    {
        int totalMinutes = Mathf.RoundToInt(Mathf.Clamp(hour, 0f, 24f) * 60f);
        if (totalMinutes >= 1440) return "24:00";

        return (totalMinutes / 60).ToString("00") + ":" + (totalMinutes % 60).ToString("00");
    }

    Text MakeText(Transform parent, string name, string content, int size,
                  TextAnchor anchor, Color color, FontStyle style = FontStyle.Normal)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        var text = go.GetComponent<Text>();
        text.font = _font;
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = anchor;
        text.color = color;
        text.text = content;
        text.supportRichText = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;

        // 浅色文字统一加黑描边; 深色按钮文字不加, 否则会糊
        if (color.grayscale > 0.5f)
        {
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            float d = Mathf.Clamp(size * 0.04f, 1f, 2.5f);
            outline.effectDistance = new Vector2(d, -d);
            outline.useGraphicAlpha = true;
        }

        return text;
    }

    Image MakeImage(Transform parent, string name, Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);

        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        var img = go.GetComponent<Image>();
        img.sprite = WhiteSprite();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    RectTransform MakePanel(Transform parent, string name, Vector2 size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);

        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = size;

        var img = go.GetComponent<Image>();
        img.sprite = WhiteSprite();
        img.type = Image.Type.Simple;
        img.color = color;
        img.raycastTarget = true;
        return rt;
    }

    static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax,
                        Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;
    }

    static void AddShadow(Text text, float distance)
    {
        var shadow = text.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
        shadow.effectDistance = new Vector2(distance, -distance);
    }

    // ---------------- 程序化贴图 ----------------

    Sprite WhiteSprite()
    {
        if (_whiteSprite != null) return _whiteSprite;

        var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        tex.name = "MainMenuWhite";
        var px = new Color32[16];
        for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
        tex.SetPixels32(px);
        tex.Apply();

        _whiteSprite = Sprite.Create(tex, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f));
        return _whiteSprite;
    }

    Sprite CheckSprite()
    {
        if (_checkSprite != null) return _checkSprite;

        const int n = 32;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.name = "MainMenuCheck";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        var a = new Vector2(8f, 17f);
        var b = new Vector2(14f, 11f);
        var c = new Vector2(25f, 24f);

        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float d = Mathf.Min(DistanceToSegment(p, a, b), DistanceToSegment(p, b, c));
                float alpha = Mathf.Clamp01(2.2f - d + 0.5f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }

        tex.SetPixels32(px);
        tex.Apply();

        _checkSprite = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f));
        return _checkSprite;
    }

    static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float len2 = ab.sqrMagnitude;
        float t = len2 > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2) : 0f;
        return Vector2.Distance(p, a + ab * t);
    }
}
