Shader "SORA/City Plaster"
{
    Properties
    {
        _BaseMap("Dry plaster", 2D) = "white" {}
        [Normal] _NormalGL("Normal", 2D) = "bump" {}
        _Roughness("Roughness", 2D) = "white" {}
        _AO("Occlusion", 2D) = "white" {}
        _Metallic("Metallic", 2D) = "black" {}
        _Height("Height", 2D) = "gray" {}
        _Stain("Window runoff", 2D) = "black" {}
        _TileMetres("Tile span in metres", Float) = 2
        _Relief("Surface relief in metres", Float) = .0019485
        _Runoff("NHA-01 window runoff", Float) = 1
        [HideInInspector] _Cull("Cull", Float) = 2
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
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_NormalGL); TEXTURE2D(_Roughness); TEXTURE2D(_AO);
            TEXTURE2D(_Height); TEXTURE2D(_Metallic);
            TEXTURE2D(_Stain); SAMPLER(sampler_Stain);
            CBUFFER_START(UnityPerMaterial)
                float _TileMetres, _Relief, _Runoff;
            CBUFFER_END
            float _SoraWetness;
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 local : TEXCOORD1;
                half3 normal : TEXCOORD2;
                half fog : TEXCOORD3;
            };
            Varyings Vert(float3 p : POSITION, half3 n : NORMAL)
            {
                Varyings o;
                o.local = p;
                o.world = TransformObjectToWorld(p);
                o.clip = TransformWorldToHClip(o.world);
                o.normal = n;
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normal);
                half3 t = abs(n.y) > .95 ? half3(1,0,0) : normalize(cross(half3(0,1,0), n));
                half3 b = cross(n,t);
                float2 uv = float2(dot(i.local,t), dot(i.local,b)) / _TileMetres;
                InputData input = (InputData)0;
                input.positionWS = i.world;
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.world);
                half3 eye = TransformWorldToObjectDir(input.viewDirectionWS);
                float height = SAMPLE_TEXTURE2D(_Height,sampler_BaseMap,uv).r - .5;
                uv += height * (_Relief / _TileMetres) * half2(dot(eye,t),dot(eye,b)) / max(.35,dot(eye,n));
                half3 detail = UnpackNormal(SAMPLE_TEXTURE2D(_NormalGL,sampler_BaseMap,uv));
                input.normalWS = TransformObjectToWorldNormal(detail.x*t + detail.y*b + detail.z*n);
                input.shadowCoord = TransformWorldToShadowCoord(i.world);
                input.bakedGI = SampleSH(input.normalWS);
                input.vertexLighting = VertexLighting(i.world, input.normalWS);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.clip);
                input.shadowMask = 1;
                SurfaceData surface = (SurfaceData)0;
                half3 color = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb;
                // Only the left upstairs sill. The opposite window has its own Runoff geometry.
                float2 stainUV = float2((2.76-i.local.x)/.92+.5, (i.local.y-3.56)/1.35+1);
                half4 stain = SAMPLE_TEXTURE2D(_Stain,sampler_Stain,stainUV);
                if (_Runoff > .5 && n.z > .98 && i.local.z > 2.4 && all(saturate(stainUV)==stainUV))
                    color = lerp(color,stain.rgb,stain.a*.72);
                half wet = _SoraWetness * lerp(.24,.53,saturate(.95-i.local.y));
                surface.albedo = color * (1-.25*wet);
                surface.smoothness = 1-SAMPLE_TEXTURE2D(_Roughness,sampler_BaseMap,uv).r * (1-.58*wet);
                surface.metallic = SAMPLE_TEXTURE2D(_Metallic,sampler_BaseMap,uv).r;
                surface.occlusion = SAMPLE_TEXTURE2D(_AO,sampler_BaseMap,uv).r;
                surface.normalTS = half3(0,0,1);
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
