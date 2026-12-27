using UnityEngine;
namespace Overtime
{
    internal sealed class DepartmentRecipe
    {
        internal readonly DepartmentFamily Family;
        internal readonly int Seed;
        internal readonly MeridianRoomVariant Program;
        internal string Title => Program?.Title ?? (Family switch
        {
            DepartmentFamily.Workfloor=>(Seed&1)==0?"Administration Workfloor":"Claims Office",
            DepartmentFamily.Boardroom=>(Seed&1)==0?"Executive Boardroom":"Committee Chamber",
            DepartmentFamily.Dispatch=>(Seed&1)==0?"Freight Dispatch":"Distribution Floor",
            DepartmentFamily.TapeArchive=>(Seed&1)==0?"Cold Tape Archive":"Records Stacks",
            DepartmentFamily.Relay=>(Seed&1)==0?"Signal Relay":"Switching Exchange",
            _=>(Seed&1)==0?"Coolant Plant":"Pump Hall"
        });
        private DepartmentPlan _plan;
        internal DepartmentPlan Plan => _plan ??= Program==null?new DepartmentPlan(Seed,Family):new DepartmentPlan(Seed,Program);
        internal DepartmentRecipe(DepartmentFamily family,int seed) { Family=family; Seed=seed; }

        internal DepartmentRecipe(MeridianRoomVariant program,int seed) { Program=program;Family=(DepartmentFamily)program.FamilyIndex;Seed=seed; }
        // Enabled only after an all-program native matrix; fixed lobby, bosses and authored gates
        // still follow the original schedule. Pure catalog selection is independent of play order.
        private static readonly bool ProgrammePoolLive=true;
        internal static void Assign(RoutePlan route,int seed)
        {
            // Fixed independent PRNG: visiting one branch cannot change the other.
            int previous=0;
            var usage=new int[6];ushort[] bags=new ushort[3];
            for(int depth=0;depth<route.Count;depth++)
            {
                int siblings=0;ushort[] siblingVariants=new ushort[3];
                foreach(var n in route.At(depth))
                {
                    // The encounter definition still owns weapons, enemy composition and rewards;
                    // only its interior is swapped. The separate orientation copy is not part of this route.
                    if(depth==0 && n.Deck==1 && n.Room.Id=="checkpoint"){
                        n.Interior=new DepartmentRecipe(MeridianVariantCatalog.Get(1,0),RoomRandom.Mix(seed,n.Id,257));
                        continue;
                    }
                    if(n.Deck<1 || (n.Deck==1 && n.Room.Category is RoomCategory.Entry or RoomCategory.Containment or RoomCategory.Executor)
                        || n.Room.Id is "atrium" or "annex-negative" or "annex-intake" or "annex-registrar" or "annex-spool" or "annex-seal" || n.Room.Id==DeadAirArena.RoomId)continue;
                    if(ProgrammePoolLive && !n.Room.IsQuiet && n.Room.Prefab.Encounter.Boss==null){
                        int deck=n.Deck;int idx;
                        if(deck==1){
                            // Campaign depth, not visit order. Choices across the same branch remain distinct;
                            // exhaust only the current department group before repeating an interior.
                            const ushort offices=(1<<1)|(1<<2)|(1<<8)|(1<<9)|(1<<10)|(1<<12);
                            const ushort dining=(1<<5)|(1<<6);
                            const ushort assembly=(1<<1)|(1<<4)|(1<<11)|(1<<15);
                            ushort eligible=depth<=3?offices:depth<=5?dining:assembly;
                            // One branch leads to the floor's major space; other doors still draw a different
                            // office, coffee commons or gathering place. No change to the chosen encounter.
                            int landmark=depth==1?1:depth==4?5:depth==6?4:-1;
                            ushort excluded=(ushort)(~eligible|siblingVariants[deck]);
                            idx=landmark>=0 && siblingVariants[deck]==0?landmark:
                                MeridianVariantCatalog.PickIndex(deck,seed,n.Id,depth,bags[deck],excluded);
                        }else{
                            // Order the operating departments, never the encounters. Side contracts
                            // use a related programme; the fixed shaft, gates and boss are skipped above.
                            int stop=depth-MeridianCampaign.SecurityLength;
                            (int landmark,int pool)=stop switch {
                                1=>(3,(1<<0)|(1<<1)|(1<<3)|(1<<8)|(1<<12)),
                                2=>(5,(1<<5)|(1<<6)|(1<<12)|(1<<13)),
                                3=>(4,(1<<2)|(1<<4)|(1<<10)|(1<<14)),
                                4=>(7,(1<<5)|(1<<7)|(1<<11)|(1<<13)),
                                6=>(9,(1<<2)|(1<<9)|(1<<10)|(1<<15)),
                                _=>(-1,ushort.MaxValue)
                            };
                            idx=landmark>=0 && siblingVariants[deck]==0?landmark:
                                stop==6 && siblingVariants[deck]!=0 && (siblingVariants[deck]&(1<<2))==0?2:
                                MeridianVariantCatalog.PickIndex(deck,seed,n.Id,depth,bags[deck],(ushort)(~pool|siblingVariants[deck]));
                        }
                        if(idx>=0){
                            if(bags[deck]==ushort.MaxValue)bags[deck]=0;
                            ushort flag=(ushort)(1<<idx);bags[deck]|=flag;siblingVariants[deck]|=flag;
                            n.Interior=new DepartmentRecipe(MeridianVariantCatalog.Get(deck,idx),RoomRandom.Mix(seed,n.Id,idx+257*deck));
                            continue;
                        }
                    }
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
