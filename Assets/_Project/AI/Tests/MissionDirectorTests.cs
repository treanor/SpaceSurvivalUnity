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
    }
}
