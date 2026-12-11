// Anime-style skybox: soft gradient, glowing sun disc and two-tone cel clouds.
Shader "AnimeMaze/Sky"
{
    Properties
    {
        _TopColor ("Top", Color) = (0.32,0.55,0.95,1)
        _HorizonColor ("Horizon", Color) = (0.86,0.9,1,1)
        _BottomColor ("Bottom", Color) = (0.78,0.82,0.95,1)
        _SunsetColor ("Sun Glow", Color) = (1,0.8,0.75,1)
        _SunDirection ("Sun Direction", Vector) = (0.3,0.45,0.8,0)
        _CloudColor ("Cloud", Color) = (1,1,1,1)
        _CloudShade ("Cloud Shade", Color) = (0.8,0.8,0.95,1)
        _CloudScale ("Cloud Scale", Float) = 1.4
        _CloudCover ("Cloud Cover", Range(0,1)) = 0.52
        _CloudSpeed ("Cloud Speed", Float) = 0.01
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor, _HorizonColor, _BottomColor, _SunsetColor;
                float4 _SunDirection;
                half4 _CloudColor, _CloudShade;
                float _CloudScale, _CloudCover, _CloudSpeed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float vnoise(float2 p)
            {
                float2 i = floor(p); float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1,0)), f.x), lerp(hash(i + float2(0,1)), hash(i + float2(1,1)), f.x), f.y);
            }
            float fbm(float2 p)
            {
                float s = 0, a = 0.5;
                for (int k = 0; k < 5; k++) { s += a * vnoise(p); p *= 2.03; a *= 0.5; }
                return s;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float y = d.y;
                half3 col = y > 0 ? lerp(_HorizonColor.rgb, _TopColor.rgb, pow(saturate(y), 0.55))
                                  : lerp(_HorizonColor.rgb, _BottomColor.rgb, saturate(-y * 4));

                float3 sd = normalize(_SunDirection.xyz);
                float sdot = saturate(dot(d, sd));
                col += _SunsetColor.rgb * pow(sdot, 6) * 0.35;
                col = lerp(col, half3(1, 0.98, 0.92), smoothstep(0.9975, 0.998, sdot));

                if (y > 0.0)
                {
                    float2 uv = d.xz / (y + 0.18) * _CloudScale + _Time.y * _CloudSpeed;
                    float n = fbm(uv);
                    float n2 = fbm(uv + sd.xz * 0.12);
                    float body = smoothstep(_CloudCover, _CloudCover + 0.02, n);
                    float lit = smoothstep(_CloudCover + 0.02, _CloudCover + 0.04, n2 * 0.9 + n * 0.1 + 0.03);
                    half3 cc = lerp(_CloudShade.rgb, _CloudColor.rgb, saturate(1.0 - (n2 - n) * 8.0));
                    float fade = smoothstep(0.0, 0.25, y);
                    col = lerp(col, cc, body * fade * 0.95);
                }
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
