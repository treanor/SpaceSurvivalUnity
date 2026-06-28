using System;
using Ship.Systems;

namespace Ship.AI
{
    /// Hybrid brain: an authored beat sequence whose beats complete by reading real
    /// sim state (never a timer/button), with the spreading fault as an acute beat the
    /// director itself seeds. Beats: 0 reactor, 1 life support, 2 contain fault, 3 resolution.
    public sealed class MissionDirector
    {
        const float Restored = 0.9f;

        sealed class Beat
        {
            public string ObjectiveText;
            public bool HasTarget;
            public ZoneId Target;
            public DirectorCommand OnEnter;
            public string[] OnEnterLines;
            public Func<ShipSnapshot, bool> Predicate; // null => terminal
            public bool RequiresFaultCleared;          // AND with "fault appeared since entry"
        }

        readonly Beat[] _beats;
        int _index;
        bool _started;
        // True once a fault has appeared since entering the current RequiresFaultCleared beat.
        // Reset on entry to each such beat (see Tick), so its meaning is per-beat, not global.
        bool _faultEverSeen;

        public MissionDirector(ZoneId faultSeedZone)
        {
            _beats = new[]
            {
                new Beat
                {
                    ObjectiveText = "Restore the reactor — Engineering",
                    HasTarget = true, Target = ZoneId.Reactor,
                    OnEnter = DirectorCommand.None,
                    OnEnterLines = new[]
                    {
                        "You're awake. Good. I'm the ship — what's left of me.",
                        "The reactor's failed. Nothing else lives without it. Get to Engineering and bring it back.",
                    },
                    Predicate = s => s.ReactorCondition >= Restored,
                },
                new Beat
                {
                    ObjectiveText = "Restore life support — O₂",
                    HasTarget = true, Target = ZoneId.LifeSupport,
                    OnEnter = DirectorCommand.None,
                    OnEnterLines = new[]
                    {
                        "Power's flowing. I can see a little more of the ship now.",
                        "Life support is starving — the sleepers breathe through it. Restore it before their air runs out.",
                    },
                    Predicate = s => s.LifeSupportCondition >= Restored && s.Oxygen >= Restored,
                },
                new Beat
                {
                    ObjectiveText = "Purge the fault at the source — hold to purge in the zone",
                    HasTarget = true, Target = faultSeedZone,
                    OnEnter = DirectorCommand.SeedFault(faultSeedZone),
                    OnEnterLines = new[]
                    {
                        "...That's not in my fault library. And it doesn't care how well you repair — anything it touches just rots again while it's there.",
                        "Don't fight it system by system. Get into the fault zone and HOLD to purge it at the source — then fall back, it builds up around you.",
                    },
                    Predicate = s => s.IsFaultExtinguished,
                    RequiresFaultCleared = true,
                },
                new Beat
                {
                    ObjectiveText = "Systems nominal",
                    HasTarget = false, Target = default,
                    OnEnter = DirectorCommand.None,
                    OnEnterLines = new[]
                    {
                        "It's out. The sleepers are stable.",
                        "We held. Not everyone — but more than none. That's the job now.",
                    },
                    Predicate = null, // terminal
                },
            };
        }

        bool IsLast(int i) => i == _beats.Length - 1;

        bool BeatComplete(Beat b, ShipSnapshot s)
        {
            if (b.Predicate == null) return false;
            bool pred = b.Predicate(s);
            return b.RequiresFaultCleared ? (_faultEverSeen && pred) : pred;
        }

        public DirectorState Tick(ShipSnapshot snapshot, float dt)
        {
            string[] lines = Array.Empty<string>();
            var command = DirectorCommand.None;

            if (!_started)
            {
                _started = true;
                lines = _beats[0].OnEnterLines;
                command = _beats[0].OnEnter;
                // Beat 0 never requires a fault-clear, so _faultEverSeen correctly stays false here.
            }
            else
            {
                var beat = _beats[_index];
                if (beat.RequiresFaultCleared && snapshot.FaultedZoneCount > 0) _faultEverSeen = true;

                if (!IsLast(_index) && BeatComplete(beat, snapshot))
                {
                    _index++;
                    var entered = _beats[_index];
                    lines = entered.OnEnterLines;
                    command = entered.OnEnter;
                    _faultEverSeen = entered.RequiresFaultCleared && snapshot.FaultedZoneCount > 0;
                }
            }

            var cur = _beats[_index];
            return new DirectorState(
                currentBeat: _index,
                objectiveText: cur.ObjectiveText,
                hasTarget: cur.HasTarget,
                target: cur.Target,
                newLines: lines,
                command: command,
                isComplete: IsLast(_index));
        }
    }
}
