Shader "SORA/Alley Paving"
{
    Properties
    {
        _BaseMap("Asphalt", 2D) = "white" {}
        _Roughness("Roughness", 2D) = "white" {}
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        _PavingTint("Paving tint", Vector) = (1,1,1,1)
        _Axis("North, East, Pavers, Plaster, Cedar, Block", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Roughness); SAMPLER(sampler_Roughness);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _PavingTint;
                float _Axis;
            CBUFFER_END
            float _SoraWetness;
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half fog : TEXCOORD2;
            };
            Varyings Vert(float3 positionOS : POSITION, half3 normalOS : NORMAL)
            {
                Varyings o;
                o.world = TransformObjectToWorld(positionOS);
                o.clip = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normalOS);
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                // World projection keeps adjacent meshes aligned at the V03 / V04 boundary.
                float2 p = i.world.xz - float2(17,-12);
                float2 uv = (_Axis > .5 ? p.yx : p) / float2(9,12) + .5;
                bool facade = _Axis > 2.5;
                bool sidewalk = _Axis > 1.5 && !facade;
                if (sidewalk) uv = p * .59;
                if (facade)
                {
                    float u = abs(i.normal.x) > .6 ? p.y : p.x;
                    uv = float2(u,i.world.y) / (_Axis > 4.5 ? float2(2.8,1.36) : float2(5.4,3.3));
                }
                half3 color = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb;
                half roughness = SAMPLE_TEXTURE2D(_Roughness,sampler_Roughness,uv).r;
                half3 normal = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,uv));
                normal = _Axis > .5 ? normal.yzx : normal.xzy;
                if (sidewalk)
                {
                    float2 cell = p / float2(.92,.61);
                    float2 aa = fwidth(cell);
                    cell.x += .5 * floor(cell.y);
                    float2 joint = abs(frac(cell)-.5);
                    float2 edge = smoothstep(.49-aa,.50+aa,joint) * saturate(.026/max(.001,aa));
                    color *= _PavingTint.rgb * half3(.38,.39,.42) * (1-.4 * max(edge.x,edge.y));
                }
                if (facade)
                {
                    half3 pigment = _Axis > 4.5 ? half3(.53,.51,.49) :
                        _Axis > 3.5 ? half3(.48,.345,.27) : half3(.72,.685,.62);
                    color *= pigment * lerp(.62,1,smoothstep(0,.73,i.world.y));
                    normal.xy = 0;
                    normal.z = 0;
                }
                InputData input = (InputData)0;
                input.positionWS = i.world;
                input.normalWS = normalize(i.normal + half3(normal.x,0,normal.z) * (sidewalk ? .32 : .67));
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.world);
                input.shadowCoord = TransformWorldToShadowCoord(i.world);
                input.bakedGI = SampleSH(input.normalWS);
                input.vertexLighting = VertexLighting(i.world, input.normalWS);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.clip);
                input.shadowMask = 1;
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = color * (facade ? 1 : lerp(1.15,.76,_SoraWetness));
                surface.smoothness = _Axis > 1.5 ? .18 : lerp(.21,.78 - .57 * roughness,_SoraWetness);
                surface.normalTS = half3(0,0,1);
                surface.occlusion = 1;
                surface.alpha = 1;
                return half4(MixFog(UniversalFragmentPBR(input,surface).rgb, i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
