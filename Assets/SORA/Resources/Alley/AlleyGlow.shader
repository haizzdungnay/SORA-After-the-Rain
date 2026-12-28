Shader "SORA/Alley Glow"
{
    Properties
    {
        [NoScaleOffset] _MainTex("Lamp halo / contact shadow", 2D) = "white" {}
        _Mode("Lamp, headlight, shadow", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float _Mode;
            CBUFFER_END
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; half fade : TEXCOORD1; };
            Varyings Vert(float3 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.uv = uv;
                float3 position = TransformObjectToWorld(vertex);
                float3 center = TransformObjectToWorld(0);
                float3 toEye = GetCameraPositionWS() - center;
                float d = length(toEye);
                o.fade = 1 - smoothstep(32,78,d);
                if (_Mode < 1.5)
                {
                    bool car = _Mode > .5;
                    float3 eye = TransformWorldToView(center);
                    eye.xy += vertex.xy * (car ? 1.49 : 2.1);
                    eye.z += car ? .035 : .24;
                    o.position = mul(UNITY_MATRIX_P, float4(eye,1));
                    o.fade *= smoothstep(.45,1.5,d);
                    if (car) o.fade *= smoothstep(.1,.8,dot(normalize(toEye),TransformObjectToWorldDir(float3(0,0,1))));
                }
                else o.position = TransformWorldToHClip(position);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half alpha = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).a * i.fade;
                if (_Mode > 1.5) return half4(0,0,0,alpha * .74);
                return half4((_Mode > .5 ? half3(2.7,2.12,1.38) : half3(1.9,1.01,.29)) * alpha,0);
            }
            ENDHLSL
        }
    }
}
