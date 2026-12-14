using System.Collections.Generic;
using UnityEngine;

// 电脑对手 BilliardAI
// 只负责"看局面 + 选球/选袋/选力度 + 让 CueController 击球",
// 规则(分组/犯规/轮换/8号/胜负)完全交给 MatchController, 物理完全走现有 BilliardPhysics.
//
// 执行顺序放在 MatchController(70) 之后, CameraRig(80) 之前:
// 这样每帧看到的是 MatchController 结算完之后的状态, 不会抢先手.
[DefaultExecutionOrder(75)]
public class BilliardAI : MonoBehaviour
{
    [Header("节奏 (秒)")]
    public float settleDelay = 0.25f;   // 球停稳后先等多久
    public float prepareTime = 0.55f;   // 观察局面 / 计算
    public float aimTime = 1.8f;        // 亮出球杆和击球点后再停多久才出杆

    [Header("力度")]
    public float potChargeMin = 0.45f;  // 进球线路的最低力度
    public float potChargeMax = 0.80f;  // 进球线路的最高力度
    public float safetyChargeMin = 0.30f; // 安全球力度
    public float safetyChargeMax = 0.50f;
    public float breakCharge = 0.95f;   // 开球力度

    [Header("玩家")]
    public int aiPlayer = 2;            // 人机对战里 AI 执玩家 2

    // 状态机
    const int PhaseIdle = 0;     // 刚轮到 AI
    const int PhasePrepare = 1;  // 等一小会儿再计算
    const int PhaseAiming = 2;   // 已摆好球杆, 等一小会儿再打
    const int PhaseWatching = 3; // 球在滚 / 等结算

    MatchController _match;
    CueController _cueCtl;
    CameraRig _rig;
    HudUI _hud;
    ReplaySystem _replay;
    BilliardPhysics _physics;
    BallMotion[] _all;
    BallMotion _cue;

    // 估算力度用的摩擦模型 (和 BallMotion 一致)
    float _rollDecel = 0.4f;
    float _slipDecel = 0.2f * 9.81f;
    float _slipRate = 0.2f * 9.81f * 3.5f;
    float _targetTransfer = 0.975f;

    bool _enabled;   // 模式是否开启 (人机对战)
    bool _control;   // 当前是否已经接管球杆
    int _phase = PhaseIdle;
    float _timer;

    Vector2 _aimDir = Vector2.right;
    Vector2 _hitOffset;
    float _charge;

    // 当前合法的目标球, 每次计划前重新收集
    readonly List<BallMotion> _targets = new List<BallMotion>();

    // 自由球摆放候选点
    struct SpotCandidate
    {
        public Vector2 pos;
        public float score;
    }
    readonly List<SpotCandidate> _spotCandidates = new List<SpotCandidate>();

    // 一条进球线路
    struct PotPlan
    {
        public Vector2 dir;     // 白球击球方向
        public Vector2 pocket;  // 目标袋口
        public float score;     // 越小越好
        public float charge;    // 需要的力度
    }

    // 给 MatchController / HudUI 判断当前是不是人机模式
    public bool IsAiMode => _enabled;

    void Start()
    {
        _match = GetComponent<MatchController>();
        _cueCtl = GetComponent<CueController>();
        _hud = GetComponent<HudUI>();
        _replay = GetComponent<ReplaySystem>();
        if (_replay == null) _replay = FindFirstObjectByType<ReplaySystem>();
        _physics = GetComponent<BilliardPhysics>();
        _rig = FindFirstObjectByType<CameraRig>();

        _all = _match != null ? _match.Balls : BallMotion.FindAll();
        _cue = _match != null ? _match.CueBall : BallMotion.FindCue(_all);

        if (_cue != null)
        {
            _rollDecel = Mathf.Max(0.05f, _cue.frictionDecel);
            _slipDecel = _cue.slipFriction * 9.81f;
            _slipRate = Mathf.Max(0.1f, _slipDecel * 3.5f);
        }

        if (_physics != null)
            _targetTransfer = (1f + _physics.ballRestitution) * 0.5f;
    }

    void Update()
    {
        if (_match == null || _cueCtl == null) return;

        // 暂停时不做任何计划; PauseGame 会禁用本组件, 这里再兜一层
        if (Time.timeScale <= 0f) return;

        // 回放中必须让出球杆, 不和 ReplaySystem 抢
        if (_replay != null && _replay.replaying)
        {
            ReleaseControl();
            return;
        }

        // 游戏结束: 交还控制, 让结算界面正常显示
        if (_match.gameOver)
        {
            ReleaseControl();
            return;
        }

        // 本地双人 / 不是 AI 的回合
        if (!_enabled || _match.currentPlayer != aiPlayer)
        {
            ReleaseControl();
            return;
        }

        if (_cue == null || _cueCtl == null)
        {
            ReleaseControl();
            return;
        }

        // 轮到 AI, 第一次进入时接管球杆和相机
        if (!_control) Engage();

        // 还有球在动: 只看, 不计划, 不抢杆
        if (AnyBallMoving())
        {
            _phase = PhaseWatching;
            _timer = 0f;
            return;
        }

        // 人类犯规给 AI 的自由球: 先自己把白球放到合法位置
        if (_cueCtl.ballInHand && !PlaceCueBall()) return;

        // 球停了, 走计时状态机
        switch (_phase)
        {
            case PhaseIdle:
            case PhaseWatching:
                _timer += Time.deltaTime;
                if (_timer >= settleDelay)
                {
                    _phase = PhasePrepare;
                    _timer = 0f;
                }
                break;

            case PhasePrepare:
                _timer += Time.deltaTime;
                if (_timer >= prepareTime)
                {
                    PlanShot();
                    _cueCtl.AiAim(_aimDir, _hitOffset, _charge);
                    _phase = PhaseAiming;
                    _timer = 0f;
                }
                break;

            case PhaseAiming:
                _timer += Time.deltaTime;
                if (_timer >= aimTime)
                {
                    _cueCtl.AiShoot();
                    _phase = PhaseWatching;
                    _timer = 0f;
                }
                break;
        }
    }

    // 模式开关 (MainMenuUI 调用)
    public void SetAiEnabled(bool on)
    {
        _enabled = on;
        enabled = on;

        if (!on) ReleaseControl();
    }

    // R 重开: 清干净状态, 但保留"人机对战"模式
    public void ResetForNewGame()
    {
        ReleaseControl();

        _phase = PhaseIdle;
        _timer = 0f;
        _aimDir = Vector2.right;
        _hitOffset = Vector2.zero;
        _charge = 0f;
        _targets.Clear();
    }

    // ---------------- 接管 / 交还 ----------------

    void Engage()
    {
        _control = true;
        _phase = PhaseIdle;
        _timer = 0f;

        // AI 回合只在自己开始的时候切一次观察模式;
        // 玩家按 Tab 自己切换时 AI 不再抢, 回合结束再统一清掉
        if (_rig != null)
        {
            _rig.observeMode = true;
            _rig.InitFree();
        }

        _cueCtl.SetAiControlled(true);

        if (_hud != null)
        {
            _hud.ShowHitPanel(false);
            _hud.SetHint("电脑回合: 观察模式, Tab 切换视角");
        }
    }

    void ReleaseControl()
    {
        if (!_control) return;

        _control = false;
        _phase = PhaseIdle;
        _timer = 0f;

        if (_cueCtl != null) _cueCtl.SetAiControlled(false);
        if (_rig != null) _rig.observeMode = false;

        if (_hud != null)
        {
            _hud.ShowHitPanel(false);
            _hud.SetHint("");
        }
    }

    // 有没有球在动
    bool AnyBallMoving()
    {
        return BallMotion.AnyMoving(_all);
    }

    // ---------------- 自由球 ----------------

    // 把白球放好; 返回 false 表示这一帧没找到/没放成, 下一帧再试
    bool PlaceCueBall()
    {
        CollectLegalTargets();

        Vector2 spot;
        if (!FindBallInHandSpot(out spot)) return false;
        return _cueCtl.AiPlaceCueBall(spot);
    }

    // 先试开球点, 再网格搜索; 从评分靠前的几个点里随机挑一个,
    // 避免每次自由球都摆在同一处
    bool FindBallInHandSpot(out Vector2 best)
    {
        best = Vector2.zero;
        _spotCandidates.Clear();

        float R = TableLayout.BallRadius;
        float maxX = TableLayout.PlayLength * 0.5f - R - 0.01f;
        float maxZ = TableLayout.PlayWidth * 0.5f - R - 0.01f;

        // 开球点也作为一个普通候选, 不再强制优先
        AddSpotCandidate(new Vector2(TableLayout.HeadSpot.x, TableLayout.HeadSpot.z));

        const int nx = 17;
        const int nz = 9;
        for (int ix = 0; ix < nx; ix++)
        {
            for (int iz = 0; iz < nz; iz++)
            {
                float tx = ix / (float)(nx - 1);
                float tz = iz / (float)(nz - 1);
                Vector2 p = new Vector2(Mathf.Lerp(-maxX, maxX, tx),
                                        Mathf.Lerp(-maxZ, maxZ, tz));
                AddSpotCandidate(p);
            }
        }

        if (_spotCandidates.Count == 0) return false;

        _spotCandidates.Sort((a, b) => b.score.CompareTo(a.score));

        // 前 5 个点的质量都够用, 随机一个让站位看起来不那么机械
        int n = Mathf.Min(5, _spotCandidates.Count);
        best = _spotCandidates[Random.Range(0, n)].pos;
        return true;
    }

    void AddSpotCandidate(Vector2 p)
    {
        if (!_cueCtl.IsFreeSpot(p)) return;

        SpotCandidate c;
        c.pos = p;
        c.score = EvaluateCueSpot(p);
        _spotCandidates.Add(c);
    }

    // 某个白球摆放点的质量
    float EvaluateCueSpot(Vector2 p)
    {
        float score = 0f;

        // 能直接进球最好; 需要力度越大扣一点分
        PotPlan pot;
        if (FindBestPot(p, _targets, out pot))
        {
            score += 100f - Mathf.Clamp(pot.score, 0f, 80f) - pot.charge * 5f;
        }
        else
        {
            // 没进球线路时, 至少要有清晰的第一碰; 越近越好
            float nearestClear = float.MaxValue;

            foreach (var t in _targets)
            {
                if (t == null || t.isPotted) continue;
                if (!PathClear(p, t.Position, t)) continue;

                float d = (t.Position - p).magnitude;
                if (d < nearestClear) nearestClear = d;
            }

            if (nearestClear < float.MaxValue) score += 20f - nearestClear * 3f;
        }

        // 更愿意放在台面中间, 不贴库
        float cx = Mathf.Abs(p.x) / (TableLayout.PlayLength * 0.5f);
        float cz = Mathf.Abs(p.y) / (TableLayout.PlayWidth * 0.5f);
        score -= (cx * cx + cz * cz) * 4f;

        // 离袋口远一点, 降低洗袋风险
        foreach (var pk in TableLayout.Pockets)
        {
            Vector2 pp = new Vector2(pk.x, pk.z);
            float d = (p - pp).magnitude;
            if (d < 0.25f) score -= (0.25f - d) * 20f;
        }

        return score;
    }

    // ---------------- 选球 ----------------

    // 直接问 MatchController 哪些球合法, 不再复制分组规则
    void CollectLegalTargets()
    {
        _targets.Clear();
        if (_all == null || _match == null) return;

        foreach (var b in _all)
        {
            if (b == null || b == _cue || b.isPotted) continue;
            if (_match.IsLegalTarget(b)) _targets.Add(b);
        }
    }

    // 球堆还是原样的三角形吗? 用来区分"真的要开球"和"人类开球犯规但 _breakDone 还没置位"
    bool RackIntact()
    {
        if (_all == null) return false;

        Vector2 foot = new Vector2(TableLayout.FootSpot.x, TableLayout.FootSpot.z);
        int near = 0;

        foreach (var b in _all)
        {
            if (b == null || b == _cue || b.isPotted) continue;
            if (b.number < 1 || b.number > 15) continue;
            if ((b.Position - foot).sqrMagnitude < 0.30f * 0.30f) near++;
        }

        return near >= 12;
    }

    // 决定这一杆: 开球 / 进球 / 安全球
    void PlanShot()
    {
        _hitOffset = Vector2.zero;
        _charge = safetyChargeMin;

        Vector2 cuePos = _cue.Position;

        // 开球: 瞄 FootSpot 的顶球, 满力
        if (!_match.BreakDone && RackIntact())
        {
            Vector2 foot = new Vector2(TableLayout.FootSpot.x, TableLayout.FootSpot.z);
            Vector2 d = foot - cuePos;

            _aimDir = d.sqrMagnitude > 1e-8f ? d.normalized : Vector2.right;
            _hitOffset = Vector2.zero;
            _charge = breakCharge;
            return;
        }

        CollectLegalTargets();

        // 理论上不会出现没球可打 (没球时比赛应该已结束), 留个兜底避免卡死
        if (_targets.Count == 0)
        {
            Vector2 toCenter = Vector2.zero - cuePos;
            _aimDir = toCenter.sqrMagnitude > 1e-8f ? toCenter.normalized : Vector2.right;
            _charge = safetyChargeMax;
            return;
        }

        Vector2 dir;
        float score;

        PotPlan pot;
        if (FindBestPot(cuePos, _targets, out pot))
        {
            _aimDir = pot.dir;
            _charge = pot.charge;
            _hitOffset = PickHitOffset(pot.pocket, cuePos); // 左右塞
            return;
        }

        // 没有可打的进球线路: 打安全球, 至少保证第一颗碰到合法球
        if (PlanSafety(cuePos, _targets, out dir, out score))
        {
            _aimDir = dir;
            _charge = Mathf.Lerp(safetyChargeMin, safetyChargeMax,
                Mathf.InverseLerp(0.2f, 2.0f, score));
            _hitOffset = Vector2.zero;
            return;
        }

        // 最后的兜底: 朝最近的目标球打
        BallMotion nearest = null;
        float nearestD = float.MaxValue;

        foreach (var t in _targets)
        {
            if (t == null || t.isPotted) continue;
            float d = (t.Position - cuePos).magnitude;
            if (d < nearestD)
            {
                nearestD = d;
                nearest = t;
            }
        }

        if (nearest != null)
        {
            Vector2 d = nearest.Position - cuePos;
            _aimDir = d.sqrMagnitude > 1e-8f ? d.normalized : Vector2.right;
        }
        else
        {
            _aimDir = Vector2.right;
        }

        _charge = safetyChargeMax;
    }

    // 击球点: 给一点左右塞 (只影响撞库后的旋转, 不影响出球方向)
    Vector2 PickHitOffset(Vector2 pocket, Vector2 cuePos)
    {
        float side;

        // 目标袋在左右两侧时, 顺着袋口方向加塞; 中袋则看白球偏哪边
        if (Mathf.Abs(pocket.x) > 0.2f)
        {
            side = Mathf.Sign(pocket.x) * 0.16f;
        }
        else
        {
            float nx = cuePos.x / (TableLayout.PlayLength * 0.5f);
            side = Mathf.Abs(nx) > 0.15f ? -Mathf.Sign(nx) * 0.12f : 0.10f;
        }

        return new Vector2(side, 0f);
    }

    // 对每个合法目标球 x 6 个袋口搜索进球线路, 返回评分最低且力度可行的一条
    bool FindBestPot(Vector2 origin, List<BallMotion> targets, out PotPlan plan)
    {
        plan = new PotPlan();
        plan.score = float.MaxValue;

        float R = TableLayout.BallRadius;
        float minX = -TableLayout.PlayLength * 0.5f + R;
        float maxX = TableLayout.PlayLength * 0.5f - R;
        float minZ = -TableLayout.PlayWidth * 0.5f + R;
        float maxZ = TableLayout.PlayWidth * 0.5f - R;

        // 切角太薄时, 目标球只拿到很小一部分速度, 实战命中率很低
        const float minCutDot = 0.5f;

        foreach (var target in targets)
        {
            if (target == null || target.isPotted) continue;

            Vector2 tp = target.Position;

            for (int i = 0; i < TableLayout.Pockets.Length; i++)
            {
                Vector3 pk = TableLayout.Pockets[i];
                Vector2 pocket = new Vector2(pk.x, pk.z);

                // 目标球 -> 袋口
                Vector2 toPocket = pocket - tp;
                float distTP = toPocket.magnitude;
                if (distTP < 1e-6f) continue;

                Vector2 dirTP = toPocket / distTP;

                // 幽灵球: 白球球心应该到的位置
                Vector2 ghost = tp - dirTP * (2f * R);

                if (ghost.x < minX || ghost.x > maxX ||
                    ghost.y < minZ || ghost.y > maxZ) continue;

                // 白球 -> 幽灵球
                Vector2 toGhost = ghost - origin;
                float distCG = toGhost.magnitude;
                if (distCG < 1e-6f) continue;

                Vector2 dirCG = toGhost / distCG;

                // 切角太薄不选
                float dot = Vector2.Dot(dirCG, dirTP);
                if (dot < minCutDot) continue;

                // 两条线都不能被别的球挡住 (白球和目标球自己除外)
                if (!PathClear(origin, ghost, target)) continue;
                if (!PathClear(tp, pocket, target)) continue;

                // 力度要够把目标球送到袋口, 又不能快到穿过目标球
                float charge;
                if (!EstimatePotCharge(distCG, distTP, dot, out charge)) continue;

                // 评分: 白球走位短、目标球离袋近、切角正
                float score = distCG + distTP + (1f - dot) * 4f;

                if (score < plan.score)
                {
                    plan.score = score;
                    plan.dir = dirCG;
                    plan.pocket = pocket;
                    plan.charge = charge;
                }
            }
        }

        return plan.score < float.MaxValue;
    }

    // 估算一杆进球需要的最低力度, 同时检查物理步长会不会直接穿过目标球
    bool EstimatePotCharge(float distCG, float distTP, float dot, out float charge)
    {
        charge = -1f;

        float minC = Mathf.Clamp01(potChargeMin);
        float maxC = Mathf.Clamp01(potChargeMax);
        if (maxC < minC) maxC = minC;

        // 找到能让目标球滚到袋口的最低力度
        const int Steps = 20;
        float step = (maxC - minC) / Steps;

        for (int i = 0; i <= Steps; i++)
        {
            float c = minC + step * i;
            float v0 = Mathf.Lerp(_cueCtl.minSpeed, _cueCtl.maxSpeed, c);
            float vContact = SpeedAfterDistance(v0, distCG);
            float vTarget = vContact * dot * _targetTransfer;

            if (TravelDistance(vTarget) >= distTP + 0.02f)
            {
                charge = c;
                break;
            }
        }

        if (charge < 0f) return false;

        // 一个物理步的位移最好不要超过碰撞弦长, 否则可能从球中间跳过去
        // 碰撞弦长 = 4R * cos(切角)
        float chord = 4f * TableLayout.BallRadius * dot;
        float maxStep = chord * 0.875f;
        float maxSpeed = maxStep / Mathf.Max(0.005f, Time.fixedDeltaTime);
        float vBest = Mathf.Lerp(_cueCtl.minSpeed, _cueCtl.maxSpeed, charge);

        if (vBest > maxSpeed) return false;

        charge = Mathf.Clamp(charge + 0.01f, minC, maxC);
        return true;
    }

    // 一颗没有初始旋转的球, 以速度 v 出发能滚多远
    float TravelDistance(float v)
    {
        if (v <= 0f) return 0f;

        float t = v / _slipRate;
        float vRoll = v - _slipDecel * t;
        if (vRoll < 0f) vRoll = 0f;

        float slipDist = v * t - 0.5f * _slipDecel * t * t;
        float rollDist = vRoll * vRoll / (2f * _rollDecel);
        return slipDist + rollDist;
    }

    // 一颗没有初始旋转的球走完 distance 后还剩多少速度
    float SpeedAfterDistance(float v, float distance)
    {
        if (v <= 0f) return 0f;
        if (distance <= 0f) return v;

        float t = v / _slipRate;
        float slipDist = v * t - 0.5f * _slipDecel * t * t;

        if (distance <= slipDist)
        {
            float v2 = v * v - 2f * _slipDecel * distance;
            return v2 > 0f ? Mathf.Sqrt(v2) : 0f;
        }

        float vRoll = v - _slipDecel * t;
        float v2r = vRoll * vRoll - 2f * _rollDecel * (distance - slipDist);
        return v2r > 0f ? Mathf.Sqrt(v2r) : 0f;
    }

    // 没有进球线路时, 选最近、线路最干净的目标球直接撞, 保证第一碰合法
    bool PlanSafety(Vector2 origin, List<BallMotion> targets,
                    out Vector2 dir, out float score)
    {
        dir = Vector2.zero;
        score = float.MaxValue;

        BallMotion best = null;

        foreach (var target in targets)
        {
            if (target == null || target.isPotted) continue;

            Vector2 to = target.Position - origin;
            float d = to.magnitude;
            if (d < 1e-6f) continue;

            bool clear = PathClear(origin, target.Position, target);
            float s = d + (clear ? 0f : 100f); // 有遮挡的线路排到最后

            if (s < score)
            {
                score = s;
                best = target;
            }
        }

        if (best == null) return false;

        Vector2 bestTo = best.Position - origin;
        dir = bestTo.sqrMagnitude > 1e-8f ? bestTo.normalized : Vector2.right;
        return true;
    }

    // 线段 a->b 上有没有别的球挡路 (要留一点余量, 避免擦着球过去)
    bool PathClear(Vector2 a, Vector2 b, BallMotion ignore)
    {
        if (_all == null) return true;

        float minDist = TableLayout.BallRadius * 2f + 0.0015f;
        float min2 = minDist * minDist;

        foreach (var o in _all)
        {
            if (o == null || o == _cue || o == ignore || o.isPotted) continue;
            if (DistanceToSegmentSqr(o.Position, a, b) < min2) return false;
        }

        return true;
    }

    static float DistanceToSegmentSqr(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float len2 = ab.sqrMagnitude;
        if (len2 < 1e-12f) return (p - a).sqrMagnitude;

        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
        Vector2 q = a + ab * t;
        return (p - q).sqrMagnitude;
    }
}
