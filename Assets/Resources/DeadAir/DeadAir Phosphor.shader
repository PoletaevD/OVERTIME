Shader "MERIDIAN/Dead Air Phosphor"
{
    Properties
    {
        [NoScaleOffset] _DAPlate ("Printed station plate", 2D) = "black" {}
        [HideInInspector] _DABridge ("Progress, Incoming tempo, Dip, Transfer", Vector) = (0,0,0,0)
        [HideInInspector] _DAFrame ("Phase, Stems, Beat, Bar", Vector) = (1,0,0,0)
        [HideInInspector] _DASignal ("Phase seconds, Silence, Window, Impact", Vector) = (0,0,0,0)
        [HideInInspector] _DAAim ("Pupil, Quiet, Recovery", Vector) = (0,0,0,1)
        [HideInInspector] _DAChannel ("Monitor", Float) = 0
        [HideInInspector] _DAPhosphorGain ("Scoped phosphor strength", Float) = 1
        [HideInInspector] _DAHasPlate ("Station plate installed", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Station Glass"
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _DAFrame, _DASignal, _DAAim, _DABridge;
            float _DAChannel, _DAHasPlate, _DAPhosphorGain;
            CBUFFER_END
            TEXTURE2D(_DAPlate);
            SAMPLER(sampler_DAPlate);

            struct Attributes { float3 xyz : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 n : TEXCOORD1;
                float3 v : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.xyz);
                o.clip = TransformWorldToHClip(world);
                o.uv = v.uv;
                o.n = TransformObjectToWorldNormal(v.n);
                o.v = GetWorldSpaceViewDir(world);
                return o;
            }

            float Stroke(float d, float halfWidth)
            {
                float aa = min(.078,max(.005,fwidth(d)*.80));
                return 1.0 - smoothstep(max(0.0,halfWidth-aa),halfWidth+aa,abs(d));
            }

            float Gate(float d, float start, float stop)
            {
                float aa = min(.063,max(.003,fwidth(d)*.67));
                return smoothstep(start-aa,start+aa,d) * (1-smoothstep(stop-aa,stop+aa,d));
            }

            float Box(float2 p, float2 halfExtent)
            {
                float2 d = abs(p) - halfExtent;
                float edge = max(d.x,d.y);
                return 1 - smoothstep(-.012,.025,edge);
            }

            float Heart(float f)
            {
                float a = frac(f);
                return .08 * smoothstep(.16,.22,a) - .125*smoothstep(.22,.27,a) +
                    .55*smoothstep(.265,.33,a) - .66*smoothstep(.34,.40,a) +
                    .17*smoothstep(.40,.47,a) + .11*smoothstep(.50,.59,a) - .125*smoothstep(.63,.80,a);
            }

            uint NoSignalMask(int i)
            {
                if(i==0 || i==6) return 24573u;
                if(i==1) return 31599u;
                if(i==3) return 31183u;
                if(i==4) return 29847u;
                if(i==5) return 31087u;
                if(i==7) return 11245u;
                if(i==8) return 18727u;
                return 0u;
            }

            float NoSignal(float2 p, float height)
            {
                float2 q = (p-float2(-.86,-height*.5))/float2(1.72,height);
                if (any(q<0) || any(q>=1)) return 0;
                float x = q.x*9.0;
                float2 tile = float2(frac(x)*1.24,q.y);
                if (tile.x>=1) return 0;
                float2 xy=float2(tile.x*3,(1-tile.y)*5);
                uint bits = (uint)(14.0 - floor(xy.x) - min(4.0,floor(xy.y))*3.0);
                return (float)((NoSignalMask((int)floor(x))>>bits)&1u) * Box(frac(xy)-.5,float2(.48,.46));
            }

            float3 Eye(float2 p, float t, float phase, float stems, float shutter, float3 ink, float3 pearl)
            {
                float2 gaze = _DAAim.xy*float2(.42,.27);
                float quiet = _DAAim.z;
                // One brief mechanical blink in eight beats; no intensity modulation
                // over the face. The eye is large enough to track with bloom disabled.
                float blink = pow(saturate(1 - abs(frac(t*.21+.21)-.5)*12.2),2.0)*(.66-.42*quiet);
                float openness = (phase<1.5?.92:phase<2.5?.61:.56+.101*stems) * (1-.76*blink);
                openness *= (1 - .27*_DASignal.w*(1-.63*quiet)) * (1.0 - shutter*.92);
                float a = abs(p.x)/.885;
                float lid = openness*sqrt(saturate(1-a*a))*.658;
                float r = length((p-gaze)*float2(1.0,1.14));
                float ringSize = phase<1.5?.293:phase<2.5?.23:.22+stems*.023;
                float cover = Gate(p.y,-lid,lid)*Gate(p.x,-.875,.875);
                float rim = Stroke(abs(p.y)-lid,.044)*Gate(p.x,-.866,.866);
                float iris = Stroke(r-ringSize*.84,.085)*cover;
                float fiber = .86+.12*sin(atan2(p.y-gaze.y,p.x-gaze.x)*7.0+2.7*r+t*.32);
                float boundary = Stroke(r-ringSize,.031)*cover;
                float oval = phase>1.5 && phase<2.5 ? length((p-gaze)*float2(1.70,.72)) : r;
                float pupil = (1-smoothstep(.081,.109,oval))*cover;
                float spark = 1-smoothstep(.02,.07,length(p-gaze-float2(-.063,.084)));
                float lockScope = Stroke(abs(p.x)-.929,.019)*Gate(abs(p.y),.46,.65) +
                    Stroke(abs(p.y)-.665,.017)*Gate(abs(p.x),.80,.93);
                float lockBrightness = .16 + .10*_DASignal.z*(1-smoothstep(.06,.27,_DAFrame.z));
                float chamber = cover*(1-pupil);
                float3 color = ink * (chamber*.09+rim*.61+iris*fiber*.58+boundary*.46);
                color += pearl * ((spark*.47)*cover + boundary*.19 + lockScope*lockBrightness);
                return color;
            }

            float3 Scope(float2 p, float t, float phase, float stems, float3 ink, float3 pearl)
            {
                float quiet = _DAAim.z;
                float trace;
                float sweep = .72*sin(t*.71);
                if (phase < 1.5)
                {
                    trace = .22*sin(p.x*7.0 - t*1.94)+.055*sin(p.x*15.0 - t);
                }
                else if (phase < 2.5)
                {
                    // Single shaded pass, never a sweep strobe or a rolling interference field.
                    trace = .29*sin(p.x*9.25-t*2.7) * exp(-1.9*abs(p.x-sweep));
                }
                else
                {
                    trace = Heart(p.x*.635-t*.67);
                    if (stems > 1.5) trace += .068*sin(p.x*20-t*3.1);
                    if (stems > 2.5) trace += .053*cos(p.x*9.0+t*2.8);
                }
                float core = Stroke(p.y - trace,.045)*Gate(p.x,-.88,.89);
                float halo = Stroke(p.y - trace,.097)*Gate(p.x,-.88,.89);
                float baseTone = Stroke(p.y+.455,.019)*Gate(p.x,-.84,.85);
                float head = Stroke(p.x-sweep,.049)*Gate(p.y,-.35,.61);
                float test = Box(p-float2(-.66,.57),float2(.155,.058)) * (phase < 1.5);
                if (phase < 1.5) test += Box(p-float2(-.31,.57),float2(.155,.058))*.62;
                float muted = _DASignal.y*.24 * Box(p-float2(.62,.54),float2(.104,.09));
                return ink*(core*.54+halo*.12+baseTone*.17+test*.24) +
                    pearl*(head*(phase>1.5 && phase<2.5 ?.20:.046)*(1.0-.65*quiet)+muted);
            }

            float3 Meters(float2 p, float t, float phase, float stems, float3 ink, float3 pearl)
            {
                float bank = floor((p.x+.9)*3.35);
                float lane = frac((p.x+.9)*3.35)-.5;
                float y = (p.y+.55)*.60;
                float drive = .53 + .22*sin(bank*1.21+t*2.13)+.07*sin(t*3.67 + bank*1.8);
                if(phase<1.5) drive = .28+.062*bank+.055*sin(t*.9+bank*.7);
                if(phase>2.5) drive *= step(bank,stems*2.0-1.0)*.79+.1;
                float extent = Gate(p.x,-.88,.88)*Gate(y,.045,drive)*Stroke(lane,.293);
                float cap = Stroke(y-drive,.039)*extent;
                float ticks = .12*(Stroke(y-.35,.015)+Stroke(y-.61,.015))*Gate(p.x,-.88,.88);
                float3 result = (extent*.49 + ticks*.16)*ink + (cap*.42 + ticks*.31)*pearl;
                result += Box(p-float2(0,-.52), float2(.84,.018)) * ink * .16;
                if (phase>2.5)
                {
                    float slot = floor((p.x+.81)*1.87);
                    float lamp = step(slot+.5,stems) * Stroke(frac((p.x+.81)*1.87)-.5,.28);
                    result += lamp*Gate(p.x,-.81,.81)*Gate(p.y,.62,.75)*ink*.46;
                }
                return result;
            }

            float3 Ink(float phase, float stems)
            {
                return phase<1.5?float3(.22,.83,.68):phase<2.5?float3(.35,.58,.94)
                    :lerp(float3(.95,.49,.32),float3(.31,.78,.67),stems*.333);
            }

            float3 Pearl(float phase)
            {
                return phase<1.5?float3(.79,.94,.87):phase<2.5?float3(.91,.67,.73):float3(.88,.81,.72);
            }

            float3 Programme(float2 p, float t, float phase, float stems, float central, float shutter, float3 ink, float3 pearl)
            {
                float3 programme = 0.0;
                if (phase>2.5 && stems<.5)
                {
                    float label = NoSignal(p,central>.5?.395:.47);
                    float rail = Stroke(p.y+.29,.023)*Gate(p.x,-.84,.84);
                    programme = pearl*(label*(central>.5?.56:.35)+rail*.19);
                }
                else if (central>.5)
                    programme = Eye(p,t,phase,stems,shutter,ink,pearl);
                else if (_DAChannel<1.5)
                    programme = Scope(p,t,phase,stems,ink,pearl);
                else
                    programme = Meters(p,t,phase,stems,ink,pearl);
                return programme;
            }

            float3 Relay(float2 p, float center, float progress, float incoming, float3 tint)
            {
                // Three mechanical states rather than a full-screen flash:
                // narrow shutter, single parked sweep, segmented fader ports.
                float3 relay = 0.0;
                if (center>.5)
                {
                    float damp = smoothstep(.44,.80,progress);
                    float shutter = Stroke(p.y,.022)*Gate(abs(p.x),.16,.85);
                    float aperture = Stroke(abs(p.y)-(.079+.078*damp),.024)*Gate(p.x,-.172,.172);
                    float lockmark = Stroke(p.x,.019)*Gate(abs(p.y),.08,.245);
                    relay = tint*(shutter*.34 + aperture*.27 + lockmark*.18);
                }
                else if (_DAChannel<1.5)
                {
                    float headX = lerp(-.56,.54,smoothstep(.22,.81,progress));
                    float bar = Stroke(p.y+.07,.029)*Gate(p.x,-.76,.76);
                    float head = Stroke(p.x-headX,.044)*Gate(p.y,-.34,.24);
                    relay = tint*(bar*.24+head*.39);
                }
                else
                {
                    float band = floor((p.x+.72)*2.1);
                    float notch = Stroke(frac((p.x+.72)*2.1)-.5,.31)*Gate(p.x,-.71,.71);
                    float limit = (incoming>2.5 ? .17 : .23) + .08*band;
                    float unlock = smoothstep(.26+.13*band,.51+.11*band,progress);
                    float socket = Gate(abs(p.y),0,limit)*notch;
                    float lip = Stroke(abs(p.y)-limit,.027)*notch;
                    relay = tint*(socket*.13 + lip*(.10+unlock*.28));
                }
                return relay;
            }

            half4 Frag(Varyings input):SV_Target
            {
                float phase = _DAFrame.x;
                float stems = _DAFrame.y;
                float2 p = input.uv * 2.0 - 1.0;
                float t = _DASignal.x*(1-_DAAim.z*.72)*.80;
                float3 ink = Ink(phase,stems);
                float fresnel = 1-abs(dot(normalize(input.n),normalize(input.v)));
                float3 reflected = float3(.021,.029,.045) * (.22+.38*pow(saturate(fresnel),2.4));
                // Old rigs can still import the two surplus glass meshes. They are
                // passive dark lenses, never clocked channels.
                if (_DAChannel>2.5)
                    return half4(float3(.022,.025,.032)+reflected,1);

                float shield = (1-smoothstep(.929,.986,max(abs(p.x),abs(p.y))))*(1-smoothstep(1.12,1.34,dot(p,p)));
                float wash = 1-smoothstep(.12,1.30,length(p*float2(.92,1)));
                float center = step(_DAChannel,.5);
                float oldOff = smoothstep(.02,.42,_DABridge.x);
                float newOn = smoothstep(.61,.995,_DABridge.x);
                float nextPhase = _DABridge.y;
                // Change broadcasts only while the relay fully masks the signal.
                // A single programme draw also avoids duplicating the CRT path
                // or animating an independent next-phase clock in the shader.
                float takingOver = step(1.5,nextPhase) * step(.56,_DABridge.x);
                float programmePhase = lerp(phase,nextPhase,takingOver);
                float programmeStems = lerp(stems,0,takingOver);
                float3 newInk = Ink(nextPhase,0);
                float3 programmeInk = lerp(ink,newInk,takingOver);
                float beamQuiet = (1.0 - _DAAim.z*.27) * _DABridge.z * (1-takingOver);
                float3 glass = float3(.018,.021,.036)+lerp(ink,newInk,newOn)*.025*wash;
                float3 content = Programme(p,t*(1-takingOver),programmePhase,programmeStems,center,beamQuiet,
                    programmeInk,Pearl(programmePhase));
                // Old art never remains burnt into the new signal.
                if (_DAHasPlate>.5 && center<.5 && !(phase>2.5 && stems<.5))
                    glass += min(SAMPLE_TEXTURE2D(_DAPlate,sampler_DAPlate,input.uv).rgb*.082,.074) * (1-oldOff);

                if (nextPhase > 1.5 && _DABridge.x > 0.0001)
                {
                    float3 relayInk = lerp(ink,newInk,_DABridge.w) * .68;
                    float hold = lerp(oldOff,1-newOn,takingOver);
                    content = lerp(content,Relay(p,center,_DABridge.x,nextPhase,relayInk),hold);
                }

                // No high-frequency scan lines, procedural noise, scrolling stripe,
                // or high dynamic range emissive power. CRT look comes from curved
                // glass, phosphor colors and a small stationary glass reflection.
                float3 signal = max(0.,content)*shield*_DAPhosphorGain;
                // Shoulder only the brightest strokes; keep channels relative so turquoise,
                // gold and rose phosphors don't converge to a white plate.
                float cap = center>.5 ? .96 : .80;
                float top = max(max(signal.r,signal.g),signal.b);
                signal *= cap/(cap + .42*top);
                return half4(glass+signal+reflected,1);
            }
            ENDHLSL
        }
    }
}
