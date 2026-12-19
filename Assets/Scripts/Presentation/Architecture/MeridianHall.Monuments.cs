using System;
using UnityEngine;
using static Overtime.MeridianPalette;

namespace Overtime
{
    internal sealed partial class MeridianHall
    {
        private static readonly Color32 s_bronze = Pigment(0x9f7652);
        private static readonly Color32 s_honey = Pigment(0xffd1a0);
        private static readonly Color32 s_paper = Pigment(0xd8ece9);
        private static readonly Color32 s_metal = Pigment(0x405766);

        private void PlaceMonuments()
        {
            bool annex = _identity.StartsWith("annex-", StringComparison.Ordinal);
            _material.SetFloat("_DeckProfile", annex ? 2f : 1f);
            if (annex)
            {
                AnnexTaskLamps();
                switch (_identity)
                {
                    case "annex-index": IndexPlate(); break;
                    case "annex-spool": FilmThread(); break;
                    case "annex-cold": ColdSluice(); break;
                }
                return;
            }

            switch (District)
            {
                case Wing.Intake: IntakeCanopy(); break;
                case Wing.Rotunda: MeridianSeal(); break;
                case Wing.Dynamo: MeridianBusbars(); break;
                case Wing.Vault: VaultIris(); break;
            }
        }

        // These are reliefs inside the existing ceiling/wall finish envelope;
        // none changes the collider a player walks on or creates new snag points.
        private void AnnexTaskLamps()
        {
            // A series of receipt presses create identifiable pools of light along the
            // high working surface. Alternating width breaks the extrusion rhythm.
            for (int bay=0; bay<3; bay++)
            {
                float lane = (bay % 2 == 0 ? _side : -_side) * _halfWidth * .29f;
                float width = _halfWidth * (bay==1 ? 1.22f : .83f);
                var p = new Vector3(lane,_roof-.38f,_length*(.24f+bay*.245f));
                _mesh.Box(p,new Vector3(width,.048f,.92f),Ink);
                _mesh.Box(p+Vector3.down*.034f,new Vector3(width*.81f,.023f,.47f),s_metal);
                for(int cell=0;cell<6;cell++)
                {
                    var at=p+new Vector3((cell-2.5f)*width*.135f,-.052f,0);
                    _mesh.Box(at,new Vector3(width*.109f,.019f,.22f),s_paper,Surface.Luminous,1.72f);
                }
            }
        }

        private void IntakeCanopy()
        {
            // Warm, broad ceramic panels over the intake lanes visually separate this
            // observation floor from the Annex's close-spaced service lamps.
            float breadth = _halfWidth * 1.39f;
            float at = _length * .295f;
            for(int rib=0;rib<5;rib++)
            {
                float z = at + (rib-2)*.58f;
                var panel=new Vector3(0,_roof-.385f,z);
                _mesh.Box(panel,new Vector3(breadth,.057f,.46f),rib%2==0?Ivory:Graphite);
                _mesh.Box(panel+Vector3.down*.04f,new Vector3(breadth*.84f,.016f,.102f),s_honey,Surface.Luminous,1.25f);
            }
            var eye=new Vector3(0,_roof-.424f,at);
            var orient=Quaternion.Euler(90f,0f,0f);
            float rim=Mathf.Min(1.96f,_halfWidth*.34f);
            _mesh.Arc(eye,rim,.097f,.035f,0,360,s_bronze,orient);
            _mesh.Arc(eye-Vector3.up*.016f,rim*.69f,.058f,.02f,0,360,s_honey,orient,Surface.Luminous,1.45f);
        }

        private void MeridianSeal()
        {
            float r = Mathf.Min(_halfWidth * .74f, _length * .20f);
            var origin = new Vector3(0, _roof - .391f, _length * .47f);
            var flat = Quaternion.Euler(90, 0, 0);
            for (int ring = 0; ring < 3; ring++)
                _mesh.Arc(origin, r * (1f-.20f*ring), .056f + .018f*ring, .025f, 0, 360, ring == 1 ? s_bronze : s_honey, flat);
            for (int i = 0; i < 24; i++)
            {
                float angle = i * 15f;
                var turn = Quaternion.Euler(0,angle,0);
                var leg = turn * Vector3.forward;
                _mesh.Box(origin + leg * r *.833f, new Vector3(i%6==0?.15f:.056f,.029f,r*.17f), i%6==0?Ivory:s_bronze, Surface.Shell, 1f, turn);
            }
            // M-shaped instrument pointer across the inner drum.
            var a = origin + new Vector3(-r*.37f,-.015f,-r*.24f);
            var b = origin + new Vector3(-r*.22f,-.015f,r*.26f);
            var c = origin + new Vector3(0,-.015f,-r*.06f);
            var d = origin + new Vector3(r*.22f,-.015f,r*.26f);
            var e = origin + new Vector3(r*.37f,-.015f,-r*.24f);
            _mesh.Beam(a,b,.13f,.025f,Ivory);
            _mesh.Beam(b,c,.13f,.025f,s_honey);
            _mesh.Beam(c,d,.13f,.025f,s_honey);
            _mesh.Beam(d,e,.13f,.025f,Ivory);
        }

        private void MeridianBusbars()
        {
            float length = _length*.66f;
            var center = new Vector3(0,_roof-.394f,_length*.51f);
            for (int i = -2; i <= 2; i++)
            {
                float x = i * _halfWidth * .13f;
                _mesh.Box(center+Vector3.right*x,new Vector3(.14f,.038f,length),s_bronze);
                for (int joint = 0; joint < 6; joint++)
                {
                    var at = center + new Vector3(x,-.026f,length*(joint/5f-.5f));
                    _mesh.Box(at, new Vector3(.32f,.038f,.50f),Ivory);
                    _mesh.Box(at-Vector3.up*.024f, new Vector3(.19f,.012f,.34f),joint==0 || joint==5 ? s_honey : Hot,Surface.Luminous,.98f);
                }
            }

            for(int side=-1; side<=1; side+=2)
                for(int slat=0;slat<5;slat++)
                {
                    var p=new Vector3(side*(_halfWidth-.36f),_roof*.5f,_length*(.34f+slat*.075f));
                    _mesh.Box(p,new Vector3(.046f,_roof*.69f,.13f),slat==2?s_honey:s_bronze);
                }
        }

        private void VaultIris()
        {
            var q=Quaternion.Euler(90,0,0);
            var end=new Vector3(0,_roof-.395f,_length*.68f);
            var r=Mathf.Min(_halfWidth*.72f,_length*.16f);
            _mesh.Arc(end,r,.23f,.043f,0,360,s_bronze,q);
            for(int leaf=0;leaf<10;leaf++)
            {
                float angle=leaf*36f;
                _mesh.Arc(end-Vector3.up*.022f,r*.94f,r*.37f,.023f,angle+2,angle+30,leaf%2==0?Alloy:Iron,q);
                _mesh.Arc(end-Vector3.up*.036f,r*.58f,.052f,.013f,angle+7,angle+30,s_honey,q,Surface.Luminous,.9f);
            }
            var band=new Vector3(0,.038f,end.z);
            _mesh.Arc(band,r,.082f,.011f,0,360,s_bronze,q);
        }

        private void IndexPlate()
        {
            // Two uninterrupted tall negative spaces interrupt the card-stack rhythm.
            for(int side=-1;side<=1;side+=2)
            {
                // This tall rack has its own bay, not the bay through the
                // Film Registry nameplate. Mirror both positions together.
                var roomward = side == _side ? 1f : -1f;
                var depth = RegistryDepth(side) + roomward * (RegistryWidth * .5f + 1.01f + .75f);
                var p = new Vector3(side * (_halfWidth - .391f), _roof * .57f, depth);
                var q=Quaternion.Euler(0,90*side,0);
                _mesh.Shell(p,new Vector3(.025f,_roof*.59f,2.02f),.009f,s_metal);
                _mesh.Box(p + new Vector3(-.019f * side, 0f, .84f * side), new Vector3(.015f, _roof * .55f, .097f), s_paper, Surface.Luminous, 1.25f);
                var face = p - Vector3.right * .028f * side;
                Mark(face + Vector3.up * .53f, "I N D E X", .31f, s_paper, side * 90f, true);
                for(int mark=0;mark<8;mark++)
                {
                    var plate = face + Vector3.up * (_roof * (-.21f + mark * .032f));
                    _mesh.Box(plate,new Vector3(.009f,.021f,mark%3==0?.62f:.28f),s_paper);
                }
            }
        }

        private void FilmThread()
        {
            // An unmistakable ribbon bridges the room's reels along the traversal plane.
            for (int side=-1;side<=1;side+=2)
            {
                float x=side*(_halfWidth-.386f);
                for(int section=0;section<27;section++)
                {
                    float z=.16f+section*.026f;
                    float y=_roof*(.72f+.077f*Mathf.Sin(section*.32f+side*_plan));
                    float y2=_roof*(.72f+.077f*Mathf.Sin((section+1)*.32f+side*_plan));
                    var a=new Vector3(x,y,z*_length);
                    var b=new Vector3(x,y2,(z+.026f)*_length);
                    _mesh.Beam(a,b,.055f,.09f,s_metal);
                    _mesh.Beam(a+Vector3.up*.18f,b+Vector3.up*.18f,.032f,.055f,s_paper);
                    if(section%3!=0)
                        _mesh.Beam(a,a+Vector3.up*.18f,.032f,.055f,s_paper);
                }
            }
        }

        private void ColdSluice()
        {
            var q=Quaternion.Euler(90,0,0);
            for(int i=0;i<3;i++)
            {
                var p=new Vector3((i%2==0?1:-1)*_side*_halfWidth*.26f,_roof-.39f,_length*(.29f+i*.23f));
                var r=Mathf.Min(_halfWidth*.24f,_length*.08f);
                _mesh.Arc(p,r,.18f,.04f,0,360,s_metal,q);
                _mesh.Arc(p-Vector3.up*.024f,r*.83f,.073f,.02f,0,360,s_paper,q,Surface.Luminous,1.35f);
                for(int fin=-3;fin<=3;fin++)
                {
                    float chord=2*Mathf.Sqrt(r*r*.56f-fin*fin*r*r*.0256f);
                    _mesh.Box(p+new Vector3(fin*r*.16f,-.028f,0),new Vector3(.066f,.023f,chord),s_paper);
                }
            }
        }
    }
}
