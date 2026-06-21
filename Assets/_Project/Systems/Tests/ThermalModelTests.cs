using NUnit.Framework;

namespace Ship.Systems.Tests
{
    public sealed class ThermalModelTests
    {
        // heat=0.01/out, cool=0.01/cap, cryoLoad=0.1, throttleStart=0.7, floor=0.2, cryoThresh=0.5
        static ThermalModel Make() => new ThermalModel(0.01f, 0.01f, 0.1f, 0.7f, 0.2f, 0.5f);

        [Test]
        public void Reactor_heats_with_output_when_uncooled()
        {
            var m = Make();
            m.Tick(100f, 0f, 0.1f); // 0.01*100*0.1 = 0.1
            Assert.AreEqual(0.1f, m.ReactorTemp, 1e-4);
        }

        [Test]
        public void Cooling_reduces_reactor_temp()
        {
            var m = Make();
            for (int i = 0; i < 5; i++) m.Tick(100f, 0f, 0.1f); // warm to 0.5
            float hot = m.ReactorTemp;
            m.ReactorShare = 1f;
            m.Tick(0f, 100f, 0.1f); // all cooling to reactor, no output
            Assert.Less(m.ReactorTemp, hot);
        }

        [Test]
        public void ReactorShare_one_cools_reactor_only_so_cryo_heats()
        {
            var m = Make();
            m.ReactorShare = 1f;
            m.Tick(0f, 100f, 0.1f);
            Assert.AreEqual(0f, m.ReactorTemp, 1e-4);   // reactor: no output, fully cooled
            Assert.Greater(m.CryoTemp, 0f);             // cryo: got no cooling, heat load warms it
        }

        [Test]
        public void ReactorShare_zero_cools_cryo_only()
        {
            var m = Make();
            m.ReactorShare = 0f;
            m.Tick(50f, 100f, 0.1f); // cryo gets all 100 cooling -> stays 0; reactor uncooled -> heats
            Assert.AreEqual(0f, m.CryoTemp, 1e-4);
            Assert.Greater(m.ReactorTemp, 0f);
        }

        [Test]
        public void Throttle_is_full_below_start_and_floors_at_max_temp()
        {
            var m = Make();
            Assert.AreEqual(1f, m.ReactorThrottle, 1e-4); // cold
            for (int i = 0; i < 20; i++) m.Tick(100f, 0f, 0.1f); // drive temp to 1.0
            Assert.AreEqual(1f, m.ReactorTemp, 1e-4);
            Assert.AreEqual(0.2f, m.ReactorThrottle, 1e-3); // floor
        }

        [Test]
        public void Throttle_ramps_between_start_and_max()
        {
            var m = Make();
            // temp 0.85 -> t=(0.85-0.7)/0.3=0.5 -> lerp(1,0.2,0.5)=0.6
            for (int i = 0; i < 85; i++) m.Tick(10f, 0f, 0.1f); // 0.01*10*0.1=0.01 per tick * 85 = 0.85
            Assert.AreEqual(0.85f, m.ReactorTemp, 1e-2);
            Assert.AreEqual(0.6f, m.ReactorThrottle, 0.05f);
        }

        [Test]
        public void CryoOverheating_flips_at_threshold()
        {
            var m = Make();
            Assert.IsFalse(m.CryoOverheating);
            m.ReactorShare = 1f; // starve cryo
            for (int i = 0; i < 60; i++) m.Tick(0f, 0f, 0.1f); // cryoLoad 0.1*0.1=0.01/tick -> 0.6 > 0.5
            Assert.IsTrue(m.CryoOverheating);
        }

        [Test]
        public void ReactorShare_is_clamped()
        {
            var m = Make();
            m.ReactorShare = 5f;  Assert.AreEqual(1f, m.ReactorShare, 1e-4);
            m.ReactorShare = -2f; Assert.AreEqual(0f, m.ReactorShare, 1e-4);
        }
    }
}
