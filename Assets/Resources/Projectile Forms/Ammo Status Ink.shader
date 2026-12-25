Shader "MERIDIAN/Ammo Status Ink"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+6" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float3 p:POSITION; float4 c:COLOR; };
            struct F { float4 p:SV_POSITION; half4 c:COLOR; };
            F Vert(V input) { F o; o.p=TransformObjectToHClip(input.p); o.c=input.c; return o; }
            half4 Frag(F input):SV_Target { return input.c; }
            ENDHLSL
        }
    }
}
