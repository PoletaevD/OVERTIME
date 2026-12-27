using System.Collections.Generic;
using UnityEngine;
namespace Overtime
{
    // Binds existing temporal actors, encounter waves, rewards and gate to a newly built physical plan.
    // Source prefabs and their serialized bindings are never edited.
    internal sealed class DepartmentRoom : MonoBehaviour
    {
        internal DepartmentPlan Plan {get;private set;}
        internal readonly HashSet<int> MachineSeats=new();
        internal readonly List<Vector3> AlternateSockets=new();
        private readonly HashSet<int> _seats=new();
        private readonly List<int> _valid=new();
        private Transform _space;
        internal bool ContainsFootprint(Vector3 world)
        {
            var local=_space.InverseTransformPoint(world);
            return Plan.Inside(Plan.At(local.x,local.z));
        }
        private Vector3 Local(Transform t)=>_space.InverseTransformPoint(t.position);
        private void Set(Transform t,Vector3 local)=>t.position=_space.TransformPoint(local);
        private Vector3 Position(int c,float y=0f)=>new(Plan.X(c),y,Plan.Z(c));
        internal static void Remap(RoomRuntime room,RouteNode node)
        {
            var d=room.gameObject.AddComponent<DepartmentRoom>();
            d.Plan=node.Interior.Plan;d._space=room.transform;d.Bind(room,node);
        }

        internal static bool IsRoomWall(RaycastHit hit,Transform room,DepartmentPlan plan)
        {
            var t=hit.collider.transform;
            if(!t.IsChildOf(room))return false;
            if(t.name=="Solid department envelope" && plan!=null)
            {
                // Props share the wall collider host. Only accept a real cell boundary
                // with a closed partition or the outside of the department behind it.
                var front=room.InverseTransformPoint(hit.point+hit.normal*.30f);
                var rear=room.InverseTransformPoint(hit.point-hit.normal*.30f);
                var a=plan.At(front.x,front.z);
                var b=plan.At(rear.x,rear.z);
                return a!=b && plan.Inside(a) && !plan.IsOpen(a,b);
            }
            if(t.name=="Retained load wall")return true;
            return t.parent!=null && t.parent.parent==room && t.parent.name=="Architecture" &&
                t.name.IndexOf("wall",System.StringComparison.OrdinalIgnoreCase)>=0;
        }

        internal static Vector2 SideBay(DepartmentPlan p,int side,float t)
        {
            int best=0;float bestScore=float.PositiveInfinity;
            for(int i=0;i<p.Floor.Length;i++)
            {
                if(!p.Inside(i)||p.Occupied.Contains(i)||p.VerticalStations.Contains(i)||p.Inside(p.Neighbor(i,side<0?3:1)))continue;
                float z=p.Z(i),x=side*p.X(i)+2;
                if(z<=6||z>=p.Length-6||x<=0)continue;
                float s=Mathf.Abs(z-p.Length*t)-.12f*x;
                if(s<bestScore){bestScore=s;best=i;}
            }
            return new Vector2(side*p.X(best)+2,p.Z(best));
        }

        private void Bind(RoomRuntime room,RouteNode node)
        {
            var p=Plan;float oldLength=Local(room.Exit).z;
            var shell=_space.Find("Architecture"); var originalDeck=shell.Find("Room Deck");
            // Preserve the template's dimensions until authored actors have been mapped.
            // Only MeridianFracture's legacy accessor reads this now-inactive deck after installation.
            var deckSize=originalDeck.localScale; deckSize.z=p.Length;deckSize.x=p.Width;originalDeck.localScale=deckSize;
            float oldWidth=room.Encounter.CombatZone.size.x;
            var gate=room.Encounter.Gate.transform.parent;
            if(gate==_space)gate=room.Encounter.Gate.transform;
            // Exit sockets and door usually have separate roots; do not translate a child twice.
            Vector3 oldExit=Local(room.Exit);
            Set(gate,Local(gate)+Vector3.forward*(p.Length-oldLength));
            Set(room.Exit,new Vector3(oldExit.x,oldExit.y,p.Length));
            var zone=room.Encounter.CombatZone;
            zone.center=zone.transform.InverseTransformPoint(_space.TransformPoint(new Vector3(0,p.Height*.5f,p.Length*.5f)));
            zone.size=new Vector3(p.Width,p.Height,p.Length);

            // Compute sweep envelopes while both old and new shells are still inert.
            Physics.SyncTransforms();
            foreach(var actor in room.WorldActors)
            {
                if(actor is ArenaMechanism mover)SeatMachine(mover,oldWidth,oldLength);
            }
            foreach(var actor in room.WorldActors)
            {
                if(actor is not ArenaHazard h)continue;
                var t=h.transform;var old=Local(t);var goal=new Vector3(old.x*p.Width/oldWidth,Mathf.Clamp(old.y,0,p.Height-.12f),old.z*p.Length/oldLength);
                var up=_space.InverseTransformDirection(t.up); int c=Closest(goal,i=>Safe(i));
                var dst=Position(c,goal.y);
                if(up.y<-.65f)dst.y=p.Height-.08f;
                else if(Mathf.Abs(up.y)<.43f)
                {
                    float best=float.PositiveInfinity;int face=0;
                    for(int i=0;i<p.Floor.Length;i++) if(Safe(i))
                    for(int k=0;k<4;k++)
                    {
                        if(p.Inside(p.Neighbor(i,k)))continue;
                        Vector3 wall=Position(i)+Direction(k)*1.95f;
                        float s=(wall-new Vector3(goal.x,0,goal.z)).sqrMagnitude;
                        if(Vector3.Dot(-Direction(k),up)<.5f)s+=10000f;
                        if(s<best){best=s;dst=wall;face=k;}
                    }
                    dst.y=Mathf.Clamp(goal.y,.75f,p.Height-1.4f);
                    t.rotation= Quaternion.FromToRotation(t.up,_space.TransformDirection(-Direction(face)))*t.rotation;
                }
                else if(old.y<.8f)dst.y=old.y;
                Set(t,dst);
            }

            for(int c=0;c<p.Floor.Length;c++)if(Safe(c)&&c/p.Columns>=1&&c/p.Columns<p.Rows-1)_valid.Add(c);
            if(_valid.Count==0)throw new System.InvalidOperationException("Department has no spawn seats.");
            var markers=room.Markers;
            var ids=new List<int>(markers.Length);
            var active=new HashSet<int>();
            foreach(int i in node.Room.Variants[node.Variant].Markers)if(active.Add(i))ids.Add(i);
            for(int i=0;i<markers.Length;i++)if(!active.Contains(i))ids.Add(i);
            var upper=p.Program?.Upper??default;
            bool upperPatrolAvailable=p.Program is {IsWing:true} && upper.Kind!=MeridianUpperKind.None &&
                Mathf.Abs(upper.EndX-upper.StartX)+Mathf.Abs(upper.EndZ-upper.StartZ)>=4;
            int upperMiddle=((upper.StartZ+upper.EndZ)/2)*p.Columns+(upper.StartX+upper.EndX)/2;
            int upperStride=System.Math.Sign(upper.EndX-upper.StartX)+p.Columns*System.Math.Sign(upper.EndZ-upper.StartZ);
            foreach(int i in ids)
            {
                var m=markers[i]; if(m?.Point==null)continue;var old=Local(m.Point);
                bool flying=m.Enemy.Kind==SecurityEnemyKind.Drone;
                float y=flying?Mathf.Clamp(old.y,1.8f,p.Height-1.1f):Mathf.Clamp(old.y,.48f,1.35f);
                var desired=new Vector3(old.x*p.Width/oldWidth,y,old.z*p.Length/oldLength);
                bool upstairs=upperPatrolAvailable && active.Contains(i) && m.Enemy.Kind==SecurityEnemyKind.Guard;
                int c=upstairs?upperMiddle:ChooseSeat(desired,i);
                if(upstairs){upperPatrolAvailable=false;y+=upper.Height;}
                Vector3 seat=Position(c,y),delta=_space.TransformVector(seat-old);
                Set(m.Point,seat);
                if(m.Warning!=null && !m.Warning.transform.IsChildOf(m.Point))m.Warning.transform.position+=delta;
                var r=new RoomRandom(RoomRandom.Mix(p.Seed,i,769));
                int start=r.Range(0,4);int stop=0;
                foreach(var patrol in m.Patrol??System.Array.Empty<Transform>())
                {
                    if(patrol==null)continue;
                    int next=c;
                    for(int k=0;k<4;k++)
                    {
                        int n=p.Neighbor(c,(start+stop+k)&3);
                        if(p.IsOpen(c,n)&&Safe(n)){next=n;break;}
                    }
                    if(upstairs)next=c+(stop%4==0?upperStride:-upperStride);
                    Set(patrol,Position(next,y)); stop+=2;
                }
                m.SetDepartmentPatrolSpace(flying?new Vector3(1.25f,Mathf.Min(.85f,y-1),1.25f):Vector3.zero);
            }

            foreach(int c in _valid)AlternateSockets.Add(_space.TransformPoint(Position(c,.05f)));
            _seats.Clear();
            for(int i=0;i<room.AmmoSockets.Length;i++)
            {
                var t=room.AmmoSockets[i];if(t==null)continue;var old=Local(t);
                int c=ChooseSeat(new Vector3(old.x*p.Width/oldWidth,0,old.z*p.Length/oldLength),i+130);
                Set(t,Position(c,Mathf.Clamp(old.y,.30f,.90f)));
            }
        }

        internal static Vector3 Direction(int d)=> (d&3) switch {0=>Vector3.forward,1=>Vector3.right,2=>Vector3.back,_=>Vector3.left};
        private bool Safe(int c)=>Plan.Inside(c) && !Plan.Occupied.Contains(c) && !Plan.VerticalStations.Contains(c) && !MachineSeats.Contains(c);
        private int Closest(Vector3 point,System.Predicate<int> filter)
        {
            int best=-1;float min=float.PositiveInfinity;
            for(int i=0;i<Plan.Floor.Length;i++)if(Plan.Inside(i)&&filter(i))
            {
                float dx=Plan.X(i)-point.x,dz=Plan.Z(i)-point.z,s=dx*dx+dz*dz;
                if(s<min){min=s;best=i;}
            }
            return best;
        }
        private int ChooseSeat(Vector3 desired,int salt)
        {
            if(_seats.Count>=_valid.Count)_seats.Clear();
            float best=float.PositiveInfinity;int which=-1;
            foreach(int c in _valid)
            {
                if(_seats.Contains(c))continue;
                float x=Plan.X(c)-desired.x,z=Plan.Z(c)-desired.z;
                float score=x*x+z*z+(RoomRandom.Mix(salt,Plan.Seed,c)&1023)*.008f;
                if(score<best){best=score;which=c;}
            }
            _seats.Add(which);return which;
        }

        private void SeatMachine(ArenaMechanism mover,float width,float length)
        {
            var t=mover.transform;var origin=Local(t);var swept=new Bounds(Vector3.zero,Vector3.one*.2f);
            var colliders=mover.GetComponentsInChildren<BoxCollider>(true);
            foreach(var box in colliders)
            {
                for(int i=0;i<8;i++)
                {
                    var q=box.center+Vector3.Scale(box.size*.5f,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                    swept.Encapsulate(_space.InverseTransformPoint(box.transform.TransformPoint(q))-origin);
                }
            }
            if(Mathf.Abs(mover.DepartmentRotation)>1f)
            {
                var radius=Mathf.Max(swept.min.magnitude,swept.max.magnitude);
                swept=new Bounds(Vector3.zero,Vector3.one*radius*2);
            }
            var drift=_space.InverseTransformVector(t.parent.TransformVector(mover.DepartmentTravel));
            var travel=swept;travel.center+=drift;swept.Encapsulate(travel);
            var target=new Vector3(origin.x*Plan.Width/width,0,origin.z*Plan.Length/length);
            foreach(float scale in new[]{1f,.77f,.56f,.40f,.25f,.12f})
            {
                if(swept.size.y*scale>Plan.Height-.22f)continue;
                int best=-1;float score=float.PositiveInfinity;var bestBlocked=new List<int>();
                for(int c=0;c<Plan.Floor.Length;c++)
                {
                    if(!Safe(c)||c/Plan.Columns<2||c/Plan.Columns>=Plan.Rows-2)continue;
                    var xy=Position(c);var box=new Bounds(xy,swept.size*scale+new Vector3(.38f,0,.38f));
                    if(box.min.x< -Plan.Width*.5f+.18f||box.max.x>Plan.Width*.5f-.18f||box.min.z<6||box.max.z>Plan.Length-6)continue;
                    var taken=new List<int>();bool legal=true;
                    for(int i=0;i<Plan.Floor.Length&&legal;i++)
                    {
                        Vector3 a=Position(i);
                        if(Mathf.Abs(a.x-xy.x)>=2+box.extents.x||Mathf.Abs(a.z-xy.z)>=2+box.extents.z)continue;
                        if(!Safe(i)){legal=false;break;}taken.Add(i);
                        for(int k=0;k<4;k++)
                        {
                            int n=Plan.Neighbor(i,k);if(!Plan.Inside(n)||!Plan.Closed(i,n))continue;
                            Vector3 e=a+Direction(k)*2;
                            if(Mathf.Abs(e.x-xy.x)<box.extents.x+((k&1)==0?2:.22f)&&Mathf.Abs(e.z-xy.z)<box.extents.z+((k&1)!=0?2:.22f)){legal=false;break;}
                        }
                    }
                    if(!legal)continue;
                    float s=(xy-target).sqrMagnitude;if(s>=score)continue;
                    var blocked=new HashSet<int>(Plan.Occupied);blocked.UnionWith(MachineSeats);blocked.UnionWith(taken);
                    if(!Plan.Connected(blocked)||(Plan.Program!=null&&!Plan.Program.TwoRoutes(blocked)))continue;score=s;best=c;bestBlocked=taken;
                }
                if(best<0)continue;
                t.localScale*=scale;mover.DepartmentTravel*=scale;
                var local=Position(best)-new Vector3(swept.center.x,0,swept.center.z)*scale;
                local.y=Mathf.Clamp(origin.y, .03f-swept.min.y*scale,Plan.Height-.12f-swept.max.y*scale);
                Set(t,local);MachineSeats.UnionWith(bestBlocked);return;
            }
            throw new System.InvalidOperationException("No clearance for department mover "+mover.name);
        }
    }
}
