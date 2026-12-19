Shader "Overtime/DEAD AIR Acoustic Pulse"
{
    Properties
    {
        [HDR]_PulseTint("Pressure spectrum", Color) = (2.1, 0.8, 0.35, 1)
        _Opacity("Packet envelope", Range(0,1)) = 1
        _Phase("Phase", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" }
        Pass
        {
            Name "Resonance"
            Blend SrcAlpha One
            Cull Off
            ZWrite Off
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _PulseTint;
                float _Opacity;
                float _Phase;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float around = i.uv.x * 6.2831853;
                float rad = i.uv.y;
                float crest = pow(saturate(0.5 + 0.5 * cos((rad * 7.7 - _Phase) * 6.2831853 + .28 * sin(around * 12))), 2.8);
                float ripple = pow(saturate(0.5 + 0.5 * cos(around * 24 + rad * 18 - _Phase * 3.9)), 2.8);
                float tooth = 0.72 + 0.28 * cos(around * 8 + _Phase * 1.5);
                float sleeve = 1 - smoothstep(.91, 1.0, rad);
                float core = (1 - smoothstep(.035, .28, rad)) * 0.84;
                float rim = smoothstep(.66, .90, rad) * sleeve;
                float wake = (crest * (.32 + .60 * rim) + core + .10 + ripple * .14) * tooth;
                float spectral = smoothstep(.44,.94,rad) * (1-smoothstep(.945,1,rad));
                wake += spectral * (.25 + .22 * ripple);
                float3 bright = lerp(_PulseTint.rgb, float3(2.65, 2.38, 2.05),
                    saturate(core + crest * .54 + spectral * .42));
                return half4(bright, saturate(_Opacity * sleeve * wake));
            }
            ENDHLSL
        }
    }
}
