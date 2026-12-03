Shader "SORA/Weather/Puddle"
{
    Properties
    {
        _DetailMap("Saltline surface noise", 2D) = "gray" {}
        [Normal] _DetailNormal("Saltline surface normal", 2D) = "bump" {}
        _WaterColor("Water tint", Color) = (.065,.085,.105,1)
        [HideInInspector] _SoraMartDrain("Store pavement edges and drainage line", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-50" }
        Pass
        {
            Name "WetGround"
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog
            #define _SURFACE_TYPE_TRANSPARENT 1
            #define _SPECULAR_SETUP
            #define _ENVIRONMENTREFLECTIONS_OFF
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_DetailMap); SAMPLER(sampler_DetailMap);
            TEXTURE2D(_DetailNormal); SAMPLER(sampler_DetailNormal);
            TEXTURE2D(_SoraRainReflection); SAMPLER(sampler_SoraRainReflection);
            float4x4 _SoraRainReflectionVP;
            float4 _SoraRainReflectionPlane;
            CBUFFER_START(UnityPerMaterial)
                half4 _WaterColor;
                float4 _SoraMartDrain;
            CBUFFER_END
            float _SoraRain, _SoraWetness, _SoraPuddles;
            float4 _SoraWetCenter;
            struct Attributes { float4 positionOS : POSITION; float2 exposure : TEXCOORD1; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half fog : TEXCOORD1;
                float2 exposure : TEXCOORD2;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.fog = ComputeFogFactor(output.positionCS.z);
                output.exposure = input.exposure;
                return output;
            }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1,311.7))) * 43758.5453); }
            float3 Ripple(float2 p)
            {
                float2 grid = floor(p);
                float3 result = 0;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 cell = grid + float2(x,y);
                    float seed = Hash(cell);
                    float cycle = _Time.y * lerp(.9, 1.55, seed) + seed * 5;
                    float life = frac(cycle);
                    float eventSeed = Hash(cell + floor(cycle) * .37);
                    float2 delta = p - cell - float2(eventSeed * .8 + .1, Hash(cell + 19 + floor(cycle)) * .8 + .1);
                    float distance = length(delta);
                    float ring = distance - lerp(.035, .64, life);
                    float pulse = exp2(-abs(ring) * 85) * smoothstep(.03,.16,life) *
                        (1 - smoothstep(.36, 1, life)) * step(eventSeed, _SoraRain * .66);
                    result.xy += delta / max(distance,.001) * pulse * sin(ring * 95);
                    result.z = max(result.z, pulse);
                }
                return result;
            }

            half3 ReflectRoad(float3 world, half3 normalWS, half3 view, float roughness)
            {
                // The baked/realtime probe is the fallback on other streets and raised sidewalks.
                half4 encodedProbe = SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0, samplerunity_SpecCube0,
                    reflect(-view, normalWS), PerceptualRoughnessToMipmapLevel(roughness));
                half3 fallback = DecodeHDREnvironment(encodedProbe, unity_SpecCube0_HDR);
                float2 footprint = abs(float2(world.x, world.z - _SoraRainReflectionPlane.z));
                float weight = _SoraRainReflectionPlane.y * (1 - smoothstep(.012,.045,abs(world.y - _SoraRainReflectionPlane.x)));
                weight *= (1 - smoothstep(10,14,footprint.x)) * (1 - smoothstep(7,10,footprint.y));
                UNITY_BRANCH if (weight <= .001) return fallback;
                float4 reflectedClip = mul(_SoraRainReflectionVP, float4(world, 1));
                if (reflectedClip.w <= 0) return fallback;
                float2 uv = (reflectedClip.xy / reflectedClip.w) * .5 + .5;
                #if UNITY_UV_STARTS_AT_TOP
                    uv.y = 1 - uv.y;
                #endif
                uv += normalWS.xz * .045;
                float distanceToBorder = min(min(uv.x, 1 - uv.x), min(uv.y, 1 - uv.y));
                half3 reflected = SAMPLE_TEXTURE2D_LOD(_SoraRainReflection, sampler_SoraRainReflection,
                    saturate(uv), lerp(.25, 5, roughness * roughness)).rgb;
                return lerp(fallback, reflected, weight * smoothstep(0,.05,distanceToBorder));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 world = input.positionWS.xz;
                float noise = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, world * .065).r * .7;
                noise += SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, world * .19 + .37).r * .3;
                float verge = min(world.x - _SoraMartDrain.x, _SoraMartDrain.y - world.x);
                float runoff = _SoraMartDrain.w * smoothstep(0,.6,verge) *
                    (1 - smoothstep(.06,.95,abs(world.y - _SoraMartDrain.z)));
                float threshold = .67 - _SoraPuddles * .18 - .085 * runoff;
                float pool = smoothstep(threshold - .055, threshold + .075, noise) *
                    smoothstep(.02,.26,_SoraPuddles);
                float coverage = max(_SoraWetness, _SoraPuddles * pool) * (1 - smoothstep(_SoraWetCenter.z - 3, _SoraWetCenter.z,
                    length(world - _SoraWetCenter.xy)));
                if (input.exposure.y > .5)
                {
                    float uneven = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, world * .91).r - .5;
                    coverage *= .57 * smoothstep(-.23, .49, input.exposure.x + uneven * .11);
                    pool = 0;
                }
                clip(coverage - .002);
                float roughness = lerp(.59,.14,pool);
                half3 grain = UnpackNormalScale(SAMPLE_TEXTURE2D(_DetailNormal, sampler_DetailNormal, world * .8),
                    lerp(.17,.021,pool));
                float3 ripple = Ripple(world * 2.8) * pool * saturate(_SoraRain * 4);
                half3 normalWS = normalize(half3(grain.x + ripple.x * .19, grain.z, grain.y + ripple.y * .19));
                InputData lighting = (InputData)0;
                lighting.positionWS = input.positionWS;
                lighting.normalWS = normalWS;
                lighting.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                lighting.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                lighting.bakedGI = SampleSH(normalWS);
                lighting.vertexLighting = VertexLighting(input.positionWS, normalWS);
                lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                lighting.shadowMask = half4(1,1,1,1);
                SurfaceData surface = (SurfaceData)0;
                surface.specular = half3(.02, .02, .02);
                surface.metallic = 0;
                surface.smoothness = 1 - roughness;
                surface.normalTS = half3(0,0,1);
                surface.occlusion = 1;
                surface.alpha = 1;
                half fresnel = .025 + .975 * pow(1 - saturate(dot(normalWS, lighting.viewDirectionWS)), 3.5);
                half reflectance = fresnel * lerp(.16,.95,pool);
                half opacity = saturate(reflectance + lerp(.075,.22,pool)) * coverage;
                half3 reflection = ReflectRoad(input.positionWS, normalWS, lighting.viewDirectionWS, roughness);
                half3 specular = UniversalFragmentPBR(lighting,surface).rgb * lerp(.8,.32,pool);
                half3 light = reflection * lerp(half3(1,1,1), _WaterColor.rgb, .12) * reflectance
                    + specular + ripple.z * .026;
                return half4(MixFogColor(light * coverage, unity_FogColor.rgb * opacity, input.fog), opacity);
            }
            ENDHLSL
        }
    }
}
