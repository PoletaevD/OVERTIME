using UnityEngine;
using static Overtime.MeridianPalette;
using static Overtime.OrientationInlay;

namespace Overtime
{
    internal sealed partial class MeridianOrientation
    {
        private const double TimeDeskDistance = .20d;
        internal const float ClockKioskRise = .92f;
        internal const float ClockKioskFaceScale = .78f;
        internal static readonly Vector3 ClockKioskSize = new(2.7f, 1.4f, .42f);
        internal static readonly Vector3 ClockKioskOrigin = new(2.4f, 0, 18f);
        private const float ClockHeight = .568f;
        private const float ClockOffset = .593f;
        private static readonly int s_timeDeskIncident = Shader.PropertyToID("_Incident");
        private static readonly string[] s_timeDeskNames = { "RESET", "OVERRIDE", "RECALL", "BULLET TIME" };
        private static readonly string[] s_timeDeskLesson =
        {
            "Both clocks run backward.",
            "Only the world runs backward.",
            "Only your clock runs backward.",
            "The world advances more slowly."
        };

        private Transform _timeDesk;
        private Transform _timeDeskWorld;
        private Transform _timeDeskPlayer;
        private readonly Renderer[] _timeDeskLamps = new Renderer[4];
        private MaterialPropertyBlock _timeDeskInk;
        private int _timeDeskMask;
        private TemporalMode _timeDeskMode;
        private double _timeDeskStartWorld;
        private double _timeDeskStartPlayer;
        private double _timeDeskLastWorld;
        private double _timeDeskLastPlayer;

        internal bool TimeDeskComplete => _timeDeskMask == 15;

        private void BuildTimeDesk(RoomRuntime room, Material enamel)
        {
            _timeDesk = new GameObject("MERIDIAN / CHRONOMETRY DESK").transform;
            _timeDesk.SetParent(room.transform, false);
            _timeDesk.localPosition = ClockKioskOrigin;
            _timeDeskInk = new MaterialPropertyBlock();
            _timeDeskMask = 0;
            _timeDeskMode = TemporalMode.Normal;

            // A broad pedestal keeps the existing floor contact. The compact instruments
            // sit higher at eye line, rather than behind the chronometry HUD and weapon.
            BuildClockPedestal(enamel);
            var face = new GameObject("Chronometry / raised head").transform;
            face.SetParent(_timeDesk, false);
            face.localPosition = Vector3.up * ClockKioskRise;
            face.localScale = new Vector3(ClockKioskFaceScale, ClockKioskFaceScale, 1f);
            var casework = new MeridianMesh();
            Plate(casework, new Vector3(0, .7f, .038f), 2.7f, 1.4f, .344f, .082f, Iron);
            Plate(casework, new Vector3(0, .706f, -.134f), 2.674f, 1.336f, .026f, .069f, Ivory);
            Plate(casework, new Vector3(0, .554f, -.149f), 2.62f, .955f, .023f, .087f, Ink);
            Plate(casework, new Vector3(0, 1.267f, -.145f), 2.60f, .18f, .036f, .041f, Graphite);
            Plate(casework, new Vector3(0, 1.104f, -.148f), .583f, .113f, .016f, .024f, Iron);
            OrientationMark(face, new Vector3(0, 1.102f, -.16f), "03  /  CLOCKS", .065f, Pearl, 0, .56f);
            _timeDeskPlayer = TimeDeskDial(face, casework, enamel, -ClockOffset, "OPERATOR", Hot);
            _timeDeskWorld = TimeDeskDial(face, casework, enamel, ClockOffset, "WORLD", Cyan);

            // Put the four meters above both dials, clear of the weapon and time HUD.
            for (var index = 0; index < _timeDeskLamps.Length; index++)
            {
                var x = (index - 1.5f) * .622f;
                var legend = s_timeDeskNames[index];
                OrientationMark(face, new Vector3(x, 1.296f, -.169f), legend, .073f, Pearl, 0, .57f);
                var center = new Vector3(x, 1.221f, -.167f);
                casework.Panel(center, Vector3.right * .533f, Vector3.up * .036f, Alloy);
                if (index != 0)
                {
                    casework.Panel(new Vector3(x - .311f, 1.266f, -.167f), Vector3.right * .006f, Vector3.up * .12f, Iron);
                }

                var meter = new MeridianMesh();
                meter.Panel(Vector3.right * .2665f, Vector3.right * .533f, Vector3.up * .036f, Cyan, Surface.Interlock, 1.92f);
                var lamp = meter.Bake(face, legend + " certification", enamel, center + new Vector3(-.2665f, 0, -.003f));
                lamp.enabled = false;
                _timeDeskLamps[index] = lamp;
            }

            // Recessed centre rail with a brass index. These are part of the static batch.
            Plate(casework, new Vector3(0, ClockHeight, -.162f), .179f, .78f, .018f, .056f, Graphite);
            for (var i = -1; i <= 1; i++)
            {
                casework.Panel(new Vector3(i * .037f, ClockHeight, -.174f), Vector3.right * .018f,
                    Vector3.up * (i == 0 ? .262f : .171f), Hot);
            }

            casework.Bake(face, "Chronometry / twin instrument case", enamel);
        }

        private void BuildClockPedestal(Material enamel)
        {
            var baseMesh = new MeridianMesh();
            var center = Vector3.up * (ClockKioskRise * .5f);
            Plate(baseMesh, center + Vector3.forward * .026f, ClockKioskSize.x, ClockKioskRise, .368f, .076f, Iron);
            Plate(baseMesh, new Vector3(0, .076f, -.157f), 2.68f, .152f, .106f, .062f, Graphite);
            Plate(baseMesh, center + new Vector3(0, -.024f, -.162f), 2.515f, .609f, .044f, .061f, Graphite);
            Plate(baseMesh, new Vector3(0, ClockKioskRise - .05f, -.159f), 2.18f, .100f, .045f, .039f, Alloy);
            for (var side = -1; side <= 1; side += 2)
            {
                var x = side * 1.023f;
                Plate(baseMesh, center + new Vector3(x, -.023f, -.187f), .22f, .474f, .035f, .038f, Iron);
                for (var row = 0; row < 5; row++)
                {
                    baseMesh.Panel(new Vector3(x, .294f + row * .058f, -.207f), Vector3.right * .144f, Vector3.up * .016f, Ink);
                }
            }

            // Dark copper data run, echoing the departure frame without becoming a light source.
            baseMesh.Panel(center + Vector3.back * .187f, Vector3.right * .527f, Vector3.up * .02f, Pigment(0xa98258));
            baseMesh.Bake(_timeDesk, "Chronometry / pedestal", enamel);
        }

        private Transform TimeDeskDial(Transform face, MeridianMesh casework, Material enamel, float side, string label, Color32 color)
        {
            var labelX = Mathf.Sign(side) * .632f;
            OrientationMark(face, new Vector3(labelX, 1.102f, -.151f), label, .08f, Ink, 0, .61f);
            for (var edge = -1; edge <= 1; edge += 2)
            {
                var trim = new Vector3(labelX + edge * .284f, 1.104f, -.15f);
                casework.Panel(trim, Vector3.right * .045f, Vector3.up * .078f, Graphite);
                casework.Panel(trim + Vector3.back * .002f, Vector3.right * .024f, Vector3.up * .056f, color, Surface.Luminous, 1.47f);
            }

            var hub = new Vector3(side, ClockHeight, -.165f);
            var border = hub + Vector3.back * .006f;
            casework.Arc(border, .451f, .032f, .021f, 0, 360f, Zinc, Quaternion.identity);
            Ring(casework, border + Vector3.back * .012f, .448f, .011f, Ivory);
            Ring(casework, hub, .42f, .117f, Graphite);
            Ring(casework, border, .313f, .007f, Alloy);
            for (var i = 0; i < 60; i++)
            {
                var axis = Radial(i * 6f);
                var major = i % 5 == 0;
                var cardinal = i % 15 == 0;
                var length = cardinal ? .071f : major ? .053f : .022f;
                var width = cardinal ? .033f : major ? .02f : .009f;
                var right = new Vector3(axis.y, -axis.x, 0);
                casework.Panel(border + axis * (.39f - length * .5f), right * width, axis * length,
                    cardinal ? color : major ? Ivory : Zinc, Surface.Luminous, cardinal ? 1.5f : major ? .92f : .54f);
                if (cardinal)
                {
                    Ring(casework, border, .416f, .012f, color, Surface.Luminous, 1.42f, 7f + i * 6f, 76f);
                }
            }

            for (var i = -2; i <= 2; i++)
            {
                var vent = new Vector3(labelX * 1.877f, ClockHeight + i * .086f, -.164f);
                casework.Panel(vent, Vector3.right * .11f, Vector3.up * .024f, Iron);
            }

            // Keep the pivot stationary. Only a single small mesh turns for each timeline.
            var hand = new MeridianMesh();
            hand.Quad(new Vector3(-.021f, -.09f, 0), new Vector3(-.008f, .314f, 0),
                new Vector3(.008f, .314f, 0), new Vector3(.021f, -.09f, 0), color, Surface.Luminous, 1.71f);
            hand.Panel(new Vector3(0, -.083f, -.002f), Vector3.right * .063f, Vector3.up * .041f, color, Surface.Luminous, 1.38f);
            hand.Panel(new Vector3(0, .285f, -.002f), Vector3.right * .009f, Vector3.up * .044f, Pearl, Surface.Luminous, 1.92f);
            Ring(casework, hub + Vector3.back * .028f, .051f, .031f, Ivory);
            Ring(casework, hub + Vector3.back * .029f, .026f, .017f, Iron);
            casework.Panel(hub + Vector3.back * .031f, Vector3.right * .02f, Vector3.up * .02f, color, Surface.Luminous, 1.3f);
            return hand.Bake(face, label + " CLOCK / needle", enamel, hub + Vector3.back * .022f).transform;
        }

        private static double TimeDeskProgress(TemporalMode mode, double p, double w, bool playerReverse, bool worldReverse)
        {
            // A lamp fills only from actual displacement of both clocks, never hold time.
            return mode switch
            {
                TemporalMode.Reset when worldReverse && playerReverse => System.Math.Min(-w, -p) / TimeDeskDistance,
                TemporalMode.Override when worldReverse && !playerReverse => System.Math.Min(-w / TimeDeskDistance, p / .07d),
                TemporalMode.Recall when !worldReverse && playerReverse => System.Math.Min(-p / TimeDeskDistance, w / .07d),
                TemporalMode.BulletTime when !worldReverse && !playerReverse && p > 0 && w / p <= .60d => System.Math.Min(p / .32d, w / .025d),
                _ => 0d
            };
        }

        internal static bool DemonstratesTimeDeskMode(TemporalMode mode, double p, double w, bool playerReverse, bool worldReverse) =>
            TimeDeskProgress(mode, p, w, playerReverse, worldReverse) >= 1d;

        private void SetTimeDeskMode(TemporalMode mode)
        {
            var previous = (int)_timeDeskMode - 1;
            if (previous >= 0 && (_timeDeskMask & (1 << previous)) == 0)
            {
                _timeDeskLamps[previous].enabled = false;
            }

            _timeDeskMode = mode;
        }

        private void FillTimeDeskLamp(int index, double progress)
        {
            var lamp = _timeDeskLamps[index];
            lamp.enabled = progress > 0;
            if (!lamp.enabled) return;

            var certified = progress >= 1d;
            if (certified)
            {
                _timeDeskMask |= 1 << index;
            }

            _timeDeskInk.SetColor(s_timeDeskIncident, certified ? Cyan : Hot);
            lamp.SetPropertyBlock(_timeDeskInk);
            lamp.transform.localScale = new Vector3(Mathf.Clamp01((float)progress), 1f, 1f);
        }

        internal string TimeDeskHint()
        {
            if (_timeDesk == null || _director == null || _player == null ||
                _director.PlayerTimeline == null || _director.WorldTimeline == null)
                return null;

            var world = _director.WorldTimeline.Position;
            var player = _director.PlayerTimeline.Position;
            // Viewed from the entrance (-Z), advancing time must turn clockwise.
            _timeDeskWorld.localRotation = Quaternion.Euler(0, 0, (float)(world % 3d) * -120f);
            _timeDeskPlayer.localRotation = Quaternion.Euler(0, 0, (float)(player % 3d) * -120f);

            var visitor = _timeDesk.InverseTransformPoint(_player.transform.position);
            if (Mathf.Abs(visitor.x) > 1.84f || visitor.z > .1f || visitor.sqrMagnitude > 6.2f * 6.2f)
            {
                SetTimeDeskMode(TemporalMode.Normal);
                return null;
            }

            var mode = _director.Mode;
            var index = (int)mode - 1;
            if (index < 0 || index >= 4)
            {
                SetTimeDeskMode(TemporalMode.Normal);
            }
            else
            {
                if (_timeDeskMode != mode || System.Math.Abs(world - _timeDeskLastWorld) > .65d ||
                    System.Math.Abs(player - _timeDeskLastPlayer) > .65d)
                {
                    SetTimeDeskMode(mode);
                    _timeDeskStartPlayer = player;
                    _timeDeskStartWorld = world;
                }

                if ((_timeDeskMask & (1 << index)) == 0)
                {
                    var worldReverse = _director.WorldTimeline.Direction == TemporalDirection.Reverse;
                    var playerReverse = _director.PlayerTimeline.Direction == TemporalDirection.Reverse;
                    FillTimeDeskLamp(index, TimeDeskProgress(mode, player - _timeDeskStartPlayer, world - _timeDeskStartWorld, playerReverse, worldReverse));
                }
            }

            _timeDeskLastPlayer = player;
            _timeDeskLastWorld = world;
            if (TimeDeskComplete)
                return "All four lamps are lit.\nFollow the red carpet to the lift.";

            if (index >= 0 && index < _timeDeskLamps.Length)
            {
                return (_timeDeskMask & (1 << index)) != 0
                    ? $"{s_timeDeskNames[index]} verified.\nRelease to try the next mode."
                    : $"{s_timeDeskNames[index]}  /  Keep holding.\n{s_timeDeskLesson[index]}";
            }

            for (var lesson = 0; lesson < 4; lesson++)
            {
                if ((_timeDeskMask & (1 << lesson)) != 0) continue;
                var key = _player.Input.TemporalLabel((TemporalMode)(lesson + 1));
                return $"Hold [{key}]  /  {s_timeDeskNames[lesson]}\n{s_timeDeskLesson[lesson]}";
            }

            return null;
        }
    }
}
