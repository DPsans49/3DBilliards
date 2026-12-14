using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
// 白球 球杆的控制

// 排在 运动和碰撞之后
[DefaultExecutionOrder(60)]
public class CueController : MonoBehaviour
{
    [Header("力度")]
    public float minSpeed = 0.8f;
    public float maxSpeed = 4.0f;
    public float chargeCycle = 1.6f; // 蓄力周期

    [Header("球杆")]
    public float tipGap = 0.02f; // 杆头离球的初始距离
    public float pullBack = 0.28f; // 蓄满时额外后拉的距离
    public float tiltDegrees = 4f; // 杆尾抬起角度

    [Header("击球点")]
    public float hitPanelRadius = 70f; // 面板半径（像素）

    [Header("转向")]
    public float rotateSpeed = 0.003f; // 每像素转多少弧度
    float _yaw; // 当前朝向

    // 自由球
    public bool ballInHand; // 自由球: 正在摆放白球
    GameObject _handBall; // 手球 纯视觉

    Camera _cam; // 视角
    BallMotion _cue; // 白球
    BallMotion[] _all; // 所有的球
    GameObject _stick; // 球杆

    bool _charging; // 是否在蓄力 和 蓄力程度
    float _chargeTimer; // 蓄力时间
    float _charge;
    public bool IsCharging => _charging; // 暴露蓄力相关
    public float Charge => _charge;
    public Vector2 AimDirection => new Vector2(Mathf.Cos(_yaw), Mathf.Sin(_yaw)); // 朝向

    // 瞄准线(按右键开启)
    LineRenderer _aimLine; // 瞄准射线
    GameObject _ghost; // 碰撞点的幽灵球圈

    Vector2 _hitOffset; // 击球点，单位圆内，(右, 上)
    bool _draggingHit; // 正在拖击球点

    // AI 接管
    bool _aiControlled; // AI 是否正在控制球杆
    bool _aiAiming; // AI 是否已经摆好球杆, 等待击球

    // 比赛判定
    MatchController _match;

    // UI(用于击球点面板)
    HudUI _hud;

    // 观察模式
    CameraRig _rig;

    void Start()
    {
        _cam = Camera.main;
        _match = GetComponent<MatchController>();
        _hud = GetComponent<HudUI>();
        _rig = FindFirstObjectByType<CameraRig>();

        _all = BallMotion.FindAll(); // 所有的球
        _cue = BallMotion.FindCue(_all); // 白球

        // 球杆的生成 材质
        BuildStick();
        ShowStick(false);

        // 瞄准线的生成
        _aimLine = MakeLine("AimLine", 2);
        _ghost = MakeGhostBall("GhostBall");

        // 手球的生成
        _handBall = MakeGhostBall("HandBall");
        // _handBall.GetComponent<Renderer>().material.color = new Color(1f, 1f, 1f, 0.35f);
    }

    void Update()
    {
        // AI 接管: 必须放在最前面, 绕过下面观察模式隐藏球杆/瞄准线的逻辑,
        // 这样玩家在 AI 回合也能看到球杆、瞄准线和右下角击球点
        if (_aiControlled)
        {
            UpdateAiTurn();
            return;
        }

        // UI
        if (_hud != null)
        {
            string hint = "";
            if (ballInHand) hint = "自由球: 移动鼠标选择位置, 左键放置";
            else if (_match != null && _match.onEight) hint = "已无其他球, 可以击打黑 8";

            _hud.ShowHitPanel(false);
            _hud.SetHint(hint);
        }

        // 若进入观察模式
        if (_rig != null && (_rig.observeMode || _rig.replayMode))
        {
            ShowStick(false);
            SetAimVisible(false);
            if (_hud != null)
            {
                _hud.ShowHitPanel(false);
                _hud.SetHint("观察模式: 右键拖拽转视角, 滚轮缩放, Tab 退出");
            }
            return;
        }

        // 如果在摆球就不能击球
        if (ballInHand)
        {
            ShowStick(false);
            UpdateBallInHand();
            return;
        }
        // 瞄准线不可见
        SetAimVisible(false);

        // 白球死了或当前不可交互
        if (_cue == null || _cue.isPotted || Mouse.current == null)
        {
            _charging = false;
            ShowStick(false);
            return;
        }

        // 还有球在动
        if (AnyBallMoving())
        {
            _charging = false;
            _charge = 0f;
            ShowStick(false);
            return;
        }

        var mouse = Mouse.current;

        // 击球面板
        Vector2 screenPos = mouse.position.ReadValue();

        Vector2 local = Vector2.zero;
        bool overPanel = _hud != null &&
           RectTransformUtility.ScreenPointToLocalPointInRectangle(
               _hud.hitPanel.rectTransform, screenPos, null, out local) &&
           local.magnitude <= _hud.hitPanel.rectTransform.rect.width * 0.5f; // 吧击球点传给local

        // 鼠标右键横向移动 = 航母掉头
        if (!_charging && !_draggingHit && !overPanel && mouse.rightButton.isPressed)
            _yaw -= Mouse.current.delta.ReadValue().x * rotateSpeed;

        // 航母掉头时锁住鼠标
        if (mouse.rightButton.isPressed && !_draggingHit)
        {
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Confined;
                Cursor.visible = false;
            }
        }
        else if (Cursor.lockState == CursorLockMode.Confined)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        Vector2 dir = AimDirection;

        if (!_draggingHit && mouse.leftButton.wasPressedThisFrame && overPanel)
            _draggingHit = true;

        if (_draggingHit)
        {
            Vector2 h = local / (_hud.hitPanel.rectTransform.rect.width * 0.5f);
            h = Vector2.ClampMagnitude(h, 1f);
            _hitOffset = h;

            if (!mouse.leftButton.isPressed) _draggingHit = false;
        }

        // 选击球点结束
        if (!_charging && !_draggingHit && !overPanel && mouse.leftButton.wasPressedThisFrame)
        {
            _charging = true;
            _chargeTimer = 0f;
            _charge = 0f;
        }

        if (_charging) // 在蓄力
        {
            if (mouse.leftButton.isPressed)
            {
                _chargeTimer += Time.deltaTime;
                // 三角波
                _charge = Mathf.PingPong(_chargeTimer / (chargeCycle * 0.5f), 1f);
            }
            else // 松开了
            {
                float speed = Mathf.Lerp(minSpeed, maxSpeed, _charge);
                _cue.velocity = dir * speed;
                Vector3 d3 = new Vector3(dir.x, 0f, dir.y);
                float k = 5f * speed / (2f * TableLayout.BallRadius);
                _cue.angularVelocity = Vector3.up * (-k * _hitOffset.x)
                                     - Vector3.Cross(d3, Vector3.up) * (k * _hitOffset.y);
                _charging = false;
                _charge = 0f;
                ShowStick(false);
                _hitOffset = Vector2.zero;
                return;
            }
        }

        // 渲染UI
        if (_hud != null)
        {
            _hud.ShowHitPanel(true);
            _hud.SetHitOffset(_hitOffset);
        }

        UpdateStick(dir, _charge); // 更新球杆状态
        // 按了右键 开关瞄准线
        if (Mouse.current.rightButton.isPressed) UpdatePrediction(dir);
    }

    // 球杆 = 一根连续的旋转体: 皮头 / 先角 / 前节 / 接牙 / 后节 / 握把 / 尾帽
    void BuildStick()
    {
        _stick = new GameObject("CueStick");

        var profile = CueProfile();
        var mesh = MeshFactory.Lathe(profile.ToArray(), 24, false);

        var cue = new GameObject("Cue");
        cue.transform.SetParent(_stick.transform, false);
        cue.AddComponent<MeshFilter>().sharedMesh = mesh;

        var mat = SceneUtil.Standard(Color.white, 0.55f);
        mat.mainTexture = CueTexture(profile);
        mat.SetFloat("_Metallic", 0.10f);

        cue.AddComponent<MeshRenderer>().sharedMaterial = mat;
    }

    // 剖面 (半径, 高度): 皮头在 y=0, 杆尾在 y=1.44, 沿本地 +Y 往后
    static List<Vector2> CueProfile()
    {
        var p = new List<Vector2>();
        void Add(float y, float r) => p.Add(new Vector2(r, y));

        // 皮头: 小圆头
        Add(0.000f, 0.0015f);
        Add(0.0008f, 0.0040f);
        Add(0.0020f, 0.0052f);
        Add(0.0100f, 0.0055f);

        // 先角 (白)
        Add(0.0105f, 0.0057f);
        Add(0.0380f, 0.0057f);

        // 前节: 从 6mm 渐粗到 8.5mm
        Add(0.0400f, 0.0060f);
        for (float y = 0.08f; y < 0.84f; y += 0.04f)
        {
            float t = (y - 0.04f) / 0.80f;
            Add(y, Mathf.Lerp(0.0062f, 0.0084f, t));
        }
        Add(0.838f, 0.0085f);

        // 接牙: 一圈略粗的银色金属
        Add(0.840f, 0.0092f);
        Add(0.868f, 0.0092f);
        Add(0.870f, 0.0098f);

        // 后节
        Add(0.880f, 0.0100f);
        for (float y = 0.92f; y < 1.02f; y += 0.04f)
        {
            float t = (y - 0.88f) / 0.14f;
            Add(y, Mathf.Lerp(0.0102f, 0.0118f, t));
        }
        Add(1.020f, 0.0120f);

        // 握把: 略粗的皮革段
        Add(1.022f, 0.0122f);
        Add(1.258f, 0.0122f);
        Add(1.260f, 0.0128f);

        // 后节尾段
        for (float y = 1.30f; y < 1.40f; y += 0.04f)
        {
            float t = (y - 1.26f) / 0.14f;
            Add(y, Mathf.Lerp(0.0128f, 0.0144f, t));
        }
        Add(1.400f, 0.0145f);

        // 尾帽
        Add(1.420f, 0.0120f);
        Add(1.435f, 0.0060f);
        Add(1.438f, 0.0020f);
        Add(1.440f, 0.0010f);

        return p;
    }

    // 一条竖向的杆身贴图: 从上到下是皮头/先角/前节/接牙/后节/握把/尾帽
    static Texture2D CueTexture(List<Vector2> profile)
    {
        const int w = 32, h = 512;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Trilinear;

        int n = profile.Count;
        var px = new Color32[w * h];

        for (int y = 0; y < h; y++)
        {
            // 贴图 v -> 剖面索引 -> 实际高度, 保证色带和截面边界对得上
            float v = (y + 0.5f) / h;
            float f = v * (n - 1);
            int i0 = Mathf.Clamp(Mathf.FloorToInt(f), 0, n - 2);
            float t = f - i0;
            float py = Mathf.Lerp(profile[i0].y, profile[i0 + 1].y, t);

            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                px[y * w + x] = CueColor(py, u);
            }
        }

        tex.SetPixels32(px);
        tex.Apply(true);
        return tex;
    }

    static Color32 CueColor(float y, float u)
    {
        const float TAU = Mathf.PI * 2f;

        Color c;

        if (y < 0.010f) c = new Color(0.07f, 0.09f, 0.15f);          // 皮头
        else if (y < 0.040f) c = new Color(0.92f, 0.90f, 0.83f);     // 先角
        else if (y < 0.840f)                                          // 前节木纹
        {
            // 用整数频率的正弦叠出沿杆长的木纹, 保证 u=0 和 u=1 无缝
            float grain = Mathf.Sin(u * TAU * 3f) * 0.5f
                        + Mathf.Sin(u * TAU * 7f + 1.3f) * 0.25f
                        + Mathf.Sin(u * TAU * 13f + 2.1f) * 0.12f;
            c = new Color(0.72f, 0.55f, 0.34f) * (1f + grain * 0.10f);
        }
        else if (y < 0.870f) c = new Color(0.72f, 0.73f, 0.76f);      // 接牙
        else if (y < 1.020f)                                          // 后节木纹
        {
            float grain = Mathf.Sin(u * TAU * 4f) * 0.5f
                        + Mathf.Sin(u * TAU * 9f + 0.8f) * 0.25f;
            c = new Color(0.26f, 0.13f, 0.075f) * (1f + grain * 0.14f);
        }
        else if (y < 1.260f)                                          // 皮革握把
        {
            float hatch = Mathf.Sin(u * TAU * 12f + y * 80f) * 0.025f;
            c = new Color(0.13f, 0.10f, 0.085f) * (1f + hatch);
        }
        else if (y < 1.400f)                                          // 后节尾段
        {
            float grain = Mathf.Sin(u * TAU * 5f + 0.4f) * 0.5f
                        + Mathf.Sin(u * TAU * 11f) * 0.25f;
            c = new Color(0.22f, 0.11f, 0.065f) * (1f + grain * 0.12f);
        }
        else c = new Color(0.06f, 0.045f, 0.04f);                     // 尾帽

        return c;
    }

    // 造瞄准线
    LineRenderer MakeLine(string name, int points)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);

        var lr = go.AddComponent<LineRenderer>();
        lr.positionCount = points;
        lr.startWidth = 0.006f;
        lr.endWidth = 0.006f;
        lr.useWorldSpace = true;
        lr.material = new Material(Shader.Find("Sprites/Default"));
        lr.startColor = new Color(1f, 0.95f, 0.95f, 0.9f);
        lr.endColor = new Color(1f, 0.95f, 0.95f, 0.3f);
        lr.enabled = false;
        return lr;
    }

    // 造幽灵球
    GameObject MakeGhostBall(string name)
    {
        float d = TableLayout.BallRadius * 2f;

        var mat = new Material(Shader.Find("Standard"));
        mat.color = new Color(1f, 1f, 1f, 0.22f);

        // 把 Standard 切到 Transparent 模式 半透明
        mat.SetFloat("_Mode", 3f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.EnableKeyword("_ALPHABLEND_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = 3000;

        var go = SceneUtil.Primitive(PrimitiveType.Sphere, name, transform,
            Vector3.zero, Vector3.one * d, mat);
        go.SetActive(false);
        return go;
    }

    // 进入摆放时把真球藏起来
    public void StartBallInHand()
    {
        ballInHand = true;
        ShowStick(false);
        SetAimVisible(false);

        // 真球退出模拟
        _cue.isPotted = true;
        _cue.velocity = Vector2.zero;
        _cue.angularVelocity = Vector3.zero;
        _cue.GetComponent<Renderer>().enabled = false;
    }

    // 有没有球在动
    bool AnyBallMoving()
    {
        return BallMotion.AnyMoving(_all);
    }

    // 展不展示球杆
    void ShowStick(bool on)
    {
        if (_stick != null) _stick.SetActive(on);
    }

    // 展不展示瞄准线
    void SetAimVisible(bool on)
    {
        if (_aimLine != null) _aimLine.enabled = on;
        if (_ghost != null) _ghost.SetActive(on);
    }

    // 打开菜单/暂停时取消当前蓄力和击球点拖动, 避免恢复后误打出一杆
    public void CancelInteraction()
    {
        _charging = false;
        _charge = 0f;
        _chargeTimer = 0f;
        _draggingHit = false;
        _hitOffset = Vector2.zero;
        ShowStick(false);
        SetAimVisible(false);
        if (_handBall != null) _handBall.SetActive(false);
    }

    // R 重开: 清掉蓄力/自由球/击球点, 朝回开球方向
    public void ResetForNewGame()
    {
        CancelInteraction();

        // 重开后控制权一定回到人类, 不残留 AI 的球杆状态
        _aiControlled = false;
        _aiAiming = false;

        ballInHand = false;
        _yaw = 0f;

        if (_cue != null)
        {
            _cue.isPotted = false;
            _cue.velocity = Vector2.zero;
            _cue.angularVelocity = Vector3.zero;
            var r = _cue.GetComponent<Renderer>();
            if (r != null) r.enabled = true;
        }

        if (_hud != null) _hud.ShowHitPanel(false);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        enabled = true;
    }

    // ---------------- AI 接口 ----------------

    public bool AiControlled => _aiControlled;
    public bool AiAiming => _aiAiming;

    // 交给 AI / 还给人类
    public void SetAiControlled(bool on)
    {
        if (_aiControlled == on) return;

        _aiControlled = on;
        _aiAiming = false;

        // 清掉人类蓄力/拖动/手球, 避免 AI 回合还残留交互状态
        CancelInteraction();
        if (_hud != null) _hud.ShowHitPanel(false);
    }

    // AI 选好方向、击球点、力度, 先把球杆/瞄准线亮出来
    public void AiAim(Vector2 dir, Vector2 hitOffset, float charge)
    {
        if (dir.sqrMagnitude < 1e-8f) dir = Vector2.right; // 兜底, 避免 atan2(0,0)
        dir.Normalize();

        _yaw = Mathf.Atan2(dir.y, dir.x);
        _hitOffset = Vector2.ClampMagnitude(hitOffset, 1f);
        _charge = Mathf.Clamp01(charge);
        _aiAiming = true;
    }

    // AI 击球: 和人类松手时完全同一套公式, 不直接改球的位置/速度
    public void AiShoot()
    {
        if (!_aiControlled || !_aiAiming) return;
        if (_cue == null || _cue.isPotted || ballInHand) return;
        if (AnyBallMoving()) return;

        Vector2 dir = AimDirection;
        float speed = Mathf.Lerp(minSpeed, maxSpeed, _charge);
        _cue.velocity = dir * speed;

        Vector3 d3 = new Vector3(dir.x, 0f, dir.y);
        float k = 5f * speed / (2f * TableLayout.BallRadius);
        _cue.angularVelocity = Vector3.up * (-k * _hitOffset.x)
                             - Vector3.Cross(d3, Vector3.up) * (k * _hitOffset.y);

        _aiAiming = false;
        _charge = 0f;
        _hitOffset = Vector2.zero;

        ShowStick(false);
        SetAimVisible(false);
        if (_hud != null) _hud.ShowHitPanel(false);
    }

    // AI 自由球: 直接把白球放到合法位置 (仍用 IsFreeSpot 校验, 不穿球不叠袋)
    public bool AiPlaceCueBall(Vector2 position)
    {
        if (_cue == null) return false;

        float R = TableLayout.BallRadius;
        float maxX = TableLayout.PlayLength * 0.5f - R;
        float maxZ = TableLayout.PlayWidth * 0.5f - R;

        position.x = Mathf.Clamp(position.x, -maxX, maxX);
        position.y = Mathf.Clamp(position.y, -maxZ, maxZ);

        if (!IsFreeSpot(position)) return false;

        // StartBallInHand() 把真球藏起来了, 这里要完整恢复
        _cue.isPotted = false;
        _cue.velocity = Vector2.zero;
        _cue.angularVelocity = Vector3.zero;
        _cue.transform.position = new Vector3(position.x, TableLayout.SurfaceY, position.y);

        var r = _cue.GetComponent<Renderer>();
        if (r != null) r.enabled = true;

        ballInHand = false;
        if (_handBall != null) _handBall.SetActive(false);

        return true;
    }

    // AI 回合的显示: 不读人类鼠标, 只把 AI 选好的方向/击球点画出来
    void UpdateAiTurn()
    {
        // 玩家在 AI 回合按 Tab 退出观察模式后, 别让光标一直锁着
        if (_rig == null || !_rig.observeMode)
        {
            if (Cursor.lockState != CursorLockMode.None || !Cursor.visible)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        if (_aiAiming)
        {
            if (_hud != null)
            {
                _hud.ShowHitPanel(true);
                _hud.SetHitOffset(_hitOffset);
                _hud.SetHint(AiHint());
            }

            UpdateStick(AimDirection, _charge);
            UpdatePrediction(AimDirection);
            return;
        }

        ShowStick(false);
        SetAimVisible(false);

        if (_hud != null)
        {
            _hud.ShowHitPanel(false);
            _hud.SetHint(AiHint());
        }
    }

    string AiHint()
    {
        if (_rig != null && _rig.observeMode) return "电脑回合: 观察模式, Tab 切换视角";
        return "电脑回合: 等待击球";
    }

    // 收杆
    void OnDisable()
    {
        ShowStick(false);
        SetAimVisible(false);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // 防窗口失焦
    void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus && Cursor.lockState == CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    bool TryPredict(Vector2 origin, Vector2 dir, out Vector2 contact)
    {
        contact = Vector2.zero;

        float d = TableLayout.BallRadius * 2f;
        float bestBall = float.MaxValue;

        // 球心到射线的距离等于直径时相撞
        foreach (var b in _all)
        {
            if (b == _cue || b.isPotted) continue;

            Vector2 m = b.Position - origin;
            float proj = Vector2.Dot(m, dir);
            if (proj <= 0f) continue; // 不在一个方向上

            float c = Vector2.Dot(m, m) - d * d; // 刚好相切
            if (c < 0f) continue; // 重叠

            float disc = proj * proj - c;
            if (disc < 0f) continue; // 擦不到

            float t = proj - Mathf.Sqrt(disc); // 较小的根
            if (t <= 0f) continue;

            // 最近的球
            if (t < bestBall) bestBall = t;
        }

        // 创上库边了
        float R = TableLayout.BallRadius;
        float maxX = TableLayout.PlayLength * 0.5f - R;
        float maxZ = TableLayout.PlayWidth * 0.5f - R;

        float wallT = float.MaxValue;
        if (dir.x > 1e-6f) wallT = Mathf.Min(wallT, (maxX - origin.x) / dir.x);
        if (dir.x < -1e-6f) wallT = Mathf.Min(wallT, (-maxX - origin.x) / dir.x);
        if (dir.y > 1e-6f) wallT = Mathf.Min(wallT, (maxZ - origin.y) / dir.y);
        if (dir.y < -1e-6f) wallT = Mathf.Min(wallT, (-maxZ - origin.y) / dir.y);

        float best;
        if (wallT < bestBall) best = wallT;
        else best = bestBall;

        if (best == float.MaxValue) return false;

        contact = origin + dir * best;
        return true;
    }

    // 尝试戳点
    bool TryAimPoint(Vector2 screenPos, out Vector3 point)
    {
        point = Vector3.zero;

        Ray ray = _cam.ScreenPointToRay(screenPos);
        if (Mathf.Abs(ray.direction.y) < 1e-6f) return false;

        float t = (TableLayout.SurfaceY - ray.origin.y) / ray.direction.y;
        if (t <= 0f) return false; // 在球心平面下

        point = ray.origin + ray.direction * t;
        return true;
    }

    // 这个位置能不能放白球 (不碰别的球、不贴袋口)
    public bool IsFreeSpot(Vector2 p)
    {
        float d = TableLayout.BallRadius * 2f;
        float d2 = d * d;

        foreach (var b in _all)
        {
            if (b == _cue || b.isPotted) continue;
            if ((b.Position - p).sqrMagnitude < d2) return false; // 会碰到别的球
        }

        float pd = TableLayout.PocketRadius + TableLayout.BallRadius;
        foreach (var pk in TableLayout.Pockets)
        {
            Vector2 pp = new Vector2(pk.x, pk.z);
            if ((p - pp).sqrMagnitude < pd * pd) return false; // 放到袋口里了
        }

        return true;
    }

    void UpdateStick(Vector2 dir, float charge)
    {
        ShowStick(true);

        Vector3 d3 = new Vector3(dir.x, 0f, dir.y);
        float gap = tipGap + pullBack * charge; // 杆头和球的距离

        // 杆头位置: 按击球点偏移, 杆指哪儿就打哪儿
        Vector3 right = Vector3.Cross(Vector3.up, d3); // 玩家右手方向
        float R = TableLayout.BallRadius;

        Vector3 contact = _cue.transform.position
                        + right * (_hitOffset.x * R)
                        + Vector3.up * (_hitOffset.y * R);

        Vector3 tip = contact - d3 * gap;

        // 杆的轴向
        Vector3 axis = (-d3 + Vector3.up * Mathf.Tan(tiltDegrees * Mathf.Deg2Rad)).normalized; // Deg2Rad 角度转弧度?

        // 根节点直接放在杆头，三节圆柱沿本地 +Y 往后排
        _stick.transform.position = tip;
        _stick.transform.rotation = Quaternion.FromToRotation(Vector3.up, axis);
    }

    void UpdatePrediction(Vector2 dir)
    {
        Vector2 origin = _cue.Position;
        Vector2 contact;

        // 尝试生成
        if (!TryPredict(origin, dir, out contact)) return;

        float y = TableLayout.SurfaceY;
        // 起终点
        _aimLine.SetPosition(0, new Vector3(origin.x, y, origin.y));
        _aimLine.SetPosition(1, new Vector3(contact.x, y, contact.y));

        // 幽灵球
        _ghost.transform.position = new Vector3(contact.x, TableLayout.SurfaceY, contact.y);

        SetAimVisible(true);
    }

    // 更新手中球
    void UpdateBallInHand()
    {
        if (Mouse.current == null) return; // 没鼠标不渲染

        Vector3 point;
        // 尝试整个点
        if (!TryAimPoint(Mouse.current.position.ReadValue(), out point)) return;

        float R = TableLayout.BallRadius;
        float maxX = TableLayout.PlayLength * 0.5f - R;
        float maxZ = TableLayout.PlayWidth * 0.5f - R;

        Vector2 p = new Vector2(Mathf.Clamp(point.x, -maxX, maxX),
                                Mathf.Clamp(point.z, -maxZ, maxZ));

        bool ok = IsFreeSpot(p); // 是否碰到别的球

        // 只移动幽灵球, 真球不参与
        _handBall.SetActive(true);
        _handBall.transform.position = new Vector3(p.x, TableLayout.SurfaceY, p.y);
        _handBall.GetComponent<Renderer>().material.color =
            ok ? new Color(1f, 1f, 1f, 0.35f) : new Color(1f, 0.25f, 0.2f, 0.5f);

        if (ok && Mouse.current.leftButton.wasPressedThisFrame) // 退出掌球状态
        {
            _handBall.SetActive(false);

            ballInHand = false;

            _cue.isPotted = false;
            _cue.velocity = Vector2.zero;
            _cue.angularVelocity = Vector3.zero;
            _cue.GetComponent<Renderer>().enabled = true;
            _cue.transform.position = new Vector3(p.x, TableLayout.SurfaceY, p.y); // 生在鼠标点的地方
        }
    }
}
