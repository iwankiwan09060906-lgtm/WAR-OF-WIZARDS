Shader "Spellbound/ArenaStone"
{
    Properties
    {
        _MainTex ("Stone detail", 2D) = "white" {}
        _Color ("Stone tint", Color) = (0.42, 0.43, 0.40, 1)
        _Masonry ("Flagstone surface", Range(0, 1)) = 1
        _Inlay ("Court inlay", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard noforwardadd
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        half _Masonry;
        float4 _Inlay;
        float4 _ArenaFrostOrigin;
        float4 _ArenaFrostSpread;

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
            float3 worldNormal;
        };

        float hashCell(float2 cell)
        {
            return frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float2 ground = IN.worldPos.xz;
            float2 tile = ground / float2(1.72, 1.16);
            tile.x += floor(tile.y) * 0.5;
            float2 across = 0.5 - abs(frac(tile) - 0.5);
            float edge = min(across.x, across.y);
            float stamp = hashCell(floor(tile));
            float joint = 1 - smoothstep(0.012, 0.038, edge);
            float bevel = smoothstep(0.015, 0.042, edge) * (1 - smoothstep(0.04, 0.08, edge));
            float facingUp = smoothstep(0.55, 0.95, IN.worldNormal.y);
            float paving = _Masonry * facingUp;
            half3 textureColor = tex2D(_MainTex, IN.uv_MainTex).rgb;
            half grit = dot(textureColor, half3(0.3, 0.58, 0.12));
            half3 stone = _Color.rgb * (0.60 + 0.40 * grit);
            stone *= 1 + paving * (stamp * 0.24 - 0.10 - joint * 0.36 + bevel * 0.12);

            float2 court = (ground - _Inlay.xy) / max(_Inlay.z, 0.01);
            float radial = length(court);
            if (_Inlay.z > 0 && radial < 1.04)
            {
                float rim = 1 - smoothstep(0.015, 0.035, min(abs(radial - 1), abs(radial - 0.86)));
                float angle = atan2(court.y, court.x + 0.00001);
                float spokes = pow(saturate(cos(angle * _Inlay.w)), 5);
                float crest = 1 - smoothstep(0.015, 0.04, abs(radial - (0.21 + spokes * 0.49)));
                float inlay = saturate(rim + crest) * paving;
                stone = lerp(stone, half3(0.44, 0.33, 0.20) * (0.72 + 0.28 * grit), inlay * 0.78);
            }

            o.Albedo = stone;
            o.Smoothness = 0.12;
            if (_ArenaFrostSpread.z > 0)
            {
                float frost = _ArenaFrostSpread.z * facingUp;
                frost *= smoothstep(0, max(_ArenaFrostSpread.y, 0.01),
                                    _ArenaFrostSpread.x - distance(ground, _ArenaFrostOrigin.xz));
                float veining = sin(ground.x * 1.7 + sin(ground.y * 1.6) * 2.4);
                half3 ice = lerp(half3(0.38, 0.52, 0.58), half3(0.69, 0.79, 0.81), saturate(grit * 0.58 + veining * 0.18));
                o.Albedo = lerp(stone, ice, frost);
                o.Smoothness = lerp(0.12, 0.58, frost);
                o.Emission = ice * frost * 0.07;
            }
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
