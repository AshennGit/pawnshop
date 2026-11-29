// 物品图标：鉴定时的「扫描溶解」显现 + 珍品的「流光」。
//
// 所有物品图标共用这一个材质（不会因为每个图标参数不同而打断合批），每个图标自己的参数放在顶点的 UV1 里，
// 由 UIEffectCoords 组件写入：
//   uv1.xy = 顶点在图标矩形里的归一化坐标（0~1，不受图集里 UV 位置的影响）
//   uv1.z  = 显现进度（1 = 完全显现，平时就是 1；鉴定成功时从 0 动画到 1）
//   uv1.w  = 是否流光（1 = 珍品）
// 需要 Canvas 打开 Additional Shader Channels 的 TexCoord1（UIEffectCoords 会自动打开）。
Shader "Pawnshop/UI/ItemIcon"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        [Header(Scan Reveal)]
        _EdgeColor ("扫描线颜色", Color) = (0.55, 0.95, 1, 1)
        _EdgeWidth ("扫描线宽度", Range(0.01, 0.4)) = 0.12
        _NoiseScale ("溶解噪声缩放", Float) = 9
        _NoiseAmount ("溶解噪声强度", Range(0, 0.8)) = 0.35
        _GhostColor ("未显现部分（颜色 / 透明度）", Color) = (0.3, 0.8, 1, 0.18)

        [Header(Shine)]
        _ShineColor ("流光颜色（a = 强度）", Color) = (1, 0.92, 1, 0.85)
        _ShineWidth ("流光宽度", Range(0.02, 0.5)) = 0.14
        _ShineAngle ("流光倾斜", Range(-1.5, 1.5)) = 0.6
        _ShinePeriod ("流光周期（秒）", Float) = 2.8

        // ---- 以下是 UGUI 标准属性：遮罩 / 模板测试 ----
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
        CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex    : POSITION;
                float4 color     : COLOR;
                float2 texcoord  : TEXCOORD0;
                float4 effect    : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex        : SV_POSITION;
                fixed4 color         : COLOR;
                float2 texcoord      : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                float4 effect        : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;

            fixed4 _EdgeColor;
            float _EdgeWidth;
            float _NoiseScale;
            float _NoiseAmount;
            fixed4 _GhostColor;

            fixed4 _ShineColor;
            float _ShineWidth;
            float _ShineAngle;
            float _ShinePeriod;

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(o.worldPosition);
                o.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.color = v.color * _Color;
                o.effect = v.effect;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                half4 col = (tex2D(_MainTex, i.texcoord) + _TextureSampleAdd) * i.color;
                float2 uv = i.effect.xy;
                float reveal = i.effect.z;
                float shine = i.effect.w;

                // ---- 扫描溶解：从上往下扫，边缘带一点噪声；扫过的部分正常显示，没扫到的只剩一层淡淡的「投影」
                if (reveal < 0.999)
                {
                    float n = ValueNoise(uv * _NoiseScale);
                    float h = (1.0 - uv.y) * (1.0 - _NoiseAmount) + n * _NoiseAmount; // 每个像素被扫到的「时刻」，0~1
                    float d = reveal * (1.0 + _EdgeWidth) - h;                        // >0 已扫过；0~EdgeWidth 是扫描线
                    float hidden = step(d, 0.0);
                    float edge = (1.0 - hidden) * (1.0 - saturate(d / _EdgeWidth));

                    half lum = dot(col.rgb, half3(0.299, 0.587, 0.114));
                    col.rgb = lerp(col.rgb, _GhostColor.rgb * (0.5 + lum), hidden);
                    col.a *= lerp(1.0, _GhostColor.a, hidden);
                    col.rgb += _EdgeColor.rgb * edge * 1.6 * step(0.02, col.a);
                }

                // ---- 流光：一道斜向的亮带周期性扫过，只在不透明的像素上叠加
                if (shine > 0.5)
                {
                    float t = frac(_Time.y / max(_ShinePeriod, 0.1));
                    const float sweepPart = 0.45; // 每个周期前 45% 的时间在扫，后面停顿
                    float progress = saturate(t / sweepPart);
                    float slant = abs(_ShineAngle) * 0.5;
                    float x = uv.x + (uv.y - 0.5) * _ShineAngle;
                    float center = lerp(-_ShineWidth - slant, 1.0 + _ShineWidth + slant, progress);
                    float band = saturate(1.0 - abs(x - center) / _ShineWidth) * step(t, sweepPart);
                    col.rgb += _ShineColor.rgb * (band * band) * _ShineColor.a * col.a;
                }

                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(col.a - 0.001);
                #endif

                return col;
            }
        ENDCG
        }
    }
}
