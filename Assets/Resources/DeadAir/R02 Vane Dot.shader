Shader "MERIDIAN/R02 Vane Dot"
{
    Properties { [HideInInspector] _DotStrength ("Vane presentation", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+15" }
        Pass
        {
            Name "Single mint projection"
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float _DotStrength;
            CBUFFER_END

            struct Attributes { float3 xyz : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 clip : SV_POSITION; float2 xy : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.clip = TransformObjectToHClip(float3(0,0,0));
                o.xy = v.uv * 2 - 1;
                // Fixed apparent size; valid only through the film. Tiny black
                // keyline reads on the ivory arena, no ring or broad bloom.
                float radiusPx = clamp(_ScaledScreenParams.y * .0031, 2.0, 3.9);
                o.clip.xy += o.xy * 2 * radiusPx * o.clip.w / _ScaledScreenParams.xy;
                return o;
            }

            half4 Frag(Varyings input):SV_Target
            {
                float d = length(input.xy);
                float centerDot = 1 - smoothstep(.34,.63,d);
                float key = 1 - smoothstep(.65,.94,d);
                float a = saturate(centerDot + key*.68) * _DotStrength;
                half3 ink = half3(.39,.96,.78) * centerDot + half3(.008,.018,.026) * key;
                return half4(ink * _DotStrength,a);
            }
            ENDHLSL
        }
    }
}
