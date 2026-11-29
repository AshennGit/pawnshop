// 全息投影：柜台窗口里的顾客剪影。
//   扫描线 + 一道往下走的亮带 + 偶尔的横向错位（信号干扰）+ 红蓝色差 + 边缘发光 + 轻微闪烁。
// 颜色来自 Image.color（按顾客阶级着色），所以同一个材质可以给所有顾客用。
// 扫描线用 UV1 里的归一化坐标（由 UIEffectCoords 写入），换成图集也不会错位。
Shader "Pawnshop/UI/Hologram"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _LineDensity ("扫描线密度", Float) = 70
        _LineSpeed ("扫描线速度", Float) = 1.5
        _LineStrength ("扫描线强度", Range(0, 1)) = 0.35
        _SweepSpeed ("亮带速度", Float) = 0.35
        _SweepStrength ("亮带强度", Range(0, 2)) = 0.8
        _EdgeWidth ("边缘宽度（像素）", Range(0.5, 6)) = 2.5
        _EdgeGlow ("边缘发光", Range(0, 3)) = 1.4
        _Aberration ("色差（像素）", Range(0, 8)) = 2.5
        _GlitchRate ("干扰频率（次/秒）", Float) = 3
        _GlitchChance ("干扰概率", Range(0, 1)) = 0.18
        _GlitchShift ("干扰错位", Range(0, 0.1)) = 0.03
        _Flicker ("闪烁", Range(0, 0.5)) = 0.08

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
        Blend SrcAlpha One // 叠加混合：投影是「发光」的，叠在深色窗口上更像全息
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
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;

            float _LineDensity, _LineSpeed, _LineStrength;
            float _SweepSpeed, _SweepStrength;
            float _EdgeWidth, _EdgeGlow;
            float _Aberration;
            float _GlitchRate, _GlitchChance, _GlitchShift;
            float _Flicker;

            float Hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            half AlphaAt(float2 uv) { return (tex2D(_MainTex, uv) + _TextureSampleAdd).a; }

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
                float t = _Time.y;
                float2 uv = i.texcoord;
                float2 p = i.effect.xy; // 归一化坐标，0~1

                // 信号干扰：每隔一小段时间随机决定要不要让一条横带错位
                float slot = floor(t * _GlitchRate);
                float active = step(1.0 - _GlitchChance, Hash11(slot));
                float bandY = Hash11(slot + 17.0);
                float inBand = active * step(abs(p.y - bandY), 0.05);
                uv.x += inBand * (Hash11(slot + 3.0) - 0.5) * _GlitchShift;

                half4 tex = tex2D(_MainTex, uv) + _TextureSampleAdd;
                half4 col = tex * i.color;

                // 色差：左右各偏一点采样透明度，多出来的部分染成红 / 蓝
                float2 off = float2(_Aberration * _MainTex_TexelSize.x, 0);
                half fringeR = saturate(AlphaAt(uv + off) - tex.a);
                half fringeB = saturate(AlphaAt(uv - off) - tex.a);
                col.rgb += half3(1.0, 0.25, 0.3) * fringeR + half3(0.25, 0.5, 1.0) * fringeB;
                col.a = max(col.a, (fringeR + fringeB) * 0.5 * i.color.a);

                // 边缘发光：周围四个方向里透明度最低的值和自己差得越多，越靠近轮廓
                float2 ts = _MainTex_TexelSize.xy * _EdgeWidth;
                half aMin = min(min(AlphaAt(uv + float2(ts.x, 0)), AlphaAt(uv - float2(ts.x, 0))),
                                min(AlphaAt(uv + float2(0, ts.y)), AlphaAt(uv - float2(0, ts.y))));
                half edge = saturate(tex.a - aMin);
                col.rgb += i.color.rgb * edge * _EdgeGlow;

                // 扫描线（变暗的细条纹）+ 一道往下走的亮带
                half scan = 0.5 + 0.5 * sin((p.y * _LineDensity + t * _LineSpeed) * 6.28318);
                col.rgb *= 1.0 - _LineStrength * scan;
                half sweep = smoothstep(0.1, 0.0, abs(p.y - (1.0 - frac(t * _SweepSpeed))));
                col.rgb += i.color.rgb * sweep * _SweepStrength * tex.a;

                // 闪烁
                col.a *= 1.0 - _Flicker * Hash11(floor(t * 24.0));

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
