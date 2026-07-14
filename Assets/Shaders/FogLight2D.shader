// Full-screen fog + 2D lighting for the built-in render pipeline.
// Driven by FogLight2DEffect on the camera; not meant to be put on materials by hand.
Shader "Hidden/FogLight2D"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            #define MAX_LIGHTS 16

            sampler2D _MainTex;

            // xy: camera world position, zw: half width/height of the view in world units.
            float4 _CamWorld;
            // rgb: tint of unlit areas, a: ambient brightness (1 = no darkness).
            float4 _Ambient;
            // rgb: fog color, a: fog opacity at its densest.
            float4 _Fog;
            float _FogScale;
            float2 _FogWind;
            float _FogLightCut;
            int _LightCount;
            // xy: world position, z: radius, w: intensity.
            float4 _LightData[MAX_LIGHTS];
            float4 _LightColors[MAX_LIGHTS];

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float2 uv : TEXCOORD0;
                float4 vertex : SV_POSITION;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            float hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453123);
            }

            float noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x),
                            lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float amp = 0.5;
                [unroll]
                for (int i = 0; i < 4; i++)
                {
                    v += amp * noise(p);
                    p = p * 2.03 + 19.19;
                    amp *= 0.5;
                }
                return v;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 col = tex2D(_MainTex, i.uv);
                float2 world = _CamWorld.xy + (i.uv - 0.5) * _CamWorld.zw * 2.0;

                float lightSum = 0.0;
                float3 lightColor = 0.0;
                for (int l = 0; l < _LightCount; l++)
                {
                    float atten = saturate(1.0 - distance(world, _LightData[l].xy) / max(_LightData[l].z, 0.0001));
                    atten = atten * atten * _LightData[l].w;
                    lightSum += atten;
                    lightColor += _LightColors[l].rgb * atten;
                }

                // Everything falls to the ambient level; lights restore brightness locally.
                col.rgb *= saturate(_Ambient.rgb * _Ambient.a + lightColor);

                // Two noise layers drifting in different directions so the fog swirls
                // instead of sliding as one sheet. World-space, so it stays put as the
                // camera moves.
                float2 fogUV = world * _FogScale;
                float fog = fbm(fogUV + _FogWind * _Time.y);
                fog = (fog + fbm(fogUV * 1.7 - _FogWind * _Time.y * 0.6)) * 0.5;
                fog = smoothstep(0.35, 0.8, fog) * _Fog.a;
                fog *= saturate(1.0 - lightSum * _FogLightCut);

                col.rgb = lerp(col.rgb, _Fog.rgb, fog);
                return col;
            }
            ENDCG
        }
    }
    Fallback Off
}
