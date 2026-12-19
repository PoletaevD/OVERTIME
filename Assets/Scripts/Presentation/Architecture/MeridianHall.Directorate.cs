using UnityEngine;
using static Overtime.MeridianPalette;

namespace Overtime
{
    internal sealed partial class MeridianHall
    {
        private static readonly Color32 CastStone = Pigment(0xb4b3a8);
        private static readonly Color32 IronOxide = Pigment(0x9d2625);
        private static readonly Color32 Patina = Pigment(0x20606b);
        private static readonly Color32 Oak = Pigment(0x996547);
        private static readonly Color32 Strip = Pigment(0xc0e1e4);
        private bool IsAnnex => _identity.StartsWith("annex-", System.StringComparison.Ordinal);
        private bool Lounge => _identity == "orientation";
        private Color32 Directorate => Lounge ? Oak : IsAnnex ? Patina : IronOxide;
        internal int InvertedPaths { get; private set; }

        // Preserve the original encounter floor and exit sockets. Form a second, gravity-
        // accessible street in the negative space above it. A clear route underneath is
        // unconditional: rejected shapes leave the authored room intact.
        private void InvertedStreet()
        {
            if (_identity is "annex-registrar" or "annex-seal" or "annex-intake") return;
            float w = _halfWidth;
            float l = _length;
            float band = Mathf.Lerp(3.54f,_roof-2.86f,.39f);
            float rise = Mathf.Min(.87f,(_roof-band-2.6f)*.71f);
            int kind = (_plan+(IsAnnex ? 2 : 0))%4;
            int side = _side;
            // Each accepted piece changes the player's actual surfaces, not just their paint.
            // Landings in front of the two safety grilles must stay clear as well.
            bool FitSpan(float x, float y, float z, float breadth, float depth, string label)
            {
                if (_gallery != null && x-breadth*.5f < _gallery.InnerEdge+1.6f &&
                    z-depth*.5f < _gallery.ReturnDepth+2.55f && y < MeridianGallery.Roof+1.22f) return false;
                var point = new Vector3(x,y,z);
                var size = new Vector3(breadth,.49f,depth);
                // No slot tighter than a standing player over or beneath a new span.
                if (Intersects(_occupied,new Bounds(point,size+new Vector3(.90f,4.2f,.90f))) ||
                    Intersects(_clearance,new Bounds(point,size+new Vector3(.54f,1f,.54f)))) return false;
                if (!AddDeck(point,size,label)) return false;
                InvertedPaths++;
                // Under the gangway the magnetic route has its own ribbed, lit ceiling.
                var soffit = point-Vector3.up*.252f;
                _mesh.Box(soffit,new Vector3(breadth*.89f,.049f,depth*.81f),Directorate);
                for (int turn=-1;turn<=1;turn+=2)
                {
                    _mesh.Box(soffit+Vector3.forward*turn*depth*.405f,
                        new Vector3(breadth*.97f,.085f,.115f),Graphite);
                    _mesh.Box(soffit+new Vector3(0,-.045f,turn*depth*.342f),
                        new Vector3(breadth*.77f,.022f,.07f),Strip,Surface.Luminous,1.93f);
                    _mesh.Box(point+Vector3.forward*turn*(depth*.5f+.009f),
                        new Vector3(breadth*.85f,.20f,.032f),Directorate);
                }
                for (int rib=0;rib<6;rib++)
                    _mesh.Box(soffit+new Vector3((rib-2.5f)*breadth*.124f,-.044f,0),
                        new Vector3(.054f,.053f,depth*.53f),Iron);
                return true;
            }

            // Try the deliberate composition first. Tall freight racks, patrol lanes
            // and moving machinery can veto it, so shift a span to a higher storey
            // before narrowing it. Keep the seed's silhouette, never resample the run.
            void Place(float x,float y,float z,float breadth,float depth,string label)
            {
                for (int trim=0;trim<3;trim++)
                {
                    float scale=trim switch { 0=>1f, 1=>.76f, _=>.55f };
                    float dx=Mathf.Max(2.1f,breadth*scale), dz=Mathf.Max(1.76f,depth*scale);
                    for (int tier=0;tier<5;tier++)
                    {
                        float level=tier switch
                        {
                            0=>y, 1=>Mathf.Min(y+1.6f,_roof-2.52f), 2=>_roof-2.55f,
                            3=>_roof*.54f, _=>Mathf.Max(3.54f,y-1.6f)
                        };
                        for (int shift=0;shift<5;shift++)
                        {
                            float delta=shift switch { 0=>0, 1=>1.4f, 2=>-1.4f, 3=>3.2f, _=>-3.2f };
                            if (FitSpan(x,level,z+delta,dx,dz,label) ||
                                FitSpan(x*.67f,level,z+delta,dx,dz,label)) return;
                        }
                    }
                }
            }

            // Monorail: a longitudinal spine; split landing: two facing tongues at
            // different heights; dog-leg: cantilever + offset return; viaduct: three spans.
            if (kind == 0)
            {
                Place(side*w*.18f,band,l*.46f,2.38f,l*.43f,"Directorate / monorail");
                Place(-side*w*.53f,band+rise,l*.68f,w*.52f,2.22f,"Directorate / train stop");
            }
            else if (kind == 1)
            {
                for (int i=-1; i<=1; i+=2)
                    Place(side*i*w*.49f,band+i*rise,l*.51f,w*.78f,3.54f,"Directorate / split landing");
            }
            else if (kind == 2)
            {
                Place(-side*w*.30f,band,l*.355f,w*1.14f,2.53f,"Directorate / dog-leg");
                Place(side*w*.36f,band+rise,l*.60f,2.32f,l*.32f,"Directorate / return");
            }
            else
            {
                for (int i=-1;i<=1;i++)
                    Place(i*side*w*.14f,band+(i==0 ? rise : 0f),l*(.5f+i*.205f),
                        w*.86f,2.22f,"Directorate / viaduct");
            }
            // Tight rooms may veto a broad cut. Search a small central span at a
            // different height, respecting exactly the same collision and spawn checks.
            for (int i=0; i<10 && InvertedPaths==0; i++)
            {
                float z = 6.72f+(l-13.44f)*((i*3+kind)%10)/9f;
                FitSpan(side*((i%3)-1)*w*.15f,band+(i%2)*rise,z,w*.45f,1.95f,"Directorate / half-span");
            }
        }

        // Shutter stacks occupy the setback beyond the window plane. The theatre
        // version uses concrete fins; the archive has louvered steel and condenser piping.
        private void Clerestory(int side, int bay, float pitch, float baseLine, float head)
        {
            float x = side*(_halfWidth+.19f), z=(bay+.5f)*pitch;
            float h = head-baseLine;
            int fins = IsAnnex ? 6 : Lounge ? 2 : 3;
            float pitchZ = (pitch-.26f)/fins;
            for (int j=0;j<fins;j++)
            {
                float pz = z-pitch*.5f+.13f+j*pitchZ;
                var basePoint = new Vector3(x,baseLine+h*.5f,pz);
                float span = j==0?.25f:IsAnnex?.041f:.082f;
                _mesh.Box(basePoint,new Vector3(.36f,h,span),j==0 ? CastStone : Iron,
                    rotation:Quaternion.Euler(0,side*(IsAnnex?9f:27f),0));
            }
            for (int row=0;row<(IsAnnex?4:2);row++)
            {
                var slat = new Vector3(x,head-.11f-.23f*row,z);
                _mesh.Box(slat,new Vector3(.32f,.11f,pitch-.22f),Iron,
                    rotation:Quaternion.Euler(0,0,side*27f));
            }
            if (Lounge) return;
            var edge = new Vector3(side*(_halfWidth-.198f),_roof*.5f,bay*pitch+.04f);
            _mesh.Box(edge,new Vector3(.236f,_roof-.16f,.421f),CastStone);
            _mesh.Box(edge-new Vector3(side*.126f,.13f,0),new Vector3(.025f,_roof-.5f,.172f),Ink);
            _mesh.Box(edge-new Vector3(side*.15f,_roof*.221f,0),new Vector3(.04f,1.18f,.095f),
                side==_side ? Strip : s_honey,Surface.Luminous,2.72f);
            if (IsAnnex)
                for (int i=0;i<3;i++)
                    _mesh.Box(new Vector3(x,.96f+.134f*i,z),new Vector3(.12f,.09f,pitch-.14f),i==0?IronOxide:Iron);
        }

        // No floating banners or non-colliding scenery inside the runway: the suspended
        // service comb sits flush on the magnetic surface. Far shafts read at human scale.
        private void ServiceComb()
        {
            int n = Mathf.Max(4,Mathf.RoundToInt(_length/4.65f));
            float pitch=_length/n;
            for (int ws=-1;ws<=1;ws+=2)
            {
                float x=ws*_halfWidth*.716f;
                int lines=IsAnnex ? 5 : 3;
                for (int line=0;line<lines;line++)
                {
                    var c=new Vector3(x+line*ws*.159f,_roof-.253f,_length*.5f);
                    _mesh.Box(c,new Vector3(.092f,.095f,_length-.32f),line==0?Directorate:Alloy);
                }
                for (int k=0;k<n;k++)
                {
                    var point=new Vector3(x+ws*.27f,_roof-.328f,(k+.5f)*pitch);
                    _mesh.Box(point,new Vector3(1.05f,.075f,.154f),Ink);
                    _mesh.Box(point+Vector3.down*.038f,new Vector3(.6f,.027f,.075f),Zinc);
                    if (k==0 || k==n-1 || (k+_plan)%2==0) continue;
                    float z=point.z;
                    var rail = new Vector3(ws*_halfWidth*.53f,_roof-.216f,z);
                    for (int rib=-4;rib<=4;rib++)
                        _mesh.Box(rail+Vector3.forward*rib*.28f,new Vector3(.93f,.064f,.067f),Graphite);
                }
            }
        }

        // The waiting room is not a recoloured combat checkpoint. The authored battle
        // furniture is disabled on this instance only; the range, clocks and magnetic
        // practice lane are laid out around a straight sightline to the departure lift.
        private void WaitingRoom()
        {
            _theme = Oak;
            _material.SetFloat("_DeckProfile",1f);
            _material.SetFloat("_Wing",0f);
            for (int i=0;i<3;i++)
            {
                float z = 6.4f+i*4.34f;
                float x = _halfWidth-2.57f;
                var seat = new Vector3(x,.245f,z);
                var size = new Vector3(2.42f,.49f,1.04f);
                _mesh.Shell(seat,size,.083f,Oak);
                _mesh.Shell(seat-Vector3.up*.158f,new Vector3(2.28f,.17f,1.07f),.085f,Iron);
                for (int j=-1;j<=1;j++)
                {
                    var cushion=seat+new Vector3(j*.79f,.20f,0);
                    _mesh.Shell(cushion,new Vector3(.755f,.115f,.981f),.06f,Patina);
                    _mesh.Box(cushion+new Vector3(0,.068f,.28f),new Vector3(.47f,.013f,.024f),s_bronze);
                }
                var bench=new GameObject("Concourse / bench");
                bench.transform.SetParent(_surround,false);
                bench.transform.localPosition=seat;
                bench.AddComponent<BoxCollider>().size=size;
                _occupied.Add(new Bounds(seat,size));
                var light = new Vector3(x,_roof-.228f,z);
                _mesh.Box(light,new Vector3(3.21f,.134f,1.45f),Oak);
                _mesh.Box(light-Vector3.up*.077f,new Vector3(2.72f,.04f,1.11f),s_honey,Surface.Luminous,1.84f);
            }
            for (int j=0;j<21;j++)
            {
                float x = (j-10)*.215f;
                _mesh.Box(new Vector3(x,_roof-.278f,_length*.5f),
                    new Vector3(.136f,.12f,_length-.86f),j%3==0 ? Oak : s_bronze);
            }
            // The lobby departure is an interaction, not an open portal into the sky.
            // Two recessed lift leaves under the departure sign close the apparent hole.
            var lift = new Vector3(0,1.8f,_length-.35f);
            _mesh.Box(lift,new Vector3(4.79f,3.59f,.08f),Ink);
            for (int side=-1;side<=1;side+=2)
            {
                var door = lift+new Vector3(1.08f*side,0,-.074f);
                _mesh.Shell(door,new Vector3(2.11f,3.5f,.088f),.035f,Patina);
                _mesh.Box(door-Vector3.forward*.052f,new Vector3(1.89f,3.27f,.043f),Graphite);
                _mesh.Box(door+new Vector3(side*.71f,0,-.09f),new Vector3(.075f,3.14f,.02f),
                    s_honey,Surface.Luminous,1.42f);
                _mesh.Box(door+new Vector3(-side*.91f,0,-.087f),new Vector3(.041f,3.2f,.023f),s_bronze);
                for (int i=0;i<6;i++)
                    _mesh.Box(door+new Vector3(side*(i*.126f-.41f),-.13f,-.08f),
                        new Vector3(.032f,2.73f,.028f),i%2==0?Iron:Alloy);
                _mesh.Beam(lift+new Vector3(side*.46f,-.15f,-.16f),lift+new Vector3(0,.27f,-.16f),
                    .082f,.069f,s_honey,Surface.Luminous,1.85f);
            }
            var back = new Vector3(-3.1f,1.01f,14.88f);
            _mesh.Shell(back-Vector3.up*.51f,new Vector3(.38f,1f,.32f),.056f,Iron);
            _mesh.Shell(back-Vector3.up*.92f,new Vector3(.97f,.14f,.55f),.044f,Oak);
            _mesh.Box(back+Vector3.up*.58f+Vector3.forward*.07f,new Vector3(1.2f,1.2f,.055f),Iron);
            // The console's enamel mesh is non-solid. Match its stepped outline, keeping
            // the old x/z footprint on the floor and narrowing the head away from the aisle.
            var original = MeridianOrientation.ClockKioskSize;
            var rise = MeridianOrientation.ClockKioskRise;
            var scale = MeridianOrientation.ClockKioskFaceScale;
            ClockStand("Concourse / clock plinth", 0f, new Vector3(original.x, rise, original.z));
            ClockStand("Concourse / clock head", rise, new Vector3(original.x * scale, original.y * scale, original.z));

            void ClockStand(string label, float bottom, Vector3 size)
            {
                var piece = new GameObject(label);
                piece.transform.SetParent(_surround, false);
                piece.transform.localPosition = MeridianOrientation.ClockKioskOrigin + Vector3.up * (bottom + size.y * .5f);
                piece.AddComponent<BoxCollider>().size = size;
                _occupied.Add(new Bounds(piece.transform.localPosition, size));
            }
        }
    }
}
