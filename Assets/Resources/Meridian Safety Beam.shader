Shader "OVERTIME/Meridian Safety Beam"
{
    Properties { [HideInInspector] _MeridianSweep ("Length, charge, armed, reduced", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "Queue"="Transparent+15" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "SafetyProjection"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 2.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _MeridianSweep;
            CBUFFER_END

            struct Attributes { float3 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(v.pos);
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings v) : SV_Target
            {
                float along = v.uv.x * _MeridianSweep.x;
                float r = abs(v.uv.y * 2 - 1);
                float soft = 1 - smoothstep(.08, .95, r);
                float aa = max(.035, min(.12, fwidth(r) * .75));
                float core = 1 - smoothstep(.125 - aa, .125 + aa, r);
                float inner = 1 - smoothstep(.20, .41, r);
                float ends = smoothstep(0,.045,along) * (1 - smoothstep(_MeridianSweep.x-.12,_MeridianSweep.x,along));
                if (_MeridianSweep.z < .5)
                {
                    float progress = _MeridianSweep.y;
                    float marks = 1 - smoothstep(.46, .57, frac(along * 2.35 - progress * (1 - _MeridianSweep.w)));
                    float wash = soft * lerp(.07,.135,progress);
                    float ink = (core * .93 + inner * .36) * marks;
                    return half4((half3(.94,.265,.022)*wash + half3(1.37,.68,.15)*ink) * ends,
                                 min(.68, wash + ink * .49) * ends);
                }
                float hotEnd = smoothstep(max(0,_MeridianSweep.x-.38), _MeridianSweep.x-.025, along) * inner;
                float bloom = soft * soft * .36;
                float spine = core * .93 + inner * .50;
                half3 live = half3(2.40,.19,.075)*bloom + half3(2.28,.53,.27)*spine +
                    half3(1.06,1.02,.92) * core + half3(1.24,.31,.12) * hotEnd;
                return half4(live * ends, saturate(bloom*.34 + spine*.84)*ends);
            }
            ENDHLSL
        }
    }
}
