using UnityEngine;

// 场景总入口: 岛体 → 观景台 → 栏杆 → (海面)，都在这里按顺序拼
public static class SceneBuilder
{
    // 场景是否已经搭好. TimeOfDay 在 LateUpdate 里等它, 避免在 Build 之前碰材质
    public static bool Built { get; private set; }

    // 运行时天空盒材质. 只读: 外面只改 uniform, 不要重新 new
    public static Material SkyMaterial => _duskSky;

    public static void Build()
    {
        Built = false;

        var root = new GameObject("Scene").transform;

        IslandBuilder.Build(root);
        DeckBuilder.Build(root);
        BalustradeBuilder.Build(root);
        SeaBuilder.Build(root);
        PropsBuilder.Build(root);
        PavilionBuilder.Build(root);
        NatureBuilder.Build(root);
        PierBuilder.Build(root);

        SetEnvironment();

        Built = true;
    }

    static Material _duskSky;

    static void SetEnvironment()
    {
        BuildDuskSky();

        // 黄昏天光: 天空盒是暖橙地平线 + 蓝紫天顶, 环境光取它,
        // 暗部自然偏冷、亮部偏暖. 强度略大于 1 保证台面暗部还能看清
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
        RenderSettings.ambientIntensity = 1.25f;

        // 远处海天交界处有点雾, 能藏住地面的边界
        RenderSettings.fog = false;
    }

    static void BuildDuskSky()
    {
        var shader = Resources.Load<Shader>("Shaders/DuskSky");
        if (shader == null) shader = Shader.Find("Custom/DuskSky");
        if (shader == null)
        {
            Debug.LogError("找不到 Custom/DuskSky");
            return;
        }

        // 每次 Build 只做一次. 注意: 这是运行时材质, 不会写回 Assets
        if (_duskSky == null)
        {
            _duskSky = new Material(shader);
            _duskSky.hideFlags = HideFlags.DontSave;

            _duskSky.SetColor("_TopColor", new Color(0.22f, 0.24f, 0.45f));
            _duskSky.SetColor("_HorizonColor", new Color(1.00f, 0.58f, 0.34f));
            _duskSky.SetColor("_GroundColor", new Color(0.45f, 0.33f, 0.32f));
            _duskSky.SetColor("_SunColor", new Color(1.00f, 0.97f, 0.86f));
            _duskSky.SetColor("_GlowColor", new Color(1.00f, 0.55f, 0.24f));
            _duskSky.SetFloat("_HorizonHeight", 0.5f);
            _duskSky.SetFloat("_SunSize", 0.9996f);
            _duskSky.SetFloat("_SunGlow", 80f);
            _duskSky.SetFloat("_GlowStrength", 0.7f);
        }

        // 每次构建都同步太阳方向: 材质是缓存的, 太阳转动后不能停在旧位置
        var sun = RenderSettings.sun;
        if (sun != null)
            _duskSky.SetVector("_SunDir", -sun.transform.forward);

        RenderSettings.skybox = _duskSky;

        // 换了天空盒必须重算环境光探针, 否则暗部还是按白天天空取色
        DynamicGI.UpdateEnvironment();
    }
}
