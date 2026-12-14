Shader "SORA/Weather/Umbrella"
{
    Properties
    {
        _BaseColor("Canopy tint", Color) = (.34,.57,.96,.28)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END
            float _SoraRain;
            struct Varyings { float4 positionCS : SV_POSITION; float2 panel : TEXCOORD0; };
            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.panel = positionOS.xz;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                // Keep beads attached to the skinned canopy as it tilts and folds.
                float2 grid = i.panel * 13;
                float2 cell = floor(grid);
                float3 seed = frac(sin(mul(float3x2(12.99,78.23,39.35,11.14,73.15,52.71), cell)) * 43758.54);
                float life = frac(_Time.y * (.4 + seed.z) + seed.x);
                float radius = length(i.panel);
                float2 drop = frac(grid) - .2 - seed.xy * .6;
                drop -= i.panel * life * life * .19;
                float d = length(drop);
                float aa = max(fwidth(d), .035);
                half wet = smoothstep(.04,.22,radius) * _SoraRain * step(.54,seed.z);
                float size = lerp(.075,.17,seed.y);
                half bead = (1 - smoothstep(size - aa,size + aa,d)) * wet * smoothstep(0,.12,life) * (1 - smoothstep(.7,1,life));
                half rim = smoothstep(.63,.68,radius);
                half3 tint = lerp(_BaseColor.rgb, half3(.68,.83,1), rim);
                return half4(lerp(tint,half3(1.6,1.8,2),bead), saturate(_BaseColor.a + .3 * rim + .7 * bead));
            }
            ENDHLSL
        }
    }
}
