using UnityEngine;
// 相机运动

[DefaultExecutionOrder(80)]
public class CameraRig : MonoBehaviour
{
    [Header("瞄准视角")]
    public float aimDistance = 0.75f; // 站在白球后方多远
    public float aimHeight = 0.50f; // 离台面多高
    public float aimLookAhead = 1.0f; // 看向白球前方多远

    [Header("平滑")]
    public float smoothTime = 0.22f;

    // 击球后视角
    [Header("跟随视角")]
    public float followHeight = 1.10f;   // 离台面多高
    public float followBase = 2.00f;   // 至少退多远

    // 回放镜头
    // 第一人称式自由相机
    [Header("自由视角")]
    public bool observeMode;
    public bool replayMode;
    public float flySpeed = 1.25f;
    public float lookSensitivity = 0.25f; // 视角灵敏度


    CueController _cueCtl; // 控制器
    BallMotion _cue; // 白球
    BallMotion[] _all; // 所有球
    Vector3 _vel;

    Vector2 _shotDir = new Vector2(1f, 0f); // 击球瞬间锁定的方向
    bool _wasMoving; // 有无球移动
    Camera _cam;

    Vector3 _freePos;
    float _freeYaw;
    float _freePitch;

    void Start()
    {
        _cueCtl = FindFirstObjectByType<CueController>();
        _all = FindObjectsByType<BallMotion>(FindObjectsSortMode.None);
        _cam = GetComponent<Camera>(); // 当前相机

        // 海面要铺到远处，远裁剪面必须够
        _cam.farClipPlane = Mathf.Max(_cam.farClipPlane, 3000f);

        foreach (var b in _all)
            if (b.name == "Ball_00")
            {
                _cue = b;
                break;
            }
    }

    void Update()
    {
        // 输入
        var kb = UnityEngine.InputSystem.Keyboard.current;
        var ms = UnityEngine.InputSystem.Mouse.current;
        if (kb == null || ms == null) return;

        if (kb.tabKey.wasPressedThisFrame)
            Debug.Log($"Tab: observe={observeMode} replay={replayMode} focused={Application.isFocused}");

        // Tab 切换观察模式(回放中不允许切)
        if (!replayMode && kb.tabKey.wasPressedThisFrame)
        {
            observeMode = !observeMode;
            if (observeMode) InitFree();
        }

        bool free = observeMode || replayMode; // 自由视角
        if (!free) return;

        // 自由视角下按住右键 = 转头，顺便锁光标
        bool look = free && ms.rightButton.isPressed;
        Cursor.lockState = look ? CursorLockMode.Confined : CursorLockMode.None;
        Cursor.visible = !look;

        if (look)
        {
            Vector2 d = ms.delta.ReadValue();
            _freeYaw += d.x * lookSensitivity;
            _freePitch = Mathf.Clamp(_freePitch - d.y * lookSensitivity, -85f, 85f);
        }

        // WASD 平移(只受水平朝向影响)
        Quaternion yaw = Quaternion.Euler(0f, _freeYaw, 0f);
        Vector3 dir = Vector3.zero;

        if (kb.wKey.isPressed) dir += yaw * Vector3.forward;
        if (kb.sKey.isPressed) dir += yaw * Vector3.back;
        if (kb.aKey.isPressed) dir += yaw * Vector3.left;
        if (kb.dKey.isPressed) dir += yaw * Vector3.right;

        // 左shift加速
        float speed = flySpeed * (kb.leftShiftKey.isPressed ? 2.5f : 1f);

        if (dir.sqrMagnitude > 0f)
            _freePos += dir.normalized * speed * Time.deltaTime;

        // 升降
        if (kb.spaceKey.isPressed) _freePos.y += speed * Time.deltaTime;
        if (kb.leftCtrlKey.isPressed) _freePos.y -= speed * Time.deltaTime;

        _freePos.y = Mathf.Max(_freePos.y, 0.35f); // 不许钻到地板以下
    }

    void LateUpdate()
    {
        if (observeMode || replayMode) // 观察会回放模式
        {
            transform.position = _freePos;
            transform.rotation = Quaternion.Euler(_freePitch, _freeYaw, 0f);
            return;
        }

        if (_cue == null) return;

        bool moving = AnyBallMoving();
        if (!_wasMoving && moving && _cueCtl != null)
            _shotDir = _cueCtl.AimDirection; // 击球那一瞬间的方向
        _wasMoving = moving;

        Vector3 pos;
        Quaternion rot; // 齐次坐标? 视点

        if (_cueCtl != null && _cueCtl.ballInHand)
        {
            // 俯视摆球
            pos = new Vector3(0f, TableLayout.TableTopY + 1.6f, 0f);
            rot = Quaternion.Euler(90f, 0f, 0f);
        }
        else if (moving)
        {
            Vector3 d3 = new Vector3(_shotDir.x, 0f, _shotDir.y);
            // 目标点: 场上所有球的质心
            Vector3 sum = Vector3.zero;

            int n = 0;
            foreach (var b in _all)
            {
                if (b.isPotted) continue;
                sum += b.transform.position;
                n++;
            }

            Vector3 target = n > 0 ? sum / n : _cue.transform.position;

            // 覆盖所有球需要的距离: 包围球半径 / tan
            float radius = 0f;
            foreach (var b in _all)
            {
                if (b.isPotted) continue;
                float r = Vector3.Distance(b.transform.position, target) + TableLayout.BallRadius;
                if (r > radius) radius = r;
            }

            float halfFov = _cam.fieldOfView * 0.5f * Mathf.Deg2Rad;
            float dist = Mathf.Max(followBase, radius / Mathf.Tan(halfFov) + 0.4f);

            pos = target - d3 * dist + Vector3.up * followHeight;
            rot = Quaternion.LookRotation(target - pos);
        }
        else
        {
            // 瞄准 贴着杆
            Vector2 d = _cueCtl != null ? _cueCtl.AimDirection : new Vector2(1f, 0f);
            Vector3 d3 = new Vector3(d.x, 0f, d.y); // 三维方向
            Vector3 cuePos = _cue.transform.position;

            pos = cuePos - d3 * aimDistance + Vector3.up * aimHeight; // 后退抬高到期望位置
            rot = Quaternion.LookRotation(cuePos + d3 * aimLookAhead - pos); // 视点
        }
        transform.position = Vector3.SmoothDamp(transform.position, pos, ref _vel, smoothTime); // smoothTime 转移时间
        transform.rotation = Quaternion.Slerp(transform.rotation, rot,
                                                      1f - Mathf.Exp(-10f * Time.deltaTime));
    }

    // 有没有球在动
    bool AnyBallMoving()
    {
        foreach (var b in _all)
        {
            if (b.isPotted) continue;
            if (b.velocity.sqrMagnitude > 1e-4f) return true;
        }
        return false;
    }

    // R 重开: 退出观察/回放, 回到跟随球杆
    public void ResetForNewGame()
    {
        observeMode = false;
        replayMode = false;
        _wasMoving = false;
        _shotDir = new Vector2(1f, 0f);
        _vel = Vector3.zero;
    }

    // 自由视角初始化
    public void InitFree()
    {
        _freePos = transform.position;

        Vector3 e = transform.eulerAngles;
        _freePitch = e.x > 180f ? e.x - 360f : e.x;
        _freeYaw = e.y;
    }
}
