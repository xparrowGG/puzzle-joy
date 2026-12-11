// Additive glow for magic barriers and light beams: fresnel edges + scrolling stripes.
Shader "AnimeMaze/Glow"
{
    Properties
    {
        _Color ("Color", Color) = (1,0.5,0.8,1)
        _Intensity ("Intensity", Float) = 1.5
        _StripeFreq ("Stripe Frequency", Float) = 6
        _StripeSpeed ("Stripe Speed", Float) = 1.5
        _FadeTop ("Fade Toward Top", Range(0,1)) = 0.6
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color; float _Intensity; float _StripeFreq; float _StripeSpeed; float _FadeTop;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 positionWS : TEXCOORD2; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float fres = 1.0 - abs(dot(normalize(i.normalWS), V));
                float stripes = 0.5 + 0.5 * sin((i.uv.y * _StripeFreq - _Time.y * _StripeSpeed) * 6.2831);
                float vfade = lerp(1.0, 1.0 - i.uv.y, _FadeTop);
                float a = (0.25 + 0.45 * stripes + 0.6 * fres * fres) * vfade;
                return half4(_Color.rgb * a * _Intensity, 1);
            }
            ENDHLSL
        }
    }
}
