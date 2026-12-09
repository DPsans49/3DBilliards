Shader "Custom/Sea"
{
    Properties
    {
        _ShallowColor ("近岸色", Color) = (0.10, 0.42, 0.44, 1)
        _DeepColor ("远海色", Color) = (0.035, 0.145, 0.235, 1)
        _SkyColor ("天空反射色", Color) = (0.62, 0.76, 0.90, 1)
        _SkyTopColor ("天顶反射色", Color) = (0.30, 0.30, 0.55, 1)
        _WaveTex ("波纹法线", 2D) = "gray" {}
        _WaveScale ("波纹密度", Float) = 0.25
        _WaveSpeed ("流动速度", Float) = 0.02
        _Smoothness ("光滑度", Range(0,1)) = 0.35
        _ShoreCenter ("岛心(XZ)", Vector) = (0, 24, 0, 0)
        _ShoreRadius ("浅水半径", Float) = 30
        _ShoreWidth ("浅水过渡宽度", Float) = 12
        _SkyReflection ("天空反射强度", Range(0,1)) = 0.38
        _SunDir ("太阳方向(指向太阳)", Vector) = (0.48, 0.28, -0.83, 0)
        _SunColor ("太阳反光色", Color) = (1.0, 0.62, 0.35, 1)
        _SunPath ("太阳光路强度", Range(0,4)) = 1.1
        _SunPathSharp ("太阳光路宽度", Range(1,400)) = 120
        _SunSparkle ("波光强度", Range(0,4)) = 0.9
        _SunSparkleSharp ("波光锐度", Range(10,600)) = 220
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        sampler2D _WaveTex;
        fixed4 _ShallowColor;
        fixed4 _DeepColor;
        fixed4 _SkyColor;
        fixed4 _SkyTopColor;
        float _WaveScale;
        float _WaveSpeed;
        half _Smoothness;
        float2 _ShoreCenter;
        float _ShoreRadius;
        float _ShoreWidth;
        half _SkyReflection;
        float4 _SunDir;
        fixed4 _SunColor;
        float _SunPath;
        float _SunPathSharp;
        float _SunSparkle;
        float _SunSparkleSharp;

        struct Input
        {
            float3 worldPos;
            float3 worldNormal; INTERNAL_DATA
        };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float2 p = IN.worldPos.xz;

            // 关键: 不要用 IN.viewDir. 海面是一张只有 4 个顶点的 2km 大平面,
            // 顶点插值出来的视线方向在近处误差很大, 会把太阳光路的方位角扭偏.
            // 用相机位置逐像素反算才是精确的.
            float3 V = normalize(_WorldSpaceCameraPos - IN.worldPos);

            // 两层波纹反向滚动，叠加出不规则的涌动感
            float2 uv1 = p * _WaveScale + _Time.y * _WaveSpeed;
            float2 uv2 = p * _WaveScale * 1.73 - _Time.y * _WaveSpeed * 1.41;

            float3 n1 = tex2D(_WaveTex, uv1).rgb * 2.0 - 1.0;
            float3 n2 = tex2D(_WaveTex, uv2).rgb * 2.0 - 1.0;

            float3 n = normalize(float3(n1.x + n2.x, n1.y + n2.y, 1.6));
            o.Normal = n;

            // 近岸浅、远海深
            float d = distance(p, _ShoreCenter);
            float shallow = 1.0 - saturate((d - _ShoreRadius) / _ShoreWidth);

            fixed3 col = lerp(_DeepColor.rgb, _ShallowColor.rgb, shallow);

            // 菲涅尔：视线越平，水面越接近天空色
            float grazing = 1.0 - saturate(V.y);
            float fres = pow(grazing, 4.0);
            col = lerp(col, _SkyColor.rgb, fres * 0.75);

            // 远处大气散射：越远越接近天空色，海天交界才不会是一刀切
            float viewDist = distance(_WorldSpaceCameraPos, IN.worldPos);
            float haze = saturate((viewDist - 100.0) / 1100.0);
            col = lerp(col, _SkyColor.rgb * 0.95, haze * 0.85);

            // 水面几乎没有自身颜色，看到的主要是"反射的天空"。
            // 所以这里给一个与视线角度无关的基础反射，背光时也不会黑成一块。
            float refl = saturate(_SkyReflection + fres * 0.5);
            col = lerp(col, _SkyColor.rgb, refl);

            // 用反射方向让天空反射有一点色彩变化：抬头是蓝紫，低头是暖橙。
            // 波纹法线会打散这块颜色，看起来才有水面的层次。
            float3 N = WorldNormalVector(IN, o.Normal);
            float3 R = reflect(-V, N);
            float3 skyTint = lerp(_SkyColor.rgb, _SkyTopColor.rgb, smoothstep(0.0, 0.5, R.y));
            col = lerp(col, skyTint, 0.30);

            // ---- 太阳光路 ----
            // 只用水面点的水平方位 + 视线的掠射程度，不经过波纹法线，
            // 所以光路永远落在太阳正下方，不会被波纹带偏。
            float3 L = normalize(_SunDir.xyz);
            float2 flatV = -V.xz;
            float flatLen = length(flatV);
            float2 toWater = (flatLen > 1e-4) ? flatV / flatLen : float2(0.0, 1.0);
            float2 sunFlat2 = L.xz;
            float sunFlatLen = length(sunFlat2);
            float2 sunFlat = (sunFlatLen > 1e-4) ? sunFlat2 / sunFlatLen : float2(0.0, 1.0);

            float az = pow(saturate(dot(toWater, sunFlat)), _SunPathSharp);
            float path = az * pow(saturate(1.0 - V.y), 2.0);

            // 波光：波纹法线把太阳打碎，只出现在光路附近
            float sparkle = pow(saturate(dot(R, L)), _SunSparkleSharp);
            float glitter = sparkle * (0.2 + 0.8 * az);

            o.Emission = _SunColor.rgb * (path * _SunPath + glitter * _SunSparkle);

            o.Albedo = col;
            o.Smoothness = _Smoothness;
            o.Metallic = 0.0;
            o.Alpha = 1.0;
        }
        ENDCG
    }

    FallBack "Diffuse"
}
