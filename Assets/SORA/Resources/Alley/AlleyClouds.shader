Shader "Hidden/SORA/Alley Clouds"
{
    Properties { _CloudNoise ("Seeded noise", 3D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment BakeSky
            #pragma target 3.5
            #include "UnityCG.cginc"

            sampler3D _CloudNoise;
            float Noise(float3 p) { return tex3Dlod(_CloudNoise, float4(p / 64, 0)).r - .5; }

            // Same cloud bank and octave frequencies as Three.js/sky.js.
            float Cloud(float3 p)
            {
                float3 a = float3(p.xy, abs(p.z));
                float d = length((a - float3(1.7, 1.83, 8.1)) * float3(.54, 1, .75)) - .89;
                d = min(d, length(a - float3(1.47, 2.9, 8.1)) - .99);
                d = min(d, length(a - float3(.58, 2.35, 8.1)) - .67);
                d = min(d, length(a - float3(1.93, 2.28, 7.65)) - .91);
                d = min(d, length((a - float3(-2.65, 1.42, 6.9)) * float3(.61, 1, .85)) - .68);
                d = min(d, length(a - float3(-2.5, 1.99, 7)) - .73);
                d = min(d, length((float3(abs(p.x), p.yz) - float3(9, 1.55, 0)) * float3(.6, 1, .19)) - 1.33);
                if (d > 1.15) return d;
                float3 q = p * 2.49;
                return d + Noise(q) * .98 + Noise(q * 2.27) * .47 + Noise(q * 5.4) * .27
                         + Noise(q * 12.1) * .11 + Noise(q * 29) * .061 + Noise(q * 65) * .027;
            }

            float4 BakeSky(v2f_img i) : SV_Target
            {
                // Store only the upper hemisphere and a narrow band below the horizon.
                float azimuth = (i.uv.x - .5) * (2 * UNITY_PI);
                float elevation = i.uv.y * (.5 * UNITY_PI + .08) - .08;
                float3 r = float3(sin(azimuth) * cos(elevation), sin(elevation), -cos(azimuth) * cos(elevation));
                float y = max(r.y, 0);
                float facing = max(0, -r.z);
                float aureole = max(0, dot(float3(-.041, .125, -.991), r));
                float3 sky = lerp(float3(1.66, .361, .144), float3(.382, .176, .354), smoothstep(.1, .34, y));
                sky = lerp(sky, float3(.047, .156, .41), smoothstep(.235, .49, y));
                sky = lerp(sky, float3(.007, .028, .108), smoothstep(.42, .93, y));
                sky = lerp(sky * .65 + float3(.005, .012, .08), sky, facing);
                sky += float3(2.63, .81, .158) * pow(aureole, 155);
                if (y > .04)
                {
                    float3 w = (r / y) * float3(3, 31, 13);
                    float cirrus = Noise(w) * .57 + Noise(w * 2.2) * .25 + Noise(w * 5) * .11 + Noise(w * 11) * .065;
                    sky += float3(.52, .103, .072) * smoothstep(.02, .315, cirrus) * smoothstep(.06, .23, y);
                }
                sky = lerp(float3(.043, .052, .083), sky, smoothstep(-.06, .005, r.y));
                if (y > .003 && y < .72)
                {
                    float t = 3 + .067 * frac(dot(i.pos.xy, float2(.754877, .56984)));
                    float4 sum = 0;
                    [loop] for (int j = 0; j < 92; j++)
                    {
                        float3 p = r * t;
                        float d = Cloud(p);
                        if (d < .09)
                        {
                            float density = smoothstep(0, .29, .09 - d);
                            float3 beam = float3(-.92, .27, -.25);
                            float tau = max(0, .09 - Cloud(p + beam * .13)) + max(0, .135 - Cloud(p + beam * .33))
                                      + max(0, .145 - Cloud(p + beam * .65)) + max(0, .18 - Cloud(p + beam * 1.2));
                            float crest = smoothstep(.6, 3.6, p.y);
                            float3 shade = lerp(float3(.055, .033, .116), float3(.178, .073, .162), crest);
                            float3 lit = shade + float3(2.42, .44, .129) * (.39 + .61 * facing) * exp(-tau * 3.4)
                                       + float3(.061, .058, .118) * (.45 + Noise(p * 5)) * crest;
                            sum += float4(lit, 1) * (1 - sum.a) * (1 - exp(-density * .56));
                        }
                        t += max(.075, d * .52);
                        if (sum.a > .995 || t > 14) break;
                    }
                    sky = lerp(sky, sky * (1 - sum.a) + sum.rgb, smoothstep(0, .127, y));
                }
                // Distant roof ridges beyond the playable grid, softened by the rain haze.
                float district = i.uv.x * 244;
                float roof = .042 + .06 * Noise(float3(floor(district), 2.4, 8))
                    - .014 * abs(frac(district) - .5);
                float3 haze = lerp(float3(.097,.114,.19), sky, .12 + .18 * smoothstep(0,.09,y));
                sky = lerp(haze, sky, smoothstep(roof - .002, roof + .003, r.y));
                return float4(sky, 1);
            }
            ENDCG
        }
    }
}
