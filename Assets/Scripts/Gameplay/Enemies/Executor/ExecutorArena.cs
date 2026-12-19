using UnityEngine;

namespace Overtime
{
    internal sealed class ExecutorArena : MonoBehaviour
    {
        public const int Sides = 24;
        public Transform Center;
        public float Radius = 20f;
        public float Height = 16f;
        public Light[] EmergencyLights;
        public Renderer[] AlertRails;
        public MeshRenderer WallCladding;
        private MaterialPropertyBlock _alerts;
        private ExecutorClockworks _clockworks;
        private static readonly int s_emission = Shader.PropertyToID("_EmissionColor");
        internal ExecutorWallPanels WallPanels { get; private set; }

        internal void BindWallPanels(Material plasma, uint seed, ExecutorTuning tuning)
        {
            if (WallCladding == null || WallPanels != null) return;
            WallPanels = new ExecutorWallPanels(this, WallCladding, plasma, seed, tuning);
            _clockworks = new ExecutorClockworks(this);
        }

        private void OnDestroy()
        {
            _clockworks?.Dispose();
            WallPanels?.Dispose();
        }

        internal Vector3 Floor(Vector3 point)
        {
            var local = Center.InverseTransformPoint(point);
            local.y = 0f;
            return Center.TransformPoint(local);
        }

        internal Vector3 ClampFloor(Vector3 point, float margin)
        {
            var local = Center.InverseTransformPoint(point);
            local.y = 0f;
            var radius = Radius - margin;
            for (var side = 0; side < Sides; side++)
            {
                var bearing = Angle(side);
                var normal = new Vector3(Mathf.Sin(bearing), 0f, Mathf.Cos(bearing));
                var depth = Vector3.Dot(local, normal) - radius;
                if (depth > 0f) local -= normal * depth;
            }
            return Center.TransformPoint(local);
        }

        internal Vector3 ProjectToSurface(Vector3 point, Vector3 normal, float inset = 0f)
        {
            var local = Center.InverseTransformPoint(point);
            var inward = Center.InverseTransformDirection(normal);
            if (Mathf.Abs(inward.y) > .67f)
            {
                local.y = inward.y > 0f ? inset : Height - inset;
            }
            else
            {
                var outward = -Vector3.ProjectOnPlane(inward, Vector3.up).normalized;
                local += outward * (Radius - inset - Vector3.Dot(local, outward));
            }
            return Center.TransformPoint(local);
        }

        internal Vector3 RollBoundary(Vector3 from, Vector3 direction, float inset, out Vector3 nextNormal)
        {
            var point = Center.InverseTransformPoint(from);
            var heading = Center.InverseTransformDirection(direction);
            var distance = float.PositiveInfinity;
            var inward = Vector3.zero;
            ClipRollPlane(point, heading, Vector3.up, Height - inset, ref distance, ref inward);
            ClipRollPlane(point, heading, Vector3.down, -inset, ref distance, ref inward);
            for (var side = 0; side < Sides; side++)
            {
                var angle = Angle(side);
                var outward = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                ClipRollPlane(point, heading, outward, Radius - inset, ref distance, ref inward);
            }
            nextNormal = Center.TransformDirection(inward);
            return from + direction * (float.IsInfinity(distance) ? 0f : Mathf.Max(0f, distance));
        }

        private void ClipRollPlane(Vector3 point, Vector3 heading, Vector3 outward, float limit, ref float nearest, ref Vector3 next)
        {
            var approach = Vector3.Dot(heading, outward);
            if (approach <= .0001f) return;
            var distance = (limit - Vector3.Dot(point, outward)) / approach;
            if (distance < nearest)
            {
                nearest = Mathf.Max(0f, distance);
                next = -outward;
            }
        }

        internal Vector3 Surface(Vector3 point, Vector3 up, float margin, out Vector3 normal)
        {
            var localUp = Center.InverseTransformDirection(up);
            var position = Center.InverseTransformPoint(point);
            if (Mathf.Abs(localUp.y) > .67f)
            {
                normal = Center.up * Mathf.Sign(localUp.y);
                var level = localUp.y > 0f ? 0f : Height;
                return ClampFloor(point, margin) + Center.up * level;
            }

            var outward = -Vector3.ProjectOnPlane(localUp, Vector3.up).normalized;
            var index = Mathf.RoundToInt(Mathf.Atan2(outward.x, outward.z) * Sides / (2f * Mathf.PI));
            var angle = Angle(index);
            var axis = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            var tangent = Vector3.Cross(Vector3.up, axis);
            var span = Radius * Mathf.Tan(Mathf.PI / Sides);
            var along = Mathf.Clamp(Vector3.Dot(position, tangent), -span + .15f, span - .15f);
            normal = Center.TransformDirection(-axis);
            return Center.TransformPoint(axis * Radius + tangent * along + Vector3.up * Mathf.Clamp(position.y, margin, Height - margin));
        }

        internal int WallFacet(Vector3 inward)
        {
            var local = -Center.InverseTransformDirection(inward);
            var index = Mathf.RoundToInt(Mathf.Atan2(local.x, local.z) * Sides / (2f * Mathf.PI));
            return (index + Sides) % Sides;
        }

        internal float Angle(int side) => side * (2f * Mathf.PI / Sides);

        internal float WallWidth => 2f * Radius * Mathf.Tan(Mathf.PI / Sides);
        internal float WallPerimeter => WallWidth * Sides;

        internal ExecutorSurface SurfaceType(Vector3 up)
        {
            var vertical = Vector3.Dot(up, Center.up);
            return vertical > .67f ? ExecutorSurface.Floor : vertical < -.67f ? ExecutorSurface.Ceiling : ExecutorSurface.Wall;
        }

        internal float DistanceToSurface(Vector3 point, ExecutorSurface surface)
        {
            var local = Center.InverseTransformPoint(point);
            if (surface == ExecutorSurface.Floor) return local.y;
            if (surface == ExecutorSurface.Ceiling) return Height - local.y;
            var facet = Mathf.RoundToInt(Mathf.Atan2(local.x, local.z) * Sides / (2f * Mathf.PI));
            var angle = Angle(facet);
            return Radius - local.x * Mathf.Sin(angle) - local.z * Mathf.Cos(angle);
        }

        internal Vector2 WallCoordinates(Vector3 point, Vector3 normal, out float inset)
        {
            var local = Center.InverseTransformPoint(point);
            var facing = -Center.InverseTransformDirection(normal);
            var facet = Mathf.RoundToInt(Mathf.Atan2(facing.x, facing.z) * Sides / (2f * Mathf.PI));
            var angle = Angle(facet);
            var outward = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            var tangent = Vector3.Cross(Vector3.up, outward);
            inset = Radius - Vector3.Dot(local, outward);
            var along = Mathf.Clamp(Vector3.Dot(local, tangent), -WallWidth * .5f, WallWidth * .5f);
            return new Vector2(Mathf.Repeat(facet * WallWidth + along, WallPerimeter), local.y);
        }

        internal Vector3 WallVertex(int facet, float side, float height, float inset)
        {
            var angle = Angle(facet);
            var outward = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            var tangent = Vector3.Cross(Vector3.up, outward);
            return outward * (Radius - inset) + tangent * ((Radius - inset) * Mathf.Tan(Mathf.PI / Sides) * side) + Vector3.up * height;
        }

        internal void Present(in ExecutorBossController.Frame frame)
        {
            _clockworks?.Present(frame);
            _alerts ??= new MaterialPropertyBlock();
            var active = frame.Started && frame.Stage != ExecutorStage.Defeated;
            var intensity = !active ? .13f : frame.Phase switch
            {
                ExecutorPhase.Overdrive => 2.8f + Mathf.Sin(frame.Clock * 3f) * .30f,
                ExecutorPhase.Pursuit => 1.40f + Mathf.Sin(frame.Clock * 2f) * .14f,
                _ => .35f
            };
            // A cool inspection key stays opposite the hot warning rail, even in Overdrive.
            // Reuse the authored light budget: the PC renderer limits additional lights per object.
            var accent = frame.Phase == ExecutorPhase.Overdrive ? new Color(1f, .18f, .055f) : new Color(1f, .42f, .16f);
            for (var index = 0; index < EmergencyLights.Length; index++)
            {
                var lamp = EmergencyLights[index];
                var key = index == 1;
                lamp.color = key ? new Color(.54f, .81f, 1f) : accent;
                lamp.intensity = key ? 4.7f + .3f * intensity : intensity * (1.2f + .14f * Mathf.Sin(frame.Clock * 4f + index));
            }
            _alerts.SetColor(s_emission, new Color(1f, .085f, .018f) * intensity);
            foreach (var rail in AlertRails) rail.SetPropertyBlock(_alerts);
        }
    }
}

