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
                float4 _SoraFootsteps[4]; // World XZ, contact time, impact strength.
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
                    float ring = distance - lerp(.035, .48, life);
                    float pulse = exp2(-abs(ring) * 56) * smoothstep(.03,.16,life) *
                        (1 - smoothstep(.36, 1, life)) * step(eventSeed, _SoraRain * .30);
                    result.xy += delta / max(distance,.001) * pulse * sin(ring * 95);
                    result.z = max(result.z, pulse);
                }
                return result;
            }

            float4 FootRipples(float2 world)
            {
                float4 wave = 0;
                float width = clamp(.62 * length(fwidth(world)), .0065, .021);
                [unroll] for (int i = 0; i < 4; i++)
                {
                    float4 hit = _SoraFootsteps[i];
                    float age = (_Time.y - hit.z) * 1.9;
                    float2 delta = world - hit.xy;
                    UNITY_BRANCH if (hit.w <= 0 || age < 0 || age >= 1 || dot(delta, delta) > .64) continue;
                    float radius = .065 + (.15 + .4 * hit.w) * age * (1.6 - .6 * age);
                    float dist = length(delta);
                    float offset = dist - radius;
                    float fade = hit.w * (1 - smoothstep(.32, 1, age));
                    float swell = fade * exp2(-abs(offset) * 37);
                    wave.xy += delta / max(.001, dist) * swell * clamp(offset * 100, -1, 1);
                    wave.z += fade * (1 - smoothstep(.002, width * (.9 + .65 * hit.w), abs(offset)));
                    wave.w += swell;
                }
                return wave;
            }

            half3 ReflectRoad(float3 world, half3 normalWS, half3 view, float roughness)
            {
                // Raised sidewalks and points outside the camera use the local probe.
                half4 encodedProbe = SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0, samplerunity_SpecCube0,
                    reflect(-view, normalWS), PerceptualRoughnessToMipmapLevel(roughness));
                half3 fallback = DecodeHDREnvironment(encodedProbe, unity_SpecCube0_HDR);
                float weight = _SoraRainReflectionPlane.y * (1 - smoothstep(.016,.045,abs(world.y - _SoraRainReflectionPlane.x)));
                UNITY_BRANCH if (weight <= .001) return fallback;
                float4 reflectedClip = mul(_SoraRainReflectionVP, float4(world, 1));
                if (reflectedClip.w <= 0) return fallback;
                float2 uv = (reflectedClip.xy / reflectedClip.w) * .5 + .5;
                #if UNITY_UV_STARTS_AT_TOP
                    uv.y = 1 - uv.y;
                #endif
                uv += normalWS.xz * float2(.044,.126);
                float distanceToBorder = min(min(uv.x, 1 - uv.x), min(uv.y, 1 - uv.y));
                half3 reflected = SAMPLE_TEXTURE2D_LOD(_SoraRainReflection, sampler_SoraRainReflection,
                    saturate(uv), lerp(.25, 5.3, smoothstep(.07,.65,roughness))).rgb;
                // Lift lit windows in the reflection without spreading lamps into adjacent dark pixels.
                reflected *= 1 + .24 * smoothstep(.12, .60, Luminance(reflected));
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
                half3 grit = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, world * .68).rgb;
                noise += .12 * (grit.r - .5) + .055 * (SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, world * 1.8).g - .5);
                float pool = smoothstep(threshold - .012, threshold + .032, noise) *
                    smoothstep(.02,.26,_SoraPuddles);
                float coverage = max(_SoraWetness, _SoraPuddles * pool) * (1 - smoothstep(_SoraWetCenter.z - 7, _SoraWetCenter.z,
                    length(world - _SoraWetCenter.xy)));
                if (input.exposure.y > .5)
                {
                    float uneven = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, world * .91).r - .5;
                    coverage *= .57 * smoothstep(-.23, .49, input.exposure.x + uneven * .11);
                    pool = 0;
                }
                clip(coverage - .002);
                // A continuous film joins deep puddles in heavy rain. Keep the covered apron matte.
                float film = smoothstep(.18, .97, _SoraWetness) * (1 - input.exposure.y);
                float damp = smoothstep(threshold - .22, threshold + .06, noise);
                float gloss = lerp(film * (.13 + .57 * damp), 1, pool);
                float roughness = lerp(.69,.068,gloss);
                half3 grain = UnpackNormalScale(SAMPLE_TEXTURE2D(_DetailNormal, sampler_DetailNormal, world * .8),
                    lerp(.58,.015,gloss));
                float3 ripple = 0;
                float2 camDelta = world - _SoraWetCenter.xy;
                UNITY_BRANCH if (_SoraRain > .001 && gloss > .08 && dot(camDelta, camDelta) < 324.0)
                    ripple = Ripple(world * 1.85) * gloss * saturate(_SoraRain * 4);
                float4 wave = FootRipples(world + grain.xy * .10) * (1 - input.exposure.y);
                ripple.xy += wave.xy * 2.5;
                half3 normalWS = normalize(half3(grain.x + ripple.x * .12, grain.z, grain.y + ripple.y * .12));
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
                half fresnel = .155 + .845 * pow(1 - saturate(dot(normalWS, lighting.viewDirectionWS)), 2.95);
                half reflectance = fresnel * lerp(.11, 1, gloss);
                half opacity = saturate(.12 + reflectance + .18 * pool) * coverage;
                half3 reflection = ReflectRoad(input.positionWS, normalWS, lighting.viewDirectionWS, roughness);
                half3 specular = UniversalFragmentPBR(lighting,surface).rgb * lerp(.58,.09,gloss);
                half3 light = reflection * lerp(half3(1,1,1), _WaterColor.rgb, .04) * reflectance
                    + specular + ripple.z * half3(.17,.24,.36);
                light = light * (1 - .72 * saturate(wave.w)) + wave.z * half3(1.12, 1.34, 1.8);
                return half4(MixFogColor(light * coverage, unity_FogColor.rgb * opacity, input.fog), opacity);
            }
            ENDHLSL
        }
    }
}
