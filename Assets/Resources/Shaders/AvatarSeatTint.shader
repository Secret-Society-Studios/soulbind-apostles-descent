// Sprites-Default with a selective seat tint. Grey pixels (low saturation) take the full vertex
// tint; painted pixels (the purple Corruption art) keep only _PaintedTint of it, so the purples
// are not muddied while the leftover grey hood rim still shows the seat colour.
Shader "SoulBind/AvatarSeatTint"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [MaterialToggle] PixelSnap ("Pixel snap", Float) = 0
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
        _PaintedSatMin ("Painted saturation start", Range(0,1)) = 0.25
        _PaintedSatMax ("Painted saturation full", Range(0,1)) = 0.45
        // Hit blink: 0 = normal, 1 = pure white (alpha kept). Set per renderer by AvatarAnimator.
        [PerRendererData] _FlashAmount ("Flash amount", Range(0,1)) = 0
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
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment SeatTintFrag
            #pragma target 2.0
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ PIXELSNAP_ON
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"

            // Set globally from AvatarSkin; not a material property.
            float _PaintedTint;
            float _PaintedSatMin;
            float _PaintedSatMax;
            float _FlashAmount;

            fixed4 SeatTintFrag(v2f IN) : SV_Target
            {
                fixed4 c = SampleSpriteTexture(IN.texcoord);
                // IN.color is vertex colour * _Color * _RendererColor (done by SpriteVert).
                float hi = max(c.r, max(c.g, c.b));
                float lo = min(c.r, min(c.g, c.b));
                float sat = (hi - lo) / max(hi, 1e-4);
                float w = smoothstep(_PaintedSatMin, _PaintedSatMax, sat);
                float3 v = IN.color.rgb;
                float3 light = lerp(float3(1, 1, 1), v, _PaintedTint);
                float3 tint = lerp(v, light, w);
                c.rgb *= tint;
                c.a *= IN.color.a;
                c.rgb *= c.a;
                // Premultiplied output: white at this alpha is (a, a, a). A multiplicative tint could never
                // get whiter than the sprite, which is why the blink lives here.
                c.rgb = lerp(c.rgb, c.aaa, _FlashAmount);
                return c;
            }
            ENDCG
        }
    }
}
