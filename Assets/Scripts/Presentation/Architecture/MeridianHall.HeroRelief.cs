using UnityEngine;
using static Overtime.MeridianPalette;

namespace Overtime
{
    internal sealed partial class MeridianHall
    {
        private static readonly Color32 s_reliefBronze = Pigment(0xc28651);
        private static readonly Color32 s_reliefCream = Pigment(0xf6e8cd);
        private static readonly Color32 s_reliefTeal = Pigment(0x82c4c0);
        private float RegistryWidth => Mathf.Min(6f, _length * .22f);
        private float RegistryDepth(int side) => _length * (side == _side ? .38f : .69f);

        private void PlaceHeroRelief()
        {
            if (District == Wing.Rotunda) BuildProcession();
            else if (_identity is "annex-index" or "annex-spool" or "annex-cold") BuildAnnexRibbon();
            AddRegistryFaces();
        }

        private void AddRegistryFaces()
        {
            bool annex = _identity.StartsWith("annex-", System.StringComparison.Ordinal);
            var baseInk = annex ? Pigment(0x282532) : Pigment(0x293736);
            var frameInk = annex ? Pigment(0x819ca4) : s_reliefBronze;
            var print = annex ? Pigment(0xcfdbde) : s_reliefCream;
            float zone = RegistryWidth;
            float rise = Mathf.Min(2.42f,_roof*.27f);
            var legend = !annex && District == Wing.Intake ? "INCOMING   /   CHECK IN"
                : !annex && District == Wing.Rotunda ? "PUBLIC TIME" : null;
            for (int side=-1;side<=1;side+=2)
            {
                float pz = RegistryDepth(side);
                var center = new Vector3(side*(_halfWidth-.314f),_roof*.64f,pz);
                _mesh.Shell(center,new Vector3(.066f,rise,zone),.034f,baseInk);
                _mesh.Box(center+Vector3.up*(rise*.465f)-Vector3.right*.043f*side,new Vector3(.035f,.055f,zone*.943f),frameInk);
                _mesh.Box(center-Vector3.up*(rise*.465f)-Vector3.right*.043f*side,new Vector3(.035f,.035f,zone*.943f),frameInk);
                var plate = center-Vector3.right*side*.086f;
                if (legend != null)
                {
                    // The brand and wayfinding share the same printed plane,
                    // with separate baselines so they cannot cross at a glance.
                    Mark(plate + Vector3.up * (rise * .31f), legend, Mathf.Min(.31f, zone * .062f), s_honey, side * 90f, true);
                }
                Mark(plate + Vector3.up * (legend == null ? .22f : .01f), annex ? "FILM REGISTRY" : "MERIDIAN", .57f, print, side * 90f, true);
                Mark(plate - Vector3.up * (legend == null ? .46f : rise * .29f), annex ? "FIXED RECORD / CUSTODY" : "TIMEKEEPING / DIVISION", .22f, print, side * 90f);
                for (int i = 0; legend == null && i < 13; i++)
                {
                    float z=pz+(i-6)*zone*.055f;
                    _mesh.Box(new Vector3(plate.x,center.y+rise*.35f,z),new Vector3(.015f,.088f,i%4==0?.144f:.048f),frameInk);
                }
            }
        }

        // Two large sight-line objects inside the existing wall/ceiling finish.
        // Holes and ribs in the relief cast contrasting bands without colliders or prop occlusion.
        private void BuildProcession()
        {
            float span = Mathf.Min(_length * .26f, _halfWidth * .86f);
            float z = _length*.50f;
            float y = _roof-.445f;
            for (int side=-1;side<=1;side+=2)
            {
                var baseX = side*(_halfWidth-.401f);
                for (int rib=0;rib<11;rib++)
                {
                    float dz = (rib-5)*span/5.5f;
                    float lift = Mathf.Sqrt(Mathf.Max(0f,1f-dz*dz/(span*span)));
                    float bottom = _roof*(.27f+.32f*(1-lift));
                    var a = new Vector3(baseX,bottom,z+dz);
                    var b = new Vector3(baseX,_roof-.71f,z+dz);
                    var c = new Vector3(side*(_halfWidth-1.6f),y,z+dz);
                    _mesh.Beam(a,b,rib%5==0?.14f:.08f,.062f,rib%2==0?s_reliefBronze:Ivory);
                    _mesh.Beam(b,c,.16f,.046f,s_reliefBronze);
                    var spec = a + new Vector3(-side*.039f,.29f,0f);
                    _mesh.Beam(spec,spec+Vector3.up*(b.y-a.y)*.71f,.032f,.037f,s_reliefCream,Surface.Luminous,.84f);
                }
                // The public-time legend moved to the registry face. Keep the
                // continuous bronze rail at the crown rather than over its copy.
                var header = new Vector3(baseX - side * .068f, _roof * .845f, z);
                _mesh.Box(header,new Vector3(.055f,.46f,span*1.65f),Ink);
                _mesh.Box(header-Vector3.right*.022f*side+Vector3.up*.235f,new Vector3(.038f,.034f,span*1.69f),s_reliefBronze);
            }
            // Guide ring echoes the monumental bearings overhead; on the ground it stays silent and flat.
            var floor = new Vector3(0,.039f,z);
            var flat = Quaternion.Euler(90f,0,0);
            float radius = Mathf.Min(span*.85f,_halfWidth*.63f);
            for (int quadrant=0;quadrant<4;quadrant++)
            {
                _mesh.Arc(floor,radius,.16f,.012f,quadrant*90+8,quadrant*90+81,Graphite,flat);
                _mesh.Arc(floor-Vector3.up*.005f,radius-.24f,.043f,.009f,quadrant*90+6,quadrant*90+84,s_reliefBronze,flat);
            }
        }

        private void BuildAnnexRibbon()
        {
            float zStart = _length*.24f, zEnd = _length*.78f;
            float roof = _roof-.46f;
            for(int side=-1;side<=1;side+=2)
            {
                var width = side*_halfWidth*.49f;
                _mesh.Box(new Vector3(width,roof,(zStart+zEnd)*.5f),new Vector3(.88f,.055f,zEnd-zStart),Graphite);
                for (int rail=-1;rail<=1;rail+=2)
                    _mesh.Box(new Vector3(width+rail*.31f,roof-.038f,(zStart+zEnd)*.5f),new Vector3(.047f,.035f,zEnd-zStart),s_reliefTeal);
                for (int frame=0;frame<19;frame++)
                {
                    var p=new Vector3(width,roof-.035f,Mathf.Lerp(zStart+.4f,zEnd-.4f,frame/18f));
                    _mesh.Box(p,new Vector3(.57f,.039f,.19f),frame%5==0?Ivory:Iron);
                    _mesh.Box(p+new Vector3((frame%3-1)*.12f,-.024f,0),new Vector3(.051f,.017f,.089f),s_reliefTeal,Surface.Luminous,.93f);
                }
                float x = side*(_halfWidth-.428f);
                // The film-feed badge sits in the bay outside the archive
                // sign, not across the upper edge of its nameplate.
                const float badgeWidth = 2.52f;
                var outwards = side == _side ? -1f : 1f;
                var depth = RegistryDepth(side) + outwards * (RegistryWidth * .5f + badgeWidth * .5f + .38f);
                var header = new Vector3(x, _roof * .79f, depth);
                _mesh.Box(header,new Vector3(.04f,1.22f,badgeWidth),Ink);
                _mesh.Box(header-Vector3.right*.025f*side+Vector3.up*.54f,new Vector3(.031f,.076f,badgeWidth),s_reliefTeal,Surface.Luminous,1.1f);
                var label = _identity=="annex-cold" ? "COLD TRANSFER" : _identity=="annex-spool" ? "REEL REGISTER" : "INDEX / FEED";
                Mark(header-Vector3.right*.037f*side,label,.28f,Ivory,side*90f,true);

                var gear = header - Vector3.up*_roof*.19f + Vector3.forward*side*.8f;
                Quaternion face = Quaternion.Euler(0,side*90f,0);
                float r = Mathf.Min(_roof*.142f,_length*.065f);
                _mesh.Arc(gear,r,.15f,.052f,0,360,Iron,face);
                _mesh.Arc(gear-Vector3.right*.03f*side,r*.82f,.043f,.017f,0,360,s_reliefTeal,face);
                for(int slot=0;slot<8;slot++)
                    _mesh.Arc(gear-Vector3.right*.026f*side,r*.64f,.18f,.02f,slot*45+5,slot*45+31,slot%2==0?Ivory:Alloy,face);
            }
        }
    }
}
