using System.Collections.Generic;
using UnityEngine;

namespace Ship
{
    /// Placeholder wayfinding: one HUD line saying which compartment and deck the player is in and
    /// which way they are facing. Meant to be replaced by signs in the ship itself.
    public sealed class LocationReadout : MonoBehaviour
    {
        [SerializeField] List<ShipPlace> places = new List<ShipPlace>();
        [SerializeField] List<DeckLevel> decks = new List<DeckLevel>();

        Camera _camera;
        string _place; // the last place we were in: doorways and wall gaps belong to no compartment

        public string Place => _place;

        public void SetPlaces(IEnumerable<ShipPlace> shipPlaces, IEnumerable<DeckLevel> deckLevels)
        {
            places = new List<ShipPlace>(shipPlaces);
            decks = new List<DeckLevel>(deckLevels);
        }

        void Update()
        {
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;
            int i = ShipPlaces.Find(places, _camera.transform.position);
            if (i >= 0) _place = places[i].name;
        }

        void OnGUI()
        {
            if (_camera == null) return;
            string deck = ShipPlaces.Deck(decks, _camera.transform.position.y);
            string text = $"<b>{_place ?? "OUTSIDE"}</b>      {deck}      facing <b>{ShipPlaces.Facing(_camera.transform.forward)}</b>";
            var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15, richText = true };
            var rect = new Rect(Screen.width / 2f - 320f, 40f, 640f, 26f);
            GUI.Box(rect, GUIContent.none);
            GUI.Label(rect, text, style);
        }
    }
}
