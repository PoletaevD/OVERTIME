using UnityEngine;
using TMPro;
using static Overtime.MeridianPalette;
namespace Overtime
{
    internal sealed partial class MeridianHall
    {
        private static readonly Vector3[,] DeptEnvelope={
            {new(3.4f,1.5f,2.4f),new(2.3f,1.25f,.85f),new(1.2f,1.15f,.72f)},
            {new(3.8f,1.3f,2.8f),new(2.8f,2.2f,.85f),new(1.2f,1.2f,.7f)},
            {new(3.5f,1.35f,1.6f),new(2.3f,1.8f,1.2f),new(1.4f,1.65f,.85f)},
            {new(2.1f,2.8f,1),new(2.6f,1.6f,1.4f),new(1.45f,1.25f,.8f)},
            {new(2.5f,2.6f,1.05f),new(2.1f,1.8f,1.3f),new(1.25f,1.5f,.78f)},
            {new(3.55f,2.25f,1.7f),new(2.8f,1.65f,1.45f),new(1.3f,1.15f,.78f)}
        };

        // Selected current first-deck programmes only. A visual roll cannot consume any shared RNG.
        internal static bool TryDepartmentVista(DepartmentPlan plan,out int face,out int start)
        {
            face=start=-1;
            var room=plan.Program;
            if(room==null || room.Deck!=1 || room.Number is not (1 or 2 or 16) ||
                plan.Width<28f || plan.Height<6f || plan.Rows<8) return false;
            var choice=unchecked((uint)RoomRandom.Mix(plan.Seed,room.Number,0x1C170517));
            if((choice&1u)!=0) return false; // one half of these three programmes, before geometry eligibility
            var picks=0;
            for(int side=0;side<2;side++)
            {
                var outX=side==0?0:plan.Columns-1;
                var inX=side==0?1:plan.Columns-2;
                var dir=side==0?3:1;
                for(int z=2; z+3<=plan.Rows-2; z++)
                {
                    bool uninterrupted=true;
                    for(int zz=z;zz<z+3;zz++)
                    {
                        var outer=zz*plan.Columns+outX;
                        if(!room.IsFree(outer) || !room.IsFree(zz*plan.Columns+inX) ||
                           plan.Inside(plan.Neighbor(outer,dir)) ||
                           room.PartitionAt(outX,zz,(dir+2)&3) ||
                           (zz<z+2 && room.PartitionAt(outX,zz,0)))
                        {
                            uninterrupted=false;
                            break;
                        }
                    }
                    if(!uninterrupted) continue;
                    picks++;
                    // Independent weighting among actual windows and both sides; no layout rewrite.
                    if(unchecked((uint)RoomRandom.Mix(plan.Seed,dir,z+907))%(uint)picks==0)
                        { face=dir; start=z; }
                }
            }
            return picks!=0;
        }

        // Walking in through the entrance faces local +Z, even when the route rotates the room.
        internal static bool IsForum(DepartmentPlan plan) => plan.Program is { Deck:1, Number:1 };

        internal enum VistaSide { None=0, Left=1, Right=2, Both=3 }

        internal static int DepartmentVistaOuterCell(DepartmentPlan plan,int row,int direction)
        {
            if(row<0 || row>=plan.Rows || (direction!=1 && direction!=3))return -1;
            int step=direction==1?-1:1;
            for(int x=direction==1?plan.Columns-1:0; x>=0 && x<plan.Columns; x+=step)
            {
                int c=row*plan.Columns+x;
                if(plan.Inside(c))return c; // Start from exposed space: holes inside a row are never a facade.
            }
            return -1;
        }

        internal static VistaSide DepartmentVistaSides(DepartmentPlan plan)
        {
            // Preserve the live programme/rare roll/geometry eligibility, not just its approximate rate.
            if(IsForum(plan))return VistaSide.Left;
            if(plan.Program is { Deck:2 } annex){
                if(annex.Number==10)return VistaSide.Both;
                if(annex.Number==4)return VistaSide.Left;
                if(annex.Number==3)return VistaSide.Right;
            }
            if(!TryDepartmentVista(plan,out _,out _))return VistaSide.None;
            bool left=true,right=true;
            for(int row=0;row<plan.Rows;row++)
            {
                left&=DepartmentVistaOuterCell(plan,row,3)>=0;
                right&=DepartmentVistaOuterCell(plan,row,1)>=0;
            }
            if(!left || !right)return left?VistaSide.Left:right?VistaSide.Right:VistaSide.None;
            // Independent, stable visual roll. No route/loot RNG or changes to the layout.
            uint roll=unchecked((uint)RoomRandom.Mix(plan.Seed,plan.Program.Number,0x4C8A392F));
            return (VistaSide)(1+roll%3u);
        }

        internal static bool IsDepartmentVistaWall(DepartmentPlan plan,VistaSide sides,int cell,int direction)
        {
            VistaSide side=direction==1?VistaSide.Right:direction==3?VistaSide.Left:VistaSide.None;
            return (sides&side)!=0 && cell>=0 && plan.Inside(cell) &&
                cell==DepartmentVistaOuterCell(plan,cell/plan.Columns,direction);
        }

        // One opaque, layered city renderer per selected exterior wall. Never a real opening,
        // scene copy, reflection camera or view into a corridor/another room.
        private void BuildDepartmentVista(DepartmentPlan plan,int direction)
        {
            int side=direction==1?1:-1;
            Vector3 outward=Vector3.right*side;
            Vector3 along=Vector3.back*side; // Panel winding takes Cross(up, along), facing the room
            const float edge=DepartmentPlan.Pitch*.5f;
            const float channel=.096f;
            var mesh=new MeridianMesh();
            for(int row=0;row<plan.Rows;row++)
            {
                int cell=DepartmentVistaOuterCell(plan,row,direction);
                if(cell<0)continue; // No coordinates outside the actual occupied envelope.
                Vector3 wall=new Vector3(plan.X(cell)+side*edge,0,plan.Z(cell));
                Vector3 center=wall+Vector3.up*(plan.Height*.5f);
                mesh.Panel(center+outward*.026f,along*(DepartmentPlan.Pitch-.016f),
                    Vector3.up*(plan.Height-2*channel),Ivory,Surface.Skyline);
                // Thin dark channels meet both slabs; no opaque waist or suspended head.
                mesh.Box(wall+outward*.018f+Vector3.up*(channel*.5f+.009f),
                    new Vector3(.116f,channel+.022f,DepartmentPlan.Pitch),Iron);
                mesh.Box(wall+outward*.018f+Vector3.up*(plan.Height-channel*.5f-.009f),
                    new Vector3(.116f,channel+.022f,DepartmentPlan.Pitch),Iron);
                int previous=DepartmentVistaOuterCell(plan,row-1,direction);
                int next=DepartmentVistaOuterCell(plan,row+1,direction);
                bool previousStep=previous<0 || plan.X(previous)!=plan.X(cell);
                bool nextStep=next<0 || plan.X(next)!=plan.X(cell);
                // One seam on straight runs; capped start/end on a stepped exterior return.
                var jamb=center+outward*.017f+Vector3.back*edge;
                mesh.Box(jamb,new Vector3(.137f,plan.Height,previousStep?.124f:.074f),Graphite);
                if(nextStep)
                    mesh.Box(center+outward*.017f+Vector3.forward*edge,
                        new Vector3(.137f,plan.Height,.124f),Graphite);
            }
            var window=mesh.Bake(_surround,plan.Program?.Deck==2?"MERIDIAN / OPERATIONS CITY VISTA / "+(direction==1?"RIGHT":"LEFT"):direction==1?"MERIDIAN / FIRST-DECK CITY VISTA / RIGHT":"MERIDIAN / FIRST-DECK CITY VISTA / LEFT",_material);
            var finish=new MaterialPropertyBlock();
            finish.SetFloat("_Directorate",1f);
            // World-looking layers use a shared exterior plane per side, not a series of per-bay decals.
            finish.SetVector("_SideVista",new Vector4(side,plan.Width*.5f+.24f,side<0?47.3f:0f,IsForum(plan)?1f:0f));
            window.SetPropertyBlock(finish);
        }

        private void AssembleDepartment(Transform shell,Transform fixtures,DepartmentPlan p)
        {
            // Completely replace prefab floor, ceiling, boundary and fixtures, including collisions.
            foreach(Transform t in shell)if(t.name!="Arrival Door")t.gameObject.SetActive(false);
            fixtures.gameObject.SetActive(false);
            foreach(Transform t in transform)if(t.name.StartsWith("Department Sign",System.StringComparison.Ordinal)
                || t.name=="MERIDIAN Safety Placard"||t.TryGetComponent<TMP_Text>(out _))t.gameObject.SetActive(false);
            _surround=new GameObject("MERIDIAN / "+p.Family+" / "+p.Shape).transform;
            _surround.SetParent(transform,false);
            _mesh=new MeridianMesh();
            var kit=_surround.gameObject.AddComponent<DepartmentKit>();kit.Begin(_surround,p,TryGetComponent<AnnexNightLighting>(out var night)?night.Mood:0f);
            var solids=new GameObject("Solid department envelope");solids.transform.SetParent(_surround,false);
            solids.layer=shell.Find("Room Deck").gameObject.layer;
            void Solid(Vector3 pos,Vector3 size)
            {
                var collider=solids.AddComponent<BoxCollider>();collider.center=pos;collider.size=size;
            }
            void Place(RoomKitPiece id,Vector3 at,int turns,Vector3 scale)
                {
                    if(_office==null || !_office.Substitute(p.Family,id,at,turns,scale,_room.SocketOpening))
                        kit.Place(p.Family,id,at,Quaternion.Euler(0,turns*90,0),scale);
                }

            // The same solid envelope is emitted below; only outer finishes can be replaced.
            var vistaSides=_office!=null?DepartmentVistaSides(p):VistaSide.None;
            // Merged, coplanar runs: two slab colliders per strip, not one collider per decoration.
            for(int z=0;z<p.Rows;z++)
            {
                int start=-1;
                for(int x=0;x<=p.Columns;x++)
                {
                    bool inside=x<p.Columns&&p.Inside(z*p.Columns+x);
                    if(inside&&start<0)start=x;
                    if(!inside&&start>=0)
                    {
                        float xx=(p.X(z*p.Columns+start)+p.X(z*p.Columns+x-1))*.5f,zz=(z+.5f)*4;
                        var size=new Vector3((x-start)*4,.34f,4);
                        Solid(new Vector3(xx,-.17f,zz),size);Solid(new Vector3(xx,p.Height+.17f,zz),size);start=-1;
                    }
                }
            }
            int[] normals={2,3,0,1};
            var tone=p.IsAnnex?Graphite:Alloy;
            float aperture=_room.SocketOpening.x, lintel=_room.SocketOpening.y;
            for(int c=0;c<p.Floor.Length;c++)
            {
                if(!p.Inside(c))continue;
                int z=c/p.Columns,x=c%p.Columns;
                var cell=new Vector3(p.X(c),0,p.Z(c));
                int floorTurn=(p.FloorVariant+(z/p.ArchitecturalRhythm&1)*2)&3;
                int roofTurn=(p.CeilingVariant+(x/p.ArchitecturalRhythm&1)*2)&3;
                // Ground markings belong to circulation aisles. Per-family ceiling modules
                // group above work bays, rather than a wall/floor/roof noise texture.
                bool aisle=p.FloorVariant%2==0?x==p.Columns/2||z==p.Rows/2:(x+p.PanelPhase)%p.ArchitecturalRhythm==0;
                bool soffit=(z+p.CeilingVariant)%p.ArchitecturalRhythm==0 && !aisle;
                Place(aisle?RoomKitPiece.FloorB:RoomKitPiece.Floor,cell,floorTurn,Vector3.one);
                Place(soffit?RoomKitPiece.CeilingB:RoomKitPiece.Ceiling,cell+Vector3.up*p.Height,roofTurn,Vector3.one);
                // Suspended light rows have a common axis, not randomly scattered luminaires.
                if((x+p.PanelPhase)%p.ArchitecturalRhythm==0&&(z+p.CeilingVariant)%3==1)
                    Place(RoomKitPiece.Light,cell+Vector3.up*(p.Height-.14f),roofTurn,Vector3.one);
                for(int d=0;d<4;d++)
                {
                    int n=p.Neighbor(c,d);bool outer=!p.Inside(n);
                    if(!outer)
                    {
                        if(n<c||!p.Closed(c,n))continue;
                        var middle=cell+DepartmentRoom.Direction(d)*2;
                        var qb=DepartmentKit.TryEnvelope(p.Family,RoomKitPiece.Divider,out var db)?db:new Bounds(new Vector3(0,.91f,0),new Vector3(3.6f,1.82f,.34f));
                        if(_office!=null&&_office.Screen(p.Family,middle,normals[d],qb,solids.transform))continue;
                        Place(RoomKitPiece.Divider,middle,normals[d],Vector3.one);
                        var size=(d&1)==0?qb.size:new Vector3(qb.size.z,qb.size.y,qb.size.x);
                        Solid(middle+Quaternion.Euler(0,90*normals[d],0)*qb.center,size);continue;
                    }
                    var normal=DepartmentRoom.Direction(d);var edge=cell+normal*2;
                    bool doors=(d==2&&z==0 || d==0&&z==p.Rows-1);
                    float left=edge.x-2,right=edge.x+2;
                    bool touchesDoor=doors && right> -aperture*.5f && left<aperture*.5f;
                    if(touchesDoor)
                    {
                        void Jamb(float a,float b,float lo,float hi)
                        {
                            if(b-a<.02f||hi-lo<.02f)return;
                            var pos=new Vector3((a+b)*.5f,(lo+hi)*.5f,edge.z+normal.z*.16f);
                            var size=new Vector3(b-a,hi-lo,.32f);Solid(pos,size);
                            if(_office!=null){
                                _office.Fit("WallBay",pos,d==0?0:180,size);
                            }else _mesh.Box(pos,size,tone);
                        }
                        Jamb(left,Mathf.Min(right,-aperture*.5f),0,p.Height);
                        Jamb(Mathf.Max(left,aperture*.5f),right,0,p.Height);
                        Jamb(Mathf.Max(left,-aperture*.5f),Mathf.Min(right,aperture*.5f),lintel,p.Height);
                        if(x==p.Columns/2)Place(RoomKitPiece.Portal,edge+normal*.12f,normals[d],new Vector3(1.65f,1.25f,1f));
                        continue;
                    }
                    // Structural backing ends at the cell boundary; the 4m FBX frontage faces into the room.
                    var pos=edge+normal*.15f+Vector3.up*(p.Height*.5f);
                    var span=(d&1)==0?new Vector3(4,p.Height,.3f):new Vector3(.3f,p.Height,4);
                    Solid(pos,span);
                    if(IsDepartmentVistaWall(p,vistaSides,c,d))
                        continue; // Never skip the solid envelope or the original arrival/exit branch.
                    int tiers=Mathf.Max(1,Mathf.RoundToInt(p.Height/4));
                    for(int j=0;j<tiers;j++)
                    {
                        var wall=((x+z+j+p.PanelPhase)%p.ArchitecturalRhythm==0)?RoomKitPiece.WallB:RoomKitPiece.WallA;
                        if(_office!=null)wall=_office.ProgrammeFacade(p,d,x,z,j,wall);
                        float step=p.Height/tiers;
                        var bay=edge+normal*.05f+Vector3.up*(j*step);
                        Place(wall,bay,normals[d],new Vector3(1,step/4,1));
                        if(_office!=null)_office.ProgrammeReveal(p,d,x,z,j,bay,((normals[d]+2)%4)*90,step,wall);
                    }
                }
            }
            if((vistaSides&VistaSide.Left)!=0)BuildDepartmentVista(p,3);
            if((vistaSides&VistaSide.Right)!=0)BuildDepartmentVista(p,1);
            if(_office!=null)_office.ProgrammeArchitecture(p,solids.transform);
            foreach(var prop in p.Props)
            {
                if(_office!=null&&_office.Furnish(p,prop,solids.transform))continue;
                var size=prop.Piece==RoomKitPiece.AnchorC?new Vector3(2f,2f,1.3f):DeptEnvelope[(int)p.Family,(int)prop.Piece-(int)RoomKitPiece.AnchorA];
                var pos=new Vector3(p.X(prop.Cell),0,p.Z(prop.Cell));
                var facing=DepartmentRoom.Direction(prop.Quarter);
                int behind=p.Neighbor(prop.Cell,(prop.Quarter+2)&3);
                if(!p.IsOpen(prop.Cell,behind))pos-=facing*Mathf.Max(0,2-size.z*.5f-.25f);
                Place(prop.Piece,pos,prop.Quarter,Vector3.one);
                var fb=DepartmentKit.TryEnvelope(p.Family,prop.Piece,out var measured)?measured:new Bounds(Vector3.up*size.y*.5f,size);
                var actual=(prop.Quarter&1)==0?fb.size:new Vector3(fb.size.z,fb.size.y,fb.size.x);
                var center=pos+Quaternion.Euler(0,prop.Quarter*90,0)*fb.center;
                Solid(center,actual);_occupied.Add(new Bounds(center,actual));
            }
            if(_office!=null)_office.UpperWorkplace(p,solids.transform);
            kit.Finish();
            _plan=(int)p.Shape;_side=(p.Seed&1)==0?1:-1;
            // Keep the skull as the late Annex exit landmark; its reveals must not fight a glowing clock.
            if(!p.IsAnnex && _office==null)Chronometer();
            if(_office==null)Mark(new Vector3(0,lintel+.36f,p.Length-.23f),p.Family.ToString().ToUpperInvariant()+"  /  "+_floor.ToString("00"),.30f,Pearl,180f,true);
            if(_office!=null){
                _office.Sign(new Vector3(aperture*.5f+1.15f,1.91f,p.Length-.19f),0,"//\nMERIDIAN\n<size=58%>I N D U S T R I E S</size>",2.14f);
                for(int s=-1;s<=1;s+=2)_office.Place("DoorSconce",new Vector3(s*(aperture*.5f+.16f),2.02f,p.Length-.22f),0,Vector3.one);
            }
            BuildContactMap();StructureTriangles=_mesh.TriangleCount;
            var draw=_mesh.Bake(_surround,"Department threshold steel",_material);if(_office!=null)draw.enabled=false;
            var finish=new MaterialPropertyBlock();finish.SetFloat("_Directorate",1f);draw.SetPropertyBlock(finish);
            MeridianSpatialAudio.AttachRoom(_director,_room,_identity,_side,_halfWidth,_roof,_length,_plan%4);
            _mesh=null;_occupied.Clear();_clearance.Clear();
        }
    }
}
