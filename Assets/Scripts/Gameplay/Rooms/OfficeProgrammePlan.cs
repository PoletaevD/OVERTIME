using System;
using System.Collections.Generic;
namespace Overtime
{
    internal sealed partial class DepartmentPlan
    {
        internal int ProgramAdditions {get;private set;}
        internal bool DoorLoopsBefore {get;private set;}
        internal bool DoorLoopsAfter {get;private set;}
        // No extra geometry in a single-file room. If the supplied shape provides two routes,
        // new furniture must preserve an alternate in case any one intermediate bay is occupied.
        private bool TwoRoutes()
        {
            var parent=new int[Floor.Length];var q=new int[Floor.Length];
            bool Reach(int avoid,bool record){
                Array.Fill(parent,-2);int head=0,end=0;q[end++]=Entrance;parent[Entrance]=-1;
                while(head<end){int c=q[head++];if(c==Exit)return true;
                    for(int j=0;j<4;j++){int n=Neighbor(c,j);if(!IsOpen(c,n)||n==avoid||Occupied.Contains(n)||parent[n]!=-2)continue;
                        parent[n]=c;q[end++]=n;}}
                return false;
            }
            if(!Reach(-1,true))return false;
            var chain=new List<int>();for(int c=parent[Exit];c!=Entrance&&c>=0;c=parent[c])chain.Add(c);
            foreach(int c in chain)if(!Reach(c,false))return false;return true;
        }
        private void ComposeWorkplace()
        {
            DoorLoopsBefore=TwoRoutes();DoorLoopsAfter=DoorLoopsBefore;if(!DoorLoopsBefore)return;
            int extra=Family==DepartmentFamily.Boardroom?4:Family==DepartmentFamily.Workfloor?5:3;
            var pin=new(float x,float z)[]{(-.26f,.36f),(.23f,.69f),(-.42f,.66f),(.41f,.43f),(-.15f,.76f)};
            int mid=Columns/2;
            for(int k=0;k<extra;k++){
                float targetX=Width*pin[k].x*((Seed&4)==0?1:-1),targetZ=Length*pin[k].z;
                var candidates=new List<(float,int,int)>();
                for(int c=0;c<Floor.Length;c++){
                    int row=c/Columns;if(!Inside(c)||row<2||row>=Rows-2||Occupied.Contains(c)||Math.Abs(X(c))<2.1f)continue;
                    int neighbors=0,b=Back(c);for(int j=0;j<4;j++)if(IsOpen(c,Neighbor(c,j)))neighbors++;
                    if(neighbors<2)continue;
                    float dx=X(c)-targetX,dz=Z(c)-targetZ;float score=dx*dx+dz*dz;
                    if(k>1 && b<0)score+=85f;
                    int face=b<0?((row+(Seed&3))&1)*2:(b+2)&3;
                    candidates.Add((score,c,face));
                }
                candidates.Sort((a,b)=>a.Item1!=b.Item1?a.Item1.CompareTo(b.Item1):a.Item2.CompareTo(b.Item2));
                int tries=0;foreach(var e in candidates){
                    if(tries++>=12)break;
                    Occupied.Add(e.Item2);
                    if(!Connected(Occupied)||!TwoRoutes()){Occupied.Remove(e.Item2);continue;}
                    var piece=Family switch{
                      DepartmentFamily.Boardroom=>k==0||k==2?RoomKitPiece.AnchorB:k==1?RoomKitPiece.Service:RoomKitPiece.AnchorC,
                      DepartmentFamily.Workfloor=>k<2?RoomKitPiece.AnchorA:k==2?RoomKitPiece.AnchorB:RoomKitPiece.Service,
                      DepartmentFamily.Dispatch=>k==1?RoomKitPiece.AnchorA:RoomKitPiece.AnchorC,
                      _=>k==0?RoomKitPiece.AnchorC:k==1?RoomKitPiece.AnchorA:RoomKitPiece.Service};
                    Props.Add(new DepartmentProp(e.Item2,e.Item3,piece));ProgramAdditions++;break;
                }
            }
            DoorLoopsAfter=TwoRoutes();
        }
    }
}
