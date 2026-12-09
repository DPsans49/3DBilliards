using UnityEngine;

// 海面：一张大平面 + 自写水面 shader（两层滚动的波纹法线 + 菲涅尔 + 近岸浅色）
public static class SeaBuilder
{
    public const float Level = -2.4f;      // 海平面高度

    // 运行时海面材质. TimeOfDay 每帧同步 _SunDir 等 uniform 时用
    public static Material SeaMaterial { get; private set; }

    public static void Build(Transform parent)
    {
        var shader = Resources.Load<Shader>("Shaders/Sea");
        if (shader == null) shader = Shader.Find("Custom/Sea");

        if (shader == null)
        {
            Debug.LogError("找不到 Custom/Sea");
            return;
        }

        var mat = new Material(shader);
        SeaMaterial = mat;
        mat.SetTexture("_WaveTex", ProcTexture.WaveNormal(256, 8, 6f));
        mat.SetFloat("_WaveScale", 0.11f);
        mat.SetFloat("_WaveSpeed", 0.025f);
        mat.SetVector("_ShoreCenter", new Vector4(0f, IslandBuilder.CenterZ, 0f, 0f));
        mat.SetFloat("_ShoreRadius", IslandBuilder.FlatRadius + 2f);
        mat.SetFloat("_ShoreWidth", 14f);

        // 黄昏: 水面反射的是暖色晚霞. 不改的话远海还是白天的高光蓝,
        // 和暖色天空在海天交界处会出现一条冷蓝色带
        mat.SetColor("_SkyColor", new Color(0.97f, 0.60f, 0.44f));
        mat.SetColor("_SkyTopColor", new Color(0.30f, 0.30f, 0.55f));
        mat.SetColor("_DeepColor", new Color(0.028f, 0.10f, 0.16f));
        mat.SetColor("_ShallowColor", new Color(0.08f, 0.33f, 0.35f));
        mat.SetFloat("_SkyReflection", 0.32f);

        // 太阳光路: 方向和颜色都从主光取. 原先海面没有太阳项,
        // 那条亮带是 Standard 的白色镜面高光, 所以既不对位也不暖
        var sun = RenderSettings.sun;
        if (sun != null)
        {
            mat.SetVector("_SunDir", -sun.transform.forward);

            // 比主光更饱和一点, 否则叠加强度后三层颜色一起截断 -> 又变白
            Color sc = sun.color;
            mat.SetColor("_SunColor", new Color(sc.r, sc.g * 0.74f, sc.b * 0.56f));
        }

        mat.SetFloat("_SunPath", 1.1f);
        mat.SetFloat("_SunPathSharp", 120f);
        mat.SetFloat("_SunSparkle", 0.9f);
        mat.SetFloat("_SunSparkleSharp", 220f);

        // 压掉 Standard 自带的白色镜面高光(它才是那条偏离太阳的亮带)
        mat.SetFloat("_Smoothness", 0.40f);

        SceneUtil.Primitive(PrimitiveType.Plane, "Sea", parent,
            new Vector3(0f, Level, 0f),
            new Vector3(220f, 1f, 220f), mat);  // Plane 默认 10 米，放大到 2200 米
    }
}
