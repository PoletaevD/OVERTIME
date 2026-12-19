Shader "MERIDIAN/Module Inlay"
{
    Properties
    {
        [HideInInspector] _TierTint ("Ceramic edge", Color) = (0.7, 0.8, 0.85, 1)
        [HideInInspector] _Power ("Inlay pulse", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Insignia"
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TierTint;
                half _Power;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half3 normalOS : NORMAL;
                half4 paint : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 surface : TEXCOORD0;
                half fogFactor : TEXCOORD1;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                const float3 p = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                half3 n = TransformObjectToWorldNormal(v.normalOS);
                half3 eye = GetWorldSpaceNormalizeViewDir(p);
                Light key = GetMainLight();
                half light = saturate(dot(n, key.direction) * 0.58h + 0.42h);
                half rim = 1.0h - saturate(dot(n, eye));
                half3 bounce = max(SampleSH(n), half3(0.26h, 0.28h, 0.3h));
                half3 lit = min(bounce * 0.85h + light * key.color, half3(1.38h, 1.38h, 1.38h));
                half enamel = step(0.25h, v.paint.a) * (1.0h - step(0.75h, v.paint.a));
                half lamp = step(0.75h, v.paint.a);
                half3 pigment = lerp(v.paint.rgb, _TierTint.rgb, enamel);
                half3 ceramic = pigment * (lit + enamel * 0.28h) + 0.061h * rim * rim;
                o.surface = lerp(ceramic, pigment * (1.22h + 1.45h * _Power), lamp);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(MixFog(input.surface, input.fogFactor), 1.0h);
            }
            ENDHLSL
        }
    }
}
