Shader "Overtime/DEAD AIR Shell Pressure"
{
    Properties
    {
        [HDR]_PressureTint("Pressure tint", Color) = (.83,1.14,1.8,1)
        _Pressure("Load", Range(0,1)) = .52
        _PulsePhase("Pulse position", Float) = 0
        _Strike("Solid front", Range(0,1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+6" }
        Pass
        {
            Name "Conformed spectral imprint"
            Blend SrcAlpha One
            Cull Off
            ZWrite Off
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _PressureTint;
                float _Pressure;
                float _PulsePhase;
                float _Strike;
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
                float2 uv = i.uv;
                float angularRidge = pow(saturate(0.5 + .5 * sin((uv.x * 26 + uv.y * 1.7) * 6.28318)), 6);
                float harmonic = pow(saturate(0.5 + .5 * cos((uv.y * 4.0 - _PulsePhase * 2.8) * 6.28318 + sin(uv.x * 37.7))), 4);
                float ridge = smoothstep(.70, .83, uv.y) * (1-smoothstep(.935, 1, uv.y));
                float echo = smoothstep(.13, .27, uv.y) * (1-smoothstep(.55, .82, uv.y));
                float edge = smoothstep(0,.028,uv.x) * (1-smoothstep(.972,1,uv.x));
                float ribs = lerp(.13, .37, _Strike) * angularRidge * (ridge + echo * .35) + harmonic * (.25 + .26 * _Strike);
                float lamp = ridge * (.46 + .25 * _Strike) + ribs + .12 * echo;
                float3 color = lerp(_PressureTint.rgb, float3(2.0, 1.79, 1.64), ridge * harmonic * .65);
                return half4(color, saturate(_Pressure * lamp * edge));
            }
            ENDHLSL
        }
    }
}
