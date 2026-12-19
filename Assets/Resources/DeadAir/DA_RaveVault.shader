Shader "Overtime/DeadAir/Equalizer Vault"
{
    Properties
    {
        _ShowWave("Show beat, accent, level and width",Vector)=(0,0,0,0)
        _ShowForm("Act, motion, segue, unused",Vector)=(1,1,0,0)
        _ShowCrescendo("Venue inhale, travel, release",Vector)=(0,0,0,0)
        _ShowFocus("Dark behind the foreground",Vector)=(0,0,1,.32)
        _ShowInk("Venue light A",Color)=(.22,.13,.98,1)
        _ShowEcho("Venue light B",Color)=(.66,.08,.81,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-35" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "LED vault"
            Tags {"LightMode"="SRPDefaultUnlit"}
            ZWrite Off ZTest LEqual Cull Off
            Blend One One
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex ShowVertex
            #pragma fragment ShowFragment
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _ShowWave, _ShowForm, _ShowFocus, _ShowInk, _ShowEcho, _ShowCrescendo;
            CBUFFER_END
            struct V { float4 position:POSITION; float2 uv:TEXCOORD0; float4 data:TEXCOORD1; };
            struct O { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; float4 data:TEXCOORD1; float3 ray:TEXCOORD2; float3 world:TEXCOORD3; };
            O ShowVertex(V v)
            {
                O o;
                o.clip = TransformObjectToHClip(v.position.xyz); o.uv = v.uv; o.data = v.data;
                o.ray = v.position.xyz; o.world = TransformObjectToWorld(v.position.xyz);
                return o;
            }
            half4 ShowFragment(O i):SV_Target
            {
                // Nearby plates don't flash into the player's eye even when jumping.
                float distanceToEye=length(i.world-GetCameraPositionWS());
                float nearFade=smoothstep(.72,4.1,distanceToEye);
                float behindFocus=smoothstep(.95,.999,dot(normalize(i.ray),normalize(_ShowFocus.xyz)));
                float guard=1.0-behindFocus*.68;
                float2 edge = abs(i.uv*2-1);
                float panel=1-smoothstep(.88,1.0,max(max(edge.x,edge.y),(edge.x+edge.y)*.60));
                float core=1-smoothstep(.5,.96,max(edge.x*.89,edge.y));
                float strip=1-smoothstep(.025,.083,abs(edge.y-.79));
                float beat=_ShowWave.x*_ShowForm.y;
                float chroma=.5+.5*cos((beat*.098+i.data.y+i.data.x*.17)*6.28318);
                float roll=.5+.5*cos((beat*.255-i.data.x*1.35+i.data.y*.62)*6.28318);
                float crawl=.5+.5*cos((beat*.104+i.data.y*1.5+i.data.z*.22)*6.28318);
                float arm=lerp(pow(roll,2.1),pow(roll*.66+crawl*.34,1.5),_ShowWave.w);
                float rise=smoothstep(.22,.91,arm);
                // Individual rising ladders: Carrier climbs the left bank,
                // Blackout mirrors banks across the sphere, and Reprise splits
                // the voice between the bottom floor and crown. Geometry is
                // unchanged; this is a low-bandwidth show signal, not a warning.
                float act=_ShowForm.x;
                float cursor = act < 1.5 ? i.data.z : act < 2.5 ? abs(i.data.z-.5)*1.8 : 1-i.data.z;
                float lever=.5+.5*cos((beat*(act < 1.5 ? .25 : .5)
                    -i.data.x*.74 + i.data.y*(act < 2.5 ? .61 : -.89) + cursor*.62)*6.28318);
                float height=lerp(.56,.19+.72*pow(lever,.91),_ShowForm.y);
                float lit=1-smoothstep(height-.047,height+.029,i.uv.y);
                float cap=(1-smoothstep(.018,.075,abs(i.uv.y-height)))*smoothstep(.42,.89,lever);
                float led=.67+.33*(1-smoothstep(.26,.46,abs(frac(i.uv.y*8)-.5)));
                float dynamicInk=lerp(.54,.18+.78*rise,_ShowForm.y);
                float body=panel*core*_ShowWave.z*(.13+.47*lit*led)*dynamicInk;
                float rim=panel*(strip*.20+cap*.60)*(_ShowWave.z*.67+_ShowWave.y*.62)*
                    lerp(.38,.47+.53*rise,_ShowForm.y);
                float3 color=lerp(_ShowInk.rgb,_ShowEcho.rgb,saturate(chroma*.55+i.data.w*.30+cursor*.13));
                // A drop is a smoothed spatial fan of segmented LED hardware:
                // one front, a soft wake and a moving colour split. The wave
                // never becomes a continuous warning ring or screen effect.
                float theater=_ShowCrescendo.z;
                float longitude=cos(i.data.y*6.28318);
                float fromCrown=1-i.data.x;
                float rowPlan=act<1.5 ? fromCrown*.59+(1+longitude)*.16 :
                    act<2.5 ? fromCrown*.80+(1+cos(i.data.y*12.56636))* .095 :
                    abs(fromCrown-.50)*1.56+(1+longitude)*.092;
                float front=_ShowCrescendo.y*1.41-.19;
                float separation=front-rowPlan-i.data.z*.047;
                float head=exp2(-32*abs(separation)*abs(separation));
                float wake=exp2(-10*max(0,separation))*smoothstep(-.02,.16,separation);
                float weave=.66+.34*cos((i.data.y*.75+i.data.z*.24+front*.37)*6.28318);
                float bodyLocation=panel*(.25+.75*core);
                float lightStrike=(head*.80+min(.51,wake)*.20)*theater*weave*bodyLocation;
                float3 accent=lerp(_ShowEcho.rgb,_ShowInk.rgb,saturate(.22+i.data.x*.39+cursor*.25));
                // Between sets only the core guides and the last edge of the
                // dimming panels stay visible; existing room/hazard lights live elsewhere.
                float pin=core*panel*.11*_ShowCrescendo.x*smoothstep(.72,1.0,1.0-abs(i.data.x-.18));
                return half4((color*(body+rim+pin)+accent*lightStrike)*guard*nearFade,0);
            }
            ENDHLSL
        }
    }
}
