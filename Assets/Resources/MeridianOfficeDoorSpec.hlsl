#ifndef MERIDIAN_DOOR_SPEC_INCLUDED
#define MERIDIAN_DOOR_SPEC_INCLUDED
float _MeridianDoorPaneCount;
float4 _MeridianDoorPaneCentre[4],_MeridianDoorPaneFrame[4];
float MeridianPow5(float x) { float x2=x*x; return x2*x2*x; }
float MeridianLuma(float3 c) { return dot(c,float3(.2126,.7152,.0722)); }
float3 MeridianBudgetedResidual(float3 candidate, float3 stockSoft,
                                float primaryFixtureY, float budget, float validity)
{
    float y=MeridianLuma(candidate);
    float notYetLit=max(0.0,y-MeridianLuma(stockSoft));
    float underFixture=1.0-smoothstep(.055,.245,primaryFixtureY);
    float reserved=min(budget,notYetLit)*underFixture*saturate(validity);
    return candidate*(reserved/max(y,.00001));
}

// Cheap direct satin glint from the four real animated inserts (two terminal
// openings). No room image, reflection camera, texture sample, light decal or history.
float3 MeridianDoorGlints(float3 p,float3 n,float3 v,float shininess,float ao)
{
    if(_MeridianDoorPaneCount<.5 || abs(p.y-.015)>.055)return 0;
    float3 ray=reflect(-v,n);
    if(ray.y<=.025)return 0;
    float base=0.0;
    [loop]for(int i=0;i<min(4,(int)_MeridianDoorPaneCount);i++)
    {
        float4 c=_MeridianDoorPaneCentre[i], f=_MeridianDoorPaneFrame[i];
        float2 n2=f.xy, t2=n2.yx*float2(-1,1);
        float den=-dot(ray.xz,n2), near=dot(p.xz-c.xz,n2);
        if(den<=.085 || near<=.23)continue;
        float len=near/den;
        if(len<=.38 || len>=16)continue;
        float3 e=p+ray*len-c.xyz;
        float2 d=float2(abs(dot(e.xz,t2)),abs(e.y));
        // Roughness broadens each footprint separately; at this physical width the
        // narrow door bands should remain two shapes near, blur into one farther away.
        float2 blur=float2(.032,.067)+len*float2(.021,.028);
        float2 roll=smoothstep(float2(c.w,f.z)-blur,float2(c.w,f.z)+blur,d);
        float strength=(1-roll.x)*(1-roll.y)*(1-smoothstep(8.5,16,len))/(1+.085*len);
        base=max(base,strength*f.w);
    }
    return base*float3(1.09,.55,.215)*shininess*ao;
}


float3 MeridianPureDoor(float3 p,float3 n,float3 v,float footprint,float3 softSource,float primaryFixtureY)
{
    if(n.y<=.88)return 0;
    float nov=saturate(dot(n,v));
    float fs=.045+(lerp(.60,.23,.38)-.045)*MeridianPow5(1.0-nov);
    float3 amber=MeridianDoorGlints(p,n,v,fs,1.0-.52*saturate(footprint));
    float analyticPriority=smoothstep(.001,.010,MeridianLuma(amber));
    return MeridianBudgetedResidual(amber*analyticPriority,softSource,primaryFixtureY,.055,1.0);
}
#endif
