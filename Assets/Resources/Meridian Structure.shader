Shader "OVERTIME/Meridian Structure"
{
    Properties
    {
        _Extent ("Room: half width, height, depth, time of day", Vector) = (9,7.4,24,0)
        _Shade ("Contact occlusion", 2D) = "white" {}
        _Signal ("Signal level", Float) = 1
        [HideInInspector] _AnnexNight ("Records Annex / route lighting", Range(0,1)) = 0
        [HideInInspector] _Directorate ("Room-space lighting", Float) = 0
        [HideInInspector] _SideVista ("Exterior sign, plane, skyline offset", Vector) = (0,0,0,0)
        [HideInInspector] _Apertures ("Glazed bays", Float) = 0
        [HideInInspector] _Lantern ("Incident angle and bay count", Vector) = (1,.52,5,0)
        [HideInInspector] _Aggregate ("Casting texture", 2D) = "gray" {}
        _Wing ("Department", Float) = 0
        _DeckProfile ("Architecture deck treatment", Float) = 0
        _Clock ("Recorded seconds", Float) = 0
        _Incident ("Transfer badge", Color) = (0.25,0.84,0.9,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Meridian"
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Extent;
                float4 _Incident;
                float4 _SideVista;
                float _Signal;
                float _Directorate;
                float _Apertures;
                float4 _Lantern;
                float _Wing;
                float _DeckProfile;
                float _Clock;
                float _AnnexNight;
            CBUFFER_END
            TEXTURE2D(_Shade);
            SAMPLER(sampler_Shade);
            TEXTURE2D(_Aggregate);
            SAMPLER(sampler_Aggregate);

            struct Attributes
            {
                float3 pos : POSITION;
                float3 normal : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 pos : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 eye : TEXCOORD2;
                half4 color : COLOR;
                float2 uv : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.clip = TransformObjectToHClip(v.pos);
                o.pos = v.pos;
                o.normal = v.normal;
                o.eye = TransformWorldToObject(GetCameraPositionWS()) - v.pos;
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            float Rand(float n)
            {
                return frac(sin(n * 0.1728 + 27.1) * 4613.584);
            }

            // Layers are sampled along the eye ray, not glued to the glass.
            half3 City(float3 p, float3 view, float3 toEye)
            {
                float2 r = -view.zy / max(abs(view.x), 0.045);
                float2 origin = p.zy;
                if (abs(_SideVista.x) > .5)
                {
                    // Fixed facade and layered distances across staggered wall bays. Start at the
                    // real eye so even a grazing clamp cannot re-anchor the layers on the glass.
                    float3 camera = p + toEye;
                    origin = camera.zy + r * (_SideVista.y - _SideVista.x*camera.x);
                    origin.x += _SideVista.z;
                }
                float y = saturate(0.33 - view.y * 1.6);
                half3 sky = lerp(half3(1.0,0.796,0.537), half3(0.196,0.448,0.587), y);
                half3 dawn = lerp(half3(1.85,1.08,0.61), half3(0.447,0.583,0.72), y);
                half3 c = lerp(sky, dawn, saturate(_Extent.w));
                float dusk = saturate(-_Extent.w);
                // A broad wash in the suspended evening. The office wing is close to midnight.
                float band = smoothstep(.0,.2,y) * (1.0-smoothstep(.24,.8,y));
                c = lerp(c,half3(1.31,.66,.37),band*saturate(_Extent.w)*.46);
                c = lerp(c, half3(.062,.177,.30) * (1.0-y*.81), dusk);
                float sun = length(float2(-view.z - .53,view.y+.135));
                c += half3(1.4,.74,.28)*(1.0-dusk)*(.13/(sun+.073)+1.2*(1-smoothstep(.04,.044,sun)));
                [unroll] for(int i=0;i<4;i++)
                {
                    float d = 92 - i * 26;
                    float2 xy = (origin + float2(0, -_Extent.y*.62) + r*d) / (13.5 - i*1.6);
                    xy.x += 8.0*i + _Extent.x*3;
                    float u = floor(xy.x);
                    float seed = Rand(u + 10*i + 78);
                    float x = frac(xy.x);
                    float h = (seed-.28) * 2.4 - i*.19;
                    float width = .20+.26*Rand(u + i*117.0);
                    float dx = abs(x-.48);
                    float roof = h + .038 * step(dx,.55*width) + .23 * step(dx,.012) * step(.56,seed);
                    float tower = step(xy.y,roof) * step(dx,width);
                    half3 baseTone = lerp(half3(.39,.55,.62),half3(.035,.081,.109),i/3.0);
                    baseTone *= 1.05 - step(.55,x)*.39 - dusk*.47;
                    float2 facade = float2(x*19,xy.y*8);
                    float strips = step(frac(facade.y),.23) * step(frac(facade.x),.65);
                    strips *= step(.31, Rand(floor(facade.x)+50*floor(facade.y)+u*99));
                    strips *= saturate(1.25 - max(fwidth(facade.x),fwidth(facade.y)) * 1.15);
                    baseTone += half3(.46,.51,.47) * strips * (.15+.9*dusk);
                    baseTone += step(h-.02,xy.y)*step(xy.y,h)*half3(.34,.24,.14);
                    c = lerp(c,baseTone,tower*(.58+i*.12));
                }
                // The distant guide rail is stationary; trains are recorded-time geometry.
                float2 deck = origin + r*21.0;
                float corridor = abs(deck.y - 1.22);
                float aa = max(.021,fwidth(deck.y));
                float railEdge = 1.0-smoothstep(.025,.025+aa,abs(corridor-.20));
                c += half3(.16,.19,.20)*railEdge*.62;
                c += half3(.43,.32,.22)*exp(-abs(deck.y-1.22)*1.7)*.076;
                float reflection = pow(1-saturate(abs(view.x)),3);
                if(_SideVista.w>.5){
                    half luminance=dot(c,half3(.2126,.7152,.0722));
                    c=lerp(c,luminance*half3(.77,.94,1.12)+half3(.065,.092,.13),.92);
                }
                return c * (1.04-reflection*.42) + half3(.061,.098,.103)*reflection;
            }

            float Grid(float2 uv, float width)
            {
                float2 d = abs(frac(uv+.5)-.5);
                float2 aa = max(fwidth(uv),.00003);
                float2 edges = saturate((width-d)/aa+.5) * saturate(1.2-aa*5);
                return max(edges.x,edges.y);
            }

            float Foundry(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_Aggregate,sampler_Aggregate,uv).r - .50;
            }

            float OpenBay(float bay)
            {
                return floor(frac(_Apertures*exp2(-floor(max(0,bay))-1.0))*2);
            }

            // In-scatter inside two finite shafts. Integrate along the sightline to the
            // visible surface, not over the weapon or HUD. The fine dust follows the same
            // timeline cursor as the tower clock rather than unscaled renderer time.
            half3 CutLight(float3 p, float3 view, float path)
            {
                float pitch = _Extent.z/max(1,_Lantern.z);
                float rate = view.z-view.x*_Lantern.x*_Lantern.y;
                float scale = (rate<0 ? -1.0 : 1.0)/max(.18,abs(rate));
                float a = p.z + (_Extent.x-p.x*_Lantern.x)*_Lantern.y;
                float film = 0;
                [unroll] for (int k=0;k<2;k++)
                {
                    float station = floor(_Lantern.z*(.32+k*.34));
                    float t = ((station+.5)*pitch-a)*scale;
                    float3 at = p+view*t;
                    float span = _Extent.x - at.x*_Lantern.x;
                    float beamY = at.y + span*.56;
                    float feather = smoothstep(0,.82,min(t,path-t))*smoothstep(.15,.55,abs(rate));
                    float lengthwise = smoothstep(.01,.31,span)*(1-smoothstep(.55,1.1,span/_Extent.x));
                    float field = 1-smoothstep(.02,.24,abs(beamY/_Extent.y-.66));
                    float motes = Foundry(float2(at.x,at.y)*.055+float2(.004,.002)*_Clock);
                    film += OpenBay(station)*feather*lengthwise*field*(.86+.25*motes);
                }
                return film*lerp(half3(.060,.045,.028),half3(.018,.038,.057),saturate(-_Extent.w));
            }

            // Steel and board-formed stone have different marks, not the same pattern
            // under a different tint. All sampling is in metres, including on the ceiling.
            half3 DirectorateFinish(float3 p, float3 n, float3 v, half3 tint, bool floorSurface)
            {
                float w = _Extent.x, h = _Extent.y, l = _Extent.z;
                float night = saturate(-_Extent.w);
                float annex = step(1.5,_DeckProfile);
                float lounge = _Lantern.w;
                float side = _Lantern.x, rake = _Lantern.y;
                float2 along = abs(n.y)>.68 ? p.xz : (abs(n.x)>.68 ? p.zy : p.xy);
                float medium = Foundry(along*.089);
                float stone = Foundry(along*.37);
                float grain = Foundry(along*1.22);
                float flow = Foundry(along*float2(.47,.0088));
                float bleed = Foundry(along*float2(.045,.013));
                float wear = saturate(.47+.79*bleed+.38*medium+.28*stone);
                float3 d = normalize(float3(side,.56,rake));
                float loft = saturate(p.y/h);
                float depth = l-p.z;
                float edge = min(w-abs(p.x), min(p.z,depth));
                float2 uv = float2(p.x/(2*w)+.5,p.z/l);
                float2 occ = SAMPLE_TEXTURE2D(_Shade,sampler_Shade,uv).rg;
                float pitch = l/max(1,_Lantern.z);
                float angle = min(w-p.x*side,(h-p.y)*1.785714);
                float zRay = p.z + angle*rake;
                float bay = abs(frac(zRay/pitch)-.5);
                float aa = max(.009,fwidth(zRay)/pitch);
                float fins = abs(frac(zRay*3/pitch)-.5);
                float shutters = (1-smoothstep(.355-aa,.425+aa,bay)) * (1-.81*smoothstep(.335,.47+aa,fins));
                float highKey = step((h-p.y)*1.785714,w-p.x*side);
                float aperture = lerp(OpenBay(zRay/pitch),.57,highKey);
                float beam = aperture * shutters * smoothstep(.015,.37,angle) *
                    smoothstep(.1,2.1,min(zRay,l-zRay));
                float shade = lerp(occ.g,1,smoothstep(.035,.36,p.y));
                float direct = (.045+beam*.955)*shade;
                // The crossed-window light, red issuing desk and cool white tools are
                // distinct sources. Objects retain some bounced colour on their dark side.
                half3 daylight = lerp(half3(1.17,.92,.72),half3(.60,.82,1.04),night);
                daylight = lerp(daylight,half3(.96,.72,.44),lounge);
                half3 field = lerp(half3(1.0,.045,.013),half3(.95,.205,.048),annex);
                float across = abs(abs(p.x)-w*.53);
                float zPulse = (frac(p.z/pitch)-.5)*pitch;
                float lightX = exp2(-across*across*.16);
                float lightZ = exp2(-zPulse*zPulse*.32);
                float emit = .17+.83*lightZ;
                float lamps = lightX*emit;
                float sun = saturate(dot(n,d));
                float diffuse = .18+.27*saturate(n.y*.48-.39*n.z+.17*n.x+.39);
                float grad = lerp(.55,1,smoothstep(-.25,1.7,p.y));
                float lampFace = saturate(.68+n.y*.32);
                half3 indirect = lerp(half3(.75,.85,.98),half3(.61,.79,.94),night);
                half3 key = indirect*diffuse*grad + daylight*((.12+sun*1.44)*direct)
                    + half3(.61,.79,.83)*(lamps*(.35+.25*loft)*lampFace);
                float issued = exp2(-abs(p.x+3.26)*.48 - abs(depth-1)*.84);
                float cold = exp2(-abs(p.x-3.26)*.62 - abs(depth-1)*.63);
                key += (field*(issued*1.5)+half3(.39,.75,.81)*cold)*(.52+.48*grad);
                float fresnel = pow(1-saturate(dot(n,v)),3);
                float3 refl = reflect(-v,n);
                float shine = pow(saturate(dot(refl,d)),34);
                half3 c;
                if (floorSurface)
                {
                    float2 tile = p.xz / float2(1.72,2.88);
                    float joint = Grid(tile,.005);
                    float2 cell = floor(tile);
                    float cast = Rand(cell.x*37+cell.y*11);
                    float3 albedo = tint*(.63+.27*cast+.17*stone+.28*medium+.27*grain);
                    float superstructure = saturate(.53+.33*shade+.14*lamps);
                    c = albedo*(key+indirect*.19)*superstructure;
                    // Project a reflected ray onto the light rails and the end wall.
                    // Rough patches break long highlights, but marks on the floor stay fixed.
                    float toRoof = h / max(.035,refl.y);
                    float2 roof = p.xz + refl.xz*toRoof;
                    float distortion = (medium*.51+stone*.21+grain*.14)*(.43+wear);
                    float railDistance = abs(abs(roof.x+distortion)-w*.53);
                    float stripZ = abs(frac((roof.y+distortion)/pitch)-.5);
                    float realRail = smoothstep(-1.5,1.5,min(roof.y,l-roof.y));
                    float rail = exp2(-railDistance*1.96)*realRail*(1-smoothstep(.37,.53,stripZ));
                    float toEnd = depth/max(.035,refl.z);
                    float gateX = p.x + refl.x*toEnd + distortion*.54;
                    float gateY = refl.y*toEnd;
                    float endMask = (1-smoothstep(3.1,4.7,gateY))*step(.035,refl.z);
                    float gate = endMask*exp2(-abs(abs(gateX)-2.54)*3.25);
                    float wash = (1-smoothstep(h*.43,h+.9,gateY))*step(.04,refl.z)
                        *exp2(-abs(gateX+4.14)*.68);
                    float wallT = (w-sign(refl.x)*p.x)/max(.04,abs(refl.x));
                    float wallZ = p.z+wallT*refl.z+distortion;
                    float wallY = wallT*refl.y;
                    float panes = smoothstep(.65,1.5,wallY)*(1-smoothstep(.61*h,h,wallY))
                        *smoothstep(.2,2.1,min(wallZ,l-wallZ))
                        *(1-smoothstep(.32,.54,abs(frac(wallZ/pitch)-.5)));
                    float polish = (.10+.90*wear)*(.18+.82*fresnel);
                    half3 spec = half3(.56,.75,.87)*rail*.54 + daylight*panes*.19 +
                        field*wash*.48 + _Incident.rgb * gate*.78;
                    c += spec*polish + daylight*(shine*direct*.34);
                    c *= occ.r*(1-.64*joint)*lerp(.35,1,smoothstep(-.01,1.33,edge));
                    // A honey-toned woven runner in the optional lounge, not a combat cue.
                    float runner = lounge*(1-smoothstep(1.23,1.26,abs(p.x)));
                    c = lerp(c,half3(.136,.032,.018)*(.88+.32*flow+.39*grain)*(.44+.83*key),runner);
                }
                else
                {
                    float2 slab = along/float2(1.47,1.08);
                    float panel = Grid(slab,.0065);
                    float2 stud = frac(slab)-.5;
                    float studD = length((abs(stud)-.368)*float2(1.47,1.08));
                    float hole = 1-smoothstep(.012,.025+min(.025,fwidth(studD)),studD);
                    float casting = Rand(dot(floor(slab),float2(39.2,6.1)));
                    float lightness = dot(tint,half3(.26,.65,.09));
                    float porous = saturate((lightness-.078)*4.5)*(1-saturate(abs(n.y)));
                    float occlusion = 1-porous*(.29*panel+.65*hole);
                    float crust = .89+flow*.22+medium*.21+bleed*.23+grain*.36+stone*.27;
                    crust += porous*(.16*(casting-.5)+.22*flow-.24*panel);
                    float runoff = 1-saturate((-flow-.1)*1.75)*(.20+.20*wear)*(1-abs(n.y));
                    float baseEdge = .68+.32*smoothstep(.03,1.06,p.y);
                    c = tint * key * max(.34,crust) * occlusion * runoff * baseEdge;
                    c += half3(.032,.044,.055)*fresnel*(.32+wear) + daylight*shine*direct*.071;
                    c += half3(.003,.005,.006)*(.5+wear);
                    // Fill from the slit luminaires above the issue elevator and at the skirting.
                    float foot = exp2(-abs(p.y-.23)*3.23-abs(w-abs(p.x))*1.77);
                    c += half3(.13,.21,.23)*foot*(.28+lightZ*.62);
                    float panels = exp2(-abs(depth-.44)*2.87);
                    float wallWash = panels * smoothstep(.21,.89,loft);
                    c += (tint*1.37 + .026)*wallWash*lerp(half3(1,.43,.21),half3(.67,.83,.88),step(0,p.x));
                    c += field*issued*.042;
                }
                return c;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 p = i.pos;
                half3 n = normalize(i.normal);
                half3 v = normalize(i.eye);
                float mode = i.uv.x;
                half3 tint = SRGBToLinear(i.color.rgb);
                half3 c;
                if(mode > 2.5 && mode < 3.5)
                {
                    c = City(p,v,i.eye);
                    if (_Directorate > .5)
                    {
                        float night = saturate(-_Extent.w);
                        float2 pane = float2(p.z,p.y);
                        float residue = Foundry(pane*float2(.16,.047))+Foundry(pane*float2(.89,.014))*.4;
                        half3 plate = lerp(half3(.52,.57,.62),half3(.47,.65,.78),night);
                        c = c*plate*(.82+.23*residue)+half3(.019,.032,.045);
                    }
                }
                else if (mode > .5 && mode < 1.5)
                {
                    c = tint * i.uv.y * _Signal;
                }
                else if (mode > 3.5)
                {
                    c = _Incident.rgb * i.uv.y;
                }
                else if (_Directorate > .5)
                {
                    c = DirectorateFinish(p,n,v,tint,mode>1.5);
                }
                else
                {
                    float edge = min(_Extent.x-abs(p.x), min(p.z,_Extent.z-p.z));
                    float down = smoothstep(-.24,2.1,p.y);
                    float overhead = saturate((_Extent.y - p.y)*.65);
                    float loft = saturate(p.y/_Extent.y);
                    float rib = .5+.5*cos(p.z*1.31);
                    float bounce = .43 + .26*down+.14*overhead - .12*loft;
                    float wrap = dot(n, normalize(float3(-.69,.75,.32)));
                    half3 ambient = lerp(half3(.61,.72,.90),half3(1.04,.98,.89),saturate(wrap*.9+.36));
                    half3 key = ambient * (bounce+.23*wrap + .07*rib);
                    float grazed = 1.0 - saturate(dot(n,v));
                    float shine = grazed*grazed*grazed;
                    float spec = pow(saturate(dot(reflect(-v,n), normalize(float3(-.41,.7,.42)))),24);
                    c = tint * key + (.025*shine+.082*spec)*half3(.78,.93,1);
                    float linearBand = p.z * .78 + p.x*.37 - p.y*.59;
                    float shafts = smoothstep(.04,.30,cos(linearBand));
                    float night = saturate(-_Extent.w);
                    c *= lerp(half3(1,1,1),half3(.38,.54,.76),night);
                    float baseBounce = pow(1.0-saturate(p.y/_Extent.y),4.0);
                    c += tint*half3(.074,.178,.209)*baseBounce*night;
                    c *= .80+.22*shafts+.09*loft;
                    c += tint*half3(.32,.205,.072)*saturate(.26+_Extent.w)*shafts*saturate(.42-p.x*.08);
                    if (mode > 1.5)
                    {
                        float2 uv = float2(p.x/(_Extent.x*2)+.5,p.z/_Extent.z);
                        float contact = SAMPLE_TEXTURE2D(_Shade,sampler_Shade,uv).r;
                        float2 tile = p.xz / float2(2.4, 3.2);
                        float joint = Grid(tile, .0052);
                        float variation = Rand(floor(tile.x)*15+floor(tile.y)*1.13);
                        float3 reflected = reflect(-v,n);
                        float2 at = p.xz + reflected.xz * (min(_Extent.y,8.0)/max(.09,reflected.y));
                        float rail = max(0,1.0-abs(abs(at.x)-_Extent.x*.53)*.39);
                        float windows = smoothstep(0,.63,abs(reflected.x)) * (.68+.32*cos(p.z*2.35+p.x*1.07));
                        float pool = .85+.15*cos((p.x+p.z*.56)*1.44);
                        float sunlight = smoothstep(.5,.53,frac((p.z+.44*p.x)*.19)) * (1-smoothstep(.92,.95,frac((p.z+.44*p.x)*.19)));
                        c = tint * (.68 + variation*.095 + .15*rib + .12*pool)
                            + (half3(.116,.136,.14)*(shine+.29)*rail*rail + windows*half3(.074,.10,.118)
                            + half3(.051,.031,.014)*sunlight*saturate(1.0+_Extent.w)*saturate(-p.x*.1+.28));
                        float day = saturate(.48 + _Extent.w*.60);
                        float2 delta = float2(p.x,p.z-.47*_Extent.z);
                        float radial = length(delta)/max(1,_Extent.x*.66);
                        float shade = .48+.52*smoothstep(-1.5,1.8,p.x*.31-p.z*.17+1.4);
                        // A tall atrium throws the shape of its overhead drum onto the floor;
                        // the perimeter is lit through slatted shutters rather than uniform fill.
                        if (_Wing == 1.0 || _Wing == 5.0)
                        {
                            half keyLight = 1.0-smoothstep(.90,1.12,radial);
                            half halo = 1.0-smoothstep(.005,.063,abs(radial-.89));
                            c *= .69;
                            c += half3(.186,.255,.274)*(keyLight+.54*halo);
                        }
                        else
                        {
                            float gate = smoothstep(-.49,-.07,cos((p.z+p.x*.50)*1.017));
                            half3 shafts = lerp(half3(.026,.093,.15),half3(.43,.27,.118),day);
                            if (_Wing == 6.0) shafts = half3(.166,.059,.199);
                            if (_Wing == 2.0) shafts = half3(.048,.183,.24);
                            c *= .64+.23*shade+.08*day;
                            c += shafts*(.088+.68*gate)*saturate(.46-p.x*.095);
                        }
                        c *= lerp(.48,1.0,smoothstep(-.1,1.45,edge)) * contact * (1-.47*joint);
                        c *= lerp(half3(1,1,1),half3(.47,.68,.83),night);
                        if (_Wing == 6.0) c += half3(.089,.019,.136)*pow(abs(p.x)/_Extent.x,3.0)*contact;
                    }
                }
                // These illumination shapes belong to the architecture bake, not to
                // characters or FX; neutral materials (profile zero) keep legacy color.
                if (_Directorate < .5 && _DeckProfile > 0.5 && (mode <= .5 || (mode >= 1.5 && mode <= 2.5)))
                {
                    if (_DeckProfile < 1.5)
                    {
                        float indirect = smoothstep(-.35,.55,n.y+n.x*.42);
                        c = c*half3(1.10,1.036,.935) + tint*half3(.104,.078,.042)*(.32+.68*indirect);
                    }
                    else
                    {
                        float axial = frac(p.z / max(4.2,_Extent.z*.238)-.15)-.5;
                        float aisle = 1.0-saturate(abs(p.x)/max(1,_Extent.x*.83));
                        float vignette = 1.0-smoothstep(.16,1.0,length(float2(axial*2.9,(1.0-aisle)*.88)));
                        float ceilingScatter = smoothstep(.26,.94,p.y/max(1,_Extent.y));
                        float bodyLight = max(vignette,ceilingScatter*.48);
                        c *= lerp(half3(.51,.64,.79),half3(1.04,1.055,1.10),bodyLight);
                        c += tint*half3(.042,.059,.068)*vignette*(.37+.63*max(0,n.y));
                        // Very broad wavelength falloff; leave diffuse daylight only at the glazed ends.
                        c += tint * half3(.062,.039,.023)*smoothstep(.78,.99,p.z/max(1,_Extent.z))*(.33+.67*saturate(n.x+.18));
                        float density = dot(c,half3(.241,.691,.068));
                        float3 archival = density*lerp(half3(.97,.85,1.08),half3(.86,1.01,1.02),bodyLight);
                        c = lerp(c,archival,mode>1.5?.62:.51);
                        if (mode>1.5) c *= .72 + .31*bodyLight;
                    }
                }
                float haze = saturate((length(i.eye)-6.5)*.003);
                if (_Directorate > .5)
                {
                    half3 air = _DeckProfile > 1.5 ? half3(.095,.154,.20) : half3(.153,.169,.177);
                    c = lerp(c,air,min(.22,haze*1.67)) + CutLight(p,v,length(i.eye));
                }
                else c = lerp(c,half3(.20,.29,.34),haze);
                // Only Annexe architecture receives this grade; never touch characters, the HUD,
                // or the procedural door interlocks. Short pools of blue break the graphite, not a screen tint.
                if (_AnnexNight > .001 && _Directorate > .5 && mode < 3.5)
                {
                    bool deck = mode >= 1.5 && mode <= 2.5;
                    if (mode > .5 && mode < 1.5)
                    {
                        // Cyan path lamps stay readable; the white ceiling strips subside.
                        half neutral = smoothstep(.60,.86,min(tint.r,min(tint.g,tint.b)));
                        c = lerp(c,c*half3(.33,.51,.68),_AnnexNight*neutral*.90);
                    }
                    else
                    {
                        half luma = dot(c,half3(.2126,.7152,.0722));
                        half3 nightSteel = lerp(c,luma*half3(.68,.86,1.14),.68);
                        nightSteel *= deck ? .54 : .40;
                        float lengthPhase = p.z / max(4.5, _Extent.z/max(4.0,_Lantern.z));
                        float bay = abs(frac(lengthPhase+.16)-.5);
                        float beamZ = exp2(-bay*bay*19.0);
                        float wallX = saturate((abs(p.x)/max(.4,_Extent.x)-.40)*1.62);
                        float height = saturate(p.y/max(1.0,_Extent.y));
                        float upper = smoothstep(.32,.68,height);
                        float facing = .35+.65*abs(n.y);
                        float pool = beamZ * (deck ? wallX*.51 : wallX*upper*facing);
                        float passage = exp2(-abs(_Extent.z-p.z)*.92-abs(p.x-2.46)*.58)
                            + exp2(-abs(_Extent.z-p.z)*.92-abs(p.x+2.46)*.58);
                        nightSteel += half3(.0028,.0048,.0090)*(.70+.30*facing);
                        nightSteel += half3(.015,.062,.105)*pool+half3(.010,.060,.094)*passage*.51;
                        c = lerp(c,nightSteel,_AnnexNight);
                    }
                }
                #if defined(UNITY_COLORSPACE_GAMMA)
                    c = LinearToSRGB(c);
                #endif
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}

