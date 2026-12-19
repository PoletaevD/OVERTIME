Shader "Overtime/DeadAir/ClubScoreInk"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+24" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float3 p:POSITION; float4 c:COLOR; };
            struct F { float4 p:SV_POSITION; half4 c:COLOR; };
            F vert(V v){F o;o.p=TransformObjectToHClip(v.p);o.c=v.c;return o;}
            half4 frag(F i):SV_Target{return i.c;}
            ENDHLSL
        }
    }
}
