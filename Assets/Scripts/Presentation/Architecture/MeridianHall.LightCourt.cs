using UnityEngine;
using static Overtime.MeridianPalette;

namespace Overtime
{
    internal sealed partial class MeridianHall
    {
        private bool Glazed(int bay, int side, int count) => _identity switch
        {
            "shaft" or "inspection-maze" or "surveillance-center" or "live-wire" => bay % 3 == 1,
            "containment" or "lockdown" or "power" => bay % 2 == 1,
            "atrium" or "observatory" or "junction" => true,
            "annex-registrar" => side == _side && bay % 3 == 1,
            "annex-index" or "annex-vault" or "annex-cold" => (bay+_plan) % 3 == 1,
            "annex-spool" or "annex-dispatch" => side == _side && (bay+_plan) % 2 == 1,
            "annex-relay" or "annex-negative" => bay > 0 && side != _side && bay < count-1,
            "annex-audit" or "annex-seal" => bay == count-2,
            _ => bay < count-1 && (side == -_side || bay != 2)
        };

        // A real four-metre cavity behind the glass. The magnetic collider stays at x=±w.
        // The returns at the ends confine the view to the current floor, even from the ceiling.
        private void LightCourt(int side, int spans, float pitch)
        {
            float h = _roof, l = _length, x = side*_halfWidth;
            const float sill=.71f;
            float head=h-Mathf.Min(1.60f,h*.14f);
            float court=_gallery!=null && side==MeridianGallery.Side ? 6.95f : 4f;
            float inset=x+side*court*.5f;
            Vector3 inside=Vector3.back*side;
            _mesh.Panel(new Vector3(x+side*court,(head+sill)*.5f,l*.5f),inside*(l+.02f),Vector3.up*(head-sill+.025f),Ivory,Surface.Skyline);
            if (_gallery == null || side != MeridianGallery.Side)
                _mesh.Panel(new Vector3(x,sill*.5f,l*.5f),inside*l,Vector3.up*sill,Ink);
            else
                for(int index=0;index<spans;index++)
                    if(!_gallery.InBay(side,index))
                        _mesh.Panel(new Vector3(x,sill*.5f,(index+.5f)*pitch),inside*pitch,Vector3.up*sill,Ink);
            _mesh.Panel(new Vector3(x,(head+h)*.5f,l*.5f),inside*l,Vector3.up*(h-head),Ink);
            _mesh.Panel(new Vector3(inset,sill,l*.5f),Vector3.right*(court+.01f),Vector3.forward*l,Graphite);
            _mesh.Panel(new Vector3(inset,head,l*.5f),Vector3.right*(court+.01f),Vector3.back*l,Iron);
            _mesh.Panel(new Vector3(inset,(head+sill)*.5f,0),Vector3.left*(court+.01f),Vector3.up*(head-sill),Iron);
            _mesh.Panel(new Vector3(inset,(head+sill)*.5f,l),Vector3.right*(court+.01f),Vector3.up*(head-sill),Iron);

            for(int j=0;j<spans;j++)
            {
                float z=(j+.5f)*pitch;
                if (_gallery != null && _gallery.InBay(side,j))
                {
                    if(head>MeridianGallery.Roof)
                        _mesh.Panel(new Vector3(x,(head+MeridianGallery.Roof)*.5f,z),
                            inside*pitch,Vector3.up*(head-MeridianGallery.Roof),Ink);
                    var jamb=(pitch-_gallery.WindowWidth)*.5f;
                    for(int edge=-1;edge<=1;edge+=2)
                        _mesh.Box(new Vector3(x,MeridianGallery.Roof*.5f,z+edge*(pitch-jamb)*.5f),
                            new Vector3(.136f,MeridianGallery.Roof,jamb),Iron);
                    continue;
                }
                bool clear=Glazed(j,side,spans);
                if (!clear)
                    _mesh.Panel(new Vector3(x,(head+sill)*.5f,z),inside*pitch,Vector3.up*(head-sill),Ink);
                else
                {
                    _mesh.Box(new Vector3(x+side*.35f,sill+.032f,z),new Vector3(.61f,.052f,pitch-.23f),Iron);
                    _mesh.Box(new Vector3(x+side*.53f,sill+.063f,z),new Vector3(.022f,.012f,pitch*.68f),Pearl,Surface.Luminous,1.45f);
                    _mesh.Box(new Vector3(x+side*.64f,head-.026f,z),new Vector3(.05f,.041f,pitch*.86f),Pearl,Surface.Luminous,1.78f);
                }
                for(int edge=-1;edge<=1;edge+=2)
                {
                    var frameZ=z+edge*(pitch*.5f-.055f);
                    _mesh.Box(new Vector3(x+side*.26f,(head+sill)*.5f,frameZ),new Vector3(.52f,head-sill,.11f),Graphite);
                }
                _mesh.Box(new Vector3(x+side*3.63f,(head+sill)*.5f,j*pitch),new Vector3(.14f,head-sill,.09f),Alloy);
            }
        }
    }
}
