Shader "SORA/Character Toon"
{
    Properties
    {
        [MainTexture] _BaseMap("Painted color", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [KeywordEnum(Face,Skin,Hair,Cloth,Coated,Atlas)] _Finish("Finish", Float) = 0
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        _BumpScale("Normal strength", Range(0,2)) = 1
        _ShadowMask("Shadow border", 2D) = "white" {}
        _StrengthMask("Shadow strength", 2D) = "white" {}
        _RimMask("Rim", 2D) = "white" {}
        _AccentMask("Iris, hair or gloss", 2D) = "black" {}
        _TintMask("Eye or hair tint", 2D) = "black" {}
        _MatCap("Reflected light", 2D) = "black" {}
        _ClipMask("Coverage", 2D) = "white" {}
        _Cutoff("Cutout threshold", Range(0,1)) = .5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
        [HideInInspector] _SrcBlend("Source", Float) = 1
        [HideInInspector] _DstBlend("Destination", Float) = 0
        [HideInInspector] _ZWrite("Depth write", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _FINISH_FACE _FINISH_SKIN _FINISH_HAIR _FINISH_CLOTH _FINISH_COATED _FINISH_ATLAS
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            // Match the material buffer in the URP depth and shadow passes.
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"

            TEXTURE2D(_ShadowMask);
            TEXTURE2D(_StrengthMask);
            TEXTURE2D(_RimMask);
            TEXTURE2D(_AccentMask);
            TEXTURE2D(_TintMask);
            TEXTURE2D(_MatCap);
            TEXTURE2D(_ClipMask);

            struct Varyings
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half3 normal : TEXCOORD2;
                half4 tangent : TEXCOORD3;
                half fog : TEXCOORD4;
            };

            Varyings Vert(float3 positionOS : POSITION, half3 normalOS : NORMAL, half4 tangentOS : TANGENT, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.world = TransformObjectToWorld(positionOS);
                o.clipPos = TransformWorldToHClip(o.world);
                o.uv = TRANSFORM_TEX(uv, _BaseMap);
                o.normal = TransformObjectToWorldNormal(normalOS);
                o.tangent = half4(TransformObjectToWorldDir(tangentOS.xyz), tangentOS.w * GetOddNegativeScale());
                o.fog = ComputeFogFactor(o.clipPos.z);
                return o;
            }

            half3 DirectLight(Light source, half3 n)
            {
                half falloff = source.distanceAttenuation * source.shadowAttenuation;
                return source.color * falloff * saturate(dot(n, source.direction) * .7h + .3h);
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE front : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half4 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                half3 n = normalize(i.normal);
                half3 v = GetWorldSpaceNormalizeViewDir(i.world);
                #if defined(_ALPHATEST_ON)
                    clip(paint.a - _Cutoff);
                #endif
                #if defined(_FINISH_SKIN) && !defined(_ALPHATEST_ON)
                    clip(SAMPLE_TEXTURE2D(_ClipMask, sampler_BaseMap, i.uv).r - .5h);
                #elif !defined(_FINISH_FACE) && !defined(_FINISH_ATLAS)
                    half3 t = normalize(i.tangent.xyz);
                    half3 b = cross(n, t) * i.tangent.w;
                    half3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                    n = normalize(t * bump.x + b * bump.y + n * bump.z) * IS_FRONT_VFACE(front, 1, -1);
                #endif

                Light key = GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 direct = DirectLight(key, n);
                #ifdef _ADDITIONAL_LIGHTS
                    uint count = GetAdditionalLightsCount();
                    for (uint j = 0; j < count; j++)
                        direct += DirectLight(GetAdditionalLight(j, i.world, half4(1,1,1,1)), n);
                #endif
                // Limit local lamp peaks before tinting painted shadows. Keep environmental light changes.
                half3 light = .72h * SampleSH(n) + direct / (1 + Luminance(direct));
                half value = Luminance(light);
                half3 tint = clamp((light - value) / (.3h + value), -.45h, .45h);
                half band = smoothstep(.43h, .85h, value);
                half rim = smoothstep(.58h, .96h, 1 - saturate(dot(v, n)));
                half contact = 1;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    contact = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.clipPos)).indirectAmbientOcclusion;
                #endif
                half3 color;
                #if defined(_FINISH_FACE) || defined(_FINISH_SKIN) || defined(_FINISH_ATLAS)
                    // Painted eyes and cheeks are smaller than the street's SSAO radius.
                    half border = SAMPLE_TEXTURE2D(_ShadowMask, sampler_BaseMap, i.uv).r;
                    half strength = SAMPLE_TEXTURE2D(_StrengthMask, sampler_BaseMap, i.uv).r;
                    half shade = (1 - band * border) * strength;
                    half3 blush = lerp(half3(1.09,.97,.90), half3(1.04,.84,.80), shade);
                    #if defined(_FINISH_ATLAS)
                        // Only the skin is warm on the mixed skin, hair and fabric atlases.
                        half skin = smoothstep(.5h, .80h, paint.r);
                        half3 fabric = (.58h + .42h * saturate(value) + .32h * tint) * lerp(.58h, 1, contact);
                        half3 face = (.67h + .32h * saturate(value) + .14h * tint) * lerp(.89h, 1, contact);
                        color = paint.rgb * lerp(fabric, face * lerp(1, blush, .65h), skin);
                    #elif defined(_FINISH_FACE)
                        half eye = SAMPLE_TEXTURE2D(_TintMask, sampler_BaseMap, i.uv).r;
                        half iris = SAMPLE_TEXTURE2D(_AccentMask, sampler_BaseMap, i.uv).r;
                        half3 skin = blush * (.77h + .29h * saturate(value) + .16h * tint);
                        skin *= lerp(half3(.958,.92,.91), 1, contact) * (1 - .07h * rim);
                        color = paint.rgb * lerp(skin, .99h, eye);
                        color += iris * (.16h * paint.rgb + .075h) + .64h * pow(iris, 4);
                    #else
                        color = paint.rgb * lerp(1, blush, .8h) * (.69h + .33h * saturate(value) + .18h * tint);
                        color *= lerp(.84h, 1, contact);
                        color += .065h * rim * SAMPLE_TEXTURE2D(_RimMask, sampler_BaseMap, i.uv).r;
                    #endif
                #else
                    half3 shadow = lerp(half3(.83,.77,.88), half3(1,1,1), band);
                    half3 irradiance = (.55h + .51h * saturate(value) + .51h * tint) * shadow * lerp(.67h, 1, contact);
                    half rimMask = SAMPLE_TEXTURE2D(_RimMask, sampler_BaseMap, i.uv).r;
                    half edge = rim * rimMask;
                    #if defined(_FINISH_CLOTH)
                        // Fine knit fades out before its yarn repeats become subpixel.
                        float2 stitch = i.uv * 470;
                        float2 footprint = fwidth(stitch);
                        float fade = 1 - smoothstep(.15, .48, max(footprint.x, footprint.y));
                        float weave = cos(6.283 * (stitch.x + .27 * abs(frac(stitch.y) - .5))) * sin(6.283 * stitch.y);
                        color = paint.rgb * irradiance * (1 + .032h * weave * fade);
                        color += edge * (.025h + .095h * paint.rgb);
                    #else
                        half accent = SAMPLE_TEXTURE2D(_AccentMask, sampler_BaseMap, i.uv).r;
                        half2 capUV = TransformWorldToViewDir(n).xy * .49h + .5h;
                        half3 cap = SAMPLE_TEXTURE2D(_MatCap, sampler_BaseMap, capUV).rgb;
                        #if defined(_FINISH_HAIR)
                            half tips = SAMPLE_TEXTURE2D(_TintMask, sampler_BaseMap, i.uv).r;
                            color = paint.rgb * irradiance * lerp(half3(1,1,1), half3(.75,.85,.87), tips);
                            // The painted rim mask also separates overlapping locks in direct light.
                            color *= lerp(half3(.77,.79,.87), 1, rimMask);
                            color += (.12h - .07h * tips) * edge + .32h * accent * cap * paint.rgb;
                        #else
                            color = paint.rgb * irradiance + accent * (.37h * cap + .11h * edge);
                        #endif
                    #endif
                #endif
                return half4(MixFog(color, i.fog), paint.a);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
