Shader "OVERTIME/Meridian Office Finishes" {
Properties { _RoomMood("Room mood",Range(0,1))=0
 [HideInInspector] _Cull("Opaque culling",Float)=2 }
SubShader { Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
Pass { Name "Office" Tags { "LightMode"="UniversalForwardOnly" } Cull Back ZWrite On
HLSLPROGRAM
#pragma target 3.5
#pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
#pragma vertex vert
#pragma fragment frag
#pragma multi_compile_local_fragment _ _MERIDIAN_DOOR_GLINT
#pragma multi_compile_local_fragment _ _MERIDIAN_FORUM _MERIDIAN_COLD
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "MeridianOfficeDoorSpec.hlsl"
float4 _TaskLights[8];float _TaskCount,_ForumHalfWidth;
float4x4 _OfficeToLocal; float4 _OfficeLights[32]; float4 _Sconces[8];float _SconceCount;float _OfficeCount,_WindowCount,_FootprintCount;float4 _OfficeWindows[28],_WindowSizes[28],_Footprint[20]; float _RoomMood;
struct V{float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;};
struct O{float4 pos:SV_POSITION;float3 ws:TEXCOORD0;float3 n:TEXCOORD1;float2 uv:TEXCOORD2;};
O vert(V v){O o; o.ws=TransformObjectToWorld(v.p.xyz);o.pos=TransformWorldToHClip(o.ws);o.n=TransformObjectToWorldNormal(v.n);o.uv=v.uv;return o;}
float hash21(float2 p){float3 p3=frac(float3(p.xyx)*.1031);p3+=dot(p3,p3.yzx+33.33);return frac((p3.x+p3.y)*p3.z);}
float noise2(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash21(i),hash21(i+float2(1,0)),f.x),lerp(hash21(i+float2(0,1)),hash21(i+1),f.x),f.y);}
float chips(float2 p){float2 f=frac(p)-.5;float v=hash21(floor(p));return (1-smoothstep(.04,.25,abs(f.x)*1.3+abs(f.y)))*v;}
float groove(float2 p,float width){float2 e=min(frac(p),1-frac(p));float2 a=max(fwidth(p),.0002);float2 dist=smoothstep(width-a*.5,width+a*.5,e);return min(dist.x,dist.y);}
float3 swatch(int k){
#if defined(_MERIDIAN_FORUM) || defined(_MERIDIAN_COLD)
 if(k==0||k==22||k==28) return float3(.84,.855,.88); // enamel wall cassette
 if(k==4||k==25||k==26) return float3(.80,.82,.84);
 if(k==3) return float3(.205,.221,.245); // polished graphite aggregate
 if(k==27||k==8) return float3(.13,.31,.51);
 if(k==29||k==21) return float3(.105,.14,.19);
 if(k==7||k==9||k==14||k==23) return float3(.18,.22,.27);
 if(k==24) return float3(.14,.225,.33); // wool seating
 if(k==5||k==16) return float3(.43,.48,.53);
 if(k==13||k==15||k==20) return float3(.67,.70,.74);
#endif
if(k==23)return float3(.60,.44,.33);if(k==24)return float3(.52,.405,.345);if(k==25)return float3(.66,.62,.56);if(k==26)return float3(.85,.82,.75);
if(k==0||k==22)return float3(.33,.344,.355);if(k==21)return float3(.125,.133,.137);if(k==1)return float3(.17,.18,.18);if(k==2)return float3(.115,.12,.125);if(k==3)return float3(.19,.20,.205);if(k==4)return float3(.43,.415,.385);if(k==5)return float3(.32,.30,.275);if(k==6)return float3(.99,.88,.72);if(k==7)return float3(.50,.37,.24);if(k==8)return float3(.56,.39,.255);if(k==9)return float3(.25,.215,.18);if(k==10)return float3(.31,.38,.17);if(k==11)return float3(.17,.235,.12);if(k==12)return float3(.24,.30,.145);if(k==13)return float3(.49,.48,.43);if(k==14)return float3(.335,.256,.195);if(k==15)return float3(.61,.55,.47);if(k==16)return float3(.48,.47,.47);if(k==18)return float3(.99,.70,.42);if(k==20)return float3(.75,.70,.61);return float3(.205,.21,.205);}
half4 frag(O i):SV_Target {
 float3 P=mul(_OfficeToLocal,float4(i.ws,1)).xyz;
 float3 n=normalize(mul((float3x3)_OfficeToLocal,i.n));float3 eye=mul(_OfficeToLocal,float4(_WorldSpaceCameraPos,1)).xyz;
 float3 v=normalize(eye-P), refl=reflect(-v,n);
 int k=(int)floor(i.uv.x*32+.0001);
 float2 uv=abs(n.y)>.65?P.xz:(abs(n.x)>abs(n.z)?P.zy:P.xy);
 float grain=(noise2(uv*18)-.5)*.041+(noise2(uv*2.4)-.5)*.03;
 float fine=saturate(1-max(fwidth(uv.x),fwidth(uv.y))*42);
 float3 c=swatch(k)*(1+grain);float light=.42+.14*max(0,n.y)+.04*max(0,-n.z);
 float lum=0, floorRefl=0, wallRefl=0;
 [loop] for(int j=0;j<_OfficeCount;j++){
  float3 d=_OfficeLights[j].xyz-P;float d2=dot(d,d);float3 ld=d*rsqrt(max(d2,.001));
  lum+=max(0,dot(n,ld))*(8.4/(2+d2));
  if(abs(n.y)<.55){float nh=saturate(dot(normalize(ld+v),n));wallRefl+=pow(nh,32)*7/(5+d2);}
  if(k==3&&refl.y>.005&&n.y>.6){float t=d.y/refl.y;float2 lampUV=d.xz-refl.xz*t;float2 e=abs(lampUV);float spread=.17+.035*t;float2 w=float2(.64,.94);
   float norm=length(max(e-w,0))/max(.1,spread);float2 grille=abs(frac(lampUV/float2(.17,.162)+.5)-.5);
   float aa=saturate(max(fwidth(uv.x),fwidth(uv.y))*42+.14+t*.016);
   // grille survives in the closest reflections; fine cells naturally dissolve in rougher, far reflections
   float lines=1-smoothstep(.04,.17,min(grille.x,grille.y));
   float lattice=1-.28*lines*(1-aa)*(1-smoothstep(.00,.38,norm));
   floorRefl+=exp2(-1.65*norm*norm)*lattice/(1+.029*t);
  }
 }
 // Stock PC SSAO is rendered before opaques. Let it darken the ambient term
 // at furniture/floor intersections, never the luminous panels or glazing.
 #if defined(_SCREEN_SPACE_OCCLUSION)
 light*=lerp(.35,1.0,GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.pos)).indirectAmbientOcclusion);
 #endif
 light+=min(.67,lum*.59);light*=1-.10*_RoomMood;
 float glass=0,side=0;
 #if defined(_MERIDIAN_DOOR_GLINT)
 float3 softSource=0;
 float3 primarySource=0;
 #endif
 [loop] for(int w=0;w<(int)_WindowCount;w++){
   float4 b=_OfficeWindows[w],s=_WindowSizes[w];float2 nn=b.zw,tg=nn.yx*float2(-1,1);
   float2 delta=P.xz-b.xy;float along=abs(dot(delta,tg));float dist=dot(delta,nn);
   if(dist>-.1 && along<s.z+6)side=max(side,exp2(-.65*abs(dist)-.8*max(0,along-s.z)));
   if(k==3&&dist>0){float den=-dot(refl.xz,nn);
    if(den>.035){float t=dist/den, hh=P.y+t*refl.y;float u=abs(dot(delta+t*refl.xz,tg));
      float B=.21+.025*t;float band=smoothstep(s.x-B,s.x+B,hh)*(1-smoothstep(s.y-B,s.y+B,hh))*(1-smoothstep(s.z-B,s.z+B,u));
      glass=max(glass,band/(1+.075*t));}}
 }
 float foot=0;if(k==3){[loop]for(int f=0;f<(int)_FootprintCount;f++){
   float4 a=_Footprint[f];float edge=max(0,length(P.xz-a.xy)-a.z*.64);
   foot=max(foot,exp2(-edge*edge/.28));}}
 light*=1-.29*foot;c+=side*float3(.072,.048,.026);
 if((k==0||k==22) && abs(n.y)<.65){
   float band=max(1-smoothstep(.016,.022,abs(P.y-1.070)),1-smoothstep(.027,.033,abs(P.y-1.144)));
   c=lerp(c,float3(.108,.113,.113),band);
 }
 if(k==0||k==22){c+=fine*(chips(uv*84)-.10)*.056;c+=float3(.26,.25,.23)*min(1,wallRefl);c*=1-.15*exp(-max(0,P.y)*3);}
 if(k==3){float tile=groove(uv/.98,.002);c*=lerp(.57,1,tile);c+= (.43+.57*fine)*(chips(uv*78)+.6*chips(uv*43)-.14)*.23;
 #if defined(_MERIDIAN_FORUM)
   // Inlaid stone fields, flush to the main slab: a continuous public aisle changes
   // direction at the stepped wing. Anti-alias metal edging instead of adding decals.
   float2 approach=abs(P.xz-float2(0,13))-float2(2.35,13);
   float2 crossAisle=abs(P.xz-float2(4,24))-float2(12,2.1);
   float path=min(max(approach.x,approach.y),max(crossAisle.x,crossAisle.y));
   float aa=clamp(fwidth(path),.012,.12);
   c+=float3(.091,.106,.125)*(1-smoothstep(-aa,aa,path));
   c+=float3(.18,.20,.21)*(1-smoothstep(.04-aa,.04+aa,abs(path)));
 #endif
   float fres=pow(1-saturate(dot(v,n)),2);float3 lampTint=float3(1.02,.92,.78);
 #if defined(_MERIDIAN_COLD) || defined(_MERIDIAN_FORUM)
   lampTint=float3(.78,.87,.94);
 #endif
   float3 fixtures=lampTint*min(floorRefl,1.15)*(.34+.68*fres);c+=fixtures;c+=.035*fres;
 #if defined(_MERIDIAN_DOOR_GLINT)
   primarySource+=fixtures;
 #endif
   float3 coloredGlass=float3(.23,.18,.13)*glass*(.30+.68*fres);c+=coloredGlass;
 #if defined(_MERIDIAN_DOOR_GLINT)
   softSource=coloredGlass;
 #endif
   if(refl.y>.005){[loop]for(int f=0;f<(int)_SconceCount;f++){
      float3 d=_Sconces[f].xyz-P;float t=d.y/refl.y;float2 e=d.xz-refl.xz*t;
      float spread=.14+.019*t;float across=length(e)/spread;
      float3 accent=float3(.66,.44,.28)*exp2(-across*across)*(.62+.31*fres);c+=accent;
 #if defined(_MERIDIAN_DOOR_GLINT)
      primarySource+=accent;
 #endif
 }}}
 if(k==4){c*=lerp(.39,1,groove(uv/float2(.75,.75),.007));c+=fine*(noise2(uv*120)-.5)*.026;}
 if(k==14)c*=.91+.1*noise2(uv*float2(1.6,42));
 float3 srgb=c*light;
 if(k==23)srgb*=.93+.13*noise2(uv*float2(1.9,48));
 if(k==24)srgb+=(chips(uv*138)-.12)*.032*fine;
 float warm=0,glint=0;
 [loop] for(int ti=0;ti<(int)_TaskCount;ti++){
   float4 task=_TaskLights[ti];float3 to=task.xyz-P;float d2=dot(to,to);
   if(d2>=task.w*task.w)continue;
   float len=max(.01,sqrt(d2));float fade=saturate(1-len/task.w);float3 ld=to/len;
   float cone=saturate((ld.y+.11)*1.45);warm+=4.5*fade*fade*cone*(.26+.74*max(0,dot(n,ld)));
   if(k==3&&n.y>.65&&refl.y>.06){float t=to.y/refl.y;float2 delta=to.xz-refl.xz*t;
     glint+=exp2(-dot(delta,delta)/(.66+.055*t))*fade*.24;}}
 srgb+=min(warm,1.5)*float3(.56,.39,.245)*(.19+c*.90);
 float3 taskSpec=k==3?min(glint,.35)*float3(.90,.64,.41):0;
 srgb+=taskSpec;
 if(k==6)srgb=float3(1.23,1.15,1.025)*(1-.105*_RoomMood);
 if(k==18)srgb=float3(.94,.65,.38)*(1-.10*_RoomMood);
 if(k==7){ float warm=.67+.30*noise2(uv*float2(1.5,.51));float shade=smoothstep(.15,.43,frac(uv.y*.8+.06*sin(uv.x*1.3)));
    srgb=c*warm*float3(.82,.77,.71)+float3(.10,.059,.02)*shade;}
 if(k==17)srgb+=(.3+.7*pow(1-saturate(dot(n,v)),2))*float3(.10,.095,.086);
 if(k==10 || k==11 || k==12){
   float w=(frac(i.uv.x*32)-.5)/.34,t=i.uv.y;
   float central=1-smoothstep(.017,.051,abs(w));float ribs=1-smoothstep(.025,.11,abs(frac(t*9.0-abs(w)*.65)-.5));
   srgb+=float3(.12,.12,.064)*(central*.8+ribs*.21)*sin(3.14159*t);
   srgb+=float3(.12,.13,.085)*pow(saturate(1-abs(dot(v,n))),3);
 }
 #if defined(_MERIDIAN_COLD)
 if(k!=10 && k!=11 && k!=12)srgb+=swatch(k)*(.075+.095*saturate(n.y));
 // Operations has daylight-white practicals and blue indicators, not amber furniture lighting.
 if(_RoomMood>.5 && k!=10 && k!=11 && k!=12){
   float y=dot(srgb,float3(.2126,.7152,.0722));
   srgb=lerp(srgb,y*float3(.95,.99,1.055),k==27||k==8?.12:.56);
   if(k==6)srgb=float3(1.13,1.18,1.22);
   if(k==18)srgb=float3(.49,.72,.95);
 }
 #endif
 #if defined(_MERIDIAN_FORUM)
 // A daylight fill from the continuous west facade, plus the same analytic speculars and occlusion.
 if(k!=10 && k!=11 && k!=12){
   float y=dot(srgb,float3(.2126,.7152,.0722));
   srgb=lerp(srgb,y*float3(.965,.99,1.04),k==27||k==8?.16:.72);
   float day=.105+.245*(1-saturate((P.x+_ForumHalfWidth)/max(1.,2.*_ForumHalfWidth)));
   srgb+=swatch(k)*day*(.73+.27*saturate(n.y));
   if(k==3 && refl.x<-.008 && n.y>.65){
     float t=(-_ForumHalfWidth-P.x)/refl.x; float2 pane=P.zy+t*refl.zy;
     float height=smoothstep(-.4,.4,pane.y)*(1-smoothstep(7.5,8.5,pane.y));
     float2 phase=abs(frac(pane/float2(4.,3.55)+.5)-.5);
     float glazing=smoothstep(.008,.045,phase.x)*smoothstep(.007,.048,phase.y);
     float fres=pow(1-saturate(dot(v,n)),2);
     srgb+=float3(.12,.17,.22)*height*glazing*(.38+.75*fres)/(1+t*.022);
   }
   if(k==6)srgb=float3(1.16,1.19,1.22);
   if(k==18)srgb=float3(.54,.75,.98);
 }
 #endif
 #if defined(_MERIDIAN_FORUM) || defined(_MERIDIAN_COLD)
 // One finish atlas, different light response. Hard-anodized frame, brushed
 // stainless and satin enamel share the existing luminaire lookup (no extra loop).
 if(k==5 || k==13 || k==16 || k==20){
   float grazing=1-saturate(dot(v,n));
   float rim=grazing*grazing;
   srgb+=float3(.62,.76,.9)*(.105*rim+.30*saturate(wallRefl));
 }else if(k==6) srgb=float3(1.46,1.49,1.51)*(1-.05*_RoomMood);
 #endif
 if(k==21)srgb+=.064*pow(1-saturate(dot(n,v)),2)+.055*wallRefl;
 #if defined(_MERIDIAN_DOOR_GLINT)
 // Compute contribution against the stock in output lighting's units.
 // Do not convert an isolated sRGB lobe; SRGBToLinear is not additive.
 float3 litScale=light+.90*min(warm,1.5)*float3(.56,.39,.245);
 float3 protectedSource=primarySource*litScale+taskSpec;
 if(k==0)protectedSource+=min(1.0,wallRefl)*float3(.26,.25,.23)*litScale*(1-.15*exp(-max(0,P.y)*3));
 if(k==21)protectedSource+=.055*wallRefl;
 float3 withoutPrimary=max(0,srgb-protectedSource);
 float3 withoutSoft=max(0,srgb-softSource*litScale);
 #ifndef UNITY_COLORSPACE_GAMMA
 withoutPrimary=SRGBToLinear(withoutPrimary);
 withoutSoft=SRGBToLinear(withoutSoft);
 #endif
 #endif
 #ifndef UNITY_COLORSPACE_GAMMA
 srgb=SRGBToLinear(max(srgb,0));
 #endif
 #if defined(_MERIDIAN_DOOR_GLINT)
 const float3 stock=srgb;
 UNITY_BRANCH if(k==3)srgb=stock+MeridianPureDoor(P,n,v,foot,max(0,stock-withoutSoft),
                             MeridianLuma(max(0,stock-withoutPrimary)));
 #endif
 return half4(srgb,1);
}
ENDHLSL
}
// The furniture is opaque and undeformed; stock passes use its actual mesh normals.
UsePass "Universal Render Pipeline/Lit/DepthOnly"
UsePass "Universal Render Pipeline/Lit/DepthNormals"
}
}
