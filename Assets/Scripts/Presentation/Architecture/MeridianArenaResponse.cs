using UnityEngine;
using static Overtime.MeridianPalette;

namespace Overtime
{
    // Secondary mechanical responses, never a second attack tell. They resolve from the
    // authoritative snapshot every frame, so neither pause nor rewind makes them drift.
    internal sealed class MeridianArenaResponse : MonoBehaviour
    {
        private const string ObjectName = "MERIDIAN / Overhead service instruments";
        private ExecutorBossController _executor;
        private MeridianRegistrar _registrar;
        private Material _material;
        private Transform[] _carriers;
        private Vector3[] _rest;
        private float _extent;

        internal static void Install(ExecutorBossController boss)
        {
            if (!boss || !boss.Arena || !boss.Arena.Center) return;
            var arena = boss.Arena;
            var art = Create(arena.Center, Vector3.up * (arena.Height - .59f), 4);
            if (!art) return;
            art._executor = boss;
            art._extent = arena.Radius * .56f;
            for (int i = 0; i < 4; i++)
            {
                var j = Quaternion.Euler(0, i * 90f + 45f, 0);
                var carrier = art.Carrier(i, j * Vector3.forward * art._extent, j);
                var mesh = new MeridianMesh();
                mesh.Shell(Vector3.zero, new Vector3(1.38f,.34f,.78f), .19f, Iron);
                mesh.Box(Vector3.down*.14f + Vector3.forward*.32f, new Vector3(.84f,.14f,.22f), Zinc);
                for (int tooth = -2; tooth <= 2; tooth++)
                    mesh.Box(new Vector3(tooth*.16f,-.2f,.41f),new Vector3(.055f,.065f,.29f),tooth==0?Ivory:Alloy);
                mesh.Bake(carrier, "Azimuth reading shoe", art._material);
            }
        }

        internal static void Install(RoomRuntime room, MeridianRegistrar boss)
        {
            if (!room || !boss || !room.Encounter || !room.Encounter.CombatZone) return;
            var zone = room.Encounter.CombatZone;
            var center = room.transform.InverseTransformPoint(zone.transform.TransformPoint(zone.center));
            var ray = new Ray(room.transform.TransformPoint(center), room.transform.up);
            // Without positive geometry evidence, don't put a floating prop in the lane.
            if (!Physics.Raycast(ray,out var hit,40f,1,QueryTriggerInteraction.Ignore)
                || !hit.collider.transform.IsChildOf(room.transform)) return;
            center.y = room.transform.InverseTransformPoint(hit.point).y - .61f;
            var art = Create(room.transform, center, 2);
            if (!art) return;
            art._registrar = boss;
            art._extent = Mathf.Min(zone.size.z*.19f,5.25f);
            for (int i = 0; i < 2; i++)
            {
                var sign = i == 0 ? -1 : 1;
                var carrier = art.Carrier(i, Vector3.right*(sign*zone.size.x*.235f), Quaternion.identity);
                var mesh = new MeridianMesh();
                mesh.Shell(Vector3.zero,new Vector3(.78f,.28f,2.4f),.16f,Graphite);
                mesh.Box(Vector3.down*.168f,new Vector3(.57f,.09f,1.81f),Zinc);
                for (int k=-3;k<=3;k++)
                    mesh.Box(new Vector3(0,-.224f,k*.23f),new Vector3(.44f,.039f,.075f),k%3==0?Ivory:Alloy);
                mesh.Bake(carrier, "Carriage / mechanical order marks", art._material);
            }
        }

        private static MeridianArenaResponse Create(Transform parent, Vector3 origin, int count)
        {
            if (parent.Find(ObjectName)) return null;
            var shader = Resources.Load<Shader>("Meridian Structure");
            if (!shader || !shader.isSupported) return null;
            var host = new GameObject(ObjectName);
            host.transform.SetParent(parent,false);
            host.transform.localPosition = origin;
            var art = host.AddComponent<MeridianArenaResponse>();
            art._carriers = new Transform[count];
            art._rest = new Vector3[count];
            art._material = new Material(shader) { name = ObjectName };
            return art;
        }

        private Transform Carrier(int i, Vector3 offset, Quaternion look)
        {
            var pivot = new GameObject("Visual pivot " + i).transform;
            pivot.SetParent(transform,false);
            pivot.SetLocalPositionAndRotation(offset,look);
            _carriers[i] = pivot;
            _rest[i] = offset;
            return pivot;
        }

        private void LateUpdate()
        {
            var reduced = ShiftSettings.ReduceMotion;
            if (_executor)
            {
                var state = _executor.State;
                var move = !reduced && (state.Stage is ExecutorStage.Telegraph or ExecutorStage.Recovery);
                for (int i = 0; i < _carriers.Length; i++)
                {
                    var dir = _rest[i].normalized;
                    var direction = Quaternion.Inverse(transform.rotation) * state.Heading * Vector3.forward;
                    // Align one pair toward the boss heading; opposite pair rests. No glow,
                    // sweeping shadows or angular telegraph on the real floor or wall.
                    var weight = Mathf.Max(0,Vector3.Dot(dir,direction));
                    var amount = move ? Mathf.Sin(Mathf.PI * state.Progress) * weight * .95f : 0f;
                    _carriers[i].localPosition = _rest[i] - dir*amount;
                }
            }
            else if (_registrar)
            {
                var state = _registrar.State;
                var phase = state.Beat == MeridianRegistrar.Beat.Tell ? Mathf.Clamp01(1f-state.Clock/1.29f) : state.Beat == MeridianRegistrar.Beat.Stroke ? Mathf.Lerp(.78f,1f,Mathf.Clamp01(state.Clock/.27f)) : 0f;
                var opening = state.Beat == MeridianRegistrar.Beat.Open ? Mathf.Clamp01(state.Clock*.65f) : 0f;
                for (int i = 0; i < _carriers.Length; i++)
                {
                    float sign = i == 0 ? -1 : 1;
                    float response = state.Pattern == MeridianRegistrar.Pattern.Divide ? Mathf.Clamp(state.Mark,-_extent,_extent)
                        : state.Pattern == MeridianRegistrar.Pattern.Audit ? -sign*_extent : Mathf.Sign(state.Mark)*_extent*.65f;
                    _carriers[i].localPosition = _rest[i] + Vector3.forward * (reduced ? 0f : response * Mathf.SmoothStep(0f,1f,Mathf.Max(phase,opening*.78f)));
                }
            }
        }

        private void OnDestroy()
        {
            if (_material) Destroy(_material);
        }
    }
}
