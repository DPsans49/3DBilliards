Shader "Custom/BilliardBall"
{
    Properties
    {
        _Color ("主色", Color) = (1,1,1,1)
        _White ("底色", Color) = (0.95,0.95,0.95,1)
        _StripeWidth ("条纹半宽", Range(0,1)) = 0.55
        _DotColor ("点色", Color) = (0.75,0.1,0.1,1)
        _DotSize ("点阈值", Range(0.8,1)) = 0.975
        _DotStrength ("点强度", Range(0,1)) = 0
        _Glossiness ("光滑度", Range(0,1)) = 0.9
        _Metallic ("金属度", Range(0,1)) = 0.0
        _NumberTex ("号码图集", 2D) = "white" {}
        _NumberCell ("格子偏移与缩放", Vector) = (0,0,0.25,0.25)
        _NumberStrength ("号码强度", Range(0,1)) = 0
        _NumberRadius ("号码圆半径", Range(0.1,0.9)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert
        #pragma target 3.0

        struct Input
        {
            float3 objectPos;
        };

        fixed4 _Color;
        fixed4 _White;
        half _StripeWidth;
        fixed4 _DotColor;
        half _DotSize;
        half _DotStrength;
        half _Glossiness;
        half _Metallic;
        sampler2D _NumberTex;
        float4 _NumberCell;
        half _NumberStrength;
        half _NumberRadius;

        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.objectPos = v.vertex.xyz;
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            // 球面坐标: 赤道 y=0，极点 y=±0.5
            float band = abs(IN.objectPos.y) * 2.0;

            // 色带边缘留一点柔化, 避免硬切的亮度断层
            float inside = 1.0 - smoothstep(_StripeWidth - 0.02, _StripeWidth + 0.02, band);
            float3 dir = normalize(IN.objectPos);

            // 六个测速点: 离最近的坐标轴足够近就算点
            float axis = max(max(abs(dir.x), abs(dir.y)), abs(dir.z));
            float dotMask = step(_DotSize, axis) * _DotStrength;

            float3 albedo = lerp(_White.rgb, _Color.rgb, inside);
            albedo = lerp(albedo, _DotColor.rgb, dotMask);

            // 号码贴片
            // 以 ±X 为正面把球冠投影成平面 UV
            float2 nuv = float2(dir.z, dir.y) * 0.5 + 0.5;
            if (dir.x < 0.0) nuv.x = 1.0 - nuv.x;   // 背面不镜像

            // 把采样限制在格子内部: 否则球面"赤道"(dir.x≈0)处 nuv 会碰到格子边界，
            // 双线性过滤和 mipmap 会把隔壁格子的内容渗进来，表现为一条虚线状水印
            nuv = clamp(nuv, 0.02, 0.98);

            float2 auv = nuv * _NumberCell.zw + _NumberCell.xy;
            fixed4 num = tex2D(_NumberTex, auv);

            // 圆形遮罩: 白圈半径由 _NumberRadius 控制，顺带裁掉贴图最外圈的描边
            float rad = length(nuv - 0.5) * 2.0;
            float circle = 1.0 - smoothstep(_NumberRadius - 0.05, _NumberRadius, rad);

            albedo = lerp(albedo, num.rgb, num.a * circle * _NumberStrength);

            o.Albedo = albedo;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Alpha = 1.0;
        }
        ENDCG
    }

    FallBack "Diffuse"
}
