Shader "MERIDIAN/Readout Film"
{
    Properties
    {
        [HideInInspector] _Meter ("Fill, low, timed, proportion", Vector) = (1, 0, 0, 2.65)
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-15" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Projector"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Meter;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.uv = uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Dark projected glass with one clipped corner. All distances in tile heights.
                float2 p = i.uv * float2(_Meter.w, 1.0);
                float aa = max(0.001, fwidth(p.y));
                float edge = min(min(p.x, _Meter.w - p.x), min(p.y, 1.0 - p.y));
                edge = min(edge, (p.x + 1.0 - p.y - 0.18) * 0.7071);
                half cover = smoothstep(0.0, aa, edge);
                half rim = 1.0 - smoothstep(aa * 0.6, aa * 1.45, edge);
                half3 tone = lerp(half3(0.32h, 0.93h, 0.98h), half3(1.0h, 0.42h, 0.08h), _Meter.y);
                tone = lerp(tone, half3(0.99h, 0.84h, 0.46h), _Meter.z);
                half3 ink = half3(0.004h, 0.014h, 0.022h);
                ink += tone * rim * 0.21h;

                float cursor = (p.x - 0.15) / (_Meter.w - 0.30);
                float mask = min(min(cursor, 1.0 - cursor), 0.021 - abs(p.y - 0.078));
                half track = smoothstep(-aa * 0.55, aa * 0.55, mask);
                half active = 1.0 - smoothstep(_Meter.x - aa * 0.19, _Meter.x + aa * 0.19, cursor);
                half3 film = lerp(ink, tone * (0.13h + 0.82h * active), track);
                return half4(film, cover * 0.89h);
            }
            ENDHLSL
        }
    }
}
