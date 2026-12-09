using UnityEngine;

// 按一天中的时刻驱动太阳/天空/海面/环境光.
// 太阳方向: "凉亭—观景台"连线的竖直平面; 6:00 升、12:00 天顶、18:00 落.
// 颜色: 下面的关键帧调色板. 17:00 的关键帧就是原来的黄昏基准, 不要随手改.
[DisallowMultipleComponent]
public class TimeOfDay : MonoBehaviour
{
    [Header("时间")]
    [Tooltip("0~24 的钟点. 关闭 useSystemClock 时由它决定场景时间")]
    [Range(0f, 24f)] public float hour = 17f;

    [Tooltip("勾上后跟随本机 System.DateTime.Now; 此时上面的滑条只显示、不生效")]
    public bool useSystemClock = false;

    [Tooltip("调试用: 让时间自己往前走")]
    public bool autoAdvance = false;

    [Tooltip("自动推进速度: 每现实秒前进多少游戏分钟")]
    public float minutesPerSecond = 1f;

    [Header("亮度倍率")]
    [Tooltip("主光强度总倍率. 1 = 调色板原值, 17:00 黄昏基准不变")]
    [Range(0.5f, 1.5f)] public float sunIntensityScale = 1f;

    [Tooltip("环境光强度总倍率. 1 = 调色板原值")]
    [Range(0.5f, 1.5f)] public float ambientScale = 1f;

    [Header("环境光")]
    [Tooltip("天空颜色变化后重算环境探针. 0.5~1s 一次, 绝不能每帧")]
    public bool updateAmbientProbe = true;

    [Tooltip("环境探针重算间隔(秒)")]
    public float ambientUpdateInterval = 0.75f;

    [Header("夜晚补光")]
    public bool enableMoon = true;

    [Tooltip("月亮强度. 夜里台面看不清就调大")]
    [Range(0f, 1f)] public float moonIntensity = 0.45f;

    public Color moonColor = new Color(0.55f, 0.65f, 0.90f, 1f);

    [Tooltip("路灯里的点光源, 日落后自动点亮")]
    public bool enableLampLights = true;

    [Tooltip("路灯强度. 8 盏灯共用这个亮度")]
    [Range(0f, 5f)] public float lampIntensity = 2.2f;

    [Header("云")]
    [Tooltip("云层总开关")]
    public bool enableClouds = true;

    [Tooltip("云量: 0 晴, 1 全阴")]
    [Range(0f, 1f)] public float cloudCoverage = 0.67f;

    [Tooltip("云层不透明度")]
    [Range(0f, 1f)] public float cloudStrength = 1f;

    [Tooltip("云尺度: 越小云块越大")]
    [Range(0.05f, 2f)] public float cloudScale = 0.3f;

    [Tooltip("云随风飘的速度(相位/秒); 0 = 只跟游戏时间走")]
    [Range(0f, 0.2f)] public float cloudDriftSpeed = 0.03f;

    // 一天的太阳弧: 6:00 从 +Z 地平线升起, 12:00 过天顶, 18:00 落到 -Z 地平线.
    const float SunriseHour = 6f;
    const float SunsetHour = 18f;

    Light _sun;
    Light _moon;

    bool _capturedSeaGlow;
    float _seaPathBase = 1.1f;
    float _seaSparkleBase = 0.9f;

    bool _ambientDirty = true;
    float _ambientTimer;
    float _lastAmbientHour = 17f;

    float _cloudPhase;
    float _lastCloudHour = 17f;

    // ---------------- 调色板 ----------------
    struct Key
    {
        public float hour;
        public Color top, horizon, ground;      // 天空三段
        public Color sunDisk, glow;             // 太阳盘 / 光晕
        public float glowStrength;
        public Color sunLight;                  // 主光颜色
        public float sunIntensity;              // 主光强度(再乘日光系数)
        public Color seaSky, seaSkyTop;         // 海面反射的天空色
        public Color seaDeep, seaShallow;       // 远海 / 近岸
        public float seaReflection;
        public float ambient;                   // 环境光强度
    }

    static Color C(float r, float g, float b) => new Color(r, g, b, 1f);

    // 关键帧必须按 hour 升序; 17:00 的数值保持原黄昏基准不动.
    static readonly Key[] Keys =
    {
        // 0:00 深夜
        new Key
        {
            hour = 0f,
            top      = C(0.035f, 0.050f, 0.110f),
            horizon  = C(0.070f, 0.085f, 0.160f),
            ground   = C(0.018f, 0.024f, 0.045f),
            sunDisk  = C(0.020f, 0.030f, 0.060f),
            glow     = C(0.050f, 0.080f, 0.150f),
            glowStrength = 0f,
            sunLight = C(0.55f, 0.65f, 0.85f),
            sunIntensity = 0.4f,
            seaSky   = C(0.030f, 0.045f, 0.090f),
            seaSkyTop= C(0.008f, 0.015f, 0.035f),
            seaDeep  = C(0.005f, 0.015f, 0.030f),
            seaShallow = C(0.015f, 0.050f, 0.070f),
            seaReflection = 0.16f,
            ambient  = 1.0f,
        },
        // 4:30 黎明前
        new Key
        {
            hour = 4.5f,
            top      = C(0.030f, 0.050f, 0.130f),
            horizon  = C(0.220f, 0.160f, 0.220f),
            ground   = C(0.030f, 0.030f, 0.060f),
            sunDisk  = C(0.300f, 0.250f, 0.300f),
            glow     = C(0.500f, 0.250f, 0.200f),
            glowStrength = 0.10f,
            sunLight = C(0.80f, 0.50f, 0.40f),
            sunIntensity = 0.6f,
            seaSky   = C(0.100f, 0.100f, 0.180f),
            seaSkyTop= C(0.020f, 0.030f, 0.070f),
            seaDeep  = C(0.010f, 0.030f, 0.050f),
            seaShallow = C(0.030f, 0.080f, 0.100f),
            seaReflection = 0.20f,
            ambient  = 1.0f,
        },
        // 6:00 日出
        new Key
        {
            hour = 6f,
            top      = C(0.120f, 0.160f, 0.360f),
            horizon  = C(0.950f, 0.450f, 0.300f),
            ground   = C(0.220f, 0.160f, 0.180f),
            sunDisk  = C(1.000f, 0.850f, 0.650f),
            glow     = C(1.000f, 0.450f, 0.200f),
            glowStrength = 0.55f,
            sunLight = C(1.00f, 0.58f, 0.32f),
            sunIntensity = 1.25f,
            seaSky   = C(0.780f, 0.440f, 0.330f),
            seaSkyTop= C(0.160f, 0.180f, 0.380f),
            seaDeep  = C(0.015f, 0.060f, 0.100f),
            seaShallow = C(0.050f, 0.200f, 0.220f),
            seaReflection = 0.28f,
            ambient  = 1.05f,
        },
        // 8:00 上午
        new Key
        {
            hour = 8f,
            top      = C(0.220f, 0.450f, 0.800f),
            horizon  = C(0.720f, 0.860f, 0.960f),
            ground   = C(0.360f, 0.460f, 0.560f),
            sunDisk  = C(1.000f, 0.980f, 0.920f),
            glow     = C(1.000f, 0.850f, 0.600f),
            glowStrength = 0.22f,
            sunLight = C(1.00f, 0.90f, 0.78f),
            sunIntensity = 1.4f,
            seaSky   = C(0.620f, 0.780f, 0.920f),
            seaSkyTop= C(0.200f, 0.380f, 0.680f),
            seaDeep  = C(0.020f, 0.100f, 0.180f),
            seaShallow = C(0.070f, 0.320f, 0.380f),
            seaReflection = 0.38f,
            ambient  = 1.15f,
        },
        // 12:00 正午
        new Key
        {
            hour = 12f,
            top      = C(0.160f, 0.400f, 0.820f),
            horizon  = C(0.660f, 0.840f, 0.980f),
            ground   = C(0.340f, 0.440f, 0.560f),
            sunDisk  = C(1.000f, 0.990f, 0.950f),
            glow     = C(1.000f, 0.950f, 0.800f),
            glowStrength = 0.15f,
            sunLight = C(1.00f, 0.96f, 0.90f),
            sunIntensity = 1.5f,
            seaSky   = C(0.600f, 0.800f, 0.950f),
            seaSkyTop= C(0.160f, 0.340f, 0.660f),
            seaDeep  = C(0.020f, 0.100f, 0.190f),
            seaShallow = C(0.060f, 0.330f, 0.400f),
            seaReflection = 0.42f,
            ambient  = 1.20f,
        },
        // 16:00 下午
        new Key
        {
            hour = 16f,
            top      = C(0.200f, 0.340f, 0.620f),
            horizon  = C(0.880f, 0.700f, 0.520f),
            ground   = C(0.420f, 0.360f, 0.330f),
            sunDisk  = C(1.000f, 0.960f, 0.840f),
            glow     = C(1.000f, 0.720f, 0.420f),
            glowStrength = 0.40f,
            sunLight = C(1.00f, 0.86f, 0.66f),
            sunIntensity = 1.4f,
            seaSky   = C(0.820f, 0.640f, 0.520f),
            seaSkyTop= C(0.260f, 0.300f, 0.550f),
            seaDeep  = C(0.025f, 0.090f, 0.150f),
            seaShallow = C(0.070f, 0.300f, 0.330f),
            seaReflection = 0.34f,
            ambient  = 1.20f,
        },
        // 17:00 黄昏 —— 原来的基准, 保持不动
        new Key
        {
            hour = 17f,
            top      = C(0.220f, 0.240f, 0.450f),
            horizon  = C(1.000f, 0.580f, 0.340f),
            ground   = C(0.450f, 0.330f, 0.320f),
            sunDisk  = C(1.000f, 0.970f, 0.860f),
            glow     = C(1.000f, 0.550f, 0.240f),
            glowStrength = 0.70f,
            sunLight = C(1.00f, 0.84f, 0.62f),
            sunIntensity = 1.4f,
            seaSky   = C(0.970f, 0.600f, 0.440f),
            seaSkyTop= C(0.300f, 0.300f, 0.550f),
            seaDeep  = C(0.028f, 0.100f, 0.160f),
            seaShallow = C(0.080f, 0.330f, 0.350f),
            seaReflection = 0.32f,
            ambient  = 1.25f,
        },
        // 19:00 入夜
        new Key
        {
            hour = 19f,
            top      = C(0.045f, 0.060f, 0.130f),
            horizon  = C(0.110f, 0.110f, 0.180f),
            ground   = C(0.030f, 0.035f, 0.060f),
            sunDisk  = C(0.050f, 0.050f, 0.080f),
            glow     = C(0.120f, 0.100f, 0.140f),
            glowStrength = 0.05f,
            sunLight = C(0.60f, 0.60f, 0.80f),
            sunIntensity = 0.5f,
            seaSky   = C(0.040f, 0.050f, 0.100f),
            seaSkyTop= C(0.010f, 0.015f, 0.035f),
            seaDeep  = C(0.006f, 0.018f, 0.035f),
            seaShallow = C(0.018f, 0.055f, 0.075f),
            seaReflection = 0.16f,
            ambient  = 1.0f,
        },
        // 24:00 深夜 (与 0:00 相同, 保证首尾连续)
        new Key
        {
            hour = 24f,
            top      = C(0.035f, 0.050f, 0.110f),
            horizon  = C(0.070f, 0.085f, 0.160f),
            ground   = C(0.018f, 0.024f, 0.045f),
            sunDisk  = C(0.020f, 0.030f, 0.060f),
            glow     = C(0.050f, 0.080f, 0.150f),
            glowStrength = 0f,
            sunLight = C(0.55f, 0.65f, 0.85f),
            sunIntensity = 0.4f,
            seaSky   = C(0.030f, 0.045f, 0.090f),
            seaSkyTop= C(0.008f, 0.015f, 0.035f),
            seaDeep  = C(0.005f, 0.015f, 0.030f),
            seaShallow = C(0.015f, 0.050f, 0.070f),
            seaReflection = 0.16f,
            ambient  = 1.0f,
        },
    };

    static Key Sample(float h)
    {
        h = Mathf.Clamp(h, 0f, 24f);

        for (int i = 0; i < Keys.Length - 1; i++)
        {
            if (h < Keys[i].hour || h > Keys[i + 1].hour) continue;

            float t = Mathf.InverseLerp(Keys[i].hour, Keys[i + 1].hour, h);
            return Lerp(Keys[i], Keys[i + 1], Mathf.SmoothStep(0f, 1f, t));
        }

        return Keys[Keys.Length - 1];
    }

    static Key Lerp(Key a, Key b, float t)
    {
        return new Key
        {
            top = Color.Lerp(a.top, b.top, t),
            horizon = Color.Lerp(a.horizon, b.horizon, t),
            ground = Color.Lerp(a.ground, b.ground, t),
            sunDisk = Color.Lerp(a.sunDisk, b.sunDisk, t),
            glow = Color.Lerp(a.glow, b.glow, t),
            glowStrength = Mathf.Lerp(a.glowStrength, b.glowStrength, t),
            sunLight = Color.Lerp(a.sunLight, b.sunLight, t),
            sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, t),
            seaSky = Color.Lerp(a.seaSky, b.seaSky, t),
            seaSkyTop = Color.Lerp(a.seaSkyTop, b.seaSkyTop, t),
            seaDeep = Color.Lerp(a.seaDeep, b.seaDeep, t),
            seaShallow = Color.Lerp(a.seaShallow, b.seaShallow, t),
            seaReflection = Mathf.Lerp(a.seaReflection, b.seaReflection, t),
            ambient = Mathf.Lerp(a.ambient, b.ambient, t),
        };
    }

    void Awake()
    {
        // 老场景里新增的序列化字段如果没写进 YAML, 这里兜底成 1
        if (sunIntensityScale <= 0f) sunIntensityScale = 1f;
        if (ambientScale <= 0f) ambientScale = 1f;

        // RenderSettings.sun 场景里已经绑了主光; 万一没绑就自己找一盏平行光补上
        _sun = RenderSettings.sun;
        if (_sun == null || _sun.type != LightType.Directional)
        {
            var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            foreach (var l in lights)
            {
                if (l.type != LightType.Directional) continue;
                _sun = l;
                RenderSettings.sun = l;
                break;
            }
        }

        CreateMoon();
        _lastAmbientHour = hour;
        _lastCloudHour = hour;
        _ambientDirty = true;
    }

    // 夜里补一盏很弱的冷色平行光. 不投影, 只负责让台面和岛面还能看清.
    void CreateMoon()
    {
        var go = new GameObject("Moon");
        go.transform.SetParent(transform, false);

        _moon = go.AddComponent<Light>();
        _moon.type = LightType.Directional;
        _moon.color = moonColor;
        _moon.intensity = 0f;
        _moon.shadows = LightShadows.None;
    }

    void LateUpdate()
    {
        if (useSystemClock)
        {
            var now = System.DateTime.Now;
            hour = now.Hour + now.Minute / 60f + now.Second / 3600f;
        }
        else if (autoAdvance)
        {
            hour = Mathf.Repeat(hour + minutesPerSecond * Time.deltaTime / 60f, 24f);
        }

        // 云相位: 跟着游戏小时走(拖滑条/自动推进都会动), 再叠一点现实时间漂移.
        // dh 取最短的带符号角差, 23:00→01:00 不会让云瞬移一整圈.
        float dh = Mathf.Repeat(hour - _lastCloudHour + 12f, 24f) - 12f;
        _lastCloudHour = hour;
        _cloudPhase += dh * 0.25f + Time.deltaTime * cloudDriftSpeed;

        // 太阳在"凉亭—观景台"连线的竖直平面里走一个过天顶的大圆:
        // θ=0 在凉亭那头的地平线, θ=90° 在天顶, θ=180° 落到反方向的地平线,
        // 夜里继续转到地下. 这条连线在入口坐标系里, 所以方位角补上 EntranceYaw(目前 0°).
        float theta = Mathf.PI * (hour - SunriseHour) / (SunsetHour - SunriseHour);
        float sinT = Mathf.Sin(theta);
        float cosT = Mathf.Cos(theta);

        float elevation = Mathf.Asin(Mathf.Clamp(sinT, -1f, 1f)) * Mathf.Rad2Deg;
        // 弧线先在入口坐标系里算: 前半天 +Z 侧用 180, 后半天 -Z 侧用 0;
        // 再加 EntranceYaw 转回世界坐标. 过天顶时仰角正好 90 度, 方位角跳变不影响方向.
        float azimuth = (cosT >= 0f ? 180f : 0f) + IslandBuilder.EntranceYawDeg;

        var rot = Quaternion.Euler(elevation, azimuth, 0f);
        var sunDir = -(rot * Vector3.forward);   // 指向太阳 = -forward

        var p = Sample(hour);

        // 太阳接近/低于地平线时压暗主光, 否则会从地面下方把整个场景照亮.
        float daylight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1f, 8f, elevation));

        if (_sun != null)
        {
            _sun.transform.rotation = rot;
            _sun.color = p.sunLight;
            _sun.intensity = p.sunIntensity * daylight * sunIntensityScale;
        }

        // 夜色因子: 月亮和路灯在日落后接管; 星星比月亮稍晚一点出来
        float night = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, -6f, elevation));
        float starNight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1f, -8f, elevation));

        if (_moon != null)
        {
            // 月亮在太阳的正对面: 太阳沉下去时月亮升起来.
            _moon.transform.rotation = Quaternion.Euler(-elevation, azimuth + 180f, 0f);
            _moon.color = moonColor;
            _moon.intensity = enableMoon ? moonIntensity * night : 0f;
        }

        // TableBuilder.Start() 里才 Build 场景, 第一帧 LateUpdate 之前一定已经建好;
        // 这里仍然等 Built, 避免任何顺序意外时去碰还不存在的材质
        if (!SceneBuilder.Built) return;

        var sky = SceneBuilder.SkyMaterial;
        if (sky != null)
        {
            sky.SetVector("_SunDir", sunDir);
            sky.SetColor("_TopColor", p.top);
            sky.SetColor("_HorizonColor", p.horizon);
            sky.SetColor("_GroundColor", p.ground);
            sky.SetColor("_SunColor", p.sunDisk);
            sky.SetColor("_GlowColor", p.glow);
            sky.SetFloat("_GlowStrength", p.glowStrength);

            // 月亮盘和星星: 方向取太阳的反方向, 夜里才亮
            sky.SetVector("_MoonDir", -sunDir);
            sky.SetFloat("_MoonStrength", enableMoon ? night : 0f);
            sky.SetFloat("_StarStrength", starNight);

            // 星空和太阳/月亮一起绕 X 轴转: 15°/小时, 17:00 作为 0 基准
            sky.SetFloat("_StarRot", -(hour - 17f) * 15f * Mathf.Deg2Rad);

            // 云: 颜色跟着天空/太阳走, 夜里压暗并带一点月光; 星星和月亮画在云前面
            Color cloudLight = Color.Lerp(p.horizon, p.sunDisk, 0.55f);
            cloudLight = Color.Lerp(cloudLight, moonColor * 0.35f, night * 0.5f);
            Color cloudShadow = p.top * 0.60f;

            sky.SetColor("_CloudLight", cloudLight);
            sky.SetColor("_CloudShadow", cloudShadow);
            sky.SetFloat("_CloudThreshold", Mathf.Lerp(0.72f, 0.35f, cloudCoverage));
            sky.SetFloat("_CloudScale", cloudScale);
            sky.SetFloat("_CloudTime", _cloudPhase);
            sky.SetFloat("_CloudStrength",
                enableClouds ? cloudStrength * Mathf.Lerp(1f, 0.55f, night) : 0f);
        }

        var sea = SeaBuilder.SeaMaterial;
        if (sea != null)
        {
            if (!_capturedSeaGlow)
            {
                _seaPathBase = sea.GetFloat("_SunPath");
                _seaSparkleBase = sea.GetFloat("_SunSparkle");
                _capturedSeaGlow = true;
            }

            sea.SetVector("_SunDir", sunDir);
            sea.SetColor("_SkyColor", p.seaSky);
            sea.SetColor("_SkyTopColor", p.seaSkyTop);
            sea.SetColor("_DeepColor", p.seaDeep);
            sea.SetColor("_ShallowColor", p.seaShallow);
            sea.SetFloat("_SkyReflection", p.seaReflection);

            // 海面的反光色跟着主光走, 但比主光更饱和一点(和 Build 时的算法一致)
            var sc = p.sunLight;
            sea.SetColor("_SunColor", new Color(sc.r, sc.g * 0.74f, sc.b * 0.56f));

            // 海面的太阳光路只用水平方位角. 太阳越高, 这条"正下方的亮路"越没有意义,
            // 到天顶时方位角退化, 必须淡出. 17:00 (15 度) 归一化成 1, 黄昏观感不变.
            float pathTilt = Mathf.Clamp01(Mathf.Cos(elevation * Mathf.Deg2Rad) /
                                           Mathf.Cos(15f * Mathf.Deg2Rad));

            sea.SetFloat("_SunPath", _seaPathBase * daylight * pathTilt);
            sea.SetFloat("_SunSparkle", _seaSparkleBase * daylight);
        }

        // 8 盏路灯: 日落后逐渐点亮, 天亮了自动熄灭
        float lamp = enableLampLights
            ? lampIntensity * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, -4f, elevation))
            : 0f;

        var lamps = PropsBuilder.LampLights;
        for (int i = 0; i < lamps.Count; i++)
            lamps[i].intensity = lamp;

        RenderSettings.ambientIntensity = p.ambient * ambientScale;

        // 天空颜色变了, 环境探针必须重算; 但绝不能每帧重算, 这里按间隔节流.
        // 用 unscaledDeltaTime: 主菜单把 timeScale 设成 0 时, 拖时间/亮度滑条也能在 0.75s 内跟上.
        if (updateAmbientProbe)
        {
            _ambientTimer += Time.unscaledDeltaTime;

            bool changed = Mathf.Abs(hour - _lastAmbientHour) > 0.01f;

            if (_ambientDirty || (changed && _ambientTimer >= ambientUpdateInterval))
            {
                _ambientDirty = false;
                _ambientTimer = 0f;
                _lastAmbientHour = hour;
                DynamicGI.UpdateEnvironment();
            }
        }
    }
}
