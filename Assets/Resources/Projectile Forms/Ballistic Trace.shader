Shader "MERIDIAN/Ballistic Trace"
{
    Properties
    {
        _Tint ("Flight Color", Vector) = (1,0.75,0.016,1)
        _Wake ("Temporal Wake", Range(0, 1)) = 0
        [HideInInspector] _FlightStyle ("Family, ally, quiet, direction", Vector) = (0,1,0,0)
        [HideInInspector] _FlightAccent ("Payload colour and slot", Vector) = (1,1,1,0)
        [HideInInspector] _MagneticGuide ("Applied magnetic correction", Float) = 0
        [Toggle(_PROJECTILE_HALO)] _Halo ("Projectile Halo", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _PROJECTILE_HALO
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            half _Wake;
            half _MagneticGuide;
            float4 _FlightStyle;
            float4 _FlightAccent;
            CBUFFER_END

            struct Attributes
            {
                float4 position : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                half fade : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float grainPhase : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                #if defined(_PROJECTILE_HALO)
                    float4 center = TransformObjectToHClip(float3(0, 0, 0));
                    float worldDiameter = length(TransformObjectToWorldDir(float3(1, 0, 0), false));
                    float screenHeight = _ScaledScreenParams.y;
                    float diameterPx = worldDiameter * abs(GetViewToHClipMatrix()._m11) * screenHeight / (2 * max(0.01, abs(center.w)));
                    // Keep head-on shots readable at distance, with a cap near the camera.
                    if (_FlightStyle.x < .5)
                    {
                        diameterPx = clamp(diameterPx, 16, max(48, screenHeight * 0.082));
                    }
                    else
                    {
                        float compact = _FlightStyle.z > .5 ? .68 : 1.0;
                        float ally = _FlightStyle.y;
                        float micro = abs(_FlightStyle.x-2.0) < .25 || abs(_FlightStyle.x-9.0) < .25 ? 1 : 0;
                        float minimum = lerp(11, lerp(22,13,micro), ally) * compact;
                        float maximum = max(19, screenHeight * lerp(.057, lerp(.064,.037,micro), ally)) * compact;
                        if (ally < .5)
                        {
                            // Red chevrons, not the almost invisible end of an axial line.
                            // The shell is solid; keep the two wings clear of its centre.
                            float scatter = _Tint.a < .92 ? 1.0 : 0.0;
                            compact = _FlightStyle.z > .5 ? .82 : 1;
                            minimum = lerp(29.0, 17.0, scatter) * compact;
                            maximum = max(minimum, screenHeight * lerp(.077, .042, scatter) * compact);
                        }
                        if (abs(_FlightStyle.x - 16) < .25)
                        {
                            minimum = 10.0 * compact;
                            maximum = max(minimum, screenHeight * .074);
                        }
                        diameterPx = clamp(diameterPx * compact, minimum, maximum);
                    }
                    center.xy += (input.uv * 2 - 1) * diameterPx * center.w / _ScaledScreenParams.xy;
                    output.position = center;
                    output.fade = 1;
                    output.grainPhase = 0;
                #else
                    float3 world = TransformObjectToWorld(input.position.xyz);
                    output.position = TransformWorldToHClip(world);
                    output.grainPhase = dot(world, float3(7.2, 11.3, 4.7));
                    output.fade = input.color.a;
                #endif
                output.uv = input.uv;
                return output;
            }

            float SoftLine(float distance, float width, float feather)
            {
                return 1.0 - smoothstep(max(0.0,width-feather), width+feather, abs(distance));
            }

            // Keep the punched ribbon narrow on a close pass, even through the long glass.
            // Measure across it in pixels. Reshape the ink, not the recorded endpoints:
            // a bank, wake and rewind can never carry old pigment onto the next segment.
            float RibbonAxis(float v, float heightFraction, out float feather)
            {
                float axis = v * 2.0 - 1.0;
                float2 grad = float2(ddx(axis), ddy(axis));
                float halfSpan = max(7.0, _ScaledScreenParams.y * heightFraction * .5);
                float squeeze = max(1.0, rsqrt(max(1e-6, dot(grad,grad) * halfSpan * halfSpan)));
                feather = clamp((abs(grad.x) + abs(grad.y)) * squeeze * .60, .023, .165);
                return axis * squeeze;
            }

            // Stationary Auditor projection. Do not taper or scroll: the unbroken strand
            // stays on the marked direction as the viewer turns. Only its banks change.
            half4 AuditStrand(Varyings input)
            {
                float locked = _FlightStyle.z;
                float live = _FlightStyle.w;
                float dy;
                // The Annex keeps its copper and lilac signatures. Three simultaneous
                // ledger marks get less screen space than a single security projection.
                bool annex = _FlightStyle.x > 13.5;
                float span = annex ? lerp(.016, .031, live) : lerp(.023, .048, live);
                float y = abs(RibbonAxis(input.uv.y, span, dy));
                float farView = smoothstep(.079, .163, dy);
                float body = SoftLine(y, lerp(.41 + .10 * locked + .12 * live, .94, farView), dy);
                float core = SoftLine(y, lerp(.12 + .22 * live, .38, farView), dy);
                float key = SoftLine(y, .89, dy);
                float slot = input.uv.x * 9.0;
                float dash = SoftLine(frac(slot) - .5, .26, clamp(fwidth(slot), .016, .22));
                float bank = SoftLine(y - .70, .067, dy) * (1.0 - farView) * lerp(dash, 1.0, max(locked, live));
                half3 ink = annex ? _Tint.rgb : _Tint.rgb * half3(1.31, .46, .22);
                half3 rail = ink * (body + .66 * bank);
                half3 thread = annex ? lerp(ink * .26h, half3(.70,.68,.62), live) * core
                    : lerp(half3(.47,.13,.017), half3(1.20,.95,.67), live) * core;
                half opacity = saturate(.68 * key + .39 * body + .32 * bank);
                return half4((rail + thread) * _Tint.a, opacity * _Tint.a);
            }

            half4 HostileMark(Varyings input)
            {
                #if defined(_PROJECTILE_HALO)
                    float2 p = input.uv * 2.0 - 1.0;
                    float r = length(p);
                    float w = max(.022, fwidth(r) * .75);
                    float quiet = _FlightStyle.z;
                    // A broken diamond with a carbon keyline stays legible in lit doorways.
                    // Keep the hot white region tiny. Reduced motion retains the danger shape.
                    float shell = abs(p.x) + .82 * abs(p.y);
                    half guard = 1 - smoothstep(.43, .64, abs(p.y));
                    half wings = SoftLine(shell-.64, .090, w) * guard;
                    half key = SoftLine(shell-.64, .176, w) * guard;
                    half ember = 1.0 - smoothstep(.08, .306, r);
                    half bloom = 1.0 - smoothstep(.10, .96, r);
                    half3 flare = half3(2.45,.57,.10) * ember + half3(1,.08,.019) * bloom*bloom*.86;
                    half3 bars = half3(1.69,.122,.026) * wings;
                    half alpha = saturate(.81*ember + .46*bloom + .93*key);
                    return half4((flare+bars) * _Tint.a * lerp(1, .68, quiet), alpha * lerp(1,.84,quiet));
                #else
                    float x = saturate(input.uv.x);
                    float dy;
                    float y = RibbonAxis(input.uv.y, _Tint.a < .92 ? .034 : .052, dy);
                    float sy = abs(y);
                    float ghost = step(.5,abs(_FlightStyle.w));
                    float xy = lerp(1,-1,step(_FlightStyle.w,-.5));
                    float dx = max(.008,min(.15,fwidth(x)*.68));
                    float taper = lerp(1.0,.36,x);
                    float hair = SoftLine(y, .14*taper, dy);
                    float veil = SoftLine(y, .46*taper, .32);
                    // The ivory core is nested in an orange-red strip edged with dark
                    // carbon. Reverse/slow retain allegiance; the chevrons reverse in place.
                    float lane = SoftLine(y,.32*taper,dy);
                    float trim = SoftLine(y,.72*taper,dy);
                    // Carry the head's two carbon-backed chevrons into the shoulder.
                    // Subpixel wakes merge back into a single, uninterrupted hot filament.
                    float notch = 1.0 - smoothstep(.055,.15,dy);
                    float stamps = SoftLine(frac(x*3.35+xy*sy*.36)-.5,.29,dx);
                    float latch = SoftLine(sy-.56*taper,.080,dy) * (1-smoothstep(.07,.82,x));
                    latch *= lerp(1.0, stamps, notch);
                    float cut = SoftLine(frac(x*4.6+xy*sy*.67)-.5,.23,dx) * ghost;
                    float weight = smoothstep(0,.047,x) * pow(saturate(input.fade),.55);
                    half3 streak = half3(2.18,.82,.29) * hair + half3(1.28,.062,.015)*lane;
                    streak += half3(1.6,.18,.04) * (latch + .40*veil + cut * trim * .48);
                    return half4(streak * weight * _Tint.a, saturate(.75*trim+.34*lane+.31*veil)*weight);
                #endif
            }

            half4 KeyedHalo(Varyings input)
            {
                float2 p = input.uv * 2.0 - 1.0;
                float r = length(p);
                float w = max(.022, fwidth(r) * .75);
                float family = _FlightStyle.x;
                float axle = _FlightStyle.y;
                float quiet = _FlightStyle.z;
                half heart = 1.0 - smoothstep(.075, .30, r);
                half falloff = 1.0 - smoothstep(.16, 1.0, r);
                half stop = 0;
                if (family < 1.5)
                {
                    float hex = max(abs(p.x) * .866 + abs(p.y) * .5, abs(p.y));
                    stop = SoftLine(hex-.60,.062,w) * smoothstep(.06,.22,abs(p.x));
                }
                else if (family < 2.5)
                {
                    float tri = max(abs(p.x) * .866 - p.y * .5, p.y);
                    stop = SoftLine(tri-.40,.060,w)*(1-smoothstep(.57,.84,r));
                }
                else if (family < 3.5)
                {
                    stop = SoftLine(r-.51,.072,w) * smoothstep(.15,.55,abs(p.x - p.y));
                }
                else if (family > 3.5 && family < 4.5)
                {
                    stop = SoftLine(abs(p.x)-.36,.047,w) * (1.0-smoothstep(.15,.64,abs(p.y)));
                }
                else if (family > 4.5 && family < 5.5)
                {
                    stop = SoftLine(length(p*float2(.85,1.43))-.58,.057,w) * smoothstep(.10,.39,abs(p.x));
                }
                else if (family > 5.5 && family < 6.5)
                {
                    stop = SoftLine(max(abs(p.x+p.y),abs(p.x-p.y))-.53,.041,w)*(1.0-smoothstep(.29,.64,r));
                }
                else if (family < 7.5)
                {
                    stop = SoftLine(abs(p.y)+abs(p.x)-.62,.057,w)*smoothstep(.26,.55,abs(p.y));
                }
                else if (family < 8.5)
                {
                    stop = SoftLine(max(abs(p.x),abs(p.y))-.46,.08,w) * smoothstep(.10,.31,min(abs(p.x),abs(p.y)));
                }
                else if (family < 9.5)
                {
                    stop = SoftLine(r-.51,.08,w) * .54;
                }
                else if (family < 10.5)
                {
                    float crosscut = min(abs(p.x),abs(p.y));
                    stop = SoftLine(crosscut,.054,w) * (1-smoothstep(.51,.89,r)) + .66*SoftLine(r-.45,.045,w);
                }
                else if (family < 11.5)
                {
                    stop = SoftLine(r-.54,.093,w) + .62*SoftLine(r-.76,.041,w);
                }
                else
                {
                    stop = SoftLine(r-.53,.071,w) * smoothstep(.1,.40,abs(p.x+p.y));
                }
                half coloured = falloff * falloff * .39h + stop * lerp(.32h,.78h,axle);
                half3 ink = _Tint.rgb;
                half3 element = lerp(ink, _FlightAccent.rgb, step(.5,_FlightAccent.w) * axle * .65);
                half3 whitecap = lerp(ink, half3(1,.94,.83), lerp(.27h,.52h,axle));
                half3 result = whitecap * heart * lerp(.97h,1.30h,axle) + lerp(ink,element,saturate(stop)) * coloured;
                half opacity = saturate(heart*.80h+coloured*.84h);
                // Etched graphite under the family stamp, not a fully white bloom.
                float keyline = saturate(stop*.8 + SoftLine(r-.39,.12,w)*.58)*axle;
                opacity = max(opacity, keyline*.76);
                result += (whitecap*heart*.38h + stop*element*.36h) * axle;
                if (abs(family-15.0)<.25)
                {
                    float jacket = SoftLine(r-.42,.16,w);
                    result = half3(2.42,1.34,.40)*heart + ink*(.73*jacket+.3*falloff*falloff);
                    opacity = saturate(.80*heart+.75*jacket+.26*falloff);
                }
                return half4(result * (_Tint.a * lerp(1.0h,.58h,quiet)), opacity * lerp(1.0h,.7h,quiet));
            }

            half4 MagneticTrim(half4 native,float x,float y,float dx,float dy,float fade)
            {
                if(_MagneticGuide<=.001 || _FlightStyle.y<.5 || _FlightStyle.y>1.5) return native;
                float trim=SoftLine(y-.44*lerp(1,.50,x),.081,dy);
                float fleck=SoftLine(frac(x*12.7+y*.34)-.5,.15,dx);
                float amount=(trim*.36+fleck*SoftLine(y-.63,.112,dy)*.44)*fade*
                    (.46+.54*_MagneticGuide)*lerp(1,.67,_FlightStyle.z);
                return half4(native.rgb+half3(1.47,1.56,.28)*amount,max(native.a,amount*.79));
            }

            half4 KeyedRibbon(Varyings input)
            {
                float x = saturate(input.uv.x);
                float typ = _FlightStyle.x;
                float dy;
                bool scatter = abs(typ-2.0)<.25 || abs(typ-9.0)<.25;
                bool brass = abs(typ-15.0)<.25;
                bool rail = abs(typ-10.0)<.25;
                float y = RibbonAxis(input.uv.y, scatter ? .023 : brass || rail ? .030 : .039, dy);
                float sy = abs(y);
                float allied = _FlightStyle.y;
                float ghost = step(.5,abs(_FlightStyle.w));
                float xy = lerp(1,-1,step(_FlightStyle.w,-.5));
                float dx = max(.008,min(.15,fwidth(x)*.68));
                float taper = lerp(1.0,.36,x);
                float hair = SoftLine(y, .14*taper, dy);
                float veil = SoftLine(y, .46*taper, .32);
                float keyed = 0;
                float split = 0;

                if (brass)
                {
                    // Weight in the shoulder, warmer shorter gold wake with a cooked tip.
                    float shell = lerp(.62,.27,x);
                    keyed = SoftLine(sy-shell,.088,dy) * (1.0-smoothstep(.35,.91,x));
                    hair = SoftLine(y,.24*taper,dy)*lerp(1.34,.62,x);
                    veil = SoftLine(y,.75*taper,.24)*lerp(1.30,.64,x);
                }
                else if (typ < 1.5)
                {
                    // Single fast blade, cut by a reflected shoulder behind the white nose.
                    keyed = SoftLine(sy-.35*taper,.055,dy) * (1.0-smoothstep(.28,.65,x));
                }
                else if (typ < 2.5)
                {
                    // Micro-impulses and scatter stay a dot and a short powder tail, not light swords.
                    float stamps = smoothstep(.35-dx,.35+dx, cos(x*20.0) * .5 + .5);
                    hair *= lerp(1.0,.69,stamps*x);
                    veil *= .62;
                    keyed = SoftLine(sy-.31*taper,.043,dy) * stamps * .48;
                }
                else if (typ < 3.5)
                {
                    float gas = .69 + .31*cos(x*9.5+input.grainPhase*.5);
                    hair *= .68;
                    veil *= .78;
                    keyed = SoftLine(sy-(.49-.26*x),.098,dy)*gas;
                }
                else if (typ < 4.5)
                {
                    // A conduit: two parallel cropped tracks, one white contact spine.
                    split = SoftLine(sy-lerp(.43,.19,x),.081,dy);
                    keyed = split * (.66+.34*SoftLine(frac(x*5+.43)-.5,.20,dx));
                    hair *= .67;
                }
                else if (typ < 5.5)
                {
                    // No need to draw a bigger disc: its outgoing wake opens into a split crescent.
                    split = SoftLine(sy-(.44+.30*x-.41*x*x),.098,dy);
                    keyed = split * (1.0-smoothstep(.69,1.0,x));
                    hair *= 1.0-smoothstep(.17,.61,x);
                    veil *= .64;
                }
                else if (typ < 6.5)
                {
                    float stamp = 1.0 - smoothstep(.27-dx,.27+dx,abs(frac(x*5.25+xy*y*.69)-.50));
                    split = SoftLine(sy-(.44-.17*x),.085,dy);
                    keyed = split*stamp;
                    hair *= lerp(.95,.55,step(.49,x));
                    veil *= .72;
                }
                else if (typ < 7.5)
                {
                    keyed = SoftLine(sy-.33*taper,.062,dy)*(1.0-x*.74);
                    hair *= .93;
                }

                else if (typ < 8.5)
                {
                    // Two cropped rectangular notches leave the fast stamp legible head-on.
                    split = SoftLine(sy-.46*taper, .072,dy);
                    keyed = split * (1-smoothstep(.47,.68,x)) * (.56 + .44*step(.23,frac(x*4.6)));
                }
                else if (typ < 9.5)
                {
                    hair *= .76;
                    veil *= .46;
                    keyed = SoftLine(sy-(.44-.34*x), .075,dy)*(1-smoothstep(.08,.38,x));
                }
                else if (typ < 10.5)
                {
                    // Suspended rails either side of a fine bright filament.
                    keyed = SoftLine(sy-(.36+.19*x), .069,dy) * (1-smoothstep(.70,1.0,x));
                    hair = SoftLine(y,.124*taper,dy)*1.75;
                    veil *= .76;
                }
                else if (typ < 11.5)
                {
                    keyed = SoftLine(sy-.41*taper,.10,dy)*(.58+.42*cos(x*28));
                    hair *= 1.12;
                }
                else
                {
                    keyed = SoftLine(sy-(.23+.36*x),.083,dy) * SoftLine(frac(x*4.25-xy*y*.48)-.5,.32,dx);
                    hair *= .61;
                    veil *= .72;
                }

                float slot = _FlightAccent.w;
                float side = SoftLine(sy-(.61-.23*x),.075,dy)*allied;
                float annotation = 0.0;
                if (slot > .5 && slot < 1.5) annotation = side*(.55+.45*cos(x*34.0));
                if (slot > 1.5 && slot < 2.5) annotation = side*(.5+.5*sin(x*18+input.grainPhase));
                if (slot > 2.5 && slot < 3.5) annotation = side;
                if (slot > 3.5 && slot < 4.5) annotation = side*SoftLine(frac(x*4.1 + y*.75)-.5,.24,dx);
                if (slot > 4.5 && slot < 5.5) annotation = SoftLine(y-.52+.41*x,.08,dy)*allied;
                if (slot > 5.5) annotation = side*SoftLine(frac(x*3.1)-.5,.19,dx);

                // Direction is recorded, not animated with wall-clock time. Reverse turns the ticks
                // back down the path. Long fades stay translucent during Bullet Time.
                float wakeBar = SoftLine(frac(x*5.1+xy*sy*.67)-.5,.13,dx);
                float wick = (1.0-smoothstep(.41,.90,sy))*wakeBar*ghost*.32;
                float fade = pow(saturate(input.fade),.72) * smoothstep(0,.046,x);
                half3 native = _Tint.rgb;
                half3 era = lerp(native, half3(.61,.70,1.0), ghost*lerp(.13,.41,allied));
                half3 shine = lerp(native, half3(1,.96,.90), allied*.55+.08);
                // Premultiplied soot around each coloured core so a pale room
                // cannot wash out the same mark read against a black stairwell.
                float keyline = SoftLine(y,.51*taper,.17) * allied;
                if (brass) shine = lerp(half3(1,.64,.22), half3(1,.91,.64), (1.0-x)*.67);
                if (rail) shine = lerp(native, half3(.99,.96,.80), .69);
                float quiet = _FlightStyle.z;
                float coreGain = brass ? lerp(1.96,1.45,quiet) : rail ? lerp(1.83,1.40,quiet) : 1.46;
                half3 hue = hair*coreGain*shine + veil*(brass ? .70 : .41)*era +
                    keyed*(brass || rail ? 1.52 : 1.29)*era + wick*era + _FlightAccent.rgb*(annotation*.62);
                half opacity = min(.94, (hair*.74+veil*.21+keyed*.68+wick*.82+annotation*.55+keyline*.59)*fade);
                return MagneticTrim(half4(hue * fade * _Tint.a, opacity),x,y,dx,dy,fade);
            }

            // Payload shapes use the existing bounded mesh. No emitter or light
            // per bullet and no time-based flicker, also when a slot is restored.
            half4 AmmoRibbon(Varyings input)
            {
                float x=saturate(input.uv.x);
                float quiet=_FlightStyle.z;
                float dy;
                bool scatter=abs(_FlightStyle.x-9)<.25 || abs(_FlightStyle.x-2)<.25;
                float y=RibbonAxis(input.uv.y,scatter?.022:.032,dy);
                float dx=max(.008,min(.15,fwidth(x)*.68));
                float core,detail,veil;
                float3 ink, tip;
                float taper=lerp(1,.38,x),slot=_FlightAccent.w;
                if(slot<1.5) // ice needle + winding fragments
                {
                    float spiral=sin(x*21.6)*.52*taper*lerp(1.0,.62,quiet);
                    float fleck=SoftLine(frac(x*12.7+y*.48)-.5,.124,dx);
                    core=SoftLine(y,.127*taper,dy);
                    detail=SoftLine(y-spiral,.081,dy)*.51+SoftLine(y+spiral,.052,dy)*(.34+.44*fleck);
                    detail+=SoftLine(abs(y)-.63*taper,.10,dy)*fleck;
                    veil=SoftLine(y,.71*taper,.32)*.37;
                    ink=float3(.28,1.22,2.52);tip=float3(.62,1.38,2.04);
                }
                else if(slot<2.5) // flame curls, coal core + contrails
                {
                    float wobble=sin(x*13.9+.9)*.39*taper*lerp(1.0,.58,quiet);
                    float stoke=SoftLine(frac(x*11.7+y*.38)-.5,.13,dx);
                    core=SoftLine(y-wobble*.23,.17*taper,dy);
                    detail=SoftLine(y-wobble,.145*taper,dy)*.52+
                        SoftLine(abs(y)-.64*taper,.107,dy)*stoke*.86;
                    veil=SoftLine(y+wobble*.71,.59*taper,.36)*.52;
                    ink=float3(2.42,.51,.092);tip=float3(2.45,1.22,.42);
                }
                else if(slot<3.5) // stasis metronome teeth, a rigid rail
                {
                    float panel=SoftLine(frac(x*8.6)-.5,.11,dx);
                    core=SoftLine(y,.094,dy);
                    detail=panel*SoftLine(y,.64*taper,dy)*.62;
                    veil=SoftLine(y,.45,.32)*.29;
                    ink=float3(1.16,.41,2.41);tip=float3(1.02,.92,1.89);
                }
                else if(slot<4.5) // arc strand and broken alternating zig-zags
                {
                    float zig=(abs(frac(x*8.3+.11)*2-1)*2-1)*.52*taper;
                    core=SoftLine(y,.096*taper,dy);
                    detail=SoftLine(y-zig,.076,dy)*(.51+.36*SoftLine(frac(x*4.85)-.5,.34,dx))+
                        SoftLine(y+zig*.68,.051,dy)*.36;
                    veil=SoftLine(y,.54*taper,.33)*.43;
                    ink=float3(.99,.33,2.74);tip=float3(.98,.77,2.34);
                }
                else if(slot<5.5) // two pink ribbons threaded through thin transit slits
                {
                    float plane=SoftLine(frac(x*5.7+y*.34)-.5,.075,dx);
                    float curve=sin(x*15.0)*.35*taper*lerp(1,.67,quiet);
                    core=SoftLine(y,.087,dy)*.53;
                    detail=(SoftLine(y-curve,.115,dy)+SoftLine(y+curve,.091,dy))*.45+
                        plane*SoftLine(y,.68*taper,dy)*.52;
                    veil=SoftLine(y,.58*taper,.40)*.31;
                    ink=float3(2.36,.34,1.56);tip=float3(2.05,.86,1.75);
                }
                else if(slot<6.5) // the solid outgoing line, plus one lagged intermittent echo
                {
                    float echo=SoftLine(frac(x*9.5)-.5,.23,dx);
                    core=SoftLine(y+.095f,.121,dy);
                    detail=SoftLine(y-.44*taper,.10,dy)*echo*.89;
                    veil=SoftLine(y,.52*taper,.37)*.32;
                    ink=float3(1.37,.75,2.56);tip=float3(1.74,1.15,2.22);
                }
                else // explosive core: chunky bright nose and wrapped pressure cones, not fire threads
                {
                    float press=SoftLine(frac(x*4.85-(y*y)*.68)-.5,.115,dx);
                    float gas=sin(x*24+.9)*.13;
                    core=SoftLine(y,.22*taper,dy)*lerp(1.24,.63,x);
                    detail=press*SoftLine(y,.54*taper,dy)*.81;
                    veil=SoftLine(y-gas,.77*taper,.36)*.48;
                    ink=float3(2.62,.31,.05);tip=float3(2.60,1.03,.22);
                }
                float sourceMask=smoothstep(.02,.16,x);
                float gain=saturate(pow(saturate(input.fade),.72)*sourceMask)*lerp(1,.70,quiet);
                half3 col=tip*core*.89+ink*(detail*.93+veil*.67);
                return MagneticTrim(half4(col*gain*_Tint.a,min(.85,(core*.71+detail*.58+veil*.54)*gain)),x,y,dx,dy,gain);
            }


            half4 Notation(Varyings input)
            {
                // Already-recorded effect marks keep their whole authored path; use an engraved
                // edge rather than lending a ring the perspective taper of a flying tracer.
                float x = saturate(input.uv.x);
                float y = abs(input.uv.y * 2.0 - 1.0);
                float dx = max(.008,min(.15,fwidth(x)*.68));
                float dy = max(.023,min(.165,fwidth(y)*.60));
                float kind = _FlightStyle.x;
                float slot = _FlightAccent.w;
                float reduced = _FlightStyle.z;
                float dash = 1.0;
                if (kind > 2.5 && kind < 3.5) dash = .72+.28*SoftLine(frac(x*5+.41)-.5,.30,dx);
                else if (kind > 3.5 && kind < 4.5) dash = .80+.20*SoftLine(frac(x*6.3)-.5,.31,dx);
                else if (kind > 4.5 && kind < 5.5) dash = .45+.55*SoftLine(frac(x*4+.27)-.5,.29,dx);
                else if (kind > 5.5 && kind < 6.5) dash = .51+.49*SoftLine(frac(x*7+.16)-.5,.24,dx);
                if (slot > 2.5 && slot < 3.5) dash = 1.0; // Square Stasis corners stay closed.
                float thread = SoftLine(y,.27,dy);
                float edge = SoftLine(y-.48,.16,dy);
                float glow = (1.0-smoothstep(.22,.96,y))*.20;
                float a = saturate(_Tint.a) * input.fade * lerp(dash,1.0,reduced*.65);
                half3 lead = lerp(_Tint.rgb, half3(.88,.96,1), slot>2.5 && slot<3.5 ? .52h : .30h);
                half3 pigment = lead*thread*.91h + _Tint.rgb*(edge*.51h + glow);
                return half4(pigment * a, min(.82,(thread*.74+edge*.37+glow)*a));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // The Auditor reads as fields of separate luminous pearls, not the chevrons on ordinary hostile fire.
                if (abs(_FlightStyle.x - 16) < .25)
                {
                    #if defined(_PROJECTILE_HALO)
                        float2 p = input.uv * 2 - 1;
                        float r = length(p);
                        half orb = 1 - smoothstep(.47, .60, r);
                        half gleam = exp2(-18 * dot(p-float2(-.12,.13), p-float2(-.12,.13)));
                        half glow = pow(saturate(1-r), 2);
                        return half4(_Tint.rgb * (orb*.83 + glow*1.35) + half3(.88,.97,1)*gleam*orb,
                                     saturate(orb + glow*.72));
                    #else
                        half thread = pow(saturate(1-abs(input.uv.y*2-1)),2) * input.fade;
                        return half4(_Tint.rgb * thread * 1.22, thread*.70);
                    #endif
                }
                if (_FlightStyle.y < .5 && abs(_FlightStyle.x - 7) < .25) return HostileMark(input);
                #if defined(_PROJECTILE_HALO)
                    if (_FlightStyle.x > .5) return KeyedHalo(input);
                    float radius = length(input.uv * 2 - 1);
                    half inner = 1 - smoothstep(0.14, 0.36, radius);
                    half glow = 1 - smoothstep(0.12, 1, radius);
                    half opacity = saturate(inner * 0.91 + glow * glow * 0.36);
                    half energy = inner * 1.65 + glow * glow * 0.66;
                    return half4(_Tint.rgb * (energy * _Tint.a), opacity);
                #else
                    if (_FlightStyle.y < .5 && abs(_FlightStyle.x - 13.5) < .75) return AuditStrand(input);
                    if (_FlightStyle.y > 1.5) return Notation(input);
                    if (_FlightStyle.x > .5 && _FlightStyle.y > .5 &&
                        _FlightAccent.w > .5 && _FlightAccent.w < 7.5) return AmmoRibbon(input);
                    if (_FlightStyle.x > .5) return KeyedRibbon(input);
                    float tail = saturate(input.uv.x);
                    float axis = input.uv.y * 2 - 1;
                    float tapered = abs(axis) / lerp(1, 0.34, tail);
                    half core = 1 - smoothstep(0.13, 0.54, tapered);
                    half glow = 1 - smoothstep(0.12, 1, tapered);
                    half fade = input.fade * smoothstep(0, 0.045, tail);

                    // The soft wake has irregular edges, with the same luminous core in both modes.
                    float phase = input.grainPhase + tail * 13;
                    float drift = (0.07 + tail * 0.23) * sin(phase);
                    float filament = 1 - smoothstep(0.12, 0.89, abs(axis - drift));
                    float broken = 0.68 + 0.22 * sin(phase * 1.7) + 0.10 * sin(phase * 3.4 + 1);
                    half wake = filament * broken * _Wake;
                    half opacity = saturate((core * 0.94 + glow * 0.32 + wake * 0.19) * fade);
                    half energy = (core * 2.2 + glow * 0.61 + wake * 0.47) * fade;
                    return half4(_Tint.rgb * (energy * _Tint.a), opacity);
                #endif
            }
            ENDHLSL
        }
    }
}
