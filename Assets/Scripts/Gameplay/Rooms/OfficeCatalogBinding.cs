using System;
using System.Collections.Generic;
namespace Overtime
{
    internal sealed partial class DepartmentPlan
    {
        internal readonly MeridianRoomVariant Program;
        // Walkers can use ramps and circulate under galleries. Do not select either
        // access or a bridge as an enemy's spawn/first patrol point or moving hazard seat.
        internal readonly HashSet<int> VerticalStations=new();
        internal DepartmentPlan(int seed,MeridianRoomVariant program)
        {
            Program=program??throw new ArgumentNullException(nameof(program));Seed=seed;
            Family=(DepartmentFamily)program.FamilyIndex;Columns=program.Columns;Rows=program.Rows;Height=program.Height;
            Shape=(DepartmentShape)(program.Number%5+(IsAnnex?5:0));
            var r=new RoomRandom(seed);ArchitecturalRhythm=r.Range(2,4);PanelPhase=r.Range(0,7);FloorVariant=r.Range(0,4);CeilingVariant=r.Range(0,4);
            Floor=new bool[Columns*Rows];_visited=new int[Floor.Length];_queue=new int[Floor.Length];
            for(int z=0;z<Rows;z++)for(int x=0;x<Columns;x++){
                int c=z*Columns+x;Floor[c]=program.FloorAt(x,z);if(!Floor[c])continue;CoreCount++;
                var tag=program.PropAt(x,z);if(tag!='\0'){
                    Occupied.Add(c);Props.Add(new DepartmentProp(c,program.PropQuarterAt(x,z),
                        tag=='d'||tag=='t'?RoomKitPiece.AnchorA:tag=='f'||tag=='k'?RoomKitPiece.AnchorB:RoomKitPiece.AnchorC));
                }
                for(int d=0;d<2;d++)if(program.PartitionAt(x,z,d)){
                    var edge=new DepartmentEdge(c,Neighbor(c,d));Partitions.Add(edge);Edges.Add(edge.Key);
                }
            }
            if(program.Upper.Kind!=MeridianUpperKind.None){
                var u=program.Upper;int dx=Math.Sign(u.EndX-u.StartX),dz=Math.Sign(u.EndZ-u.StartZ);
                for(int x=u.AccessX,z=u.AccessZ;;x+=dx,z+=dz){
                    VerticalStations.Add(z*Columns+x);if(x==u.AccessX2&&z==u.AccessZ2)break;
                }
            }
            DoorLoopsBefore=program.TwoRoutes();DoorLoopsAfter=TwoRoutes();ProgramAdditions=Props.Count;
            if(!Connected(Occupied)||!DoorLoopsAfter)throw new InvalidOperationException("Office route invalid: "+program.Id);
        }
    }
}
