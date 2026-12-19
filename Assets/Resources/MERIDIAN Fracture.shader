Shader "MERIDIAN/Fracture"
{
    Properties
    {
        _Ink("Pigment",Color)=(.38,.76,.83,.57)
        _Opaque("Enamel",Float)=0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+15" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Ink;
            half _Opaque;
            CBUFFER_END
            struct A { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 ray:TEXCOORD1; float3 normal:TEXCOORD2; };
            V Vert(A x)
            {
                V o;
                float3 w=TransformObjectToWorld(x.positionOS.xyz);
                o.pos=TransformWorldToHClip(w);
                o.uv=x.uv;
                o.ray=GetCameraPositionWS()-w;
                o.normal=TransformObjectToWorldNormal(float3(0,0,1));
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                half edge=pow(1-saturate(abs(dot(normalize(i.ray),normalize(i.normal)))),2.9);
                float2 mark=abs(frac(i.uv*float2(12,9))-.5);
                float grid=1.0-smoothstep(.018,.049,min(mark.x,mark.y));
                float scribe=1.0-smoothstep(.008,.045,abs(i.uv.y-.70));
                float tint=0.5+0.5*cos((i.uv.x+i.uv.y*.64)*9.1);
                half3 glass=_Ink.rgb*(.18+.16*tint+.65*edge)+half3(.33,.51,.59)*scribe*.52;
                half3 ceramic=_Ink.rgb*(.69+.38*tint)+half3(.18,.12,.08)*(scribe*.8+edge*.35);
                half alpha=lerp(saturate(_Ink.a*.52+.52*edge+.08*grid+.17*scribe),1,_Opaque);
                return half4(lerp(glass,ceramic,_Opaque)+(grid*.035),alpha);
            }
            ENDHLSL
        }
    }
}
