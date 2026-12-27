using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    internal sealed partial class MeridianOfficeInterior
    {
        private bool _optionalSmallPropPicked;
        private bool _optionalBankPicked;

        // Only optional props in already-reserved furniture bays. The main desk,
        // table, partitions, climb supports, transitions and original fixed rooms stay intact.
        private bool OptionalFractureProp(DepartmentPlan plan,string key,string visual,Transform marker)
        {
            // Preserve newer art: a branded workstation, window rail or fitted wall is
            // never replaced by its old generic stand-in just to make it break.
            if (visual!=key && visual!="CanteenTrayReturn" && visual!="CafeteriaBoothSeat") return false;
            if (_optionalBankPicked==false && key=="RecordsBank")
            {
                var a=BankHalf(marker,-.805f,"left");
                var b=BankHalf(marker,.805f,"right");
                marker.gameObject.AddComponent<TemporalBreakable>().ConfigureOptionalProp(
                    FractureMode.Partial,FractureFinish.Alloy,a,b);
                _optionalBankPicked=true;
                return true;
            }
            // Loose seating and the wheeled operations carts are furniture, never permanent support.
            bool movableSeat=key=="WaitBench" && plan.Program!=null || key=="DispatchCart" && plan.Program?.Deck==2;
            if ((_optionalSmallPropPicked && !movableSeat) || key!="DispatchCart" && key!="WaitBench") return false;
            if (visual is "CanteenTrayReturn" or "CafeteriaBoothSeat")
            {
                if (!FitoutOpaqueBoxes(visual,marker)) return false;
                var skin=SeparatePropDraw(marker,visual,Vector3.zero,Vector3.one);
                marker.gameObject.AddComponent<TemporalBreakable>().ConfigureOptionalProp(
                    FractureMode.Full,FractureFinish.Alloy,
                    new TemporalBreakable.Part {
                        Receivers=marker.GetComponents<BoxCollider>(),Visuals=new Renderer[]{skin},Integrity=30f
                    });
                _optionalSmallPropPicked=true;
                return true;
            }
            var draw=SeparatePropDraw(marker,key,Vector3.zero,Vector3.one);
            BoxCollider[] surfaces;
            if (key=="DispatchCart")
            {
                surfaces=new[] {
                    PropBox(marker,new Vector3(0,.48f,0),new Vector3(2.17f,.17f,.89f)),
                    PropBox(marker,new Vector3(0,.77f,0),new Vector3(1.70f,.55f,.74f))
                };
            }
            else
            {
                surfaces=new[] {
                    PropBox(marker,new Vector3(0,.474f,0),new Vector3(2.63f,.19f,.66f)),
                    PropBox(marker,new Vector3(0,.801f,.296f),new Vector3(2.62f,.60f,.10f)),
                    PropBox(marker,new Vector3(-.93f,.18f,0),new Vector3(.15f,.35f,.48f)),
                    PropBox(marker,new Vector3(.93f,.18f,0),new Vector3(.15f,.35f,.48f))
                };
            }
            marker.gameObject.AddComponent<TemporalBreakable>().ConfigureOptionalProp(
                FractureMode.Full,key=="DispatchCart"?FractureFinish.Alloy:FractureFinish.Cladding,
                new TemporalBreakable.Part {Receivers=surfaces,Visuals=new Renderer[]{draw},Integrity=33f});
            _optionalSmallPropPicked=true;
            return true;
        }

        // Cosmetic only: match the actual visual, keep batched intact art and every
        // existing solid. Never attach receivers to displays with no solid optic,
        // upper routes, the structural envelope or glazed screen stems.
        private bool BindFurnitureChips(DepartmentPlan plan,string visual,Transform marker)
        {
            if (plan.Program==null) return true;
            var finish=visual switch
            {
                "ReceptionCounter" or "PairedDesks" or "BoardTable" or "CafeteriaBoothSeat"
                    => FractureFinish.Laminate,
                "AnnexDispatchConsole" or "DispatchCart" or "RecordsBank" or "AnnexServerStack"
                    => FractureFinish.Alloy,
                _ => (FractureFinish?)null
            };
            if (finish.HasValue)
            {
                var colliders=marker.GetComponents<BoxCollider>();
                if (colliders.Length>0)
                    marker.gameObject.AddComponent<TemporalBreakable>().ConfigureDecorative(finish.Value,colliders);
            }
            return true;
        }

        private TemporalBreakable.Part BankHalf(Transform marker,float x,string label)
        {
            var half=new GameObject("File bank section / "+label) {layer=marker.gameObject.layer};
            half.transform.SetParent(marker,false);
            half.transform.localPosition=new Vector3(x,0f,0f);
            var draw=SeparatePropDraw(half.transform,"RecordsBank",Vector3.zero,new Vector3(.496f,1f,1f));
            var body=PropBox(half.transform,new Vector3(0f,1.11f,0f),new Vector3(1.59f,2.22f,.73f));
            return new TemporalBreakable.Part {
                Receivers=new Collider[]{body},Visuals=new Renderer[]{draw},Integrity=31f
            };
        }

        private BoxCollider PropBox(Transform marker,Vector3 center,Vector3 size)
        {
            var c=marker.gameObject.AddComponent<BoxCollider>(); c.center=center; c.size=size; CoverBoxes++;
            return c;
        }

        private MeshRenderer SeparatePropDraw(Transform marker,string key,Vector3 center,Vector3 scale)
        {
            var part=catalog[key];
            var mesh=new Mesh {name="MERIDIAN optional station / "+key};
            mesh.CombineMeshes(new[] { new CombineInstance {
                mesh=part.mesh,subMeshIndex=0,transform=Matrix4x4.TRS(center,Quaternion.identity,scale)*part.toKit
            } },true,true,false);
            mesh.RecalculateBounds();
            owned.Add(mesh);
            var drawObject=new GameObject("Independent station skin"){layer=marker.gameObject.layer};
            drawObject.transform.SetParent(marker,false);
            drawObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var draw=drawObject.AddComponent<MeshRenderer>();
            draw.sharedMaterial=material;
            draw.shadowCastingMode=ShadowCastingMode.Off;
            draw.receiveShadows=false;
            surfaces.Add(draw);
            // Do not batch breakable skins into persistent architecture renderers.
            mesh.UploadMeshData(true);
            PlacementAccounting(key);
            return draw;
        }

        private void PlacementAccounting(string key)
        {
            Placements++;
            counts[key]=Modules(key)+1;
        }
    }
}
