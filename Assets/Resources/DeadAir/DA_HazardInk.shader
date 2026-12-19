Shader "Overtime/DEAD AIR Hazard Ink"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+54" }
        Pass
        {
            Name "Local hazard contrast"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex InkVertex
            #pragma fragment InkFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float3 positionOS : POSITION; float4 ink : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 ink : COLOR; float3 world : TEXCOORD0; };

            Varyings InkVertex(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.world);
                o.ink = v.ink;
                return o;
            }

            half4 InkFragment(Varyings v) : SV_Target
            {
                // Never paint through camera-near geometry. This is a world-space warning,
                // not an overlay and not a projected aim ray.
                half f = smoothstep(.16, .64, distance(GetCameraPositionWS(), v.world));
                return half4(v.ink.rgb, saturate(v.ink.a * f));
            }
            ENDHLSL
        }
    }
    Fallback Off
}

