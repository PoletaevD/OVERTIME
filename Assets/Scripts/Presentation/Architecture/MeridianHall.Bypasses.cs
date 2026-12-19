using UnityEngine;
using static Overtime.MeridianPalette;

namespace Overtime
{
    internal sealed partial class MeridianHall
    {
        private void ConstructBypasses()
        {
            // Reserve the first 4.8 and last 3.5 metres, all spawns, cache sockets,
            // authored gravity surfaces, mechanisms and hazards, before placing static platforms.
            var w = _halfWidth;
            var h = _roof;
            var l = _length;
            var height = Mathf.Min(h-2.65f,3.55f+_plan*.41f);
            var side = _side;
            var offset = _plan switch { 0 => .31f, 1 => .48f, 2 => .62f, _ => .4f };
            var span = Mathf.Min(l*.39f,11.8f);
            var width = Mathf.Min(w*.45f,4.35f);

            // Entry pylons flank a short terminal bridge on even seeds. Tall rooms instead offer
            // split levels or a pair of opposed gallery tongues, accessed via the magnet surfaces.
            if (_plan == 0 && _identity is "checkpoint" or "processing" or "transit" or "atrium")
                AddDeck(new Vector3(0,height+.32f,6.52f),new Vector3(w*1.52f,.39f,2.24f),"Customs bridge");
            if (_plan == 1 || _plan == 3)
                AddDeck(new Vector3(side*(w-width*.5f),height,l*offset),new Vector3(width,.41f,span),"North gallery");
            if (_plan == 2 || _plan == 3)
                AddDeck(new Vector3(-side*(w-width*.5f),height+.21f,l*.675f),new Vector3(width,.38f,span*.7f),"South gallery");

            for (var i = 0; i < 10 && AddedPaths < 3; i++)
            {
                var sign = i%2==0 ? side : -side;
                var area = ((i / 2 + _plan) % 5 + .5f) / 5f;
                var z = 5.38f + (l-10.0f)*area;
                var y = 2.95f + (h-5.8f)*((i*3+_plan*2)%7)/7f;
                var x = i%3==0 ? 2.85f : 2.12f;
                AddDeck(new Vector3(sign*(w-x*.5f),y,z),new Vector3(x,.33f,3.35f),"Magnetic balcony");
            }
            // In tall volumes leave a floating central route over the arena as an alternative to
            // both lateral paths, avoiding the sight line to the exit and the encounter markers.
            if (h >= 9.6f)
            {
                var vertical = _plan%2==1;
                AddDeck(new Vector3(-side*w*.23f,h-3.1f,l*.435f),new Vector3(vertical?2.45f:w*.79f,.51f,vertical?7.2f:2.6f),"Suspended crossing");
            }
        }

        private bool AddDeck(Vector3 p, Vector3 s, string id)
        {
            var bounds = new Bounds(p,s);
            if (bounds.min.z < 4.8f || bounds.max.z > _length-3.5f || bounds.max.y > _roof-2.1f || bounds.min.y < 2.41f) return false;
            var space = new Bounds(p+Vector3.up*.29f,s+new Vector3(.35f,2.95f,.65f));
            foreach (var b in _occupied) if (b.Intersects(space)) return false;
            var margin = new Bounds(p,s+new Vector3(.27f,.54f,.27f));
            foreach (var b in _clearance) if (b.Intersects(margin)) return false;
            var part = new GameObject(id);
            part.transform.SetParent(_surround,false);
            part.transform.localPosition = p;
            part.AddComponent<BoxCollider>().size = s;
            _occupied.Add(bounds);
            Deck(p,s,Quaternion.identity);
            for (var end = -1; end <= 1; end += 2)
            {
                var a = new Vector3(p.x+s.x*.35f*end,p.y+s.y*.5f,p.z-s.z*.3f*end);
                _mesh.Box(a+new Vector3(0,.01f,0),new Vector3(.18f,.015f,.58f),_theme);
            }
            AddedPaths++;
            return true;
        }

        private void Chronometer()
        {
            var radius = Mathf.Min((_roof-4.1f)*.49f,2.3f);
            var center = new Vector3(0,_roof*.5f+1.93f,_length-.78f);
            var q = Quaternion.identity;
            _mesh.Arc(center, radius, .19f,.42f,0,360,Iron,q);
            _mesh.Arc(center+Vector3.back*.222f,radius-.023f,.037f,.043f,0,360,Pearl,q,Surface.Luminous,1.18f);
            _mesh.Arc(center+Vector3.forward*.07f,radius*.782f,radius*.778f,.13f,0,360,Ink,q);
            _mesh.Arc(center+Vector3.back*.05f,radius*.62f,.018f,.05f,0,360,Alloy,q);
            for (var i=0; i<60; i++)
            {
                var rot = Quaternion.Euler(0,0,i*6);
                var tick = i%5==0;
                _mesh.Box(center+rot*new Vector3(0,radius*.721f,-.062f),new Vector3(tick?.055f:.019f,radius*(tick?.12f:.05f),.035f),tick?Pearl:Zinc,Surface.Luminous,tick?1f:.6f,rot);
            }
            var arcs = new MeridianMesh();
            for (var i=0; i<4; i++)
            {
                arcs.Arc(Vector3.zero,radius*.935f,.125f,.13f,i*90+6,i*90+79,i==1?_theme:Ivory,q);
                arcs.Arc(new Vector3(0,0,-.08f),radius*.855f,.046f,.024f,i*90+7,i*90+59,Cyan,q,Surface.Luminous,1.66f);
            }
            _dial = arcs.Bake(_surround,"Chronometer / ratchet",_material,center+Vector3.back*.24f).transform;
            var second = new MeridianMesh();
            second.Box(new Vector3(0,radius*.229f,0),new Vector3(.067f,radius*.90f,.054f),Amber,Surface.Luminous,1.31f);
            second.Arc(new Vector3(0,0,-.06f),.163f,.129f,.06f,0,360,Pearl,q);
            _sweep = second.Bake(_surround,"Chronometer / second",_material,center+Vector3.back*.19f).transform;
            for (var side = -1; side <= 1; side+=2)
            {
                _mesh.Beam(center+new Vector3(side*radius*.55f,0,-.12f),center+new Vector3(0,0,-.12f),.083f,.073f,Zinc);
                for (var i = 0; i < 4; i++)
                    _mesh.Box(center+new Vector3(side*(radius+.19f+i*.29f),0,.072f),new Vector3(.108f,(1.6f-i*.24f)*radius,.16f),i==0?Ivory:Iron);
            }
        }
    }
}
