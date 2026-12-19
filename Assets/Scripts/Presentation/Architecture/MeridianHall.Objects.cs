using UnityEngine;

namespace Overtime
{
    internal sealed partial class MeridianHall
    {
        private const string Anchor = "Epoch Anchor";
        private const string Stack = "Record Stack";
        private const string Register = "Pause Register";
        private MeridianExhibitGallery _exhibits;

        // All authored work takes place behind the old wall plane. The room still owns its window,
        // solid geometry and all playable volume. Do not use an object as an alternate gravity surface.
        private void InstallObjects()
        {
            var material = MeridianExhibitLibrary.Finish();
            if (material == null || _surround == null)
            {
                return;
            }
            var district = District;
            var (first, second, along) = district switch
            {
                Wing.Rotunda => (Anchor, Stack, .44f),
                Wing.Archive => (Stack, Register, .39f),
                Wing.Dynamo => (Anchor, Register, .47f),
                Wing.Vault => (Register, Anchor, .35f),
                Wing.Exchange => (Stack, Anchor, .40f),
                Wing.Hearing => (Register, Stack, .50f),
                _ => (Register, Anchor, .35f)
            };
            var side = district == Wing.Intake ? _side : -_side;
            ExhibitBesideWindow(material, first, side, along);
            // A meaningful asymmetry instead of repeating the same objet d'art around a corridor.
            if (_length >= 24f)
            {
                ExhibitBesideWindow(material, second, -side, Mathf.Clamp01(along + .21f));
            }
        }

        private void ExhibitBesideWindow(Material material, string which, int side, float along)
        {
            var parts = MeridianExhibitLibrary.Read(which);
            if (parts == null)
            {
                return;
            }

            var spans = Mathf.Max(4, Mathf.RoundToInt(_length / 4.65f));
            var pitch = _length / spans;
            var chosen = -1;
            var closest = float.PositiveInfinity;
            for (var j = 1; j < spans - 1; j++)
            {
                if (!Glazed(j, side, spans))
                {
                    continue;
                }

                var gap = Mathf.Abs((j + .5f) * pitch - along * _length);
                if (gap < closest)
                {
                    chosen = j;
                    closest = gap;
                }
            }
            var head = _roof - Mathf.Min(1.6f, _roof * .14f);
            var apertureZ = (chosen + .5f) * pitch;
            var apertureHalf = (pitch - .16f) * .5f;
            if (chosen < 0 || !ObjectPlacement(_halfWidth, _roof, _length, side, apertureZ, apertureHalf, head, out var pose))
            {
                return;
            }

            if (_exhibits == null)
            {
                _exhibits = _surround.gameObject.AddComponent<MeridianExhibitGallery>();
                _exhibits.Bind(transform, _director, material, new Vector4(_halfWidth, _roof, _length, _hour));
            }

            _exhibits.Add(which, parts, pose, new Vector4(side * _halfWidth, .71f, head, apertureZ),
                apertureHalf - .018f, _floor, which == Register, _floor * .37f + chosen * .51f);
        }

        internal static bool ObjectPlacement(float w, float h, float length, int side, float z, float half,
            float head, out MeridianExhibitGallery.Pose pose)
        {
            const float depth = 1.97f;
            // Envelopes include all decor poses, not just the static model bounds.
            const float lateral = 1.90f, vertical = 2.52f, outward = 1.59f;
            var y = Mathf.Lerp(.95f, head - .18f, .46f);
            var xz = Mathf.Min(.94f, Mathf.Min((half - .18f) / lateral, Mathf.Min(depth - .4f, 3.60f - depth) / outward));
            xz = Mathf.Min(xz, Mathf.Min(z - .70f, length - .70f - z) / lateral);
            var sy = Mathf.Min(1.13f, Mathf.Min(y - .95f, head - .18f - y) / vertical);
            pose = new MeridianExhibitGallery.Pose(new Vector3(side * (w + depth), y, z), side, new Vector3(xz, sy, xz));
            return side is -1 or 1 && h > head && xz >= .45f && sy >= .51f;
        }
    }
}
