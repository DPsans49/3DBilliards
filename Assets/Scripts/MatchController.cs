using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
// 比赛规则

// 排在所有物理之后
[DefaultExecutionOrder(70)]
public class MatchController : MonoBehaviour
{
    public int currentPlayer = 1; // 当前玩家
    public string lastEvent = "开球"; // 游戏阶段

    public bool groupsAssigned; // 是否已分球
    public int player1Group = -1; // 玩家1的分组 -1 未定, 0 全色(1-7), 1 花色(9-15)

    BallMotion _cue; // 白球
    BallMotion[] _all; // 所有的球

    struct BallHome
    {
        public Vector3 position;
        public Quaternion rotation;
    }
    BallHome[] _home; // 开局球位, R 重开时原地还原

    bool _shotActive; // 这一杆是否已经开始、还没结算
    bool _canShootEightAtShotStart; // 这一杆开始时是否已经轮到打黑 8
    readonly List<BallMotion> _potted = new List<BallMotion>(); // 本杆落袋的球
    readonly HashSet<BallMotion> _pottedAtStart = new HashSet<BallMotion>(); // 开杆前已经在袋里的
    readonly List<BallMotion> _pottedOrder = new List<BallMotion>(); // 本杆真实落袋顺序

    // 当前玩家的分组
    int MyGroup() => currentPlayer == 1 ? player1Group : 1 - player1Group;

    // 球的分组
    static int GroupOf(int number) => number < 8 ? 0 : 1;

    // 组名
    static string GroupName(int group) => group == 0 ? "全色 1-7" : "花色 9-15";

    bool _matchStarted; // 是否已经真正开始过一局; 初始空闲为 false, 不能只看 gameOver
    public bool gameOver; // 游戏结束
    public bool MatchInProgress => _matchStarted && !gameOver; // 是否有进行中的对局
    public bool onEight; // 当前玩家可以打黑 8
    public bool BreakDone => _breakDone; // 开球杆是否已过 (只读, 给 AI 判断开球用)
    BallMotion _firstHit; // 白球先碰到的球
    bool _railAfterContact; // 首次碰撞后有没有球碰库
    readonly HashSet<BallMotion> _railBalls = new HashSet<BallMotion>(); // 这一杆碰过库的球
    bool _breakDone; // 开球杆是否已过
    BilliardPhysics _physics;

    // UI
    HudUI _hud;

    // 人机模式
    BilliardAI _ai;

    public bool AiMode => _ai != null && _ai.IsAiMode;
    public BallMotion[] Balls => _all;
    public BallMotion CueBall => _cue;

    // 当前玩家显示名: 人机模式叫"玩家"和"台球bot", 本地双人保持玩家 1/2
    public string PlayerName(int player)
    {
        if (AiMode) return player == 1 ? "玩家" : "台球bot";
        return "玩家 " + player;
    }

    // 这颗球能不能作为当前玩家的目标球 (AI 选球也走这里, 不另写一套分组规则)
    public bool IsLegalTarget(BallMotion b)
    {
        if (b == null || b == _cue || b.isPotted) return false;
        return IsLegalNumber(b.number);
    }

    void Start()
    {
        _all = BallMotion.FindAll(); // 所有的球
        _cue = BallMotion.FindCue(_all); // 白球

        _hud = GetComponent<HudUI>();

        // 记住开局球位, R 重开时直接复位, 不重载场景
        _home = new BallHome[_all.Length];
        for (int i = 0; i < _all.Length; i++)
        {
            _home[i].position = _all[i].transform.position;
            _home[i].rotation = _all[i].transform.rotation;
        }

        _firstHit = null;
        _railAfterContact = false;
        _breakDone = false;

        _physics = GetComponent<BilliardPhysics>();
        if (_physics != null) _physics.BallHit += OnBallHit;

        foreach (var b in _all)
        {
            b.RailHit += OnRailHit;
            b.Potted += OnBallPotted;
        }

        // 电脑对手: 运行时挂到同一个物体上, 不改场景文件;
        // 是否真正启用由 MainMenuUI 按模式决定
        if (GetComponent<BilliardAI>() == null)
            gameObject.AddComponent<BilliardAI>();

        _ai = GetComponent<BilliardAI>();
    }

    void Update()
    {
        // 可以打黑八时的提示
        onEight = !gameOver && CanShootEight() && !AnyBallMoving();

        bool moving = AnyBallMoving();

        // 正常出杆会在 CueController.ApplyShot() 里调用 OnShotStarted() 开始记录;
        // 这里兜底: 万一有出杆路径没经过 ApplyShot(), 看到球动起来时再补记
        if (!_shotActive && moving)
            BeginShot();

        // 所有球都停了就结算, 不依赖上一帧是否在动:
        // 很短的球路可能在两次 Update 之间就已经停稳
        if (_shotActive && !moving)
        {
            _shotActive = false;
            ResolveShot();
        }

        // 更新UI
        RefreshHud();

        // 重开: 原地复位, 不重载场景
        if (gameOver && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            RestartGame();
    }

    // 有没有球在动
    bool AnyBallMoving()
    {
        return BallMotion.AnyMoving(_all);
    }

    // 出杆瞬间由 CueController.ApplyShot() 调用, 人类和 AI 共用
    public void OnShotStarted()
    {
        if (gameOver || _all == null) return;
        BeginShot();
    }

    // 开始记录一杆: 清掉上一杆的数据, 并在任何球落袋前记下这一杆开始时的状态
    void BeginShot()
    {
        _shotActive = true;

        _potted.Clear();
        _pottedOrder.Clear();

        _firstHit = null;
        _railAfterContact = false;
        _railBalls.Clear(); // 打的时候清空碰库的球

        // 黑 8 能不能打按出杆前判断:
        // 同一杆里清完最后一颗组球后再进黑 8, 也不能算合法胜利
        _canShootEightAtShotStart = CanShootEight();

        // 记住开杆前已经在袋里的球
        _pottedAtStart.Clear();
        foreach (var b in _all)
            if (b.isPotted) _pottedAtStart.Add(b);
    }

    void ResolveShot()
    {
        _potted.Clear();
        foreach (var b in _all)
            if (b.isPotted && !_pottedAtStart.Contains(b)) _potted.Add(b);

        bool cuePotted = _cue.isPotted; // 白球活着吗
        int objectPotted = 0; // 除白球外的进球数
        int potted8 = 0; // 打进黑8了吗

        foreach (var b in _potted)
        {
            if (b == _cue) continue;
            objectPotted++;

            if (b.number == 8)
                potted8++;
        }

        // 犯规
        bool foul = false;
        string reason = "";

        // 白球死了
        if (cuePotted)
        {
            foul = true;
            reason = "白球落袋";
        }
        else if (_firstHit == null) // 没打到
        {
            foul = true;
            reason = "白球没碰到任何球";
        }
        else if (!IsLegalFirstHit(_firstHit)) // 打的不对
        {
            foul = true;
            reason = "先碰到了不该碰的球";
        }
        else if (objectPotted == 0 && !_railAfterContact)
        {
            foul = true;
            reason = "没进球也没有球碰库";
        }

        // 8号球的处理
        if (potted8 > 0)
        {
            // 黑 8 是否合法看的是这一杆开始时的状态:
            // 同杆打进最后一颗组球和黑 8 (无论先后) 都不能判胜
            bool win = !foul && _canShootEightAtShotStart;
            gameOver = true;

            if (win)
            {
                lastEvent = "恭喜" + PlayerName(currentPlayer) + "获胜";
            }
            else
            {
                int winner = 3 - currentPlayer;
                lastEvent = "恭喜" + PlayerName(winner) + "获胜";
                currentPlayer = winner;
            }

            if (_hud != null)
                _hud.ShowGameOver(lastEvent);

            DisableAiming(); // 控制器消失
            return;
        }

        if (foul)
        {
            lastEvent = "犯规: " + reason + ", " + PlayerName(3 - currentPlayer) + "获得自由球";
            // RespawnCue();
            GiveBallInHand();
            currentPlayer = 3 - currentPlayer;
            return;
        }

        // 开球
        if (!_breakDone)
        {
            _breakDone = true;
            if (objectPotted > 0)
            {
                lastEvent = "开球进球, 继续(局面仍开放)";
                return;
            }
            if (_railBalls.Count < 4)
            {
                lastEvent = "犯规: 开球不足四球碰库, " + PlayerName(3 - currentPlayer) + "获得自由球";
                GiveBallInHand();
                currentPlayer = 3 - currentPlayer;
                return;
            }
            lastEvent = "开球无进球, 换人";
            currentPlayer = 3 - currentPlayer;
            return;
        }

        // 开放局面 第一颗合法进球定分组
        if (!groupsAssigned && objectPotted > 0)
        {
            int first = -1;
            foreach (var b in _pottedOrder)
            {
                if (b != _cue && b.number != 8) // 如果第一回同时进全色和花色怎么办(
                {
                    first = b.number;
                    break;
                }
            }
            if (first >= 0)
            {
                player1Group = currentPlayer == 1 ? GroupOf(first) : 1 - GroupOf(first);
                groupsAssigned = true;
                lastEvent = "分组确定: " + PlayerName(1) + " " + GroupName(player1Group)
                          + ", " + PlayerName(2) + " " + GroupName(1 - player1Group);
                return;
            }
        }

        // 已分组
        if (groupsAssigned && objectPotted > 0)
        {
            bool allMine = true;
            foreach (var b in _potted) // 有球不对
                if (b != _cue && b.number != 8 && GroupOf(b.number) != MyGroup()) allMine = false;
            if (allMine)
            {
                lastEvent = "打进自己的球, 继续";
                return;
            }
            lastEvent = "打进对方的球, " + PlayerName(3 - currentPlayer) + "获得自由球";
            GiveBallInHand();
            currentPlayer = 3 - currentPlayer;
            return;
        }

        lastEvent = "空杆，换人";
        currentPlayer = 3 - currentPlayer;
    }

    // 两球碰撞 更新第一次碰到的球
    void OnBallHit(BallMotion a, BallMotion b)
    {
        if (_firstHit != null) return;
        if (a == _cue) _firstHit = b;
        else if (b == _cue) _firstHit = a;
    }

    // 碰库边
    void OnRailHit(BallMotion b)
    {
        if (_firstHit != null) _railAfterContact = true; // 有球碰到库边
        _railBalls.Add(b);
    }

    // 落袋
    void OnBallPotted(BallMotion b)
    {
        _pottedOrder.Add(b);
    }

    // 打了多少当前组的球
    int RemainingOf(int group)
    {
        int n = 0;
        foreach (var b in _all)
        {
            if (b.isPotted || b.number == 0 || b.number == 8) continue;
            if (GroupOf(b.number) == group) n++;
        }
        return n;
    }

    // 能打黑八了
    bool CanShootEight()
    {
        if (!groupsAssigned) return false;
        return RemainingOf(MyGroup()) == 0;
    }

    // 第一杆合法
    bool IsLegalFirstHit(BallMotion b)
    {
        return IsLegalNumber(b.number);
    }

    // 号码是否合法; 进球判定和 AI 选球共用
    bool IsLegalNumber(int number)
    {
        if (number < 1 || number > 15) return false;
        if (number == 8) return CanShootEight();
        if (!groupsAssigned || player1Group < 0) return true;
        return GroupOf(number) == MyGroup();
    }

    void DisableAiming()
    {
        var cc = GetComponent<CueController>();
        if (cc != null) cc.enabled = false;
    }

    void GiveBallInHand()
    {
        var cc = GetComponent<CueController>();
        if (cc != null) cc.StartBallInHand();
    }

    // R 重开: 不重载场景, 只把球和比赛状态复位
    public void RestartGame()
    {
        _matchStarted = true; // 从这里开始才算“已开局”, 初始空闲不算

        currentPlayer = 1;
        lastEvent = "开球";
        groupsAssigned = false;
        player1Group = -1;
        gameOver = false;
        onEight = false;

        _firstHit = null;
        _railAfterContact = false;
        _railBalls.Clear();
        _breakDone = false;
        _shotActive = false;
        _canShootEightAtShotStart = false;
        _potted.Clear();
        _pottedAtStart.Clear();
        _pottedOrder.Clear();

        // 球回到开局位置, 清速度/落袋/隐藏状态
        for (int i = 0; i < _all.Length; i++)
        {
            var b = _all[i];
            b.transform.SetPositionAndRotation(_home[i].position, _home[i].rotation);
            b.velocity = Vector2.zero;
            b.angularVelocity = Vector3.zero;
            b.isPotted = false;
            b.enabled = true;

            var r = b.GetComponent<Renderer>();
            if (r != null) r.enabled = true;
        }

        Time.timeScale = 1f;

        // 退出回放/清空录像, 重新打开物理和球杆
        var replay = GetComponent<ReplaySystem>();
        if (replay != null) replay.ResetForNewGame();

        var cue = GetComponent<CueController>();
        if (cue != null) cue.ResetForNewGame();

        // AI 复位: 清掉 AI 的球杆/观察状态, 但保留人机对战模式
        var ai = GetComponent<BilliardAI>();
        if (ai != null) ai.ResetForNewGame();

        if (_hud != null)
        {
            _hud.SetHint("");
            _hud.ShowHitPanel(false);
            if (_hud.gameOverPanel != null) _hud.gameOverPanel.SetActive(false);
        }

        enabled = true;
        RefreshHud();
    }

    // 更新UI
    void RefreshHud()
    {
        if (_hud == null) return;

        // 当前轮到谁由球带高亮提示; 这里只把比赛事件送到 hint
        // 分组前球带还没出现, 在 hint 里补一句轮到谁
        string ev = groupsAssigned
            ? lastEvent
            : PlayerName(currentPlayer) + " 击球    局面开放(未分组)    " + lastEvent;
        _hud.SetEventText(ev);
    }
}
