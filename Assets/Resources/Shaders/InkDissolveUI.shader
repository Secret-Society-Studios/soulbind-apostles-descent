// UI-Default with a procedural ink/ash dissolve edge. Used by the End Turn timer: the Image is
// stretched over the whole button, and the shader decides where the ink is. u (0..1 across the
// quad) is compared against a noisy threshold that sweeps right to left as _Progress falls, so
// the ink covers the right part of the button with a ragged, hard-edged border. No texture needed.
// Keeps the stencil properties so it still works if a uGUI Mask is ever above it.
Shader "SoulBind/InkDissolveUI"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255

        _ColorMask ("Color Mask", Float) = 15

        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0

        // 1 = full time left (no ink), 0 = time is up (ink covers everything).
        _Progress ("Progress", Range(0,1)) = 1
        _EdgeWidth ("Edge width", Range(0.01,0.6)) = 0.22
        _NoiseScale ("Noise scale", Float) = 6
        _Speed ("Churn speed", Float) = 0.08
        _Softness ("Edge softness", Range(0.001,0.2)) = 0.015
        // Quad width / height, so the blobs are round instead of stretched on a wide button.
        _Aspect ("Aspect", Float) = 4

        // Glowing ember line along the ink's torn edge, so the time left reads at a glance. ActionBar sets
        // the colour (UiKit gold) and pulses the strength in the warning seconds.
        _RimColor ("Rim colour", Color) = (1, 0.86, 0.5, 1)
        _RimWidth ("Rim width (0..1 across the button)", Range(0.005,0.2)) = 0.04
        _RimStrength ("Rim strength", Range(0,1)) = 0.9
        // A faint white sheen over the part that is still clear, for contrast against the ink.
        _Lift ("Clear-part lift", Range(0,0.3)) = 0.06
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
            #pragma target 2.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;

            float _Progress;
            float _EdgeWidth;
            float _NoiseScale;
            float _Speed;
            float _Softness;
            float _Aspect;
            fixed4 _RimColor;
            float _RimWidth;
            float _RimStrength;
            float _Lift;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            // Cheap sine-free hash so it behaves the same on mobile GPUs.
            float hash21(float2 p)
            {
                float3 p3 = frac(float3(p.x, p.y, p.x) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float valueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1));
                float d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            // Three octaves, normalised to 0..1.
            float fbm(float2 p)
            {
                float v = 0.0;
                float amp = 0.5;
                for (int o = 0; o < 3; o++)
                {
                    v += amp * valueNoise(p);
                    p = p * 2.03 + 17.1;
                    amp *= 0.5;
                }
                return v / 0.875;
            }

            // Standard "over" blend of two non-premultiplied colours, so the sheen, the ink and the rim stack.
            float4 overColor(float4 src, float4 dst)
            {
                float a = src.a + dst.a * (1.0 - src.a);
                float3 rgb = (src.rgb * src.a + dst.rgb * dst.a * (1.0 - src.a)) / max(a, 0.0001);
                return float4(rgb, a);
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float u = IN.texcoord.x;
                float v = IN.texcoord.y;

                float t = _Time.y * _Speed;
                float n = fbm(float2(u * _Aspect, v) * _NoiseScale + float2(t, t * 0.37));

                // The threshold overshoots both ends by half the edge width, so the ink is
                // completely gone at progress 1 and completely covering at progress 0.
                float edge = lerp(-_EdgeWidth * 0.5, 1.0 + _EdgeWidth * 0.5, _Progress);
                float d = u + (n - 0.5) * _EdgeWidth - edge;
                float coverage = smoothstep(-_Softness, _Softness, d);

                half4 c = (tex2D(_MainTex, IN.texcoord) + _TextureSampleAdd) * IN.color;
                c.a *= coverage;

                // No rim or sheen at full time: the edge sits just off the right side then.
                float gate = 1.0 - smoothstep(0.97, 1.0, _Progress);

                // Glow peaks on the edge (d = 0): long falloff on the clear side, short bright line on the ink.
                float rw = max(_RimWidth, 0.0001);
                float ahead = pow(saturate(1.0 + min(d, 0.0) / rw), 2.0);
                float inside = saturate(1.0 - max(d, 0.0) / (rw * 0.35));
                float glow = min(ahead, inside);
                float hot = glow * glow * glow * glow;
                float3 rimRgb = lerp(_RimColor.rgb, float3(1.0, 1.0, 1.0), hot * 0.55);

                float4 layer = float4(1.0, 1.0, 1.0, _Lift * (1.0 - coverage) * gate);
                layer = overColor(float4(c.rgb, c.a), layer);
                layer = overColor(float4(rimRgb, saturate(glow * _RimStrength * gate)), layer);
                c = half4(layer);

                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(c.a - 0.001);
                #endif

                return c;
            }
            ENDCG
        }
    }
}
