using NUnit.Framework;
using Ship.Systems;

namespace Ship.AI.Tests
{
    public sealed class MissionDirectorTests
    {
        static ShipSnapshot Snap(
            float reactor = 0f, float lifeSupport = 0f, float oxygen = 1f,
            int faulted = 0, bool extinguished = true,
            ZoneId zone = ZoneId.Reactor, int souls = 100, float power = 0f) =>
            new ShipSnapshot(power, oxygen, reactor, lifeSupport, faulted, extinguished, zone, souls);

        [Test]
        public void Snapshot_exposes_its_fields()
        {
            var s = Snap(reactor: 0.5f, souls: 42);
            Assert.AreEqual(0.5f, s.ReactorCondition, 1e-4);
            Assert.AreEqual(42, s.SoulsRemaining);
        }

        [Test]
        public void FirstTick_enters_beat0_with_objective_and_lines()
        {
            var d = new MissionDirector(ZoneId.Corridor);
            var st = d.Tick(Snap(), 0.1f);
            Assert.AreEqual(0, st.CurrentBeat);
            StringAssert.Contains("reactor", st.ObjectiveText.ToLowerInvariant());
            Assert.IsTrue(st.HasTarget);
            Assert.AreEqual(ZoneId.Reactor, st.Target);
            Assert.Greater(st.NewLines.Length, 0, "beat 0 lines should be emitted on entry");
            Assert.AreEqual(DirectorCommandKind.None, st.Command.Kind);
            Assert.IsFalse(st.IsComplete);
        }

        [Test]
        public void Beat0_holds_until_reactor_restored()
        {
            var d = new MissionDirector(ZoneId.Corridor);
            d.Tick(Snap(reactor: 0f), 0.1f);
            var st = d.Tick(Snap(reactor: 0.5f), 0.1f);
            Assert.AreEqual(0, st.CurrentBeat);
            Assert.AreEqual(0, st.NewLines.Length, "no transition, no new lines");
        }

        [Test]
        public void Beat0_advances_to_lifesupport_when_reactor_restored()
        {
            var d = new MissionDirector(ZoneId.Corridor);
            d.Tick(Snap(reactor: 0f), 0.1f);
            var st = d.Tick(Snap(reactor: 0.95f), 0.1f);
            Assert.AreEqual(1, st.CurrentBeat);
            StringAssert.Contains("life support", st.ObjectiveText.ToLowerInvariant());
            Assert.AreEqual(ZoneId.LifeSupport, st.Target);
            Assert.Greater(st.NewLines.Length, 0);
        }

        [Test]
        public void Beat1_requires_both_lifesupport_and_oxygen()
        {
            var d = new MissionDirector(ZoneId.Corridor);
            d.Tick(Snap(reactor: 0f), 0.1f);
            d.Tick(Snap(reactor: 0.95f), 0.1f);                       // -> beat 1
            var hold = d.Tick(Snap(reactor: 1f, lifeSupport: 0.95f, oxygen: 0.5f), 0.1f);
            Assert.AreEqual(1, hold.CurrentBeat, "low oxygen must hold beat 1");
            var go = d.Tick(Snap(reactor: 1f, lifeSupport: 0.95f, oxygen: 0.95f), 0.1f);
            Assert.AreEqual(2, go.CurrentBeat);
        }

        [Test]
        public void Entering_fault_beat_emits_seedfault_once()
        {
            var d = new MissionDirector(ZoneId.Corridor);
            d.Tick(Snap(reactor: 0f), 0.1f);
            d.Tick(Snap(reactor: 0.95f), 0.1f);                       // -> beat 1
            var enter = d.Tick(Snap(reactor: 1f, lifeSupport: 0.95f, oxygen: 0.95f), 0.1f); // -> beat 2
            Assert.AreEqual(2, enter.CurrentBeat);
            Assert.AreEqual(DirectorCommandKind.SeedFault, enter.Command.Kind);
            Assert.AreEqual(ZoneId.Corridor, enter.Command.Zone);
            var next = d.Tick(Snap(reactor: 1f, lifeSupport: 1f, oxygen: 1f, faulted: 1, extinguished: false), 0.1f);
            Assert.AreEqual(DirectorCommandKind.None, next.Command.Kind, "seed only once");
        }

        [Test]
        public void Fault_beat_completes_only_after_fault_appeared_then_cleared()
        {
            var d = new MissionDirector(ZoneId.Corridor);
            d.Tick(Snap(reactor: 0f), 0.1f);
            d.Tick(Snap(reactor: 0.95f), 0.1f);
            d.Tick(Snap(reactor: 1f, lifeSupport: 0.95f, oxygen: 0.95f), 0.1f); // -> beat 2, seeds
            // Pre-seed snapshot is trivially "extinguished" — must NOT complete.
            var premature = d.Tick(Snap(reactor: 1f, lifeSupport: 1f, oxygen: 1f, faulted: 0, extinguished: true), 0.1f);
            Assert.AreEqual(2, premature.CurrentBeat);
            // Fault appears, then is cleared.
            d.Tick(Snap(reactor: 1f, lifeSupport: 1f, oxygen: 1f, faulted: 2, extinguished: false), 0.1f);
            var cleared = d.Tick(Snap(reactor: 1f, lifeSupport: 1f, oxygen: 1f, faulted: 0, extinguished: true), 0.1f);
            Assert.AreEqual(3, cleared.CurrentBeat);
            Assert.IsTrue(cleared.IsComplete);
        }

        [Test]
        public void Full_arc_runs_in_order_and_completes_once()
        {
            var d = new MissionDirector(ZoneId.Corridor);
            Assert.AreEqual(0, d.Tick(Snap(reactor: 0f), 0.1f).CurrentBeat);
            Assert.AreEqual(1, d.Tick(Snap(reactor: 0.95f), 0.1f).CurrentBeat);
            Assert.AreEqual(2, d.Tick(Snap(reactor: 1f, lifeSupport: 0.95f, oxygen: 0.95f), 0.1f).CurrentBeat);
            d.Tick(Snap(reactor: 1f, lifeSupport: 1f, oxygen: 1f, faulted: 1, extinguished: false), 0.1f);
            var done = d.Tick(Snap(reactor: 1f, lifeSupport: 1f, oxygen: 1f, faulted: 0, extinguished: true), 0.1f);
            Assert.AreEqual(3, done.CurrentBeat);
            Assert.IsTrue(done.IsComplete);
            Assert.IsFalse(done.HasTarget, "resolution beat has no waypoint");
            // Terminal stays put and stops emitting.
            var after = d.Tick(Snap(reactor: 1f, lifeSupport: 1f, oxygen: 1f), 0.1f);
            Assert.AreEqual(3, after.CurrentBeat);
            Assert.AreEqual(0, after.NewLines.Length);
        }
    }
}
