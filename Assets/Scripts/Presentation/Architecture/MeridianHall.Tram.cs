using System;
using UnityEngine;
using static Overtime.MeridianPalette;

namespace Overtime
{
    internal sealed partial class MeridianHall
    {
        private void PlaceCommuter()
        {
            var source = Resources.Load<TextAsset>("Meridian Tram");
            if (source == null || _length < 15f) return;
            var kit = JsonUtility.FromJson<MeridianTramKit>(source.text);
            if (kit?.parts == null || kit.parts.Length == 0) return;
            int side = _gallery == null ? _side : MeridianGallery.Side;
            float width = side * (_halfWidth + (_gallery == null ? 2.45f : MeridianGallery.Shelf + 1.53f));
            var mesh = new MeridianMesh();
            const float length = 6.96f;
            for(int car=0;car<2;car++)
            {
                float offset = (car-.5f)*length;
                foreach(var part in kit.parts)
                {
                    var p = new Vector3(part.x,part.y,part.z+offset);
                    var s = new Vector3(part.w,part.h,part.d);
                    var paint = Pigment(part.color);
                    if (part.cut > 0) mesh.Shell(p,s,part.cut,paint);
                    else mesh.Box(p,s,paint,part.emit>0?Surface.Luminous:Surface.Shell,part.emit>0?part.emit:1f);
                }
            }

            // Existing gallery sill, return walls and window apertures fully occlude the reset.
            // No train geometry, rail or platform intersects the player’s magnetic collision hull.
            var stock = mesh.Bake(_surround,"Light Court / two-car Meridian tram",_material);
            stock.gameObject.AddComponent<MeridianTramMotion>().Configure(_director,width,.75f,_length,_plan,side);

            for(int rail=-1;rail<=1;rail+=2)
            {
                _mesh.Box(new Vector3(width + rail*.64f,.793f,_length*.5f),new Vector3(.075f,.058f,_length),Alloy);
                _mesh.Box(new Vector3(width + rail*.64f,.76f,_length*.5f),new Vector3(.19f,.036f,_length),Ink);
            }
            float platform = side * (_halfWidth + (_gallery==null ? 1.24f : MeridianGallery.Shelf+.53f));
            _mesh.Box(new Vector3(platform,.844f,_length*.5f),new Vector3(.45f,.13f,_length-.56f),Iron);
            _mesh.Box(new Vector3(platform+.20f*side,.924f,_length*.5f),new Vector3(.031f,.019f,_length-.56f),Hot,Surface.Luminous,.81f);
            for (float z=1.05f;z<_length-.52f;z+=.90f)
                _mesh.Box(new Vector3(width,.758f,z),new Vector3(1.59f,.025f,.14f),Graphite);
        }
    }

    [Serializable]
    internal sealed class MeridianTramKit
    {
        [Serializable]
        internal sealed class Panel
        {
            public string name;
            public float x,y,z,w,h,d;
            public int color;
            public float cut,emit;
        }
        public Panel[] parts;
    }

    internal sealed class MeridianTramMotion : MonoBehaviour
    {
        private const float Margin = 8.15f;
        private const float Speed = 4.42f;
        private const float EmptyInterval = 10.1f;
        private TemporalDirector _director;
        private float _x, _y, _length, _offset;
        private int _side;
        internal void Configure(TemporalDirector director,float x,float y,float length,int plan,int side)
        {
            _director=director;
            _x=x;
            _y=y;
            _length=length;
            _offset=Margin+length*.23f+plan*4.29f;
            _side=side;
            Sample(0d);
            MeridianSpatialAudio.AttachTram(_director,transform,_length);
        }

        private void LateUpdate()
        {
            if (_director == null || _director.WorldTimeline == null) return;
            Sample(_director.ReducedMotion ? 0d : _director.WorldTimeline.Position);
        }

        private void Sample(double worldSeconds)
        {
            double period = _length + 2*Margin + EmptyInterval;
            double travelled = _offset + worldSeconds * Speed;
            double progress = travelled - Math.Floor(travelled / period) * period;
            float z = (float)progress - Margin;
            if (_side < 0) z = _length-z;
            transform.localPosition = new Vector3(_x,_y,z);
        }
    }
}