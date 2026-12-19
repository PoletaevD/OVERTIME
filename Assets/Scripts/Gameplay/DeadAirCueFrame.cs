using System;

namespace Overtime
{
    internal enum DeadAirGuideResult { None, Good, Timing, Aim }

    internal readonly struct DeadAirGuideMark
    {
        internal readonly long Token;
        internal readonly double OffsetFromCue, Window;
        internal readonly bool Silent, Open;

        internal DeadAirGuideMark(long token, double offset, bool silent, bool open, double window)
        {
            Token = token;
            OffsetFromCue = offset;
            Silent = silent;
            Open = open;
            Window = window;
        }
    }

    // Fixed-size immutable queue: no arrays/GC per DSP sample. Add only in chronological order.
    internal readonly struct DeadAirGuideQueue
    {
        internal const int Limit = 3;
        internal const double LeadSeconds = 2.40d;
        private readonly DeadAirGuideMark _one, _two, _three;
        internal readonly int Count;

        private DeadAirGuideQueue(int count, DeadAirGuideMark one, DeadAirGuideMark two, DeadAirGuideMark three)
        {
            Count = count;
            _one = one;
            _two = two;
            _three = three;
        }

        internal DeadAirGuideQueue Append(in DeadAirGuideMark mark) => Count switch
        {
            0 => new DeadAirGuideQueue(1, mark, default, default),
            1 => new DeadAirGuideQueue(2, _one, mark, default),
            2 => new DeadAirGuideQueue(3, _one, _two, mark),
            _ => this
        };

        internal DeadAirGuideMark this[int index] => index switch
        {
            0 when Count > 0 => _one,
            1 when Count > 1 => _two,
            2 when Count > 2 => _three,
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };
    }

    // One calibrated, immutable view of the same ledger that approves a BeatGun shot.
    // Neither the reticle nor the weapon display integrates time independently.
    internal readonly struct DeadAirCueFrame
    {
        internal const double LeadSeconds = .40d;
        internal const double ResultSeconds = .16d;

        internal readonly bool Active;
        internal readonly bool HasGuide;
        internal readonly bool Silent;
        internal readonly bool Open;
        internal readonly bool Armed;
        internal readonly bool Transition;
        internal readonly long Token;
        internal readonly double OffsetFromCue;
        internal readonly float Convergence;
        internal readonly DeadAirPhase Phase;
        internal readonly DeadAirFeedback Feedback;
        internal readonly float FeedbackStrength;
        internal readonly DeadAirGuideQueue Guides;

        internal DeadAirCueFrame(bool active, bool guide, bool silent, bool open, bool armed, long token,
            double offset, float convergence, DeadAirPhase phase, DeadAirFeedback feedback, float strength, bool transition = false,
            DeadAirGuideQueue guides = default)
        {
            Active = active;
            HasGuide = guide;
            Silent = silent;
            Open = open;
            Armed = armed;
            Transition = transition;
            Token = token;
            OffsetFromCue = offset;
            Convergence = convergence;
            Phase = phase;
            Feedback = feedback;
            FeedbackStrength = strength;
            Guides = guides;
        }

        // The on-beat alignment miss is never a timing error. A locked click,
        // repeat or bridge has no result flash; it is not judged input.
        internal DeadAirGuideResult GuideResult => !(Active && !Transition && FeedbackStrength > 0f)
            ? DeadAirGuideResult.None : Feedback switch
            {
                DeadAirFeedback.Perfect or DeadAirFeedback.SilentPerfect => DeadAirGuideResult.Good,
                DeadAirFeedback.Early or DeadAirFeedback.Late or DeadAirFeedback.OffGrid => DeadAirGuideResult.Timing,
                DeadAirFeedback.Aim => DeadAirGuideResult.Aim,
                _ => DeadAirGuideResult.None
            };

        internal bool Successful => Feedback is DeadAirFeedback.Perfect or DeadAirFeedback.SilentPerfect;
        internal int ShapeCode => Feedback switch
        {
            DeadAirFeedback.Perfect or DeadAirFeedback.SilentPerfect => 1,
            DeadAirFeedback.Early => 2,
            DeadAirFeedback.Late => 3,
            DeadAirFeedback.Aim => 4,
            _ => 0
        };

        internal static float Response(double age)
        {
            // Stable hold first, then decay; not a hard blink or camera kick.
            if (age < 0d || age >= ResultSeconds) return 0f;
            return (float)Math.Clamp((ResultSeconds - age) / .105d, 0d, 1d);
        }
    }
}

