using UnityEngine;

namespace Overtime
{
    // The chamber has two flat caps joined by a continuous, developed wall.
    // Rim links let the front take shortcuts across either cap and enter the wall again.
    internal sealed class ExecutorSurfaceField
    {
        internal const int SegmentsPerFacet = 4;
        internal const int Segments = ExecutorArena.Sides * SegmentsPerFacet;
        internal const float WallEffectInset = .46f;
        private readonly Geometry _geometry;
        private readonly float[] _arrival = new float[Segments * 2];
        private readonly bool[] _settled = new bool[Segments * 2];
        private Vector3 _center, _normal, _local;
        private Vector2 _wall;
        private int _surface;
        private bool _ready;

        internal ExecutorSurfaceField(Geometry geometry) => _geometry = geometry;
        internal int Revision { get; private set; }

        internal void SetSource(Vector3 center, Vector3 normal)
        {
            if (_ready && center == _center && normal == _normal) return;
            _ready = true;
            _center = center;
            _normal = normal;
            Revision++;
            var arena = _geometry.Arena;
            _local = arena.Center.InverseTransformPoint(center);
            _surface = Surface(normal);
            _wall = _surface == 0 ? arena.WallCoordinates(center, normal, out _) : default;
            for (var index = 0; index < _arrival.Length; index++)
            {
                var rim = _geometry.Rim[index];
                _settled[index] = false;
                _arrival[index] = _surface == 0 ? _geometry.WallDistance(_wall, rim.Wall) :
                    _surface == rim.Surface ? Vector2.Distance(new Vector2(_local.x, _local.z), rim.Flat) : float.PositiveInfinity;
            }

            for (var step = 0; step < _arrival.Length; step++)
            {
                var closest = -1;
                var shortest = float.PositiveInfinity;
                for (var index = 0; index < _arrival.Length; index++)
                {
                    if (_settled[index] || _arrival[index] >= shortest) continue;
                    closest = index;
                    shortest = _arrival[index];
                }
                if (closest < 0) break;
                _settled[closest] = true;
                var links = _geometry.Links[closest];
                for (var index = 0; index < _arrival.Length; index++)
                    _arrival[index] = Mathf.Min(_arrival[index], shortest + links[index]);
            }
        }

        internal float Distance(Vector3 point, Vector3 normal, out float inset)
        {
            var arena = _geometry.Arena;
            var surface = Surface(normal);
            if (surface == 0)
            {
                var wall = arena.WallCoordinates(point, normal, out inset);
                return Distance(0, default, wall);
            }
            var local = arena.Center.InverseTransformPoint(point);
            inset = surface < 0 ? local.y : arena.Height - local.y;
            return Distance(surface, new Vector2(local.x, local.z), default);
        }

        internal float Distance(in Sample sample) => Distance(sample.Surface, sample.Flat, sample.Wall);

        private float Distance(int surface, Vector2 flat, Vector2 wall)
        {
            var shortest = surface != _surface ? float.PositiveInfinity :
                surface == 0 ? _geometry.WallDistance(_wall, wall) : Vector2.Distance(new Vector2(_local.x, _local.z), flat);
            var first = surface > 0 ? Segments : 0;
            var last = surface < 0 ? Segments : _arrival.Length;
            for (var index = first; index < last; index++)
            {
                if (_arrival[index] >= shortest) continue;
                var rim = _geometry.Rim[index];
                var remaining = surface == 0 ? _geometry.WallDistance(rim.Wall, wall) : Vector2.Distance(rim.Flat, flat);
                shortest = Mathf.Min(shortest, _arrival[index] + remaining);
            }
            return shortest;
        }

        private int Surface(Vector3 normal)
        {
            var up = Vector3.Dot(normal, _geometry.Arena.Center.up);
            return up > .67f ? -1 : up < -.67f ? 1 : 0;
        }

        internal readonly struct Sample
        {
            internal readonly int Surface;
            internal readonly Vector2 Flat, Wall;
            internal Sample(int surface, Vector2 flat, Vector2 wall) { Surface = surface; Flat = flat; Wall = wall; }
        }

        internal sealed class Geometry
        {
            internal readonly ExecutorArena Arena;
            internal readonly Sample[] Rim = new Sample[Segments * 2];
            internal readonly float[][] Links = new float[Segments * 2][];
            private readonly float _perimeter, _half;

            internal Geometry(ExecutorArena arena)
            {
                Arena = arena;
                _perimeter = arena.WallPerimeter;
                _half = _perimeter * .5f;
                for (var index = 0; index < Segments; index++)
                {
                    var facet = index / SegmentsPerFacet;
                    var fraction = (index % SegmentsPerFacet) / (float)SegmentsPerFacet;
                    var flat = arena.WallVertex(facet, fraction * 2f - 1f, 0f, 0f);
                    var along = (facet + fraction - .5f) * arena.WallWidth;
                    Rim[index] = new Sample(-1, new Vector2(flat.x, flat.z), new Vector2(along, 0f));
                    Rim[Segments + index] = new Sample(1, Rim[index].Flat, new Vector2(along, arena.Height));
                }
                for (var index = 0; index < Rim.Length; index++)
                {
                    Links[index] = new float[Rim.Length];
                    for (var other = 0; other < Rim.Length; other++)
                        Links[index][other] = Rim[index].Surface == Rim[other].Surface
                            ? Vector2.Distance(Rim[index].Flat, Rim[other].Flat)
                            : WallDistance(Rim[index].Wall, Rim[other].Wall);
                }
            }

            internal float WallDistance(Vector2 from, Vector2 to)
            {
                var delta = to - from;
                if (delta.x > _half) delta.x -= _perimeter;
                else if (delta.x < -_half) delta.x += _perimeter;
                return delta.magnitude;
            }
        }
    }
}
