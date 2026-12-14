using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 回放: 只记录状态, 不重跑物理
[DefaultExecutionOrder(90)]
public class ReplaySystem : MonoBehaviour
{
    [Header("录制")]
    public float sampleRate = 20f; // 每秒最多采样多少次
    public float moveEpsilon = 1e-5f; // 位置变化超过这个值才算“动过” 用于去重复帧
    public float idleDrop = 1f; // 静止超过这么多秒，这段空等就不录

    [Header("回放")]
    public bool replaying;
    public float playSpeed = 1f;
    [System.NonSerialized] public int escapeFrame = -1; // 本帧 Esc 已被回放用来退出, 供 MainMenuUI 跳过暂停

    struct Frame
    {
        public float t; // 发生在“动作时间轴”上的第几秒
        public Vector3[] pos;
        public Quaternion[] rot;   // 球的朝向（这样回放里能看见自转）
        public bool[] potted;
    }

    readonly List<Frame> _frames = new List<Frame>();

    BallMotion[] _all;
    CameraRig _rig;
    MatchController _match;
    HudUI _hud;

    float _sampleTimer;
    float _actionTime;// 只累计画面有变化的时长
    float _playTime;

    // 上一次采样结果, 用来判断“有没有变化”
    Vector3[] _lastPos;
    Quaternion[] _lastRot;
    bool[] _lastPotted;
    bool _hasLast;

    // 进入回放前的现场备份
    Vector3[] _bakPos;
    Quaternion[] _bakRot;
    Vector2[] _bakVel;
    Vector3[] _bakAng;
    bool[] _bakPotted;

    void Start()
    {
        _all = FindObjectsByType<BallMotion>(FindObjectsSortMode.None);
        _rig = FindFirstObjectByType<CameraRig>();
        _match = FindFirstObjectByType<MatchController>();
        _hud = GetComponent<HudUI>();

        _lastPos = new Vector3[_all.Length];
        _lastRot = new Quaternion[_all.Length];
        _lastPotted = new bool[_all.Length];
    }

    void FixedUpdate()
    {
        if (replaying) return;

        float dt = Time.fixedDeltaTime;
        _sampleTimer += dt;

        // 每 1/sampleRate 秒最多采样一次
        if (_sampleTimer < 1f / sampleRate) return;

        // 有没有球动过 或者落袋状态变了
        bool changed = !_hasLast;

        if (!changed)
        {
            float eps = moveEpsilon * moveEpsilon;

            for (int i = 0; i < _all.Length; i++)
            {
                if (_all[i].isPotted != _lastPotted[i] ||
                    (_all[i].transform.position - _lastPos[i]).sqrMagnitude > eps ||
                    Quaternion.Angle(_all[i].transform.rotation, _lastRot[i]) > 0.05f)
                {
                    changed = true;
                    break;
                }
            }
        }

        // 完全静止: 不记录 空等超过 idleDrop 秒就把这段等待丢掉
        if (!changed)
        {
            if (_sampleTimer > idleDrop) _sampleTimer = idleDrop;
            return;
        }

        // 空档之后的第一帧: 先补一帧“原地不动”. 
        // 否则回放会把这段空等插值成“球慢慢挪过去”, 看起来像出手前抖了一下.
        if (_hasLast && _sampleTimer > 1.5f / sampleRate)
        {
            var still = new Frame
            {
                t = _actionTime + _sampleTimer,
                pos = (Vector3[])_lastPos.Clone(),
                rot = (Quaternion[])_lastRot.Clone(),
                potted = (bool[])_lastPotted.Clone()
            };
            _frames.Add(still);
        }

        // 时间轴按“真实间隔”推进, 而不是固定 dt, 否则回放会整体快进
        _actionTime += _sampleTimer;
        _sampleTimer = 0f;

        var f = new Frame
        {
            t = _actionTime,
            pos = new Vector3[_all.Length],
            rot = new Quaternion[_all.Length],
            potted = new bool[_all.Length]
        };

        for (int i = 0; i < _all.Length; i++)
        {
            f.pos[i] = _all[i].transform.position;
            f.rot[i] = _all[i].transform.rotation;
            f.potted[i] = _all[i].isPotted;

            _lastPos[i] = f.pos[i];
            _lastRot[i] = f.rot[i];
            _lastPotted[i] = f.potted[i];
        }

        _hasLast = true;
        _frames.Add(f);
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        if (replaying && kb.escapeKey.wasPressedThisFrame)
        {
            ToggleReplay();
            escapeFrame = Time.frameCount;
            return;
        }

        bool canReplay = replaying || (_match != null && _match.gameOver);

        if (canReplay && kb.pKey.wasPressedThisFrame)
        {
            ToggleReplay();
            return;
        }

        if (!replaying) return;

        if (kb.rKey.wasPressedThisFrame)
        {
            if (_match != null) _match.RestartGame();
            return;
        }

        PlayBack(); // 播放
    }

    void PlayBack()
    {
        if (_frames.Count == 0) return;

        _playTime += Time.deltaTime * playSpeed;

        float end = _frames[_frames.Count - 1].t;
        float t = Mathf.Min(_playTime, end);

        int i = 0;
        while (i + 1 < _frames.Count && _frames[i + 1].t <= t) i++;

        float a = 0f;
        if (i + 1 < _frames.Count)
        {
            float span = _frames[i + 1].t - _frames[i].t;
            a = span > 0.0001f ? (t - _frames[i].t) / span : 0f;
        }

        for (int b = 0; b < _all.Length; b++)
        {
            Vector3 p = _frames[i].pos[b];
            Quaternion r = _frames[i].rot[b];

            if (i + 1 < _frames.Count)
            {
                p = Vector3.Lerp(p, _frames[i + 1].pos[b], a);
                r = Quaternion.Slerp(r, _frames[i + 1].rot[b], a);
            }

            _all[b].transform.position = p;
            _all[b].transform.rotation = r;
            _all[b].GetComponent<Renderer>().enabled = !_frames[i].potted[b];
        }
    }

    // R 重开: 丢掉本局录像和回放状态, 不恢复旧局面
    public void ResetForNewGame()
    {
        replaying = false;
        escapeFrame = -1;
        _playTime = 0f;
        _sampleTimer = 0f;
        _actionTime = 0f;
        _frames.Clear();
        _hasLast = false;

        _bakPos = null;
        _bakRot = null;
        _bakVel = null;
        _bakAng = null;
        _bakPotted = null;

        if (_rig != null)
        {
            _rig.replayMode = false;
            _rig.observeMode = false;
            _rig.ResetForNewGame();
        }

        SetGameplay(true);

        if (_hud != null)
        {
            _hud.ShowHitPanel(false);
            _hud.SetHint("");
            if (_hud.gameOverPanel != null) _hud.gameOverPanel.SetActive(false);
        }
    }

    void ToggleReplay()
    {
        if (!replaying && _frames.Count < 2) return;

        replaying = !replaying;

        if (replaying)
        {
            BackupState();
            SetGameplay(false);
            _playTime = 0f;
        }
        else
        {
            RestoreState();
            SetGameplay(true);
            Time.timeScale = 1f; // 退出回放后回到可操作的比赛结束状态
        }

        if (_rig != null)
        {
            _rig.replayMode = replaying;
            _rig.observeMode = false;
            if (replaying) _rig.InitFree();
        }

        if (_hud != null)
        {
            _hud.ShowHitPanel(false); // 回放里也收掉击球点面板

            if (replaying)
            {
                _hud.SetEventText(""); // 回放里只显示回放操作提示, 不带比赛事件
                _hud.SetHint("回放中: 右键转头, WASD 移动, 空格/Ctrl 升降, P 或 Esc 退出, R 重开");
            }
            else
                _hud.SetHint("");

            if (_hud.gameOverPanel != null)
                _hud.gameOverPanel.SetActive(!replaying && _match != null && _match.gameOver);
        }

        Debug.Log("回放切换: replaying=" + replaying + " frames=" + _frames.Count);
    }

    void SetGameplay(bool on)
    {
        foreach (var b in _all) b.enabled = on;

        var phys = GetComponent<BilliardPhysics>();
        if (phys != null) phys.enabled = on;

        var match = GetComponent<MatchController>();
        if (match != null) match.enabled = on;

        var cue = GetComponent<CueController>();
        if (cue != null)
        {
            bool over = match != null && match.gameOver;
            cue.enabled = on && !over;
        }
    }

    void BackupState() // 备份
    {
        int n = _all.Length;
        _bakPos = new Vector3[n];
        _bakRot = new Quaternion[n];
        _bakVel = new Vector2[n];
        _bakAng = new Vector3[n];
        _bakPotted = new bool[n];

        for (int i = 0; i < n; i++)
        {
            _bakPos[i] = _all[i].transform.position;
            _bakRot[i] = _all[i].transform.rotation;
            _bakVel[i] = _all[i].velocity;
            _bakAng[i] = _all[i].angularVelocity;
            _bakPotted[i] = _all[i].isPotted;
        }
    }

    void RestoreState() // 恢复现场
    {
        if (_bakPos == null) return;

        for (int i = 0; i < _all.Length; i++)
        {
            _all[i].transform.position = _bakPos[i];
            _all[i].transform.rotation = _bakRot[i];
            _all[i].velocity = _bakVel[i];
            _all[i].angularVelocity = _bakAng[i];
            _all[i].isPotted = _bakPotted[i];
            _all[i].GetComponent<Renderer>().enabled = !_bakPotted[i];
        }
    }
}
