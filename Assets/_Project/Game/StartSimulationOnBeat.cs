using UnityEngine;

namespace Ship
{
    /// Holds the ship simulation still until a story beat, then lets it run. The opening is a walk to
    /// the bridge; the ship's clock (air, souls) only starts once the player has taken command.
    public sealed class StartSimulationOnBeat : MonoBehaviour
    {
        [SerializeField] ShipSimulationHost host;
        [SerializeField] StoryBeat beat;
        [SerializeField] ScriptableEventStoryBeat channel;

        void OnEnable() { if (channel != null) channel.OnRaised += OnBeat; }
        void OnDisable() { if (channel != null) channel.OnRaised -= OnBeat; }

        void OnBeat(StoryBeat raised)
        {
            if (raised == beat && host != null) host.enabled = true;
        }
    }
}
