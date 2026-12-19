using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Overtime
{
    // Single surface-ink draw; no colliders, flash lights, existing stage material changes
    // or camera-facing quads stuck to a fictitious flat floor. Dimensions are in metres.
    internal sealed class DeadAirClubLook : IDisposable
    {
        private readonly GameObject _root;
        private readonly Mesh _mesh;
        private readonly Material _material;
        private readonly MeshRenderer _renderer;
        private readonly List<Vector3> _vertices=new(6500);
        private readonly List<Color> _colors=new(6500);
        private readonly List<int> _indices=new(10000);
        private const float NearShell=.21f;
        private static readonly Color Amber=new(2.5f,.89f,.13f,1f), AmberIce=new(2.35f,1.76f,.79f,1f),
            Violet=new(1.36f,.29f,2.71f,1f), Pink=new(2.65f,.16f,1.18f,1f), Cold=new(.12f,1.16f,1.46f,1f);
        private Vector3 _center,_eye,_playerSupport;
        private float _shell;
        private DeadAirClubMap _map;
        private readonly AudioSource[] _voices=new AudioSource[3];
        private readonly AudioClip[,] _takes=new AudioClip[3,2];

        internal DeadAirClubLook(Transform parent)
        {
            _root=new GameObject("DEAD AIR / stamped club score");
            _root.transform.SetParent(parent,false);
            _mesh=new Mesh {name="Raised enamel / spherical score ink"}; _mesh.MarkDynamic();
            _root.AddComponent<MeshFilter>().sharedMesh=_mesh;
            _renderer=_root.AddComponent<MeshRenderer>();
            var shader=Resources.Load<Shader>("DeadAir/DA_ClubScore")??Shader.Find("Sprites/Default");
            _material=new Material(shader){hideFlags=HideFlags.DontSave};
            _renderer.sharedMaterial=_material; _renderer.shadowCastingMode=ShadowCastingMode.Off;_renderer.receiveShadows=false;
            string[,] names={{"BossScrapeWindup","BossScrapePass"},{"BossAmpWarning","BossAmpCommit"},{"BossShelterRise","BossShelterDrop"}};
            for(int i=0;i<3;i++)
            {
                var child=new GameObject("DJ cue / "+i);child.transform.SetParent(parent,false);
                _voices[i]=child.AddComponent<AudioSource>();var v=_voices[i];
                v.playOnAwake=false;v.spatialBlend=.55f;v.dopplerLevel=0f;v.rolloffMode=AudioRolloffMode.Linear;v.minDistance=4f;v.maxDistance=46f;
                for(int j=0;j<2;j++)_takes[i,j]=Resources.Load<AudioClip>("DeadAir/Audio/"+names[i,j]);
            }
            Clear();
        }
        internal void Cue(DeadAirThreat kind,bool launch,Vector3 source,int voice=0)
        {
            int row=kind==DeadAirThreat.NeedleSweep?0:kind==DeadAirThreat.AmpGate?1:2;
            var v=_voices[voice];v.transform.position=source;var clip=_takes[row,launch?1:0];
            if(clip!=null)v.PlayOneShot(clip,voice==0?.7f:.48f);
        }
        internal void Clear() { if(_renderer!=null)_renderer.enabled=false; }
        internal void Stop(){Clear();foreach(var v in _voices)if(v!=null)v.Stop();}
        private static Color Op(Color c,float a){c.a=Mathf.Clamp01(a);return c;}
        private Vector3 W(float x,float y,float lift=0f)=>_center+_map.Unit(x,y)*(_shell-NearShell-lift);
        private void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color)
        {
            var n=_vertices.Count;_vertices.Add(a);_vertices.Add(b);_vertices.Add(c);_vertices.Add(d);
            for(int i=0;i<4;i++)_colors.Add(color);
            _indices.Add(n);_indices.Add(n+1);_indices.Add(n+2);_indices.Add(n);_indices.Add(n+2);_indices.Add(n+3);
        }
        private void Box(float x0,float x1,float y0,float y1,Color c,float lift=0f)
        {
            // Project all four corners of each chord. No cell sinks into the shell at a pole.
            int n=Mathf.Max(1,Mathf.CeilToInt((x1-x0)/1.15f));
            int k=Mathf.Max(1,Mathf.CeilToInt((y1-y0)/1.35f));
            for(int j=0;j<k;j++){
                float lo=Mathf.Lerp(y0,y1,j/(float)k),hi=Mathf.Lerp(y0,y1,(j+1)/(float)k);
                for(int i=0;i<n;i++){
                    var l=Mathf.Lerp(x0,x1,i/(float)n);var r=Mathf.Lerp(x0,x1,(i+1)/(float)n);
                    Quad(W(l,lo,lift),W(r,lo,lift),W(r,hi,lift),W(l,hi,lift),c);
                }
            }
        }
        private void Stick(Vector3 a,Vector3 b,float width,Color c)
        {
            var side=Vector3.Cross(b-a,_eye-.5f*(a+b));
            if(side.sqrMagnitude<1e-8f) return;
            side=side.normalized*width*.5f;Quad(a-side,b-side,b+side,a+side,c);
        }
        private void Mark(float x,float y,float dx,float dy,float width,Color color,float lift=.07f)=>
            Stick(W(x,y,lift),W(x+dx,y+dy,lift),width,color);
        private void FacingChevron(float x,float y,float length,float halfWidth,float width,Color color,float lift=.055f)
        {
            var glyph=DeadAirChevron.At(_map.Unit(x,y),_playerSupport,_map.Across,
                _shell-NearShell-lift,length,halfWidth);
            if(glyph.Confidence<=0f)return;
            color.a*=glyph.Confidence;
            var tip=_center+glyph.Tip;
            Stick(_center+glyph.Left,tip,width,color);
            Stick(tip,_center+glyph.Right,width,color);
        }
        private void Tether(Vector3 from,Vector3 to,Color color,bool dashed,float size)
        {
            var d=to-from;
            if(d.sqrMagnitude<.0001f)return;
            // Start on the luminous face rather than drawing a beam through the CRT.
            from+=d.normalized*Mathf.Min(.53f,d.magnitude*.1f);
            const int n=15;
            for(int i=0;i<n;i++)
            {
                if(dashed && i%3==2)continue;
                var a=i/(float)n;var b=(i+1)/(float)n;
                var head=Vector3.Lerp(from,to,a);var tail=Vector3.Lerp(from,to,b);
                Stick(head,tail,size*3.4f,Op(color,.12f));Stick(head,tail,size,Op(color,.8f));
            }
        }

        private void Needle(in DeadAirThreatFrame f,bool warning,float q,Vector3 core)
        {
            var lo=DeadAirClubMap.StartX;var hi=_map.EndX;float w=DeadAirClubScore.NeedleHalf;float c=_map.MarkY;
            Box(lo,hi,c-w,c+w,Op(Amber,warning?.105f:.13f));
            Box(lo,lo+.16f,c-w,c+w,Op(Amber,.92f),.032f);Box(hi-.16f,hi,c-w,c+w,Op(Amber,.92f),.032f);
            for(float x=lo;x<hi;x+=1.24f)
            {
                float end=Mathf.Min(hi,x+.79f);
                Box(x,end,c-w,c-w+.085f,Op(Amber,.88f),.032f);Box(x,end,c+w-.085f,c+w,Op(Amber,.88f),.032f);
            }
            Tether(core,W(_map.BossX,c),Cold,true,.042f);
            if(warning)
            {
                for(float x=lo+1.5f;x+1f<hi;x+=4f)
                for(int lane=-2;lane<=2;lane++)
                {
                    var y=c+lane*w*.39f;
                    FacingChevron(x-.335f,y,.67f,.63f,.088f,Op(AmberIce,.82f),.07f);
                }
                return;
            }
            float p=DeadAirClubScore.NeedleX(_map,f.Age);
            float trail=Mathf.Min(hi,p+5.1f);
            float crest=DeadAirClubScore.NeedleCrestHalf;
            Box(Mathf.Max(lo,p-crest),Mathf.Min(hi,p+crest),c-w,c+w,Op(Amber,Mathf.Clamp01(q)*.95f),.068f);
            if(trail>p+crest)Box(p+crest,trail,c-w*.75f,c+w*.75f,Op(Amber,.29f*q),.061f);
            Box(Mathf.Max(lo,p-.19f),Mathf.Min(hi,p+.19f),c-w,c+w,Op(AmberIce,q),.085f);
        }

        private void Gate(in DeadAirThreatFrame f,bool warning,float q,byte survivors)
        {
            var lo=DeadAirClubMap.StartX;var hi=_map.EndX;
            for(int i=0;i<2;i++)
            {
                if((_map.Speakers & survivors & (1<<i))==0)continue;
                float cy=_map.Lane(i),w=DeadAirClubScore.GateHalf;
                var lower=Mathf.Max(-_map.BandLimit,cy-w);
                var upper=Mathf.Min(_map.BandLimit,cy+w);
                Vector3 pod=i==0?_map.PodA:_map.PodB;
                var hue=warning?Amber:Violet;var mount=W(_map.BossX,cy);
                Tether(pod,mount,hue,warning,warning?.09f:.17f);
                Box(lo,hi,lower,upper,Op(hue,warning?.09f:.27f*q));
                Box(lo,lo+.17f,lower,upper,Op(hue,.93f*q),.035f);
                Box(hi-.17f,hi,lower,upper,Op(hue,.93f*q),.035f);
                for(float x=lo;x<hi;x+=1.18f)
                {
                    var r=Mathf.Min(hi,x+(warning?.64f:1.18f));
                    Box(x,r,lower,lower+.12f,Op(hue,.86f*q),.035f);
                    Box(x,r,upper-.12f,upper,Op(hue,.86f*q),.035f);
                }
                // Paired vs single ticks correspond to their pod; not color-only.
                for(float x=lo+.55f;x+.5f<hi;x+=2.2f)
                {
                    int lines=i+1;
                    for(int j=0;j<lines;j++)
                    {
                        float u=x+j*.26f;
                        if(warning)
                        {
                            for(int y=-2;y<=2;y++)
                            {
                                float at=cy+y*w*.36f;
                                if(at-.6f<lower || at+.6f>upper)continue;
                                FacingChevron(u+.185f,at,.37f,.52f,.092f,Op(AmberIce,q*.83f),.07f);
                            }
                        }
                        else {
                            float wave=.13f*Mathf.Sin(u*.95f-f.Age*5f);
                            FacingChevron(u+(wave+.34f)*.5f,cy,.48f,Mathf.Min(cy-lower,upper-cy),
                                .105f,Op(Violet*.65f+Color.white*.35f,q),.07f);
                        }
                    }
                }
            }
        }

        private void Cells(in DeadAirThreatFrame f,bool warning,float q)
        {
            const float w=DeadAirClubScore.CellX,h=DeadAirClubScore.CellY;
            for(int i=0;i<4;i++)
            {
                var c=_map.Cell(i);var col=warning?Amber:Pink;
                var l=c.x-w;var r=c.x+w;var b=Mathf.Max(-_map.BandLimit,c.y-h);var t=Mathf.Min(_map.BandLimit,c.y+h);
                Box(l,r,b,t,Op(col,warning?.12f:.36f*q));
                Box(l,r,b,b+.11f,Op(col,q),.04f); Box(l,r,t-.11f,t,Op(col,q),.04f);
                Box(l,l+.11f,b,t,Op(col,q),.04f); Box(r-.11f,r,b,t,Op(col,q),.04f);
                if(warning) for(int k=-1;k<=1;k++) for(int j=-1;j<=1;j++) {
                    float x=c.x+k*w*.60f,y=c.y+j*h*.52f;
                    FacingChevron(x+.335f,y,.65f,1.07f,.25f,Op(Amber,.81f),.07f);
                } else for(int k=-3;k<=3;k++)
                {
                    float yy=c.y+k*h*.24f;
                    for(int j=0;j<12;j++){
                        float x0=l+.13f+(2*w-.26f)*j/12f;float dx=(2*w-.26f)/12f;
                        float rise=.32f*Mathf.Sin((x0-l)*2.5f+f.Age*6f+k);
                        float rise2=.32f*Mathf.Sin((x0+dx-l)*2.5f+f.Age*6f+k);
                        Mark(x0,yy+rise,dx,rise2-rise,.095f,Op(Pink*1.3f,q),.08f);
                    }
                }
            }
        }
        private void HighwayBand(float from,float to,float lower,float upper,Color hue,float lift=0f)
        {
            if(upper-lower<.001f || to-from<.001f)return;
            var len=to-from;
            var count=Mathf.Max(1,Mathf.CeilToInt(len/2.1f));
            var ys=Mathf.Max(1,Mathf.CeilToInt((upper-lower)/2.0f));
            for(int j=0;j<ys;j++){
                var a=Mathf.Lerp(lower,upper,j/(float)ys);var b=Mathf.Lerp(lower,upper,(j+1)/(float)ys);
                for(int i=0;i<count;i++){
                    var x=from+len*i/count;var next=from+len*(i+1f)/count;
                    Quad(W(x,a,lift),W(next,a,lift),W(next,b,lift),W(x,b,lift),hue);
                }
            }
        }

        private void HighwayRail(float cy,bool open,float beat,Color color,bool reduced)
        {
            var edge=DeadAirHighway.LongEdge(_map);
            float width=DeadAirHighway.SafeHalf;
            float drift=(!open&&!reduced)?Mathf.Repeat(beat*.38f,2.05f):0f;
            for(float x=-edge+drift;x<edge+.001f;x+=2.05f)
            {
                var clip=Mathf.Min(x+(open?2.05f:1.10f),edge);
                if(clip<=x)break;
                HighwayBand(x,clip,cy-width-.075f,cy-width+.075f,Op(color,open?.84f:.58f),.084f);
                HighwayBand(x,clip,cy+width-.075f,cy+width+.075f,Op(color,open?.84f:.58f),.084f);
                if(open && ((int)((x+edge)/2.05f))%2==0){
                    var n=Mathf.Min(edge,x+.40f);
                    HighwayBand(x,n,cy-1.06f,cy-.84f,Op(color,.29f),.085f);
                    HighwayBand(x,n,cy+.84f,cy+1.06f,Op(color,.29f),.085f);
                }
            }
            // Small stationary enamel posts bracket the real rail near the DJ and
            // initial support. They are below the console, not new reticle guides.
            for(int marker=0;marker<3;marker++)
            for(int sign=-1;sign<=1;sign+=2)
            {
                float x=marker==0?Mathf.Clamp(_map.BossX+1.5f,-edge,edge):marker==1?4f:-4f;
                float y=cy+sign*width;
                Stick(W(x,y,.10f),W(x,y,.81f),.105f,Op(color,open?.74f:.39f));
                Stick(W(x,y,.81f),W(x+.61f,y-sign*.29f,.49f),.121f,Op(color,open?.78f:.39f));
            }
        }

        private void HighwayNotches(float lo,float hi,float intensity,float beat,int kind,Color color,bool reduced)
        {
            if(hi-lo<.25f)return;
            float r=DeadAirHighway.LongEdge(_map);
            var stride=4.2f;
            var shift=reduced?0f:Mathf.Repeat(beat*1.25f,stride);
            for (float y=lo+1.10f;y<=hi-1.10f;y+=3.8f)
            {
                float phase=kind==1?.38f:kind==2?.82f:0f;
                float pole=DeadAirScoreLight.PoleFalloff(y,_map.Radius);
                for(float x=-r+shift+phase;x<r-1.08f;x+=stride)
                {
                    var pulse=DeadAirScoreLight.Pulse(beat,(x+y*.6f)*.075f,reduced);
                    if(kind==2)
                    {
                        // Paired accent and thin white enamel make the second
                        // amp and the equalizer rank readable without large tiles.
                        var c=DeadAirScoreLight.Accent(color,intensity*.86f*pole,pulse);
                        HighwayBand(x+.12f,x+.72f,y-.24f,y-.12f,c,.062f);
                        HighwayBand(x+.12f,x+.72f,y+.12f,y+.24f,c,.062f);
                    }
                    else
                    {
                        var half=kind==1?.55f:.36f;
                        var c=DeadAirScoreLight.Accent(color,intensity*MapAccent(pole),pulse);
                        FacingChevron(x+.29f,y,.58f,half,.119f,c);
                    }
                }
            }
        }

        private static float MapAccent(float polar)=>.28f+.72f*polar;

        private void ScoreEdge(float edge,float lower,float upper,bool nearLower,Color tint,float beat,float q,bool reduced)
        {
            float y=nearLower?lower+.14f:upper-.14f;
            for(float x=-edge;x<edge-.12f;x+=3.8f)
            {
                var pulse=DeadAirScoreLight.Pulse(beat,x*.040f,reduced);
                HighwayBand(x,Mathf.Min(edge,x+1.35f),y-.046f,y+.046f,
                    DeadAirScoreLight.Accent(tint,.42f*q,pulse),.089f);
            }
        }

        private void MovingLip(float center,float edge,float lower,float upper,Color tint,float q,float beat,bool reduced)
        {
            // Chromatic skirt, two narrowly separated slivers and a white-hot
            // core. Every decorative strip stays within the original hurt band.
            float from=Mathf.Max(-edge,center-DeadAirHighway.CrestHalf);
            float to=Mathf.Min(edge,center+DeadAirHighway.CrestHalf);
            if(to<=from)return;
            var pulse=DeadAirScoreLight.Pulse(beat,0f,reduced);
            HighwayBand(from,to,lower,upper,DeadAirScoreLight.Accent(tint,.108f*q,pulse),.052f);
            HighwayBand(Mathf.Max(-edge,center-.54f),Mathf.Min(edge,center+.54f),lower,upper,
                DeadAirScoreLight.Accent(tint,.29f*q,pulse),.079f);
            HighwayBand(Mathf.Max(-edge,center-.118f),Mathf.Min(edge,center+.118f),lower,upper,
                DeadAirScoreLight.Glint(tint,.90f*q,pulse),.115f);
            for(float y=lower+.85f;y+1.07f<upper;y+=3.1f)
            {
                float polar=DeadAirScoreLight.PoleFalloff(y,_map.Radius);
                var ripple=DeadAirScoreLight.Pulse(beat,y*.11f,reduced);
                HighwayBand(Mathf.Max(-edge,center+.36f),Mathf.Min(edge,center+.69f),y,y+.72f,
                    DeadAirScoreLight.Glint(tint,.72f*q*polar,ripple),.107f);
            }
        }

        private void HighwaySweep(in DeadAirThreatFrame f,bool warning,float q,float beat,bool reduced,byte mask)
        {
            var m=f.Club;
            var edge=DeadAirHighway.LongEdge(m);
            float poles=DeadAirHighway.PoleEdge(m)-.005f;
            bool gate=f.Kind==DeadAirThreat.AmpGate;
            for(int lane=0;lane<2;lane++)
            {
                float side=(lane==0?-1f:1f)*m.GateHand;
                var lower=side<0?-poles:DeadAirHighway.SafeHalf;
                var upper=side<0?-DeadAirHighway.SafeHalf:poles;
                bool runs=!gate || (m.Speakers&mask&(1<<lane))!=0;
                var tint=warning?Amber:gate?(lane==0?Violet:new Color(1.82f,.24f,2.60f)):Amber;
                var flat=runs?DeadAirScoreLight.Field(tint,warning,false,false,q):Op(Cold,.015f);
                HighwayBand(-edge,edge,lower,upper,flat);
                if(!runs)continue;
                ScoreEdge(edge,lower,upper,side>0f,tint,beat,q,reduced);
                HighwayNotches(lower,upper,warning?.540f:.430f*q,beat,gate?lane+1:0,tint,reduced);
                if(gate) Tether(lane==0?m.PodA:m.PodB,W(m.BossX,side*6.2f),tint,warning,.086f);
                var delay=gate?lane*DeadAirHighway.GateOffsetBeats*m.Beat:0f;
                var total=gate?(int)DeadAirHighway.GateTravelBeats:(int)DeadAirHighway.NeedleBeats;
                if(warning || f.Age<delay || f.Age>delay+m.Beat*total)continue;
                var crest=DeadAirHighway.Front(m,f.Age,gate?lane:0,total);
                for(int k=-1;k<=1;k++)
                {
                    float ring=crest+2f*edge*k;
                    MovingLip(ring,edge,lower,upper,tint,q,beat,reduced);
                }
            }
            if(!gate)Tether(f.Origin,W(m.BossX,0f),Cold,warning,.039f);
        }

        private void HighwayCells(in DeadAirThreatFrame f,bool warning,float q,float beat,bool reduced)
        {
            var m=f.Club;
            bool second=DeadAirHighway.Second(f), transfer=DeadAirHighway.InTransfer(f);
            float age=f.Age-(second?DeadAirHighway.TransferEnd(m):0f);
            var edge=DeadAirHighway.LongEdge(m);
            var width=2f*edge/DeadAirHighway.Cells;
            var poles=DeadAirHighway.PoleEdge(m)-.005f;
            var c=DeadAirHighway.Center(f);
            float south=c-DeadAirHighway.SafeHalf, north=c+DeadAirHighway.SafeHalf;
            for(int i=0;i<DeadAirHighway.Cells;i++)
            {
                var x=-edge+width*i;var next=x+width;
                for(int lobe=0;lobe<2;lobe++)
                {
                    // Align rendered partition to the same hemispheric song-group
                    // classifier. Crossing a physical wall/ceiling is unremarkable.
                    var pair=lobe==0?new Vector2(-poles,south):new Vector2(north,poles);
                    float cut=Mathf.Clamp(0f,pair.x,pair.y);
                    for(int j=0;j<2;j++)
                    {
                        float lower=j==0?pair.x:cut;
                        float upper=j==0?cut:pair.y;
                        if(upper-lower<.065f)continue;
                        int phrase=DeadAirHighway.Breath(m,new Vector2((x+next)*.5f,(lower+upper)*.5f));
                        var when=phrase*m.Beat;
                        var hot=!warning && !transfer && age>=when && age<=when+.365f;
                        var tint=hot?Pink:warning?Amber:Violet;
                        HighwayBand(x,next,lower,upper,DeadAirScoreLight.Field(tint,warning,hot,transfer,q),.01f);
                        for(float y=lower;y<upper;y+=1.70f)
                        {
                            var polar=DeadAirScoreLight.PoleFalloff(y+.6f,m.Radius);
                            if(polar<.035f)continue;
                            float extent=Mathf.Min(1.70f,upper-y);
                            var pulse=DeadAirScoreLight.Pulse(beat,y*.10f+phrase*.18f,reduced);
                            var line=DeadAirScoreLight.Accent(tint,(hot?.69f:transfer?.16f:.32f)*polar*q,pulse);
                            Mark(x,y,0f,extent,hot?.12f:.069f,line);
                            if(hot && extent>.32f)Mark(next-.24f,y+.13f,0f,extent-.13f,.073f,line);
                        }
                        if(hot)
                        {
                            var a=DeadAirScoreLight.PoleFalloff(lower,m.Radius);
                            var b=DeadAirScoreLight.PoleFalloff(upper,m.Radius);
                            var pulse=DeadAirScoreLight.Pulse(beat,phrase*.11f,reduced);
                            HighwayBand(x,next,lower,Mathf.Min(upper,lower+.105f),DeadAirScoreLight.Glint(tint,.76f*a*q,pulse),.11f);
                            HighwayBand(x,next,Mathf.Max(lower,upper-.105f),upper,DeadAirScoreLight.Glint(tint,.76f*b*q,pulse),.11f);
                        }
                        for(float y=lower+1.75f;y<upper-1.27f;y+=4.13f)
                        {
                            float t=x+width*.50f;
                            var pole=DeadAirScoreLight.PoleFalloff(y,m.Radius);
                            var pulse=DeadAirScoreLight.Pulse(beat,y*.069f+phrase*.22f,reduced);
                            var ink=DeadAirScoreLight.Accent(tint,(hot?.82f:transfer?.21f:.52f)*MapAccent(pole)*q,pulse);
                            FacingChevron(t-.31f,y,.62f,.53f,.139f,ink,.07f);
                        }
                    }
                }
            }
            var upcoming=DeadAirHighway.Shift(m);
            if(!second) HighwayRail(upcoming,transfer,beat,transfer?Cold:new Color(.37f,.65f,.92f),reduced);
        }

        private void Equalizer(in DeadAirThreatFrame f,bool warning,float q,float beat,bool reduced)
        {
            var m=f.Club;
            var edge=DeadAirHighway.LongEdge(m);
            float poles=DeadAirHighway.PoleEdge(m)-.005f;
            var color=warning?Amber:Pink;
            var cold=new Color(.94f,.42f,1.18f);
            var border=new Color(2.46f,.58f,1.27f);
            var basePlane=.08f;
            for(int side=-1;side<=1;side+=2)
            {
                var min=side<0?-poles:DeadAirHighway.SafeHalf;
                var max=side<0?-DeadAirHighway.SafeHalf:poles;
                HighwayBand(-edge,edge,min,max,DeadAirScoreLight.Field(color,warning,false,false,q));
                ScoreEdge(edge,min,max,side>0,color,beat,q,reduced);
                HighwayNotches(min,max,warning?.52f:.39f*q,beat,2,color,reduced);
                if(warning || f.Age>DeadAirEqualizer.Beats*m.Beat)continue;
                var front=DeadAirHighway.Front(m,f.Age,0,DeadAirEqualizer.Beats);
                // Bars can undulate. The leading lip (magenta/white) has invariant
                // geometry and is the jump timing reference in both accessibility modes.
                for(int wrap=-1;wrap<=1;wrap++)
                {
                    float x=front+2f*edge*wrap;
                    float lip=x-DeadAirEqualizer.Half;
                    if(x<-edge-2f || x>edge+2f)continue;
                    var pulse=DeadAirScoreLight.Pulse(beat,0f,reduced);
                    HighwayBand(Mathf.Max(-edge,lip-.105f),Mathf.Min(edge,lip+.105f),min,max,
                        DeadAirScoreLight.Glint(border,.94f*q,pulse),basePlane);
                    HighwayBand(Mathf.Max(-edge,x-.17f),Mathf.Min(edge,x+.17f),min,max,
                        DeadAirScoreLight.Accent(Pink,.38f*q,pulse),.28f);
                    HighwayBand(Mathf.Max(-edge,x-DeadAirEqualizer.Half),Mathf.Min(edge,x+DeadAirEqualizer.Half),
                        min,max,DeadAirScoreLight.Accent(Pink,.095f*q,pulse),.043f);
                    int idx=0;
                    for(float y=min+.34f;y<max-.33f;y+=.56f)
                    {
                        var h=DeadAirEqualizer.Peak(beat,y,reduced);
                        var lean=DeadAirEqualizer.Lean(beat,y,reduced);
                        var hue=Color.Lerp(Pink,cold,(idx++%4)*.12f);
                        float pole=DeadAirScoreLight.PoleFalloff(y,m.Radius);
                        float barPulse=DeadAirScoreLight.Pulse(beat,.12f*y,reduced);
                        Bar(x,y,h,lean,DeadAirScoreLight.Accent(hue,.82f*q*MapAccent(pole),barPulse),
                            DeadAirScoreLight.Glint(hue,.85f*q*MapAccent(pole),barPulse));
                    }
                }
            }
        }

        private void Bar(float x,float y,float peak,float lean,Color color,Color crown)
        {
            float w=.198f;float d=.14f;
            var a=W(x-d,y-w,.09f);var b=W(x-d,y+w,.09f);
            var c=W(x+d,y+w,.09f);var e=W(x+d,y-w,.09f);
            var topA=W(x-d+lean,y-w,peak);var topB=W(x-d+lean,y+w,peak);
            var topC=W(x+d+lean,y+w,peak);var topE=W(x+d+lean,y-w,peak);
            Quad(a,b,topB,topA,color);
            Quad(e,c,topC,topE,Op(color,color.a*.80f));
            Quad(b,c,topC,topB,Op(color,color.a*.57f));
            Quad(e,a,topA,topE,Op(color,color.a*.57f));
            Quad(topA,topB,topC,topE,crown);
        }

        private void Highway(in DeadAirThreatFrame f,bool warning,float progress,float q,byte mask,bool reduced)
        {
            var beat=warning?progress*f.Club.HighwayLead
                :f.Age/Mathf.Max(.001f,f.Club.Beat);
            var transfer=DeadAirHighway.InTransfer(f);
            var c=DeadAirHighway.Center(f);
            if(f.Kind==DeadAirThreat.DropCells)HighwayCells(f,warning,q,(float)beat,reduced);
            else if(f.Kind==DeadAirThreat.EqualizerJump)Equalizer(f,warning,q,(float)beat,reduced);
            else HighwaySweep(f,warning,q,(float)beat,reduced,mask);
            HighwayRail(c,!transfer,(float)beat,Cold,reduced);
        }

        internal void Show(in DeadAirThreatFrame f,bool warning,float progress,Vector3 center,float shell,Vector3 eye,
            Vector3 playerPosition,Vector3 core,byte survivors,bool reduced=false)
        {
            if(f.Kind==DeadAirThreat.None || f.Kind==DeadAirThreat.AmpGate && (f.Club.Speakers & survivors)==0){ Clear();return; }
            _map=f.Club;_eye=eye;_center=center;_shell=shell;
            _playerSupport=(playerPosition-center).normalized;
            _vertices.Clear();_colors.Clear();_indices.Clear();
            var alpha=warning?.72f+.28f*Mathf.Clamp01(progress):1f-Mathf.InverseLerp(DeadAirClubScore.End(f),DeadAirClubScore.Tail(f),f.Age);
            if(f.Club.Highway)Highway(f,warning,progress,alpha,survivors,reduced);
            else if(f.Kind==DeadAirThreat.NeedleSweep)Needle(f,warning,alpha,core);
            else if(f.Kind==DeadAirThreat.AmpGate)Gate(f,warning,alpha,survivors);
            else Cells(f,warning,alpha);
            // Resolved local coordinates: room need not be at origin or unrotated.
            var worldToLocal=_root.transform.worldToLocalMatrix;
            for(int i=0;i<_vertices.Count;i++)_vertices[i]=worldToLocal.MultiplyPoint3x4(_vertices[i]);
            _mesh.Clear(false);_mesh.SetVertices(_vertices);_mesh.SetColors(_colors);_mesh.SetTriangles(_indices,0,false);_mesh.RecalculateBounds();
            _renderer.enabled=true;
        }
        public void Dispose()
        {
            foreach(var s in _voices)if(s)Object.Destroy(s.gameObject);
            if(_root)Object.Destroy(_root);if(_mesh)Object.Destroy(_mesh);if(_material)Object.Destroy(_material);
        }
    }
}



