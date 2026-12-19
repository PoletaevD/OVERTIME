using UnityEngine;
namespace Overtime
{
    internal sealed class DepartmentRecipe
    {
        internal readonly DepartmentFamily Family;
        internal readonly int Seed;
        internal string Title => Family switch
        {
            DepartmentFamily.Workfloor=>(Seed&1)==0?"Administration Workfloor":"Claims Office",
            DepartmentFamily.Boardroom=>(Seed&1)==0?"Executive Boardroom":"Committee Chamber",
            DepartmentFamily.Dispatch=>(Seed&1)==0?"Freight Dispatch":"Distribution Floor",
            DepartmentFamily.TapeArchive=>(Seed&1)==0?"Cold Tape Archive":"Records Stacks",
            DepartmentFamily.Relay=>(Seed&1)==0?"Signal Relay":"Switching Exchange",
            _=>(Seed&1)==0?"Coolant Plant":"Pump Hall"
        };
        private DepartmentPlan _plan;
        internal DepartmentPlan Plan => _plan ??= new DepartmentPlan(Seed,Family);
        internal DepartmentRecipe(DepartmentFamily family,int seed) { Family=family; Seed=seed; }

        internal static void Assign(RoutePlan route,int seed)
        {
            // Fixed independent PRNG: visiting one branch cannot change the other.
            int previous=0;
            var usage=new int[6];
            for(int depth=0;depth<route.Count;depth++)
            {
                int siblings=0;
                foreach(var n in route.At(depth))
                {
                    if(n.Deck<1 || (n.Deck==1 && n.Room.Category is RoomCategory.Entry or RoomCategory.Containment or RoomCategory.Executor)
                        || n.Room.Id is "atrium" or "annex-negative" or "annex-intake" or "annex-registrar" or "annex-spool" or "annex-seal" || n.Room.Id==DeadAirArena.RoomId)continue;
                    int first=n.Deck==2?3:0; var rng=new RoomRandom(RoomRandom.Mix(seed,n.Id,depth));
                    int best=-1,score=int.MinValue;
                    for(int i=first;i<first+3;i++)
                    {
                        if((siblings & 1<<i)!=0)continue;
                        int old=(previous & 1<<i)!=0?500:0;
                        int s=rng.Range(0,40)-old-usage[i]*19;
                        if(i==2 && n.Room.Category==RoomCategory.Logistics || i==1 && n.Room.Category==RoomCategory.Assessment ||
                            i==3 && n.Room.Id=="annex-index" || i==5 && n.Room.Id=="annex-cold")s+=14;
                        if(s>score){best=i;score=s;}
                    }
                    n.Interior=new DepartmentRecipe((DepartmentFamily)best,RoomRandom.Mix(seed,n.Id,best+217));
                    usage[best]++; siblings|=1<<best;
                }
                previous=siblings;
            }
        }

        internal Bounds Bounds(Pose placement)
        {
            var p=Plan; var min=new Vector3(-p.Width*.5f-.62f,-.78f,-.60f);
            var max=new Vector3(p.Width*.5f+.62f,p.Height+.72f,p.Length+.28f);
            var result=new Bounds(placement.position + placement.rotation*min,Vector3.zero);
            for(int i=1;i<8;i++)result.Encapsulate(placement.position + placement.rotation*new Vector3((i&1)!=0?max.x:min.x,(i&2)!=0?max.y:min.y,(i&4)!=0?max.z:min.z));
            return result;
        }
    }
}
