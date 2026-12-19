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
                => kit.Place(p.Family,id,at,Quaternion.Euler(0,turns*90,0),scale);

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
                        Place(RoomKitPiece.Divider,middle,normals[d],Vector3.one);
                        var qb=DepartmentKit.TryEnvelope(p.Family,RoomKitPiece.Divider,out var db)?db:new Bounds(new Vector3(0,.91f,0),new Vector3(3.6f,1.82f,.34f));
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
                            var size=new Vector3(b-a,hi-lo,.32f);Solid(pos,size);_mesh.Box(pos,size,tone);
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
                    int tiers=Mathf.Max(1,Mathf.RoundToInt(p.Height/4));
                    for(int j=0;j<tiers;j++)
                    {
                        var wall=((x+z+j+p.PanelPhase)%p.ArchitecturalRhythm==0)?RoomKitPiece.WallB:RoomKitPiece.WallA;
                        float step=p.Height/tiers;
                        Place(wall,edge+normal*.05f+Vector3.up*(j*step),normals[d],new Vector3(1,step/4,1));
                    }
                }
            }
            foreach(var prop in p.Props)
            {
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
            kit.Finish();
            _plan=(int)p.Shape;_side=(p.Seed&1)==0?1:-1;
            // Keep the skull as the late Annex exit landmark; its reveals must not fight a glowing clock.
            if(!p.IsAnnex)Chronometer();
            Mark(new Vector3(0,lintel+.36f,p.Length-.23f),p.Family.ToString().ToUpperInvariant()+"  /  "+_floor.ToString("00"),.30f,Pearl,180f,true);
            BuildContactMap();StructureTriangles=_mesh.TriangleCount;
            var draw=_mesh.Bake(_surround,"Department threshold steel",_material);
            var finish=new MaterialPropertyBlock();finish.SetFloat("_Directorate",1f);draw.SetPropertyBlock(finish);
            MeridianSpatialAudio.AttachRoom(_director,_room,_identity,_side,_halfWidth,_roof,_length,_plan%4);
            _mesh=null;_occupied.Clear();_clearance.Clear();
        }
    }
}
