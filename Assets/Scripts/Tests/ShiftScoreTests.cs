using NUnit.Framework;

namespace Overtime.Tests
{
    public sealed class ShiftScoreTests
    {
        [Test]
        public void ScoreChangesOnMusicalBoundariesAndDoesNotChatterAcrossPressureThresholds()
        {
            var mix = new ShiftArrangement();
            mix.Step(0,.02f,ShiftMood.Transit,0,false,1f);
            mix.Step(.12,.02f,ShiftMood.Contact,0,false,1f);
            mix.Step(.249,.02f,ShiftMood.Contact,0,false,1f);
            Assert.That(mix.Playing, Is.EqualTo(ShiftMood.Transit));
            mix.Step(.5,.02f,ShiftMood.Contact,0,false,1f);
            Assert.That(mix.Playing, Is.EqualTo(ShiftMood.Contact));
            var first=mix.Level(1);
            Assert.That(first, Is.GreaterThan(0f).And.LessThan(mix.Target(1)));
            mix.Step(.71,.02f,ShiftMood.Pressure,0,false,1f);
            mix.Step(1,.02f,ShiftMood.Pressure,0,false,1f);
            Assert.That(mix.Playing, Is.EqualTo(ShiftMood.Pressure));
            mix.Step(2.5,.02f,ShiftMood.Contact,0,false,1f);
            mix.Step(3.3,.02f,ShiftMood.Contact,0,false,1f);
            Assert.That(mix.Playing, Is.EqualTo(ShiftMood.Pressure));
            mix.Step(3.6,.02f,ShiftMood.Contact,0,false,1f);
            mix.Step(4,.02f,ShiftMood.Contact,0,false,1f);
            Assert.That(mix.Playing, Is.EqualTo(ShiftMood.Contact));
            var initial=mix.Target(1);
            mix.Step(16.5,.02f,ShiftMood.Contact,0,false,1f);
            Assert.That(mix.Target(1),Is.LessThan(initial));
        }

        [Test]
        public void TheWorldKeepsItsBeatDuringPersonalRecallAndPauseMutesTheAttack()
        {
            var mix = new ShiftArrangement();
            for(int i=0;i<120;i++)
                mix.Step(i/60d,1f/60f,ShiftMood.Contact,0,false,1);
            Assert.That(mix.Step(2,.02f,ShiftMood.Contact,TemporalMode.Override,false,1),Is.EqualTo(ShiftCue.FoldTime));
            var gone = mix.Target(1);
            Assert.That(mix.Target(3),Is.GreaterThan(.30f));
            Assert.That(mix.Step(2.08,.02f,ShiftMood.Contact,TemporalMode.Reset,false,1),Is.EqualTo(ShiftCue.None));
            Assert.That(mix.Step(2.95,.02f,ShiftMood.Contact,TemporalMode.Recall,false,1),Is.EqualTo(ShiftCue.Afterimage));
            Assert.That(mix.Target(1),Is.GreaterThan(gone));
            Assert.That(mix.Step(3.68,.02f,ShiftMood.Contact,TemporalMode.Normal,false,1),Is.EqualTo(ShiftCue.TimeReturns));
            Assert.That(mix.Step(4.60,.02f,ShiftMood.Contact,TemporalMode.BulletTime,false,1),Is.EqualTo(ShiftCue.TimeDilation));
            for(int i=0;i<120;i++)
                mix.Step(5+i/60d,1f/60f,ShiftMood.Contact,TemporalMode.BulletTime, true,1);
            Assert.That(mix.Level(1), Is.Zero);
            Assert.That(mix.Level(0), Is.EqualTo(.13f).Within(.0001f));
            for (int i=0;i<120;i++)
                mix.Step(7+i/60d,1f/60f,ShiftMood.Contact,0,false,0);
            for (int i=0;i<ShiftArrangement.Layers;i++) Assert.That(mix.Level(i), Is.Zero);
        }

        [Test]
        public void BossStingersBelongToOneEncounterNotToEachReplayedPhase()
        {
            var mix = new ShiftArrangement();
            mix.Step(0,.02f,ShiftMood.Lockdown,0,false,1);
            Assert.That(mix.Target(5),Is.GreaterThan(.30f));
            ShiftCue At(double when, ShiftMood mood, TemporalMode mode = TemporalMode.Normal)
            {
                mix.Step(when,.02f,mood,mode,false,1);
                return mix.Step(when+.5,.02f,mood,mode,false,1);
            }
            Assert.That(At(1,ShiftMood.Pursuit), Is.EqualTo(ShiftCue.PursuitPhase));
            Assert.That(At(2,ShiftMood.Overdrive), Is.EqualTo(ShiftCue.OverdrivePhase));
            Assert.That(mix.Target(6),Is.GreaterThan(.40f));
            At(3,ShiftMood.Lockdown,TemporalMode.Override);
            At(4,ShiftMood.Lockdown);
            Assert.That(At(5,ShiftMood.Pursuit), Is.EqualTo(ShiftCue.None));
            Assert.That(At(6,ShiftMood.Overdrive), Is.EqualTo(ShiftCue.None));
            Assert.That(At(7,ShiftMood.Victory), Is.EqualTo(ShiftCue.Reconciled));
            Assert.That(mix.Target(1), Is.Zero);
            Assert.That(At(8,ShiftMood.Victory), Is.EqualTo(ShiftCue.None));
        }
    }
}
