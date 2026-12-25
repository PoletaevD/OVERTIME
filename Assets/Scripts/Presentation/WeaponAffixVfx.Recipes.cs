using UnityEngine;

namespace Overtime
{
    internal sealed partial class WeaponAffixVfx
    {
        internal readonly struct Recipe
        {
            internal readonly AffixFluxChannel Channel;
            internal readonly string Profile;
            internal readonly Color Main;
            internal readonly Color Highlight;
            internal readonly float Pace;

            internal Recipe(AffixFluxChannel channel, string profile, Color main, Color highlight, float pace)
            {
                Channel = channel;
                Profile = profile;
                Main = main;
                Highlight = highlight;
                Pace = pace;
            }
        }

        private const AffixFluxChannel M = AffixFluxChannel.Muzzle;
        private const AffixFluxChannel A = AffixFluxChannel.Aura;

        internal static Recipe Describe(WeaponModifier kind) => kind switch
        {
            WeaponModifier.BurstModule => new(M, "Triple-feed ratchet", new(.93f,.51f,.12f), new(1f,.88f,.37f), .86f),
            WeaponModifier.SlugConversion => new(M, "Weighted twin collar", new(.28f,.47f,1f), new(.75f,.91f,1f), .31f),
            WeaponModifier.Splitter => new(M, "Bifurcating fork", new(.57f,.90f,.17f), new(.82f,1f,.67f), .49f),
            WeaponModifier.ExplosiveCore => new(M, "Petalled pressure wave", new(1f,.19f,.065f), new(1f,.73f,.32f), .47f),
            WeaponModifier.RicochetChamber => new(M, "Bank chevrons", new(.12f,.88f,.64f), new(.70f,1f,.76f), .63f),
            WeaponModifier.CryoPayload => new(M, "Hex ice mantle", new(.20f,.75f,1f), new(.77f,.97f,1f), .24f),
            WeaponModifier.FanOutput => new(M, "Palm of fan rays", new(.99f,.63f,.19f), new(.95f,.97f,.71f), .52f),
            WeaponModifier.GyroscopicStabilizer => new(A, "Counter-rotating gimbals", new(.19f,.66f,.92f), new(.62f,.98f,.97f), .38f),
            WeaponModifier.PhaseAccelerator => new(M, "Rising twin helical feed", new(.37f,.32f,1f), new(.62f,.90f,1f), .92f),
            WeaponModifier.OverloadCell => new(M, "Capacitor jaws", new(.96f,.78f,.15f), new(.98f,.92f,.65f), .58f),
            WeaponModifier.ReflexSight => new(A, "Quick split chevrons", new(.48f,.94f,.31f), new(.83f,1f,.70f), .77f),
            WeaponModifier.PrismSight => new(A, "Triangular spectrum", new(.31f,.68f,.98f), new(.76f,.89f,1f), .35f),
            WeaponModifier.ScopeSight => new(A, "Nested telescopic brackets", new(.60f,.60f,.99f), new(.90f,.91f,1f), .28f),
            WeaponModifier.ThermicRounds => new(M, "Convection filaments", new(.97f,.26f,.075f), new(1f,.83f,.34f), .68f),
            WeaponModifier.StasisRounds => new(M, "Suspended wire cube", new(.58f,.30f,.98f), new(.89f,.72f,1f), .24f),
            WeaponModifier.ArcRounds => new(M, "Branched electrical lace", new(.48f,.19f,1f), new(.83f,.65f,1f), .74f),
            WeaponModifier.PhaseRounds => new(M, "Split transit portals", new(.91f,.23f,.65f), new(1f,.64f,.89f), .46f),
            WeaponModifier.EchoRounds => new(M, "Three delayed contours", new(.66f,.39f,.94f), new(.92f,.81f,1f), .39f),
            WeaponModifier.VaneSight => new(A, "Trailing wind vanes", new(.93f,.61f,.22f), new(1f,.90f,.63f), .62f),
            WeaponModifier.OrbitSight => new(A, "Elliptic satellite tracks", new(.13f,.77f,.90f), new(.82f,.95f,1f), .48f),
            WeaponModifier.IndexSight => new(A, "Indexed stair ruler", new(.85f,.37f,.73f), new(1f,.83f,.92f), .43f),
            WeaponModifier.MagneticRounds => new(M, "Tight green field lines", new(.69f,.82f,.16f), new(.87f,.95f,.48f), .45f),
            WeaponModifier.Detonation => new(A, "Copper pressure charge", new(.83f,.31f,.12f), new(.99f,.63f,.36f), .29f),
            WeaponModifier.Kickback => new(A, "Cold compression bands", new(.29f,.59f,.69f), new(.69f,.86f,.91f), .34f),
            _ => default
        };

        private static int Priority(WeaponModifier kind)
        {
            var rank = WeaponModCatalog.Slot(kind) switch
            {
                WeaponModSlot.Payload => 0,
                WeaponModSlot.Pattern => 32,
                WeaponModSlot.Chamber => 64,
                _ => 96
            };
            return rank + (int)kind;
        }

        private static (int Flow, int Mist, int Debris, float Width, float Vapor, Medium Grit) Density(WeaponModifier kind) => kind switch
        {
            WeaponModifier.BurstModule => (3, 5, 9, .09f, .29f, Medium.Spark),
            WeaponModifier.SlugConversion => (2, 6, 10, .125f, .46f, Medium.Crystal),
            WeaponModifier.Splitter => (3, 6, 11, .073f, .29f, Medium.Spark),
            WeaponModifier.ExplosiveCore => (3, 7, 17, .069f, .57f, Medium.Spark),
            WeaponModifier.RicochetChamber => (3, 5, 13, .073f, .35f, Medium.Crystal),
            WeaponModifier.CryoPayload => (3, 9, 15, .076f, .54f, Medium.Crystal),
            WeaponModifier.FanOutput => (3, 8, 14, .078f, .36f, Medium.Spark),
            WeaponModifier.GyroscopicStabilizer => (3, 7, 14, .093f, .41f, Medium.Spark),
            WeaponModifier.PhaseAccelerator => (3, 6, 14, .066f, .33f, Medium.Spark),
            WeaponModifier.OverloadCell => (3, 8, 18, .082f, .45f, Medium.Spark),
            WeaponModifier.ReflexSight => (3, 7, 12, .077f, .42f, Medium.Spark),
            WeaponModifier.PrismSight => (3, 7, 12, .10f, .38f, Medium.Crystal),
            WeaponModifier.ScopeSight => (2, 7, 10, .091f, .39f, Medium.Spark),
            WeaponModifier.ThermicRounds => (3, 9, 18, .105f, .59f, Medium.Spark),
            WeaponModifier.StasisRounds => (3, 8, 12, .062f, .46f, Medium.Crystal),
            WeaponModifier.ArcRounds => (4, 6, 14, .076f, .42f, Medium.Spark),
            WeaponModifier.PhaseRounds => (3, 7, 13, .098f, .49f, Medium.Crystal),
            WeaponModifier.EchoRounds => (3, 7, 12, .090f, .44f, Medium.Spark),
            WeaponModifier.VaneSight => (3, 8, 13, .087f, .48f, Medium.Spark),
            WeaponModifier.OrbitSight => (3, 6, 11, .082f, .44f, Medium.Spark),
            WeaponModifier.IndexSight => (2, 8, 12, .096f, .38f, Medium.Crystal),
            WeaponModifier.MagneticRounds => (2, 4, 8, .052f, .29f, Medium.Spark),
            WeaponModifier.Detonation => (2, 4, 6, .055f, .22f, Medium.Spark),
            WeaponModifier.Kickback => (2, 4, 6, .051f, .23f, Medium.Haze),
            _ => (0, 0, 0, 0f, 0f, Medium.Haze)
        };

        private void DrawRecipe(WeaponModifier kind, float seconds, float seed)
        {
            var descriptor = Describe(kind);
            var (lanes, vapor, debris, weight, mist, fleck) = Density(kind);
            _primary = descriptor.Main;
            _accent = descriptor.Highlight;
            var clock = seconds * descriptor.Pace * _motion + seed + (int)kind * .214f;
            var spin = clock * Tau;
            var aura = descriptor.Channel == AffixFluxChannel.Aura;
            var wake = Vector3.ClampMagnitude(_wake / Mathf.Max(.025f, _size), aura ? 1.24f : .45f);
            var burst = _pulse * (aura ? .33f : 1f);
            // The broad particulate layer has grain and irregular edges. A few
            // tracked filaments and loose motes carry the identifiable motion.
            for (var i = 0; i < vapor; i++)
            {
                var entropy = Fraction(i * .6813f + seed + (int)kind * .128f);
                var progress = Fraction(clock * (.58f + entropy * .48f) + i * .19367f);
                var j = i % lanes;
                var at = Flow(kind, progress, j, spin, entropy, burst) + wake * progress * (aura ? 1f : .53f);
                var life = Life(progress);
                var width = (.24f + entropy * .37f + progress * .30f) * (1f + burst * .23f);
                MediumAt(at, new Vector2(width * .86f, width * (aura ? .60f : 1.19f)),
                    spin * .25f + i * .978f, mist * life * (.65f + entropy * .70f),
                    Medium.Haze, false, clock + entropy * 5.19f, entropy);
            }

            var longitudinalAlpha = aura ? .62f : kind == WeaponModifier.ArcRounds ? .93f : .72f;
            for (var lane = 0; lane < lanes; lane++)
            {
                var entropy = Fraction(seed + (lane + 1) * .41419f);
                var begin = .07f + entropy * .14f;
                var before = Flow(kind, begin, lane, spin, entropy, burst) + wake * begin;
                var steps = kind == WeaponModifier.ArcRounds ? 7 : 12;
                for (var i = 1; i <= steps; i++)
                {
                    var tc = i / (float)steps;
                    var progress = begin + tc * (.94f - begin);
                    var next = Flow(kind, progress, lane, spin, entropy, burst) + wake * progress * (aura ? 1f : .53f);
                    var notch = .50f + .50f * Mathf.Sin(spin * .49f - tc * 8.6f + lane * 1.19f);
                    var life = .38f + .62f * Life(progress);
                    var w = weight * (.59f + .66f * notch) * (1.18f - .41f * tc);
                    Filament(before, next, w, life * longitudinalAlpha * (.63f + notch * .39f), lane == 1, clock + tc * 2.67f + entropy);
                    before = next;
                }
            }

            for (var i = 0; i < debris; i++)
            {
                var entropy = Fraction((i + 1) * .618f + seed * .97f);
                var life = Fraction(clock * (.74f + entropy * .63f) + i * .1799f);
                var size = (.038f + entropy * .074f) * (1f + burst * .37f);
                var spread = .17f + .32f * life + burst * .19f;
                var at = Flow(kind, life, i % lanes, spin, entropy, burst) + wake * life * (aura ? 1f : .53f);
                at += Polar(spread * entropy, i * 2.39996f + spin * .48f, .10f * entropy);
                if (kind == WeaponModifier.CryoPayload)
                {
                    // Frost breaks off the core and sinks after the humid puff has detached.
                    at += new Vector3(.10f * Mathf.Sin(spin + i), -.32f * life * life, life * .15f);
                }

                MediumAt(at, new Vector2(size, size * (fleck == Medium.Crystal ? 1.77f : .89f)),
                    spin * (.4f + entropy * .65f) + i * 1.85f, Life(life) * (.55f + entropy * .44f), fleck,
                    true, clock + 1.7f * entropy, entropy);
            }

            if (kind is WeaponModifier.ExplosiveCore or WeaponModifier.PhaseRounds or WeaponModifier.EchoRounds)
            {
                var waves = kind == WeaponModifier.EchoRounds ? 3 : 2;
                for (var i = 0; i < waves; i++)
                {
                    var growth = Fraction(clock * .67f + i * .31f + seed * .18f);
                    var at = Flow(kind, growth, i, spin, .27f + i * .16f, burst);
                    var radius = .43f + .67f * growth + burst * .28f;
                    MediumAt(at, new Vector2(radius, radius * (.61f + .08f * i)), spin * .13f + i * .48f,
                        .32f * Life(growth), Medium.Membrane, false, clock + i * .84f, .28f * i);
                }
            }

            if (burst > .12f && !aura)
            {
                for (var i = 0; i < 5; i++)
                {
                    var at = Flow(kind, .18f + i * .14f, i % lanes, spin, Fraction(i*.381f+seed), burst);
                    var p = .20f + i * .055f;
                    MediumAt(at, new Vector2(p, p * 1.45f), spin + i * 1.17f, burst * .58f,
                        i < 2 ? Medium.Haze : fleck, i > 0, clock + i, .31f * i);
                }
            }
        }

        private static float Fraction(float value) => value - Mathf.Floor(value);

        private static float Life(float progress) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .18f, progress)) *
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.58f, 1f, progress)));

        // Field coordinates deliberately describe physical-looking flow. No
        // affordance arrows, glyphs, repeated labels, or color-only variants.
        private static Vector3 Flow(WeaponModifier kind, float t, int lane, float ph, float seed, float kick)
        {
            var phase = ph + lane * 2.39996f + seed * 1.32f;
            var fan = lane == 0 ? -.66f : lane == 1 ? .69f : .14f;
            var y = Mathf.Sin(phase - t * 5.2f);
            var broken = Mathf.Sin(phase * .73f + t * 12.6f);
            var breath = .6f + .4f * Mathf.Sin(ph * .5f);
            var push = t * (1f + .58f * kick);
            switch (kind)
            {
                case WeaponModifier.BurstModule:
                    var packets = Mathf.Pow(.5f + .5f * Mathf.Sin(ph - lane * 1.74f - t * 5.4f), 3f);
                    return new Vector3(fan * (.23f + .38f * t) + .11f * y, -.21f + .20f * packets + .08f * broken,
                        push * (1.0f + .39f * packets) + lane * .22f);
                case WeaponModifier.SlugConversion:
                    return Polar(.53f - t * .26f + .07f * broken, phase * .23f - t * 3.2f,
                        .12f + push * 1.90f, .70f) + Vector3.down * t * t * .18f;
                case WeaponModifier.Splitter:
                    return new Vector3(fan * (.19f + Mathf.Pow(t, 1.7f) * 1.18f) + broken * .10f,
                        -.17f + y * (.17f + t * .18f), push * 1.64f);
                case WeaponModifier.ExplosiveCore:
                    return Polar(.31f + t * (1.16f + .39f * kick), phase - t * 1.7f, push * .88f, .92f)
                        + Vector3.up * (.10f + t * t * .31f);
                case WeaponModifier.RicochetChamber:
                    var reflect = Mathf.PingPong(t * (2.43f + lane * .28f) + ph * .12f + seed, 1f) * 2f - 1f;
                    return new Vector3(fan * .29f + reflect * .44f, y * .21f + .13f * Mathf.Abs(reflect), push * 1.48f);
                case WeaponModifier.MagneticRounds:
                    return Polar(.18f+.36f*t,phase*.63f-t*2.7f,.13f+push*1.35f,.83f);
                case WeaponModifier.Detonation:
                    return Polar(.43f+.37f*t,phase*.31f,.17f+push*.66f,.96f);
                case WeaponModifier.Kickback:
                    return Polar(.38f+.25f*t,phase*.39f+t*.93f,-.21f+push*.62f,.72f);
                case WeaponModifier.CryoPayload:
                    var snow = .27f + t * (.40f + .42f * kick) + .11f * broken;
                    return Polar(snow, phase - t * (6.2f + lane * .63f), push * (1.81f + .44f * seed), .77f)
                        + new Vector3(.18f * t * y, -.26f - .32f * t * t + .22f * breath * t, 0f);
                case WeaponModifier.FanOutput:
                    var width = fan * Mathf.Pow(t, .76f) * (1.42f + .32f * breath);
                    return new Vector3(width + broken * .16f * t, -.12f + .23f * y * t, push * (1.68f - .37f * Mathf.Abs(fan)));
                case WeaponModifier.GyroscopicStabilizer:
                    var gyro = phase * (lane == 1 ? -.78f : .72f) - t * (7.5f + seed);
                    return Polar(.55f + .10f * broken + .32f * t, gyro, -.24f - t * (1.32f + seed), .64f)
                        + new Vector3(-.25f * t, -.24f - .27f * t * t, 0f);
                case WeaponModifier.PhaseAccelerator:
                    return Polar(.65f - .43f * t + .11f * broken, phase + t * t * 14.5f,
                        .10f + push * (1.09f + t * 1.40f), .69f);
                case WeaponModifier.OverloadCell:
                    var ion = Mathf.Pow(.5f + .5f * Mathf.Cos(phase - t * 7.3f), 2f);
                    return Polar(.28f + t * .68f + ion * .28f, phase * .54f + t * 6.2f, push * (1.08f + ion * .57f), .82f);
                case WeaponModifier.ReflexSight:
                    return new Vector3(fan * (.37f + t * .26f) + .11f * broken, y * .23f + t * .25f,
                        -.34f + t * (1.48f + .18f * breath));
                case WeaponModifier.PrismSight:
                    return Polar(.19f + t * .67f, lane * Tau / 3f + ph * .25f + t * 1.8f,
                        t * .99f + fan * .44f, .74f) + Vector3.down * .22f;
                case WeaponModifier.ScopeSight:
                    return Polar(.63f - t * .39f + .05f * y, phase * .22f - t * 3.6f,
                        (lane == 0 ? -1f : 1f) * (1.62f * t - .39f), .49f);
                case WeaponModifier.ThermicRounds:
                    return new Vector3(fan * (.19f + t * .56f) + y * .31f * t, -.40f + Mathf.Pow(t, 1.6f) * (1.24f + breath * .45f),
                        push * (.93f + .37f * seed));
                case WeaponModifier.StasisRounds:
                    return Polar(.53f + seed * .23f + y * .07f, phase * .13f + t * 3.45f,
                        .21f + t * (1.05f + seed * .37f), .91f) + Vector3.up * .23f * broken;
                case WeaponModifier.ArcRounds:
                    var jump = Mathf.Round((t * 13f) + seed) * (1f / 13f);
                    var kink = Mathf.Sin(jump * 28f + phase) > 0f ? 1f : -1f;
                    return Polar(.62f + kink * (.15f + t * .13f), phase * .47f + t * 2.43f, push * 1.73f, .68f)
                        + Vector3.up * kink * .19f;
                case WeaponModifier.PhaseRounds:
                    var gap = .19f * Mathf.Sin(phase + t * 5.17f);
                    return Polar(.60f + gap + .30f * t, phase * .36f + t * 6.35f,
                        push * 1.38f + fan * .46f, 1.09f) + Vector3.right * gap;
                case WeaponModifier.EchoRounds:
                    var delay = (float)lane * .30f;
                    return Polar(.38f + t * (.43f + delay) + y * .08f, phase * .49f + t * 3.6f - delay * 3.8f,
                        push * (1.83f - .20f * lane) + delay, .70f);
                case WeaponModifier.VaneSight:
                    return new Vector3(fan * (.31f + t * .68f) + y * .17f, -.23f + (t * .39f + .23f * broken) * (.65f + breath),
                        .12f - t * (1.60f + seed * .44f));
                case WeaponModifier.OrbitSight:
                    var around = phase * (lane == 1 ? -.50f : .60f) + t * 6.15f;
                    return new Vector3(Mathf.Cos(around) * (.45f + t * .31f), Mathf.Sin(around) * (.34f + t * .19f) - t * .24f,
                        Mathf.Sin(around + .61f) * (1.0f + t * .47f) - .18f);
                case WeaponModifier.IndexSight:
                    var slide = Mathf.Lerp(.36f, .69f, Mathf.Pow(.5f + .5f * y, 2f));
                    return new Vector3(fan * slide + .13f * broken, -.14f + seed * .39f + .16f * y,
                        t * (1.51f - .41f * seed) - .54f);
                default:
                    return Vector3.zero;
            }
        }
    }
}
