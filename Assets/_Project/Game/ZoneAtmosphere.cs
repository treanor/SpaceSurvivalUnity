using UnityEngine;
using Ship.Systems;

namespace Ship
{
    /// Ties a place in the level to a zone of the ship's atmosphere: it answers "can you breathe here?"
    /// from the sim, and shows it — lamps burn full and warm when the air is good, dim red when it isn't.
    public sealed class ZoneAtmosphere : MonoBehaviour, IAirSource
    {
        static readonly Color EmergencyColour = new Color(1f, 0.12f, 0.08f);
        const float EmergencyDim = 0.2f;

        [SerializeField] ShipSimulationHost host;
        [SerializeField] ZoneId zone;
        [SerializeField] Light[] lamps = new Light[0];

        Color[] _colours;
        float[] _intensities;
        bool? _shown;

        public ZoneId Zone => zone;
        public bool Breathable => host != null && host.Simulation != null && host.Simulation.Atmosphere.Breathable(zone);

        void Awake()
        {
            _colours = new Color[lamps.Length];
            _intensities = new float[lamps.Length];
            for (int i = 0; i < lamps.Length; i++)
            {
                if (lamps[i] == null) continue;
                _colours[i] = lamps[i].color;
                _intensities[i] = lamps[i].intensity;
            }
        }

        void Update()
        {
            bool breathable = Breathable;
            if (_shown == breathable) return;
            _shown = breathable;
            for (int i = 0; i < lamps.Length; i++)
            {
                if (lamps[i] == null) continue;
                lamps[i].color = breathable ? _colours[i] : EmergencyColour;
                lamps[i].intensity = breathable ? _intensities[i] : _intensities[i] * EmergencyDim;
            }
        }
    }
}
