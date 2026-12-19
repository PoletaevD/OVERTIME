using UnityEngine;
using static Overtime.MeridianPalette;

namespace Overtime
{
    internal sealed partial class MeridianHall
    {
        internal enum Wing { Intake, Rotunda, Dynamo, Exchange, Archive, Hearing, Vault }
        internal Wing District { get; private set; }
        internal int AddedGround { get; private set; }

        private void Distinguish()
        {
            District = _identity switch
            {
                "atrium" or "junction" or "observatory" => Wing.Rotunda,
                "power" or "turbine" or "live-wire" => Wing.Dynamo,
                "processing" or "cargo" or "transit" => Wing.Exchange,
                "shaft" or "surveillance-center" or "inspection-maze" => Wing.Archive,
                "lockdown" or "containment" => Wing.Vault,
                "tactical" => Wing.Hearing,
                _ => Wing.Intake
            };
            _material.SetFloat("_Wing",(float)District);
            switch (District)
            {
                case Wing.Rotunda:
                    Oculus(.47f,_identity=="observatory" ? .75f : .65f);
                    if (_identity=="junction") Oculus(.81f,.25f);
                    break;
                case Wing.Dynamo:
                    Dynamo();
                    break;
                case Wing.Archive:
                    Archive();
                    break;
                case Wing.Exchange:
                    Exchange();
                    break;
                case Wing.Vault:
                    Vault();
                    break;
                case Wing.Hearing:
                    Oculus(.61f,.52f);
                    Vault();
                    break;
                default:
                    Intake();
                    break;
            }
        }

        // All overhead registers fit the 39 cm magnetic surface allowance. Never leave a
        // solid-looking suspended object that a wall walker could enter from behind.
        private void Oculus(float zFraction,float reach)
        {
            var c = new Vector3(0,_roof-.312f,_length*zFraction);
            var radius = Mathf.Min(_halfWidth*reach,_length*.27f);
            var flat = Quaternion.Euler(90f,0f,0f);
            _mesh.Arc(c,radius,radius-.026f,.018f,0,360,Ink,flat);
            _mesh.Arc(c-Vector3.up*.015f,radius*.98f,radius*.155f,.03f,0,360,Ivory,flat);
            _mesh.Arc(c-Vector3.up*.021f,radius*.809f,.076f,.028f,0,360,Pearl,flat,Surface.Luminous,2.1f);
            _mesh.Arc(c-Vector3.up*.021f,radius*.61f,radius*.57f,.033f,0,360,_theme,flat,Surface.Luminous,1.53f);
            for (var index=0; index<12; index++)
            {
                var a=index*30f;
                _mesh.Arc(c-Vector3.up*.043f,radius*.747f,radius*.077f,.036f,a+3f,a+29f,
                    index%3==0?Cyan:Zinc,flat,Surface.Luminous,index%3==0?2.45f:1.04f);
                var turn = Quaternion.Euler(0,a,0);
                var axis = turn*Vector3.forward;
                _mesh.Box(c+axis*radius*.32f-Vector3.up*.055f,new Vector3(.085f,.033f,radius*.611f),Graphite,Surface.Shell,1,turn);
                _mesh.Box(c+axis*radius*.89f-Vector3.up*.047f,new Vector3(.086f,.021f,radius*.11f),Ink,Surface.Shell,1,turn);
            }
            var eye = c-Vector3.up*.07f;
            _mesh.Arc(eye,radius*.176f,radius*.175f,.032f,0,360,Graphite,flat);
            _mesh.Arc(eye-Vector3.up*.013f,radius*.1f,.082f,.02f,0,360,Cyan,flat,Surface.Luminous,1.6f);
            var floor = new Vector3(0,.01f,c.z);
            for (var arc=0; arc<8; arc++)
            {
                var a=arc*45f;
                _mesh.Arc(floor,radius,.16f,.009f,a+4f,a+43f,Graphite,flat);
                _mesh.Arc(floor,radius-.27f,.049f,.008f,a+4f,a+43f,Ivory,flat);
                _mesh.Arc(floor,radius-.46f,.036f,.009f,a+19f,a+30f,Cyan,flat,Surface.Luminous,1.34f);
            }
        }

        private void Intake()
        {
            // The first floor reads as passport control, not a smaller copy of the generator hall.
            var lane = _length*.344f;
            for (var side = -1; side<=1; side+=2)
            {
                for (var i=0; i<17; i++)
                {
                    var x = side*(2.03f+i*.322f);
                    _mesh.Panel(new Vector3(x,.017f,lane), Vector3.right*(i%3==0?.176f:.088f), Vector3.forward*1.1f, i==0?Cyan:Zinc);
                }
                var head = new Vector3(side*3.1f,_roof-.303f,lane);
                _mesh.Box(head,new Vector3(6f,.054f,1.23f),Ivory);
                for (var index=0; index<8; index++)
                {
                    _mesh.Box(head+new Vector3(side*(index-3.5f)*.63f,-.044f,0),new Vector3(.115f,.031f,1.12f),
                        index%4==0?Cyan:Iron,Surface.Luminous,index%4==0?1.87f:.77f);
                }
            }
        }

        private void Dynamo()
        {
            // Alternating three-phase buses, with a ceramic sleeve under each busbar.
            for (var side=-1; side<=1; side+=2)
            {
                for (var phase=0; phase<3; phase++)
                {
                    var x=side*(_halfWidth*.30f+phase*.47f);
                    _mesh.Box(new Vector3(x,_roof-.258f,_length*.5f),new Vector3(.36f,.25f,_length-.56f),Graphite);
                    _mesh.Box(new Vector3(x,_roof-.393f,_length*.5f),new Vector3(.155f,.026f,_length-.66f),phase==1?Hot:Cyan,Surface.Luminous,1.32f);
                    for (var z = 2.98f; z < _length-1; z+=2.43f)
                        _mesh.Box(new Vector3(x,_roof-.354f,z+phase*.10f),new Vector3(.408f,.151f,.216f),Ivory);
                }
                var p = new Vector3(side*(_halfWidth-.33f),_roof*.47f,_length*.5f);
                var upright=Quaternion.Euler(0,side*90f,0);
                var radius=Mathf.Min(_roof*.39f,4.13f);
                _mesh.Arc(p,radius,radius-.018f,.045f,0,360,Iron,upright);
                for (var i=0; i<9; i++)
                {
                    var a=i*40;
                    _mesh.Arc(p-Vector3.right*side*.03f,radius*.925f,.36f,.047f,a+2,a+37,Ivory,upright);
                    _mesh.Arc(p-Vector3.right*side*.03f,radius*.69f,.18f,.047f,a+3,a+36,Cyan,upright,Surface.Luminous,1.89f);
                    _mesh.Arc(p-Vector3.right*side*.033f,radius*.57f,radius*.31f,.052f,a,a+17,Zinc,upright);
                }
                _mesh.Arc(p-Vector3.right*side*.039f,radius*.214f,.114f,.049f,0,360,Hot,upright,Surface.Luminous,1.76f);
            }
        }

        private void Archive()
        {
            // Deep slotted library: alternating exposed stacks and blue-white vertical census lamps.
            for (var side=-1; side<=1; side+=2)
            {
                var groups = Mathf.RoundToInt(_length/5.1f);
                var spacing = _length/groups;
                for (var cell=0; cell<groups; cell++)
                {
                    if (cell%3 == 1) continue;
                    var z=spacing*(cell+.5f);
                    var p=new Vector3(side*(_halfWidth-.218f),_roof*.5f,z);
                    _mesh.Box(p,new Vector3(.115f,_roof-2.1f,spacing*.85f),Ink);
                    for (var row=0; row<9; row++)
                    {
                        var y=(row-4)*((_roof-2.9f)/9);
                        var origin=p+new Vector3(-side*.087f,y,0);
                        _mesh.Shell(origin,new Vector3(.086f,(_roof-3.45f)/9,spacing*.714f),.03f,row%3==2 ? Iron : Graphite);
                        _mesh.Box(origin+new Vector3(-side*.06f,.01f,spacing*.213f),new Vector3(.021f,.037f,spacing*.157f),
                            row%5==2?Amber:Cyan,Surface.Luminous,1.46f);
                        for (var i=0; i<3; i++)
                            _mesh.Box(origin+new Vector3(-side*.057f,0,spacing*(-.28f+i*.043f)),new Vector3(.025f,.14f,.062f),Alloy);
                    }
                    _mesh.Box(p+new Vector3(-side*.116f,0,spacing*.387f),new Vector3(.047f,_roof-2.72f,.06f),Pearl,Surface.Luminous,1.89f);
                }
            }
        }

        private void Exchange()
        {
            for (var side=-1; side<=1; side+=2)
            {
                var x=side*(_halfWidth*.645f);
                _mesh.Box(new Vector3(x,_roof-.184f,_length*.5f),new Vector3(.815f,.355f,_length-.82f),Iron);
                _mesh.Box(new Vector3(x,_roof-.375f,_length*.5f),new Vector3(.47f,.041f,_length-1f),Ink);
                for(var i=1; i<_length-1f; i+=2)
                {
                    _mesh.Box(new Vector3(x,_roof-.39f,i),new Vector3(.65f,.06f,.22f),Zinc);
                    _mesh.Box(new Vector3(x+side*.49f,_roof-.32f,i),new Vector3(.135f,.14f,.62f),Hot,Surface.Luminous,1.43f);
                    _mesh.Panel(new Vector3(side*2.35f,.016f,i),Vector3.right*.39f-Vector3.forward*.18f,Vector3.forward*.23f,Hot);
                }
                _mesh.Box(new Vector3(side*(_halfWidth-.254f),1.22f,_length*.5f),new Vector3(.12f,.292f,_length-.54f),Graphite);
                _mesh.Box(new Vector3(side*(_halfWidth-.32f),1.27f,_length*.5f),new Vector3(.025f,.082f,_length-.54f),Hot,Surface.Luminous,.96f);
            }
        }

        private void Vault()
        {
            for (var side=-1; side<=1; side+=2)
            {
                for (var i=0; i<4; i++)
                {
                    var z=_length*(i+.58f)/4.2f;
                    var housing=new Vector3(side*(_halfWidth-.244f),_roof*.5f,z);
                    _mesh.Shell(housing,new Vector3(.2f,_roof-.24f,1.46f),.075f,Ink);
                    _mesh.Box(housing+new Vector3(-side*.109f,0,.26f),new Vector3(.04f,_roof-1.6f,.19f),Plum,Surface.Luminous,1.85f);
                    for (var j=-4; j<=4; j++)
                        _mesh.Box(housing+new Vector3(-side*.14f,j*(_roof-1.3f)/9,-.17f),new Vector3(.07f,.105f,.41f),Ivory);
                    _mesh.Box(new Vector3(side*_halfWidth*.5f,_roof-.34f,z),new Vector3(_halfWidth-.31f,.112f,1.37f),Iron);
                    _mesh.Box(new Vector3(side*_halfWidth*.5f,_roof-.407f,z),new Vector3(_halfWidth-.47f,.025f,.073f),Plum,Surface.Luminous,1.74f);
                }
            }
        }

        // New cover plus a climb/deck changes the route, not merely its paint. Keep an uninterrupted
        // four-metre centre aisle, both door aprons, actual spawn/patrol buffers and moving sweeps.
        private void SideAccess()
        {
            if (_identity=="checkpoint" && _plan==0) return;
            var target = _identity=="checkpoint" ? 1 : _plan==3 ? 3 : 2;
            // Try both sides of every lane. Sparse plans should change route choices
            // without repeatedly retrying the same blocked point behind an authored prop.
            for (var k=0; k<336 && AddedGround<target; k++)
            {
                var sign = (_plan+k)%2==0 ? _side : -_side;
                var cell = (k/2*23+_plan*11)%168;
                var x = Mathf.Lerp(3.55f,_halfWidth-2.5f,(cell%8)/7f);
                var z = Mathf.Lerp(6.26f,_length-5.67f,(cell/8)/20f);
                var type = (AddedGround+_plan+cell+(_identity=="checkpoint"?2:0))%3;
                var size = type switch
                {
                    0 => new Vector3(1.58f,2.4f,1.14f),
                    1 => new Vector3(1.08f,1.12f,2.62f),
                    _ => new Vector3(1.72f,.83f,1.18f)
                };
                var p=new Vector3(sign*x,size.y*.5f,z);
                if (Mathf.Abs(p.x)-size.x*.5f<2.18f || _halfWidth-Mathf.Abs(p.x)-size.x*.5f<1.6f) continue;
                var passage = new Bounds(p+Vector3.up*.29f,size+new Vector3(2.66f,2.6f,2.66f));
                if (Intersects(_occupied,passage) || Intersects(_clearance,new Bounds(p,size+new Vector3(1.68f,2.4f,1.68f)))) continue;
                var physical = new GameObject(type==0?"Timekeeper":"Bypass / stepping bank");
                physical.transform.SetParent(_surround,false);
                physical.transform.localPosition=p;
                physical.AddComponent<BoxCollider>().size=size;
                _occupied.Add(new Bounds(p,size));
                if (type==0)
                {
                    _mesh.Shell(p,size,.15f,Graphite);
                    _mesh.Shell(p+Vector3.up*.59f,new Vector3(size.x+.032f,.979f,size.z+.023f),.16f,Ivory);
                    _mesh.Shell(p-Vector3.up*.21f,new Vector3(size.x+.016f,.48f,size.z+.021f),.14f,_theme);
                    for (var flank=-1; flank<=1; flank+=2)
                    {
                        var face=p+new Vector3(0,.61f,flank*(size.z*.5f+.026f));
                        var q=flank<0?Quaternion.identity:Quaternion.Euler(0,180,0);
                        _mesh.Arc(face,.418f,.412f,.024f,0,360,Ink,q);
                        _mesh.Arc(face+Vector3.forward*flank*.02f,.36f,.044f,.017f,0,300,PowerLight(),q,Surface.Luminous,1.65f);
                        _mesh.Box(face+Vector3.forward*flank*.023f,new Vector3(.057f,.41f,.017f),Pearl,Surface.Luminous,1.26f,Quaternion.Euler(0,0,sign*27f));
                    }
                }
                else
                {
                    Deck(p,size,Quaternion.identity);
                    _mesh.Box(p+Vector3.up*(size.y*.5f+.018f),new Vector3(size.x*.45f,.008f,.061f),Cyan,Surface.Luminous,1.26f);
                }
                var four = new Vector3(p.x,.012f,p.z);
                for (var corner=-1;corner<=1;corner+=2)
                for (var edge=-1;edge<=1;edge+=2)
                {
                    var br = four+new Vector3(corner*(size.x*.5f+.2f),0,edge*(size.z*.5f+.2f));
                    _mesh.Panel(br-Vector3.right*corner*.155f,Vector3.right*.39f,Vector3.forward*.07f,Ivory);
                    _mesh.Panel(br-Vector3.forward*edge*.155f,Vector3.right*.07f,Vector3.forward*.39f,Ivory);
                }
                AddedGround++;
            }
        }

        private static bool Intersects(System.Collections.Generic.List<Bounds> others, Bounds space)
        {
            foreach (var b in others)
                if (b.Intersects(space)) return true;
            return false;
        }

        private Color32 PowerLight() => District == Wing.Vault ? Plum : Cyan;
    }
}
