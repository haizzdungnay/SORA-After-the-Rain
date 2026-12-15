Shader "SORA/Alley Sky"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Dusk panorama", 2D) = "black" {}
        _Storm ("Storm", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex SkyVertex
            #pragma fragment SkyColor
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Storm;
            struct Varyings { float4 position : SV_POSITION; float3 ray : TEXCOORD0; };

            Varyings SkyVertex(float4 vertex : POSITION)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(vertex);
                output.ray = vertex.xyz;
                return output;
            }

            half4 SkyColor(Varyings i) : SV_Target
            {
                // Looking down the street (+X), camera right points toward -Z.
                float3 r = normalize(i.ray);
                float u = atan2(-r.z, r.x) / (2 * UNITY_PI) + .5;
                float v = (asin(clamp(r.y, -1, 1)) + .08) / (.5 * UNITY_PI + .08);
                float3 dusk = tex2D(_MainTex, float2(u, v)).rgb;
                float luma = dot(dusk, float3(.213, .715, .072));
                float3 storm = dusk * float3(.085, .17, .42) + luma * float3(.044, .135, .37);
                float3 hdr = lerp(dusk, storm, _Storm);
                #ifdef UNITY_COLORSPACE_GAMMA
                    hdr = LinearToGammaSpace(hdr);
                #endif
                return half4(hdr, 1);
            }
            ENDCG
        }
    }
}
