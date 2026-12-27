using System;
using System.Collections.Generic;
using System.Text;

namespace Overtime
{
    // Geometry recipes only. No Unity, process state, IO, or native-room assertions.
    internal enum MeridianUpperKind { None, Gallery, Bridge, Ramp, Terraces }

    internal readonly struct MeridianUpperAnchor
    {
        internal readonly MeridianUpperKind Kind;
        internal readonly int StartX, StartZ, EndX, EndZ, AccessX, AccessZ, AccessX2, AccessZ2;
        internal readonly float Height;
        internal MeridianUpperAnchor(MeridianUpperKind kind, int sx, int sz, int ex, int ez,
            int ax, int az, int ax2, int az2, float height)
        {
            Kind=kind; StartX=sx; StartZ=sz; EndX=ex; EndZ=ez; AccessX=ax; AccessZ=az; AccessX2=ax2; AccessZ2=az2; Height=height;
        }
    }

    internal sealed class MeridianRoomVariant
    {
        internal readonly int Deck, Number, FamilyIndex, Columns, Rows;
        internal readonly string Id, Title;
        internal readonly float Height;
        internal readonly bool IsWing;
        internal readonly MeridianUpperAnchor Upper;
        private readonly string[] _rows;
        private readonly HashSet<int> _partitions = new HashSet<int>();
        private const int EdgeStride = 512;

        // Format: +z increases with rows (entry first). '#' no floor, '.' clear floor;
        // d desk or counter, t table pedestal, f filing rack, b opaque bench/credenza,
        // p concrete planter base, k service kiosk, w solid-backed partition.
        // Capitals set quarter yaw=1. Furnished cells have a floor but are reserved as blocked.
        // Optional partitions: each triple [x,z,dir], dir 0=+z, 1=+x; both sides have floor.
        internal MeridianRoomVariant(int deck, int number, string slug, string title,
            int familyIndex, float height, string[] rows, int[] partitions = null, MeridianUpperAnchor upper = default, bool isWing = false)
        {
            if (rows == null || rows.Length == 0) throw new ArgumentException(nameof(rows));
            Deck=deck; Number=number; Id="office-"+deck+"-"+slug; Title=title;
            FamilyIndex=familyIndex; Height=height; Rows=rows.Length; Columns=rows[0].Length;
            Upper=upper; IsWing=isWing; _rows=(string[])rows.Clone();
            foreach (var row in _rows)
                if (row.Length!=Columns) throw new InvalidOperationException(Id+": nonrectangular row");
            if (partitions == null) return;
            if (partitions.Length%3!=0) throw new ArgumentException(nameof(partitions));
            for (int i=0;i<partitions.Length;i+=3)
            {
                var x=partitions[i]; var z=partitions[i+1]; var d=partitions[i+2];
                if (d<0 || d>1 || !FloorAt(x,z) || !FloorAt(x+(d==1?1:0),z+(d==0?1:0)))
                    throw new InvalidOperationException(Id+": invalid partition "+x+","+z+","+d);
                if (!_partitions.Add(Edge(z*Columns+x,(z+(d==0?1:0))*Columns+x+(d==1?1:0))))
                    throw new InvalidOperationException(Id+": repeated partition");
            }
        }

        internal int Entrance => Columns/2;
        internal int Exit => (Rows-1)*Columns + Columns/2;
        internal int CellCount => Rows*Columns;
        internal int PartitionCount => _partitions.Count;
        internal bool FloorAt(int x,int z) => InBounds(x,z) && _rows[z][x]!='#';
        internal char PropAt(int x,int z)
        {
            if (!FloorAt(x,z)) return '\0';
            char c=_rows[z][x];
            return c=='.'?'\0':char.ToLowerInvariant(c);
        }
        internal int PropQuarterAt(int x,int z) => FloorAt(x,z) && char.IsUpper(_rows[z][x])?1:0;
        internal bool PartitionAt(int x,int z,int direction)
        {
            if (direction<0 || direction>3 || !InBounds(x,z)) return false;
            int nx=x+(direction==1?1:direction==3?-1:0);
            int nz=z+(direction==0?1:direction==2?-1:0);
            return InBounds(nx,nz) && _partitions.Contains(Edge(z*Columns+x,nz*Columns+nx));
        }
        internal bool IsFree(int c) => c>=0 && c<CellCount && FloorAt(c%Columns,c/Columns) && PropAt(c%Columns,c/Columns)=='\0';
        internal int Neighbor(int cell,int dir)
        {
            if (cell<0 || cell>=CellCount || dir<0 || dir>3) return -1;
            int x=cell%Columns+(dir==1?1:dir==3?-1:0);
            int z=cell/Columns+(dir==0?1:dir==2?-1:0);
            return InBounds(x,z)?z*Columns+x:-1;
        }
        private bool InBounds(int x,int z)=>x>=0 && z>=0 && x<Columns && z<Rows;
        private static int Edge(int a,int b)=>Math.Min(a,b)*EdgeStride+Math.Max(a,b);

        internal string TopologyKey(bool furniture)
        {
            // Mirror/reverse equivalent masks intentionally collide; styling/prop types don't count.
            string canonical=null;
            for (int mode=0;mode<4;mode++)
            {
                var s=new StringBuilder(); s.Append(Columns).Append('x').Append(Rows).Append(':');
                for (int z=0;z<Rows;z++)
                for (int x=0;x<Columns;x++)
                {
                    int tx=(mode&1)==0?x:Columns-1-x, tz=(mode&2)==0?z:Rows-1-z;
                    s.Append(!FloorAt(tx,tz)?'#':furniture && PropAt(tx,tz)!='\0'?'x':'.');
                    s.Append(x<Columns-1 && PartitionAt(tx,tz,(mode&1)==0?1:3)?'|':'-');
                    s.Append(z<Rows-1 && PartitionAt(tx,tz,(mode&2)==0?0:2)?'|':'-');
                }
                string candidate=s.ToString();
                if (canonical==null || string.CompareOrdinal(candidate,canonical)<0) canonical=candidate;
            }
            return canonical;
        }

        internal void Validate()
        {
            if (Deck!=1 && Deck!=2 || Number<1 || Number>16 || FamilyIndex/3!=Deck-1 ||
                Columns<7 || Columns%2!=1 || Rows<7 || CellCount>=EdgeStride || Height<5 || Height>14)
                throw new InvalidOperationException(Id+": malformed dimensions/deck or family");
            int floor=0, free=0, furniture=0;
            for (int z=0;z<Rows;z++)
            for (int x=0;x<Columns;x++)
            {
                char c=char.ToLowerInvariant(_rows[z][x]);
                bool trim=z<2 || z>=Rows-2;
                if (trim && Math.Abs(x-Columns/2)<=1 && c!='.')
                    throw new InvalidOperationException(Id+": blocked approach collar");
                if (trim && (PartitionAt(x,z,0) || PartitionAt(x,z,1) || PartitionAt(x,z,2) || PartitionAt(x,z,3)))
                    throw new InvalidOperationException(Id+": partition intersects approach rows");
                if (c=='#') continue;
                floor++;
                if (c=='.') { free++; continue; }
                if (trim || "dtfbpkw".IndexOf(c)<0) throw new InvalidOperationException(Id+": invalid prop "+c);
                furniture++;
            }
            if (furniture<3 || free<28 || !Reach(true,-1,null,out int count) || count!=floor ||
                !Reach(false,-1,null,out count) || count!=free || !TwoRoutes())
                throw new InvalidOperationException(Id+": route connectivity or content density");
            if (Upper.Kind!=MeridianUpperKind.None)
            {
                int dx=Math.Sign(Upper.EndX-Upper.StartX), dz=Math.Sign(Upper.EndZ-Upper.StartZ);
                if ((dx==0)==(dz==0) || Upper.Height<1f || Upper.Height>Height-2.25f ||
                    !FloorAt(Upper.AccessX,Upper.AccessZ) || PropAt(Upper.AccessX,Upper.AccessZ)!='\0' ||
                    !FloorAt(Upper.AccessX2,Upper.AccessZ2) || PropAt(Upper.AccessX2,Upper.AccessZ2)!='\0' ||
                    Upper.AccessX!=Upper.StartX-dx || Upper.AccessZ!=Upper.StartZ-dz ||
                    Upper.AccessX2!=Upper.EndX+dx || Upper.AccessZ2!=Upper.EndZ+dz)
                    throw new InvalidOperationException(Id+": invalid upper axis/access");
                for (int x=Upper.StartX,z=Upper.StartZ;; x+=dx,z+=dz)
                {
                    if (!FloorAt(x,z) || PropAt(x,z)!='\0' || z<2 || z>=Rows-2 ||
                        PartitionAt(x,z,dx>0?1:dx<0?3:dz>0?0:2))
                        throw new InvalidOperationException(Id+": invalid upper floor projection");
                    if (x==Upper.EndX && z==Upper.EndZ) break;
                }
                int entryDirection=dx>0?1:dx<0?3:dz>0?0:2;
                if (PartitionAt(Upper.AccessX,Upper.AccessZ,entryDirection) ||
                    !TwoRoutes(new HashSet<int> { Upper.StartZ*Columns+Upper.StartX,Upper.EndZ*Columns+Upper.EndX }))
                    throw new InvalidOperationException(Id+": upper ramp reservations cut the floor routes");
            }
        }

        internal bool TwoRoutes(HashSet<int> temporaryUnavailable = null)
        {
            var parent=new int[CellCount];
            if (!Reach(false,-1,temporaryUnavailable,out _,parent)) return false;
            // Each path vertex dominator must be on this path. If omitting each internal vertex
            // leaves an entry-to-exit path, the graph has two internally vertex-disjoint routes.
            for (int c=parent[Exit]; c!=Entrance; c=parent[c])
                if (!Reach(false,c,temporaryUnavailable,out _)) return false;
            return true;
        }

        private bool Reach(bool includeFurnished,int avoid,HashSet<int> temporaryUnavailable,out int visitedCount,int[] parent=null)
        {
            int[] seen=parent??new int[CellCount]; Array.Fill(seen,-2);
            var q=new int[CellCount]; int i=0,n=0;
            if (temporaryUnavailable?.Contains(Entrance)==true ||
                temporaryUnavailable?.Contains(Exit)==true) { visitedCount=0; return false; }
            q[n++]=Entrance; seen[Entrance]=-1;
            while (i<n)
            {
                int c=q[i++], x=c%Columns,z=c/Columns;
                for (int dir=0;dir<4;dir++)
                {
                    int d=Neighbor(c,dir);
                    if (d<0 || seen[d]!=-2 || d==avoid || temporaryUnavailable?.Contains(d)==true ||
                        PartitionAt(x,z,dir) || !(includeFurnished?FloorAt(d%Columns,d/Columns):IsFree(d))) continue;
                    seen[d]=c; q[n++]=d;
                }
            }
            visitedCount=n;
            return seen[Exit]!=-2;
        }
    }

    internal static partial class MeridianVariantCatalog
    {
        internal const int PerDeck = 16;
        internal static MeridianRoomVariant Get(int deck,int index)
        {
            if (deck<1 || deck>2 || index<0 || index>=PerDeck)
                throw new ArgumentOutOfRangeException(deck<1 || deck>2 ? nameof(deck) : nameof(index));
            return Data[(deck-1)*PerDeck+index];
        }

        // Stable permutation rank; used-mask owned by one fixed route composition (never by
        // live visitation order). If all 16 used, start next bag, retaining sibling exclusion.
        // A mask can additionally blacklist ineligible indices; caller can keep authored room fallback.
        internal static int PickIndex(int deck,int runSeed,int stableNode,int depth,ushort usedMask=0,ushort excludeMask=0)
        {
            if (deck<1 || deck>2) throw new ArgumentOutOfRangeException(nameof(deck));
            uint state;
            unchecked { state=Mix((uint)runSeed ^ ((uint)stableNode*0x85ebca6bu) ^ ((uint)depth*0xc2b2ae35u) ^ ((uint)deck*0x9e3779b9u)); }
            int start=(int)(state&15u), step=2*(int)((state>>8)&7u)+1;
            int blocked=usedMask|excludeMask;
            if (blocked==ushort.MaxValue) blocked=excludeMask;
            if (blocked==ushort.MaxValue) return -1;
            for (int i=0;i<PerDeck;i++)
            {
                int next=(start+i*step)&15;
                if ((blocked&(1<<next))==0) return next;
            }
            return -1;
        }

        private static uint Mix(uint x)
        {
            unchecked { x^=x>>16; x*=0x7feb352du; x^=x>>15; x*=0x846ca68bu; return x^(x>>16); }
        }
    }
}
