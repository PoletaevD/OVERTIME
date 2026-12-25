Shader "MERIDIAN/Signature Foil"
{
    Properties { [HideInInspector] _CoatProfile ("Profile",Float)=0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-20" "DisableBatching"="True" }
        Pass
        {
            Name "Foil" Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha One
            ColorMask RGB
            ZWrite Off ZTest LEqual Cull Back Offset -1,-1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4x4 _FoilFromObject;
                float4 _FoilMin, _FoilInv;
                float _CoatProfile, _CoatTime, _CoatDrive, _CoatPulse, _FieldMask;
            CBUFFER_END
            struct Attr {float4 pos:POSITION; float3 normal:NORMAL; float4 color:COLOR;};
            struct Data {float4 clip:SV_POSITION; float3 p:TEXCOORD0; float3 n:TEXCOORD1; float3 w:TEXCOORD2; float paint:TEXCOORD3;};
            Data Vert(Attr a)
            {
                Data o;
                o.clip=TransformObjectToHClip(a.pos.xyz);
                o.w=TransformObjectToWorld(a.pos.xyz);
                o.n=TransformObjectToWorldNormal(a.normal);
                o.p=(mul(_FoilFromObject,a.pos).xyz-_FoilMin.xyz)*_FoilInv.xyz;
                o.paint=a.color.a; return o;
            }
            #include "MeridianSignatureInk.hlsl"
            half4 Frag(Data i):SV_Target
            {
                // Field Issue meshes encode their original paint class in vertex alpha.
                if(_FieldMask>.5 && round(i.paint*255)>8) discard;
                float x=i.p.z, y=i.p.y, side=i.p.x-.5, t=_CoatTime, h=saturate(_CoatDrive), k=saturate(_CoatPulse);
                float a,b;float3 lo,hi;
                SignatureInk(_CoatProfile,x,y,side,t,h,k,a,b,lo,hi);
                float rim=1-saturate(abs(dot(normalize(i.n),GetWorldSpaceNormalizeViewDir(i.w))));
                float ink=saturate(max(a,b)); float3 col=lerp(lo,hi,saturate(b*.83+rim*.29));
                return half4(col*(1.15+.46*k),(.035+.59*ink)*(.73+.23*rim));
            }
            ENDHLSL
        }
    }
}
