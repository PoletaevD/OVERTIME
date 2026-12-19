Shader "MERIDIAN/Security dispatch"
{
    Properties
    {
        [HideInInspector] _DispatchInk ("Plate, progress, release, quiet", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+2" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _DispatchInk;
            CBUFFER_END

            struct Attributes
            {
                float4 pos : POSITION;
                float3 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Fragment
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float nearFade : TEXCOORD1;
                float layer : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Fragment Vert(Attributes v)
            {
                Fragment o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float4 origin = TransformObjectToHClip(float3(0,0,0));
                o.uv = v.uv.xy * 2 - 1;
                o.layer = v.uv.z;
                o.nearFade = smoothstep(.47, 1.65, origin.w);
                o.pos = TransformObjectToHClip(v.pos.xyz);
                if (_DispatchInk.x > 1.5 && _DispatchInk.x < 2.5)
                {
                    float scale = length(TransformObjectToWorldDir(float3(1,0,0), false));
                    float px = scale * abs(GetViewToHClipMatrix()._m11) * _ScaledScreenParams.y / (2 * max(.01, abs(origin.w)));
                    float size = clamp(px, 23, max(28, _ScaledScreenParams.y * .072));
                    origin.xy += o.uv * size * origin.w / _ScaledScreenParams.xy;
                    o.pos = origin;
                }
                return o;
            }

            float Band(float x, float halfWidth)
            {
                float feather = max(.006, fwidth(x) * .68);
                return 1 - smoothstep(max(0, halfWidth - feather), halfWidth + feather, abs(x));
            }

            // Premultiplied amber foil and a graphite backing rather than pure additive
            // glow. This separator survives the paper-white side of the lobby and the dark.
            half4 Foil(float amber, float ivory, float shadow, float fade)
            {
                half3 ink = half3(1.76,.141,.029) * amber + half3(2.15,1.05,.42) * ivory;
                half opacity = saturate(.87*amber + .87*ivory + shadow);
                return half4(ink + half3(.018,.012,.014) * shadow, opacity) * fade;
            }

            // No additive wash: the dark key stays legible against concrete, the
            // hot pin survives graphite. All motion comes from the same world tick
            // as contact; no wall clock, UV pan during pause or flashes on restore.
            half4 RegisterInk(float signal, float hot, float key, float t, bool live)
            {
                half3 foil = live ? half3(2.04,.074,.018) : lerp(half3(1.34,.42,.045), half3(1.71,.19,.021), t);
                half3 ivory = half3(2.12,1.51,.85);
                half alpha = saturate(key + .93*signal + hot);
                return half4(foil*signal + ivory*hot + half3(.018,.021,.024)*key, alpha);
            }

            half4 RegisterField(float2 p, float layer, float t, bool live, float quiet)
            {
                float2 q = abs(p);
                float motion = lerp(t, .5, quiet);
                if (_DispatchInk.x > 4.5)
                {
                    // The swept line uses the authored endpoints. A broken amber
                    // tracer means acquisition; a continuous hot wire means live.
                    float dashes = smoothstep(.16,.29,abs(frac(p.x*7.0 - motion) - .5));
                    float wire = 1 - smoothstep(.45,1.06,q.y);
                    float pin = 1 - smoothstep(.14,.41,q.y);
                    float core = live ? pin : 0;
                    return RegisterInk((live ? 1-.47*core : .34+.66*dashes)*wire, core, .53*wire, t, live);
                }

                float major = max(q.x,q.y);
                float minor = min(q.x,q.y);
                float rim = Band(major-.966,.027);
                float corner = smoothstep(.51,.68,minor);
                float progress = live ? 1-t : t;
                float timer = 1-smoothstep(progress-.045,progress+.045,1-minor);

                if (_DispatchInk.x > 3.5)
                {
                    // A see-through shutter, stamped on BOTH limits of its depth.
                    // Film on the ends shows the same extent during a side pass.
                    if (layer > 1.5)
                    {
                        float seal = Band(q.y-.85,.11);
                        float ticks = Band(frac(p.x*5)-.5,.18);
                        return RegisterInk(.66*seal+.20*ticks, (live ? .39 : .12)*ticks, .49, t, live);
                    }
                    if (layer > .5)
                    {
                        float cornerTick = Band(major-.899,.017)*corner;
                        return RegisterInk(.74*rim + cornerTick, rim*timer*.68, Band(major-.95,.044), t, live);
                    }
                    float cell = frac((p.y+1)*3)-.5;
                    float lane = Band(cell,live ? .091 : .054);
                    float spine = Band(cell,.026);
                    float dashes = smoothstep(.08,.27,abs(frac(q.x*8)-.5));
                    float charge = .35+.65*smoothstep(1-progress-.03,1-progress+.03,q.x);
                    float rail = live ? lane : lane*lerp(.32,1,dashes)*charge;
                    float separator = Band(cell,live ? .14 : .093);
                    float contact = Band(q.x-.91,.04)*Band(cell,.19);
                    float fade = 1-smoothstep(.90,1,q.x);
                    return RegisterInk(rail*fade+contact, live ? .82*spine*fade : .45*contact, separator*.63+.08, t, live);
                }

                // Conductor bed, then the short perimeter skirt on its true Y limit.
                if (layer > 1.5)
                {
                    float seam = Band(frac(p.x*5)-.5,.015);
                    float bevel = Band(p.y-.68,.057);
                    return half4(half3(.021,.026,.031)*(1-.67*seam+bevel*2),1);
                }
                if (layer > .5)
                {
                    float lineTop = Band(p.y-.89,.072);
                    float teeth = Band(frac(p.x*7)-.5,.14);
                    float tip = smoothstep(.52,.96,p.y)*teeth;
                    return RegisterInk(lineTop*(live ? .71 : .3)+tip, live ? .59*tip : 0, .08+.24*lineTop, t, live);
                }

                // Diagonal insulating cuts and a four-sided fuse read from any
                // gravity. Opposed jaws close in amber, then separate on release.
                float cornerBand = Band(major-.84,.068)*corner;
                float hatch = smoothstep(.37,.59,frac((q.x-q.y)*9));
                float rails = Band(major-.935,.022)*timer;
                float rad = q.x+q.y;
                float jaw = live ? .54 : lerp(.75,.54,motion);
                float bevel = Band(rad-jaw,.031)*smoothstep(.032,.086,minor);
                float trace = Band(major-.75,.008);
                float backing = smoothstep(.58,.68,rad);
                float electrode = Band(frac((p.x+1)*3)-.5,.33)*backing*(1-smoothstep(.67,.75,major));
                float ribs = Band(frac((p.y+1)*13)-.5,.08)*electrode;
                float pulse = 0;
                if (live)
                {
                    // An irregular, continuous high-tension arc between the two
                    // terminal combs. Quiet mode holds its shape without pulsing.
                    float x = p.x*5.2 + motion*1.41;
                    float bend = abs(frac(x)-.5)*.24 + abs(frac(2.67*x)-.5)*.15;
                    float arc = q.y - .43 - bend*(.62 + .38*q.x);
                    pulse = Band(arc,.013)*(1-smoothstep(.65,.73,q.x));
                    pulse += .17*Band(arc,.059)*(1-smoothstep(.65,.73,q.x));
                }

                // Split lightning stamp with a graphite countershape.
                float lightning = Band(p.x + .61*p.y - (p.y > 0 ? .062 : -.062), .071)*(1-smoothstep(.24,.28,q.y));
                lightning = max(lightning, Band(p.y,.032)*Band(p.x,.128));
                float metal = .14*electrode+.053*ribs+.045*trace;
                float amber = .84*rim+.58*bevel+cornerBand*hatch+lightning*(live ? .28 : 1);
                float hot = rails*.82 + pulse + (live ? lightning+.42*bevel : 0);
                half4 color = RegisterInk(amber + metal*(live ? 1.4 : .51), hot, 1, t, live);
                color.rgb += half3(.038,.044,.048)*electrode;
                return color;
            }

            half4 Frag(Fragment v) : SV_Target
            {
                float2 p = v.uv;
                float2 q = abs(p);
                float t = saturate(_DispatchInk.y);
                bool issued = _DispatchInk.z > .5;
                float quiet = _DispatchInk.w;
                if (_DispatchInk.x > 2.5)
                    return RegisterField(p, v.layer, t, issued, quiet);
                float fade = v.nearFade * lerp(1, .71, quiet);
                if (_DispatchInk.x > 1.5)
                {
                    // Inward-facing brackets close once before discharge. No strobe.
                    float lane = q.x - lerp(.67,.34,t) - q.y * .68;
                    float crop = 1 - smoothstep(.20,.36,q.y);
                    float bars = Band(lane, .081) * crop;
                    float key = Band(lane, .155) * crop;
                    float pin = 1 - smoothstep(.02,.165 + .10*t,length(p));
                    float stripe = Band(p.y,.018) * (1-smoothstep(.35,.91,q.x));
                    return Foil(bars + stripe*.52, pin * (.42+t*.54), key*.77, fade * (.62+.38*t));
                }

                float envelope = issued ? 1 - smoothstep(.41,.999,t) : .59 + .41*t;
                if (_DispatchInk.x < .5)
                {
                    // Chamfered footing and opposing bay numbers, compressed on lock.
                    float d = max(max(q.x,q.y), (q.x+q.y)*.65);
                    float size = issued ? .56+.275*t : .78-.22*t;
                    float key = Band(d-size,.078);
                    float edge = Band(d-size,.031);
                    float breaks = smoothstep(.08,.14,min(q.x,q.y));
                    float pins = Band(min(q.x,q.y),.034)*Band(max(q.x,q.y)-size,.127);
                    float rim = Band(d - size + .085,.009) * breaks;
                    return Foil(edge * (.42+.58*breaks) + rim*.65, pins*.93, .69*key, fade*envelope);
                }

                // Shutter: individually staggered paper strips register, then tear away
                // towards the ground. All phases come from world snapshots, never _Time.
                float column = floor((p.x+1)*12);
                float seed = frac(column*.61803399 + .3);
                float space = abs(frac((p.x+1)*12)-.5);
                float ribbons = 1-smoothstep(.29,.50,space);
                float limit = 1-smoothstep(.64,.79,q.x);
                float bounds = limit * (1-smoothstep(.74,.97,q.y));
                float scan = issued ? .97-2.23*saturate(t*1.41) : -.76+1.53*t;
                float height = scan + (seed-.5)*.32;
                float blade = Band(p.y - scan,.036) * (1-smoothstep(.75,.99,q.x));
                float flake = Band(p.y - height, .028+seed*.18) * ribbons * bounds;
                float edge = Band(q.x - .73, .013) * (1-smoothstep(.65,.94,q.y));
                float teeth = Band(q.y - .71,.025)*Band(q.x-.62,.12);
                float shutter = (1-smoothstep(height-.09,height+.05,p.y))*bounds*ribbons;
                float carbon = issued ? (.20+.54*shutter) * bounds : shutter*.26;
                float tail = issued ? 1-smoothstep(.17,.55,t) : .53;
                float foil = edge*.75+teeth+.90*flake+shutter*tail*(.10+seed*.15);
                return Foil(foil, blade * .79 + flake*.33, carbon + edge*.32, fade*envelope);
            }
            ENDHLSL
        }
    }
}
