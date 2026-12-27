using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;

namespace Overtime
{
    // All transforms are posed from the captured simulation, including wheel
    // mileage. No animation coroutine or second clock survives a reversal.
    internal sealed class AnnexPlant : MonoBehaviour
    {
        private static readonly int s_base = Shader.PropertyToID("_BaseColor");
        private static readonly int s_emission = Shader.PropertyToID("_EmissionColor");
        private readonly AudioClip[] _cues = new AudioClip[5];
        private readonly LineRenderer[] _marks = new LineRenderer[4];
        private readonly Joint[] _arms = new Joint[2];
        private readonly Joint[] _rollers = new Joint[2];
        private readonly Joint[] _forks = new Joint[2];
        private Material _shell;
        private Material _paint;
        private Texture2D _base;
        private Texture2D _light;
        private Transform _anchor;
        private Joint _screen;
        private AudioSource _motor, _remote;
        private bool _press;

        private readonly struct Joint
        {
            private readonly Transform _part;
            private readonly Quaternion _rest;
            private readonly Vector3 _at;
            internal Vector3 Point => _part.position;
            internal float Side => Mathf.Sign(_at.x);
            internal Joint(Transform root, Transform part)
            {
                _part = part;
                _rest = Quaternion.Inverse(root.rotation) * part.rotation;
                _at = root.InverseTransformPoint(part.position);
            }

            internal void Pose(Transform root, Vector3 shift, Vector3 euler)
            {
                _part.SetPositionAndRotation(root.TransformPoint(_at + shift),
                    root.rotation * Quaternion.Euler(euler) * _rest);
            }
        }

        internal static bool ValidModel(GameObject model, string name)
        {
            if (!AnnexMachine.Validate(model, name)) return false;
            var parts = model.GetComponentsInChildren<Transform>(true);
            bool Mesh(string id)
            {
                foreach (var t in parts)
                    if (t.name == id && t.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null &&
                        filter.sharedMesh.subMeshCount == 1 && filter.sharedMesh.HasVertexAttribute(VertexAttribute.TexCoord0)) return true;
                return false;
            }
            return Mesh("Back") && Mesh("Axle") && (name == "Press" || Mesh("ForkLeft") && Mesh("ForkRight"));
        }

        internal static AnnexPlant Build(SecurityEnemy enemy, AnnexDuty role)
        {
            var id = role.ToString();
            var model = Resources.Load<GameObject>("Annex/" + id);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (!ValidModel(model, id) || lit == null || unlit == null) return null;
            var unit = new GameObject("Annex / " + id).AddComponent<AnnexPlant>();
            unit.transform.SetParent(enemy.transform, false);
            unit._press = role == AnnexDuty.Press;
            unit.Rig(model, id, lit, unlit);
            unit.Foley(id);
            return unit;
        }

        private void Rig(GameObject model, string id, Shader lit, Shader unlit)
        {
            _base = AnnexMachine.Palette(false);
            _light = AnnexMachine.Palette(true);
            _shell = new Material(lit) { name = id + " / service ceramic" };
            _shell.SetTexture("_BaseMap", _base);
            _shell.SetTexture("_EmissionMap", _light);
            _shell.SetFloat("_Metallic", .29f);
            _shell.SetFloat("_Smoothness", .56f);
            _shell.EnableKeyword("_EMISSION");
            _shell.SetColor(s_emission, Color.white);
            _paint = new Material(unlit) { name = id + " / work order" };
            _anchor = new GameObject("Axle datum").transform;
            _anchor.SetParent(transform, false);
            _anchor.localPosition = Vector3.down * SecurityEnemy.AxleSeat;
            var art = Instantiate(model, _anchor, false).transform;
            var nodes = art.GetComponentsInChildren<Transform>(true);
            Transform Find(string label) => System.Array.Find(nodes, t => t.name == label);
            Vector3 Local(string label) => _anchor.InverseTransformPoint(Find(label).position);
            art.localRotation = Quaternion.Inverse(Quaternion.LookRotation(Local("North"), Local("Vertical"))) * art.localRotation;
            foreach (var drawer in art.GetComponentsInChildren<MeshRenderer>(true))
                drawer.sharedMaterial = _shell;
            _arms[0] = new Joint(_anchor, Find(id + "Left"));
            _arms[1] = new Joint(_anchor, Find(id + "Right"));
            _rollers[0] = new Joint(_anchor, Find("Axle"));
            _rollers[1] = new Joint(_anchor, Find("Back"));
            _screen = new Joint(_anchor, Find(id + "Plate"));
            if (!_press)
            {
                _forks[0] = new Joint(_anchor, Find("ForkLeft"));
                _forks[1] = new Joint(_anchor, Find("ForkRight"));
            }
            for (var n = 0; n < _marks.Length; ++n)
            {
                var line = new GameObject(_press ? "Press / run-out" : "Reclaim / service seal").AddComponent<LineRenderer>();
                line.transform.SetParent(transform, false);
                line.useWorldSpace = true;
                line.sharedMaterial = _paint;
                line.numCornerVertices = 2;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.enabled = false;
                _marks[n] = line;
            }
        }

        private void Foley(string id)
        {
            var mixer = Resources.Load<AudioMixer>("Meridian SFX");
            var groups = mixer != null ? mixer.FindMatchingGroups("Enemy Weapons") : null;
            AudioSource Make(string label)
            {
                var a = new GameObject(label).AddComponent<AudioSource>();
                a.transform.SetParent(transform, false);
                a.playOnAwake = false;
                if (groups != null && groups.Length > 0) a.outputAudioMixerGroup = groups[0];
                a.spatialBlend = 1f;
                a.rolloffMode = AudioRolloffMode.Linear;
                a.minDistance = 4f;
                a.maxDistance = 34f;
                a.dopplerLevel = 0f;
                a.volume = .29f;
                a.priority = 48;
                return a;
            }
            _motor = Make(id + " / drive");
            _remote = Make(id + " / destination");
            _cues[0] = Resources.Load<AudioClip>("Annex/" + id + "Lead");
            _cues[1] = Resources.Load<AudioClip>("Annex/" + id + "Roll");
            _cues[2] = Resources.Load<AudioClip>(_press ? "Annex/PlantBrake" : "Annex/ReclaimJam");
            _cues[3] = Resources.Load<AudioClip>(_press ? "Annex/PressContact" : "Annex/ReclaimSeal");
            _cues[4] = Resources.Load<AudioClip>("Annex/ReclaimWake");
        }

        internal void Silence()
        {
            if (_motor.isPlaying) _motor.Stop();
            if (_remote.isPlaying) _remote.Stop();
        }

        internal void Cue(int index, TemporalDirector director)
        {
            Silence();
            if (_cues[index] == null || director.WorldTimeline?.Direction == TemporalDirection.Reverse) return;
            _motor.pitch = 1f;
            _motor.clip = _cues[index];
            director.SoundTransport.Play(_motor, false);
        }

        internal void Mark(Vector3 point, TemporalDirector director)
        {
            if (_cues[4] == null || director.WorldTimeline?.Direction == TemporalDirection.Reverse) return;
            _remote.transform.position = point;
            _remote.pitch = 1f;
            _remote.clip = _cues[4];
            director.SoundTransport.Play(_remote, false);
        }

        internal void SetReady(bool ready)
        {
            if (!ready) Silence();
            if (gameObject.activeSelf != ready) gameObject.SetActive(ready);
        }

        internal void Draw(in SecurityEnemy.AiState ai, float clock, bool quiet, SecurityEnemy ally, SecurityEnemy[] neighbors)
        {
            var down = ai.State == SecurityEnemyState.Dead;
            var tell = ai.State == SecurityEnemyState.Aiming;
            var rolling = _press && ai.State == SecurityEnemyState.Attacking;
            var duration = _press ? SecurityEnemy.PressLead : SecurityEnemy.RepairSeconds;
            var f = rolling ? 1f : tell ? Mathf.Clamp01(1f - ai.PhaseRemaining / duration) : 0f;
            var open = ai.State == SecurityEnemyState.Recovering ? Mathf.SmoothStep(0f,1f,ai.PhaseRemaining * 2.4f) : 0f;
            var hit = ai.Mill.Flash * (quiet ? .35f : 1f);
            var shift = quiet ? 0f : Mathf.Sin(clock * 5.2f) * .012f;
            var collapse = down ? Mathf.SmoothStep(0f,1f,ai.DeathTime * 2.2f) : 0f;
            var visible = !down || ai.DeathTime < 1.28f;
            if (_anchor.gameObject.activeSelf != visible) _anchor.gameObject.SetActive(visible);
            _anchor.localScale = new Vector3(1f,1f - collapse * .67f,1f);
            _anchor.localRotation = Quaternion.Euler(0f,0f,-collapse * 12f);
            _shell.SetColor(s_emission, Color.white * (down ? .09f : !_press && ai.Mill.Spent ? .29f : 1f + .91f * f + open + hit));
            _shell.SetColor(s_base, Color.Lerp(Color.white, new Color(2.4f,.62f,.34f), hit));
            for (var i = 0; i < 2; ++i)
            {
                var arm = _arms[i];
                var s = arm.Side;
                var servo = open * .125f - f * .049f;
                var yaw = s * (open * 32f - f * 13f);
                arm.Pose(_anchor,new Vector3(servo*s,shift, -.06f * open), new Vector3(0f,yaw,s * shift * 110f));
                _rollers[i].Pose(_anchor,Vector3.zero,Vector3.right * (ai.StrideDistance * Mathf.Rad2Deg / (_press ? .232f : .204f)));
                if (!_press) _forks[i].Pose(_anchor,new Vector3(0f, .09f * f, f * .105f),
                    new Vector3(40f * f + shift*450f, s * -18f * f, 0f));
            }
            _screen.Pose(_anchor,_press ? Vector3.forward * ((rolling ? .09f : -.067f * f) - .055f * hit) :
                Vector3.up * shift, Vector3.right * (_press ? 0f : -13f * f));
            var lane = _press && (rolling || tell) && ai.Mill.Track != null;
            var weld = !_press && tell && ally != null;
            foreach (var mark in _marks) mark.enabled = lane || weld;
            if (lane) DrawLane(ai.Mill.Track, ai.Mill.Run, f);
            if (weld) DrawWeld(ally.ServicePoint, f, quiet ? 0f : clock);
            if (!_press && !down && !weld && neighbors != null && ai.Mill.HealingSlots != Vector3Int.zero)
            {
                _paint.SetColor(s_base, new Color(.3f, 1.65f, .29f));
                for (var i = 0; i < 3; i++)
                {
                    int slot = ai.Mill.HealingSlots[i];
                    if (slot == 0 || !neighbors[slot - 1].Health.Alive || !neighbors[slot - 1].EncounterReady) continue;
                    var line = _marks[i];
                    line.enabled = true;
                    line.positionCount = 2;
                    line.widthMultiplier = quiet ? .065f : .065f + .012f * Mathf.Sin(clock * 8f);
                    line.SetPosition(0, _forks[i & 1].Point);
                    line.SetPosition(1, neighbors[slot - 1].ServicePoint);
                }
            }
        }

        private void DrawLane(AnnexRail path, float run, float f)
        {
            _paint.SetColor(s_base, Color.Lerp(new Color(1.7f,.5f,.036f),new Color(3.1f,.12f,.025f),f));
            var start = path.Span(run);
            for (var j = 0; j < 2; ++j)
            {
                var mark = _marks[j];
                mark.widthMultiplier = .033f + f * .026f;
                mark.positionCount = path.Count - start;
                for (var n = start; n < path.Count; ++n)
                {
                    var knot = path[n];
                    var side = knot.Pose.rotation * Vector3.right;
                    mark.SetPosition(n - start, knot.Stripe + side * (j == 0 ? -.53f : .53f));
                }
            }
            for (var j = 2; j < 4; ++j)
            {
                var mark = _marks[j];
                var u = j == 2 ? 1f : Mathf.Repeat(f * 2f,1f);
                var edge = path[Mathf.Clamp(start + Mathf.RoundToInt((path.Count - 1 - start) * u), start, path.Count - 1)];
                var right = edge.Pose.rotation * Vector3.right;
                var forward = edge.Pose.rotation * Vector3.forward;
                mark.positionCount = 3;
                mark.widthMultiplier = .086f;
                mark.SetPosition(0, edge.Stripe - right * .47f - forward * .22f);
                mark.SetPosition(1, edge.Stripe);
                mark.SetPosition(2, edge.Stripe + right * .47f - forward * .22f);
            }
        }

        private void DrawWeld(Vector3 destination, float f, float clock)
        {
            _paint.SetColor(s_base,Color.Lerp(new Color(.07f,1.39f,1.18f),new Color(.72f,2.38f,1.92f),f));
            var axis = (destination - transform.position).normalized;
            var x = Vector3.Cross(axis, Mathf.Abs(axis.y) < .9f ? Vector3.up : Vector3.forward).normalized;
            var y = Vector3.Cross(x, axis);
            for (var j = 0; j < 2; ++j)
            {
                var from = _forks[j].Point;
                var line = _marks[j];
                line.positionCount = 17;
                line.widthMultiplier = .027f + .035f * f;
                for (var n = 0; n <= 16; ++n)
                {
                    var t = n/16f;
                    var curve = Mathf.Sin(t * Mathf.PI) * .107f * Mathf.Cos(t * 11f - clock * 9f);
                    line.SetPosition(n, Vector3.Lerp(from, destination, t) + x * (j == 0 ? curve : -curve));
                }
                var ring = _marks[j+2];
                ring.widthMultiplier = j == 0 ? .022f : .062f;
                ring.positionCount = 33;
                for (var n = 0; n <= 32; ++n)
                {
                    var angle = n * (Mathf.PI / 16f) * (j == 0 ? 1f : Mathf.Max(.02f,f));
                    var r = .69f + .12f * (1f - f) + j * .045f;
                    ring.SetPosition(n, destination + (x * Mathf.Cos(angle) + y * Mathf.Sin(angle)) * r);
                }
            }
        }

        private void OnDestroy()
        {
            if (_shell != null) Destroy(_shell);
            if (_paint != null) Destroy(_paint);
            if (_base != null) Destroy(_base);
            if (_light != null) Destroy(_light);
        }
    }
}
