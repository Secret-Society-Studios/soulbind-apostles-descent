// A soft light from a sprite's shape: the sprite's alpha, blurred over two rings of samples so it falls off
// gently, filled with the vertex colour and ADDED to what is behind (so it brightens like light instead of
// painting a flat ring). Drawn behind the Awakened avatar, slightly larger. The glow used to be painted into
// the frames; drawing it here lets it pulse and be tuned on AvatarSkin. Mobile-safe: no lighting, 17 texture reads.
Shader "SoulBind/SpriteGlowSilhouette"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Spread ("Spread (texels)", Float) = 1.5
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

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Spread;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            // Eight samples on a ring of radius r (texels).
            float Ring(float2 uv, float2 r)
            {
                float a = tex2D(_MainTex, uv + float2(r.x, 0)).a;
                a += tex2D(_MainTex, uv - float2(r.x, 0)).a;
                a += tex2D(_MainTex, uv + float2(0, r.y)).a;
                a += tex2D(_MainTex, uv - float2(0, r.y)).a;
                float2 d = r * 0.7071;
                a += tex2D(_MainTex, uv + d).a;
                a += tex2D(_MainTex, uv - d).a;
                a += tex2D(_MainTex, uv + float2(d.x, -d.y)).a;
                a += tex2D(_MainTex, uv + float2(-d.x, d.y)).a;
                return a / 8;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 r = _MainTex_TexelSize.xy * _Spread;
                // Strong near the body, fading over a wider halo: a light, not a hard outline.
                float a = tex2D(_MainTex, i.uv).a * 0.35 + Ring(i.uv, r) * 0.4 + Ring(i.uv, r * 2.5) * 0.25;
                // The light is drawn on the frame's rectangle, and the body reaches its edges, so the blur would
                // stop dead on the border and leave a visible box. Fade it out toward the edges instead (each
                // frame is its own texture, so uv 0..1 is exactly the frame).
                float edge = smoothstep(0.0, 0.14, i.uv.x) * smoothstep(0.0, 0.14, 1.0 - i.uv.x)
                           * smoothstep(0.0, 0.07, i.uv.y) * smoothstep(0.0, 0.07, 1.0 - i.uv.y);
                return fixed4(i.color.rgb, saturate(a) * edge * i.color.a);
            }
            ENDCG
        }
    }
}
