Shader "Custom/DuskSky"
{
    Properties
    {
        _TopColor ("天顶色", Color) = (0.22, 0.24, 0.45, 1)
        _HorizonColor ("地平线色", Color) = (1.0, 0.58, 0.34, 1)
        _GroundColor ("地平线以下", Color) = (0.45, 0.33, 0.32, 1)
        _SunColor ("太阳盘色", Color) = (1.0, 0.97, 0.86, 1)
        _GlowColor ("光晕色", Color) = (1.0, 0.55, 0.24, 1)
        _SunDir ("太阳方向(指向太阳)", Vector) = (0.48, 0.28, -0.83, 0)
        _HorizonHeight ("暖色带高度", Range(0.02, 1)) = 0.5
        _SunSize ("太阳大小(cos阈值)", Range(0.9, 1)) = 0.9996
        _SunGlow ("光晕锐度", Float) = 80
        _GlowStrength ("光晕强度", Range(0, 2)) = 0.7
        _MoonDir ("月亮方向(指向月亮)", Vector) = (0, 1, 0, 0)
        _MoonColor ("月亮颜色", Color) = (0.85, 0.90, 1.00, 1)
        _MoonSize ("月亮大小(cos阈值)", Range(0.9, 1)) = 0.9995
        _MoonGlow ("月亮光晕锐度", Float) = 350
        _MoonStrength ("月亮强度", Range(0, 2)) = 0
        _StarStrength ("星星强度", Range(0, 2)) = 0
        _StarRot ("星星旋转(弧度)", Float) = 0
        _CloudLight ("云亮部", Color) = (1, 0.90, 0.80, 1)
        _CloudShadow ("云暗部", Color) = (0.45, 0.50, 0.65, 1)
        _CloudStrength ("云强度", Range(0, 1)) = 1
        _CloudThreshold ("云阈值", Range(0, 1)) = 0.52
        _CloudScale ("云尺度", Float) = 0.35
        _CloudTime ("云时间", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            fixed4 _TopColor;
            fixed4 _HorizonColor;
            fixed4 _GroundColor;
            fixed4 _SunColor;
            fixed4 _GlowColor;
            float4 _SunDir;
            float _HorizonHeight;
            float _SunSize;
            float _SunGlow;
            float _GlowStrength;
            float4 _MoonDir;
            fixed4 _MoonColor;
            float _MoonSize;
            float _MoonGlow;
            float _MoonStrength;
            float _StarStrength;
            float _StarRot;
            fixed4 _CloudLight;
            fixed4 _CloudShadow;
            float _CloudStrength;
            float _CloudThreshold;
            float _CloudScale;
            float _CloudTime;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                // 天空盒网格的顶点方向就是视线方向（球/立方体包围盒）
                o.dir = mul((float3x3)unity_ObjectToWorld, v.vertex.xyz);
                return o;
            }

            // 3D 哈希: 用方向本身分格, 没有球面 UV 的接缝和极点拉伸
            float hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            // 2D 值噪声 + 4 层 FBM, 给云用
            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));

                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbm(float2 p)
            {
                float sum = 0.0;
                float amp = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    sum += vnoise(p) * amp;
                    p = p * 2.03 + 17.1;
                    amp *= 0.5;
                }
                return sum;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float h = dir.y;

                // 地平线 → 天顶: 低空一条厚暖色带, 高处过渡到蓝紫
                float t = smoothstep(0.0, _HorizonHeight, h);
                float3 col = lerp(_HorizonColor.rgb, _TopColor.rgb, t);

                // 地平线以下压暗: 远裁剪裁掉海面时不会露出一条亮边
                float below = saturate(-h * 2.5);
                col = lerp(col, _GroundColor.rgb, below);

                // ---- 云: 投到水平面, 多层噪声 + 朝太阳方向的假自阴影 ----
                // 地平线附近必须早点淡出: 视线几乎平行于云层时, 平面投影会把云拉成横条
                float cloudFade = smoothstep(0.04, 0.26, h);
                float cloudPlane = max(h, 0.08);
                float2 cloudUV = (dir.xz / cloudPlane) * _CloudScale;
                float2 wind = float2(_CloudTime * 0.55, _CloudTime * 0.22);

                // 大块 / 中块 / 细节三层, 细节层让云边不那么"一整片"
                float n1 = fbm(cloudUV + wind);
                float n2 = fbm(cloudUV * 2.3 + wind * 1.7 + 19.7);
                float n3 = fbm(cloudUV * 5.1 + wind * 2.3 + 41.3);
                float cloudDensity = n1 * 0.60 + n2 * 0.28 + n3 * 0.12;
                // 阈值随时间轻微起伏, 云量会缓慢"呼吸", 不只是整体平移
                float threshold = _CloudThreshold + sin(_CloudTime * 0.35) * 0.02;
                cloudDensity = smoothstep(threshold, threshold + 0.14, cloudDensity);

                // 朝太阳的水平方向偏移采样: 偏移处更密, 说明当前点在云的背光侧
                float2 sunFlat = normalize(_SunDir.xz + float2(1e-4, 0.0));
                float shadowSample = fbm(cloudUV + sunFlat * 0.05 + wind);
                float shade = saturate((shadowSample - n1) * 3.0 + cloudDensity * 0.55);

                float3 cloudCol = lerp(_CloudLight.rgb, _CloudShadow.rgb, shade);

                // 太阳附近的云边加一点银边, 轮廓不再是平色
                float sunAmount = saturate(dot(dir, normalize(_SunDir.xyz)));
                cloudCol += _SunColor.rgb * pow(sunAmount, 8.0) * 0.12 * (1.0 - cloudDensity);

                col = lerp(col, cloudCol, cloudDensity * cloudFade * _CloudStrength);

                // 光晕用暖橙、太阳盘用偏白的暖白: 两者同色时盘会融进光晕里看不清
                float sunDot = saturate(dot(dir, normalize(_SunDir.xyz)));
                float glow = pow(sunDot, _SunGlow) * _GlowStrength;
                col += _GlowColor.rgb * glow;

                float disk = smoothstep(_SunSize, _SunSize + 0.0005, sunDot);
                col = lerp(col, _SunColor.rgb, disk);

                // ---- 星空: 每个方向格子里最多一颗, 只在夜里出现 ----
                // 绕 X 轴转 _StarRot, 跟着太阳/月亮一起转, 不再是钉死在世界方向上的
                float ca = cos(_StarRot);
                float sa = sin(_StarRot);
                float3 starDir = float3(dir.x,
                                        dir.y * ca - dir.z * sa,
                                        dir.y * sa + dir.z * ca);

                float3 starP = starDir * 60.0;
                float3 starCell = floor(starP);
                float3 starF = frac(starP);
                float starH = hash31(starCell);
                float star = step(0.98, starH);

                float3 starJit = float3(hash31(starCell + 1.7),
                                        hash31(starCell + 9.2),
                                        hash31(starCell + 4.3));
                star *= 1.0 - smoothstep(0.05, 0.35, length(starF - starJit));

                float twinkle = 0.65 + 0.35 * sin(_Time.y * 2.0 + starH * 40.0);
                float horizonFade = smoothstep(0.0, 0.10, h);
                col += star * twinkle * horizonFade * _StarStrength * float3(0.90, 0.95, 1.00);

                // ---- 月亮: 方向和太阳相反, 白天强度为 0 ----
                float moonDot = saturate(dot(dir, normalize(_MoonDir.xyz)));
                col += _MoonColor.rgb * pow(moonDot, _MoonGlow) * (0.12 * _MoonStrength);

                float moonDisk = smoothstep(_MoonSize, _MoonSize + 0.0005, moonDot);
                col = lerp(col, _MoonColor.rgb, moonDisk * _MoonStrength);

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
