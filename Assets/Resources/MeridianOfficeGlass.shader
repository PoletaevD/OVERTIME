Shader "OVERTIME/Meridian Workplace Glass" {
 SubShader {Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent"}
 Pass { Name "Glazing" Tags{"LightMode"="UniversalForwardOnly"} Blend SrcAlpha OneMinusSrcAlpha Cull Back ZWrite Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct A{float4 p:POSITION;float3 n:NORMAL;};struct V{float4 p:SV_POSITION;float3 ws:TEXCOORD0;float3 n:TEXCOORD1;};
 V vert(A a){V o;o.ws=TransformObjectToWorld(a.p.xyz);o.p=TransformWorldToHClip(o.ws);o.n=TransformObjectToWorldNormal(a.n);return o;}
 half4 frag(V i):SV_Target{float n=abs(dot(normalize(_WorldSpaceCameraPos-i.ws),normalize(i.n)));float edge=pow(1-n,3);
 float stripe=1-smoothstep(.017,.032,abs(frac(i.ws.y*.77)-.18));
 // Keep the city legible head-on. A cool enamel reflection at grazing
 // angles distinguishes glazing from the opaque graphite mullions.
 return half4(lerp(float3(.20,.32,.40),float3(.66,.80,.92),edge),.055+.35*edge+.06*stripe);}
 ENDHLSL
 }} }
