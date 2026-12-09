Shader "Custom/IslandTerrain"
{
    Properties
    {
        _SandTex ("沙地贴图", 2D) = "white" {}
        _RockTex ("岩石贴图", 2D) = "white" {}
        _SandColor ("沙色", Color) = (0.78, 0.72, 0.60, 1)
        _RockColor ("岩色", Color) = (0.62, 0.58, 0.52, 1)
        _SandScale ("沙平铺(米)", Float) = 9
        _RockScale ("岩平铺(米)", Float) = 5
        _Glossiness ("光滑度", Range(0,1)) = 0.08
        _SeaLevel ("海平面高度", Float) = -2.4
        _WetHeight ("湿沙过渡高度", Float) = 1.8
        _DryTint ("干沙色偏", Color) = (1.05, 1.03, 0.98, 1)
        _WetTint ("湿沙色偏", Color) = (0.74, 0.72, 0.69, 1)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        sampler2D _SandTex;
        sampler2D _RockTex;
        fixed4 _SandColor;
        fixed4 _RockColor;
        float _SandScale;
        float _RockScale;
        half _Glossiness;
        float _SeaLevel;
        float _WetHeight;
        fixed4 _DryTint;
        fixed4 _WetTint;

        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
        };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float3 n = normalize(IN.worldNormal);

            // 坡度：n.y 越接近 1 越平。平的刷沙，陡的露岩
            float flatness = smoothstep(0.55, 0.88, n.y);

            // 高度：越靠近水面以下越偏岩石
            float low = 1.0 - smoothstep(-2.6, -0.4, IN.worldPos.y);

            // 噪声打散边界，避免一条数学曲线
            float noise = tex2D(_RockTex, IN.worldPos.xz * 0.02).r;

            float rock = saturate(1.0 - flatness + low * 0.45 + (noise - 0.5) * 0.6);

            // 沙：平面映射；岩：把 y 也折进 u，避免崖壁上纹理被拉成竖条
            float2 suv = IN.worldPos.xz / _SandScale;
            float2 ruv = float2(IN.worldPos.x + IN.worldPos.y * 0.7,
                                IN.worldPos.z - IN.worldPos.y * 0.7) / _RockScale;

            fixed3 sand = tex2D(_SandTex, suv).rgb * _SandColor.rgb;

            // 低频斑块调制沙色: 采样放大 8 倍, 自动吃 mipmap 变成大块噪声,
            // 同一种沙也能有深浅、冷暖的层次
            float patch = tex2D(_SandTex, suv * 0.12).r;
            patch = saturate((patch - 0.90) * 8.0 + 0.5);
            sand *= lerp(0.84, 1.12, patch);
            sand *= lerp(fixed3(0.97, 1.00, 1.03), fixed3(1.04, 1.01, 0.96), patch);

            fixed3 stone = tex2D(_RockTex, ruv).rgb * _RockColor.rgb;

            fixed3 col = lerp(sand, stone, rock);

            // 干湿分层: 离水面越近越湿. 湿沙更深、更光滑, 干沙更亮
            float above = IN.worldPos.y - _SeaLevel;
            float wet = 1.0 - smoothstep(0.0, _WetHeight, above);

            // 用已有的岩界噪声把水线打碎, 不要一圈完美的等高线
            wet *= 1.0 - (noise - 0.5) * 0.35;
            wet = saturate(wet);

            col = lerp(col * _DryTint.rgb, col * _WetTint.rgb, wet);

            o.Albedo = col;
            o.Smoothness = lerp(_Glossiness, 0.52, wet);
            o.Metallic = 0.0;
            o.Alpha = 1.0;
        }
        ENDCG
    }

    FallBack "Diffuse"
}
