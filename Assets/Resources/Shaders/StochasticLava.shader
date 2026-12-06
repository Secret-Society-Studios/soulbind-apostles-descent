Shader "SoulBind/StochasticLava"
{
    Properties
    {
        [PerRendererData] _MainTex ("Lava Texture", 2D) = "white" {}
        _Tiling ("Tiles Across Sea", Float) = 1
        _Flow ("Flow Offset and Time", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Tiling;
            float4 _Flow;

            struct Interpolators
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Interpolators vert(appdata_base input)
            {
                Interpolators output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.texcoord.xy;
                return output;
            }

            float2 TileOffset(float2 corner)
            {
                float3 hash = frac(corner.xyx * float3(0.1031, 0.1030, 0.0973));
                hash += dot(hash, hash.yzx + 33.33);
                return frac((hash.xx + hash.yz) * hash.zy);
            }

            half4 frag(Interpolators input) : SV_Target
            {
                float2 uv = input.uv * _Tiling;
                // Skew the grid into equilateral triangles. Shared corners use the same sample on either side.
                float2 grid = float2(uv.x - uv.y * 0.57735027, uv.y * 1.15470054);
                float2 cell = floor(grid);
                float2 local = frac(grid);
                float diagonal = 1.0 - local.x - local.y;
                float upper = step(diagonal, 0.0);
                float3 weight = float3(abs(diagonal), lerp(local, 1.0 - local.yx, upper));
                weight *= weight;
                weight /= weight.x + weight.y + weight.z;

                float2 flow = uv - _Flow.xy;
                float2 dx = ddx(flow);
                float2 dy = ddy(flow);
                half3 heatSamples = half3(
                    tex2Dgrad(_MainTex, flow + TileOffset(cell + upper), dx, dy).g,
                    tex2Dgrad(_MainTex, flow + TileOffset(cell + float2(1, 0)), dx, dy).g,
                    tex2Dgrad(_MainTex, flow + TileOffset(cell + float2(0, 1)), dx, dy).g);
                half heat = dot(heatSamples, weight);

                // Color after blending so the hotter patches still have a distinct core.
                half3 crust = half3(0.028, 0.004, 0.007);
                half3 molten = half3(0.60, 0.047, 0.006);
                half3 hot = half3(1.40, 0.53, 0.10);
                half pulse = 0.90 + 0.10 * sin(dot(uv, float2(4.2, 2.7)) - _Flow.z * 1.6);
                half3 color = lerp(crust, molten * pulse, smoothstep(0.012, 0.22, heat));
                color = lerp(color, hot * pulse, smoothstep(0.22, 0.60, heat));
                return half4(color, 1.0);
            }
            ENDCG
        }
    }
}
