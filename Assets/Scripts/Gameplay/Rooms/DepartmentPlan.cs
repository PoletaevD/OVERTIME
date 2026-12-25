using System;
using System.Collections.Generic;

namespace Overtime
{
    // Geometry is planned without Unity objects or physics. This lets route planning,
    // replays, content tools and tests sample exactly the same footprint and door graph.
    internal enum DepartmentFamily { Workfloor, Boardroom, Dispatch, TapeArchive, Relay, Coolant }
    internal enum DepartmentShape { LongHall, Corner, MeetingT, TwinCourts, OfficeCross, ArchiveRing, Staggered, DoubleVault, SplitStack, ServiceCross }
    internal enum RoomKitPiece { WallA, WallB, Floor, Ceiling, Divider, Portal, AnchorA, AnchorB, Service, Light, FloorB, CeilingB, AnchorC }

    internal struct RoomRandom
    {
        private uint _state;
        internal RoomRandom(int seed) { _state = seed == 0 ? 0x9e3779b9u : unchecked((uint)seed); Next(); }
        private uint Next() { uint x = _state; x ^= x << 13; x ^= x >> 17; x ^= x << 5; return _state=x; }
        internal int Range(int a,int b) => a+(int)(Next()%(uint)(b-a));
        internal bool Coin() => (Next() & 1u)!=0;
        internal static int Mix(int a,int b,int c)
        {
            unchecked { uint x=(uint)a ^ ((uint)b*0x85ebca6bu) ^ ((uint)c*0xc2b2ae35u); x^=x>>16; x*=0x7feb352du; x^=x>>15; x*=0x846ca68bu; return (int)(x^(x>>16)); }
        }
    }

    internal readonly struct DepartmentEdge
    {
        internal readonly int A,B;
        internal DepartmentEdge(int a,int b) { A=Math.Min(a,b); B=Math.Max(a,b); }
        internal int Key => A*512+B;
    }
    internal readonly struct DepartmentProp
    {
        internal readonly int Cell,Quarter;
        internal readonly RoomKitPiece Piece;
        internal DepartmentProp(int cell,int quarter,RoomKitPiece piece) { Cell=cell; Quarter=quarter; Piece=piece; }
    }

    internal sealed partial class DepartmentPlan
    {
        internal const float Pitch=4f;
        private readonly int[] _visited, _queue;
        private int _version;
        internal readonly int Seed,Columns,Rows;
        internal readonly float Height;
        internal readonly DepartmentFamily Family;
        internal readonly DepartmentShape Shape;
        internal readonly bool[] Floor;
        internal readonly List<DepartmentEdge> Partitions=new();
        internal readonly HashSet<int> Edges=new();
        internal readonly List<DepartmentProp> Props=new();
        internal readonly HashSet<int> Occupied=new();
        internal bool IsAnnex => (int)Family>=3;
        internal float Length => Rows*Pitch;
        internal float Width => Columns*Pitch;
        internal int Entrance => Columns/2;
        internal int Exit => (Rows-1)*Columns+Columns/2;
        internal int CoreCount {get;private set;}
        internal readonly int ArchitecturalRhythm,PanelPhase,FloorVariant,CeilingVariant;

        internal DepartmentPlan(int seed,DepartmentFamily family)
        {
            Family=family;Seed=seed;
            var r=new RoomRandom(seed);
            // Program-specific proportions. Broad hearing rooms, long freight paths, compact relay halls.
            int baseline=family switch { DepartmentFamily.Boardroom=>9, DepartmentFamily.Dispatch=>7, DepartmentFamily.TapeArchive=>9, DepartmentFamily.Coolant=>9, _=>7 };
            Columns=baseline+2*r.Range(0,2);
            Rows=family switch { DepartmentFamily.Boardroom=>r.Range(6,10), DepartmentFamily.Dispatch=>r.Range(9,14), DepartmentFamily.TapeArchive=>r.Range(9,13), _=>r.Range(7,12) };
            Height=(family switch {DepartmentFamily.Boardroom=>6,DepartmentFamily.Coolant=>8,DepartmentFamily.Dispatch=>8,_=>6})+2*r.Range(0,3);
            int ticket=r.Range(0,10);
            // Each function has two preferred envelopes, with rarer alternatives.
            int preferred=family switch {DepartmentFamily.Workfloor=>1,DepartmentFamily.Boardroom=>2,DepartmentFamily.Dispatch=>0,
                DepartmentFamily.TapeArchive=>0,DepartmentFamily.Relay=>2,_=>3};
            int kind=ticket<3?preferred:ticket<5?(preferred+2)%5:r.Range(0,5);Shape=(DepartmentShape)(kind+(IsAnnex?5:0));
            ArchitecturalRhythm=r.Range(2,5); PanelPhase=r.Range(0,7); FloorVariant=r.Range(0,4); CeilingVariant=r.Range(0,4);
            Floor=new bool[Columns*Rows]; _visited=new int[Floor.Length];_queue=new int[Floor.Length]; bool mirror=r.Coin(),reverse=r.Coin();
            int split=r.Range(2,Rows-2),cut=r.Range(2,Math.Max(3,Columns/2)),mid=Columns/2;
            for(int z=0;z<Rows;z++)
            for(int x=0;x<Columns;x++)
            {
                int i=mirror?Columns-1-x:x, j=reverse?Rows-1-z:z;
                bool on=Shape switch
                {
                    DepartmentShape.LongHall=>!(j<2 && i<cut || j>=Rows-2 && i>=Columns-cut),
                    DepartmentShape.Corner=>!(j<split && i<cut+1),
                    DepartmentShape.MeetingT=>j>=split || Math.Abs(i-mid)<=mid-2,
                    DepartmentShape.TwinCourts=>!(j>1 && j<split && i>=Columns-cut || j>=split && j<Rows-1 && i<cut),
                    DepartmentShape.OfficeCross=>(j>=split-1 && j<=split+1) || (i>=2 && i<Columns-2),
                    DepartmentShape.ArchiveRing=>!(j>=2 && j<Rows-2 && i>=mid && i<mid+2),
                    DepartmentShape.Staggered=>!(j<split && i<cut || j>=split && i>=Columns-cut),
                    DepartmentShape.DoubleVault=>j<split-1 || j>split || Math.Abs(i-mid)<=1,
                    DepartmentShape.SplitStack=>!(j>=2 && j<Rows-2 && (i==2 || i==Columns-3)),
                    _=> (j>=split-1 && j<split+2) || Math.Abs(i-mid)<=2
                };
                if((j<2 || j>=Rows-2) && Math.Abs(i-mid)<=1)on=true;
                Floor[z*Columns+x]=on;
                if(on)CoreCount++;
            }
            // In a separated wing two opposite cut-outs are never connected by a single-point diagonal.
            if(!Connected(null))throw new InvalidOperationException("Footprint is disconnected: "+Shape);
            CutPartitions(ref r); Furnish(ref r); ComposeProgram(ref r); ComposeWorkplace();
        }

        internal int Neighbor(int cell,int dir)
        {
            int x=cell%Columns,z=cell/Columns;
            switch(dir&3){case 0:z++;break;case 1:x++;break;case 2:z--;break;default:x--;break;}
            return x<0 || z<0 || x>=Columns || z>=Rows ? -1 : z*Columns+x;
        }
        internal bool Inside(int c) => c>=0 && c<Floor.Length && Floor[c];
        internal bool Closed(int a,int b)=>Edges.Contains(new DepartmentEdge(a,b).Key);
        internal bool IsOpen(int a,int b) => Inside(a) && Inside(b) && !Closed(a,b);
        internal float X(int c)=>(c%Columns-Columns/2)*Pitch;
        internal float Z(int c)=>(c/Columns+.5f)*Pitch;
        internal int At(float x,float z)
        {
            int ix=(int)Math.Floor(x/Pitch+Columns*.5f), iz=(int)Math.Floor(z/Pitch);
            return ix<0||iz<0||ix>=Columns||iz>=Rows ? -1 : iz*Columns+ix;
        }

        internal bool Connected(HashSet<int> occupied)
        {
            int expected=CoreCount-(occupied?.Count??0); if(expected<=0)return false;
            var visited=_visited; var queue=_queue; int version=++_version,front=0,tail=0;
            queue[tail++]=Entrance; visited[Entrance]=version;
            while(front<tail)
            {
                int c=queue[front++];
                for(int d=0;d<4;d++){int n=Neighbor(c,d);if(!IsOpen(c,n)||visited[n]==version||occupied?.Contains(n)==true)continue; visited[n]=version;queue[tail++]=n;}
            }
            return tail==expected && visited[Exit]==version;
        }

        private void CutPartitions(ref RoomRandom r)
        {
            // Each run is a contiguous internal screen or service wall. Openings are
            // real omitted wall edges. Reject the entire cut if it isolates even one bay.
            int target=Family switch {DepartmentFamily.Boardroom=>2,DepartmentFamily.TapeArchive=>4,_=>3};
            for(int attempt=0,accepted=0;attempt<48&&accepted<target;attempt++)
            {
                bool along=r.Coin(); int dir=along?1:0;
                int col=along?r.Range(1,Columns-2):r.Range(0,Math.Max(1,Columns-3));
                int row=along?r.Range(2,Math.Max(3,Rows-3)):r.Range(2,Rows-2);
                int span=r.Range(2,along?Math.Min(6,Rows-row+1):Math.Min(6,Columns-col+1));
                var cut=new List<DepartmentEdge>();int door=span>=4?r.Range(1,span-1):-1;
                for(int k=0;k<span;k++)
                {
                    int x=col+(along?0:k),z=row+(along?k:0);
                    if(z<2||z>=Rows-2||x>=Columns||k==door)continue;
                    int c=z*Columns+x,n=Neighbor(c,dir); if(!Inside(c)||!Inside(n)||Closed(c,n))continue;
                    var e=new DepartmentEdge(c,n);Edges.Add(e.Key);cut.Add(e);
                }
                if(cut.Count<2||!Connected(null)){foreach(var e in cut)Edges.Remove(e.Key);continue;}
                Partitions.AddRange(cut);accepted++;
            }
        }

        private int Back(int c)
        {
            for(int d=0;d<4;d++)if(!IsOpen(c,Neighbor(c,d)))return d;
            return -1;
        }
        private int Toward(int from,int to)
        {
            float x=X(to)-X(from),z=Z(to)-Z(from);
            return Math.Abs(x)>Math.Abs(z)?(x>0?1:3):(z>0?0:2);
        }
        private float Distance(int c,int other)
        {
            float x=X(c)-X(other),z=Z(c)-Z(other);return x*x+z*z;
        }

        // Separate safe sockets from semantic composition. A boardroom is a single
        // hearing table aimed at a projection cabinet, not a maze of repeated conference
        // tables; an archive is primarily banks of media, not inspection desks everywhere.
        private void ComposeProgram(ref RoomRandom r)
        {
            if(Props.Count<3)
            {
                for(int c=0;c<Floor.Length && Props.Count<3;c++)
                {
                    if(!Inside(c)||Occupied.Contains(c)||Math.Abs(X(c))<7||c/Columns<2||c/Columns>=Rows-2)continue;
                    int neighbours=0;bool adjacent=false;
                    for(int d=0;d<4;d++){int n=Neighbor(c,d);if(IsOpen(c,n))neighbours++;if(Occupied.Contains(n))adjacent=true;}
                    if(neighbours<2||adjacent)continue;
                    Occupied.Add(c);if(!Connected(Occupied)){Occupied.Remove(c);continue;}
                    int back=Back(c);Props.Add(new DepartmentProp(c,back<0?0:(back+2)&3,RoomKitPiece.AnchorC));
                }
            }
            if(Props.Count==0)return;
            int hero=0,display=-1;float best=float.PositiveInfinity;
            for(int i=0;i<Props.Count;i++)
            {
                int c=Props[i].Cell;float x=X(c),z=Z(c)-Length*.52f;
                float cost=x*x+z*z+(Back(c)>=0?110f:0);
                if(cost<best){best=cost;hero=i;}
            }
            int anchor=Props[hero].Cell;best=float.PositiveInfinity;
            for(int i=0;i<Props.Count;i++)
            {
                if(i==hero)continue;int c=Props[i].Cell,b=Back(c),toward=Toward(c,anchor);
                float cost=Math.Abs(Distance(c,anchor)-96f)+(b<0?180:((b+2)&3)!=toward?90:0);
                if(cost<best){best=cost;display=i;}
            }
            int rowAxis=Rows>=Columns?0:1, extra=0;
            var arranged=new List<DepartmentProp>(Props.Count);
            for(int i=0;i<Props.Count;i++)
            {
                var socket=Props[i];int c=socket.Cell,b=Back(c);
                int face=b<0?socket.Quarter:(b+2)&3;
                RoomKitPiece item=RoomKitPiece.AnchorA;
                if(Family==DepartmentFamily.Boardroom)
                {
                    if(i==hero){item=RoomKitPiece.AnchorA;if(display>=0)face=(Toward(c,Props[display].Cell)+1)&3;}
                    else if(i==display){item=RoomKitPiece.AnchorB;if(b<0)face=Toward(c,anchor);}
                    else if(b>=0&&extra<3){item=extra++==0?RoomKitPiece.Service:RoomKitPiece.AnchorC;}
                    else {Occupied.Remove(c);continue;}
                }
                else if(Family==DepartmentFamily.Workfloor)
                {
                    if(i==hero||b<0||i%3==0){item=RoomKitPiece.AnchorA;if(b<0)face=((c/Columns+PanelPhase)&1)*2;}
                    else item=i%5==1?RoomKitPiece.AnchorC:i%4==0?RoomKitPiece.Service:RoomKitPiece.AnchorB;
                }
                else if(Family==DepartmentFamily.Dispatch)
                {
                    item=i==hero||b<0&&i%3!=0?RoomKitPiece.AnchorA:i%4==1?RoomKitPiece.AnchorC:b>=0&&i%3==0?RoomKitPiece.AnchorB:RoomKitPiece.Service;
                    if(item==RoomKitPiece.AnchorA)face=(rowAxis+1)&3;
                }
                else if(Family==DepartmentFamily.TapeArchive || Family==DepartmentFamily.Relay)
                {
                    if(i==display || (Props.Count>14 && i==Props.Count-1 && i!=hero))item=RoomKitPiece.AnchorB;
                    else if(i!=hero && i%5==2 && b>=0)item=RoomKitPiece.AnchorC;
                    else if(i!=hero && i%7==3 && b>=0)item=RoomKitPiece.Service;
                    else {item=RoomKitPiece.AnchorA;if(b<0)face=(rowAxis+((c%Columns&1)==0?1:3))&3;}
                }
                else
                {
                    if(i==hero || i!=display&&extra==0&&Distance(c,anchor)>185f){item=RoomKitPiece.AnchorA;if(i!=hero)extra++;}
                    else if(i==display || b<0||i%3==0)item=RoomKitPiece.AnchorB;
                    else item=i%3==1?RoomKitPiece.AnchorC:RoomKitPiece.Service;
                }
                arranged.Add(new DepartmentProp(c,face,item));
            }
            Props.Clear();Props.AddRange(arranged);
        }

        private void Furnish(ref RoomRandom r)
        {
            // Furniture belongs to a zone: either a perimeter service wall, a partition
            // back, or a program-specific island with at least two open sides.
            int desired=Math.Min(CoreCount/5,21);
            for(int n=0;n<Floor.Length*4&&Props.Count<desired;n++)
            {
                int c=r.Range(0,Floor.Length),row=c/Columns;
                if(!Inside(c)||row<2||row>=Rows-2||Occupied.Contains(c))continue;
                int start=r.Range(0,4),back=-1,open=0;
                for(int d=0;d<4;d++){int dir=(start+d)&3,b=Neighbor(c,dir); if(!IsOpen(c,b)){if(back<0)back=dir;}else open++;}
                if(open<2)continue;
                var type=Props.Count%5==4 ? RoomKitPiece.Service : (r.Coin()?RoomKitPiece.AnchorA:RoomKitPiece.AnchorB);
                if(type==RoomKitPiece.Service&&back<0)continue;
                // Local services (printer, control box, manifold, planter) sit against an
                // actual boundary; in freight spaces a pallet can form an island.
                if(Props.Count%6==2&&(back>=0||Family==DepartmentFamily.Dispatch))type=RoomKitPiece.AnchorC;
                if(back<0 && (Family==DepartmentFamily.TapeArchive || Family==DepartmentFamily.Relay) && c%2!=0)continue;
                // Keep one free aisle next to every chair, shelf, or console; retain loops.
                bool adjacent=false;
                for(int d=0;d<4;d++)if(Occupied.Contains(Neighbor(c,d)))adjacent=true;
                if(adjacent)continue;
                Occupied.Add(c);if(!Connected(Occupied)){Occupied.Remove(c);continue;}
                int face=back<0 ? (r.Coin()?0:2) : ((back+2)&3);
                Props.Add(new DepartmentProp(c,face,type));
            }
        }
    }
}
