using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ship
{
    [Serializable]
    public struct RouteStop
    {
        public string label;
        public Vector3 position;
        [Tooltip("Optional: something to take here. The route holds at this stop until that object is gone.")]
        public GameObject until;
    }

    /// The way to one objective of one quest: the stops to pass, in order.
    [Serializable]
    public sealed class QuestRoute
    {
        public Quest quest;
        public int objective;
        public RouteStop[] stops = new RouteStop[0];
    }

    /// Placeholder wayfinding: a HUD marker on the next stop toward the current objective, with its
    /// distance. Meant to be replaced by guide lights and signs in the ship itself.
    public sealed class RouteGuide : MonoBehaviour
    {
        [SerializeField] QuestRunner runner;
        [SerializeField] List<QuestRoute> routes = new List<QuestRoute>();
        [SerializeField, Min(0.5f)] float reachRadius = 5f;

        Quest _quest;
        int _objective = -1;
        QuestRoute _route;
        RouteTracker _tracker;
        Camera _camera;

        /// The stop being pointed at, or null when there is nowhere to send the player.
        public string CurrentLabel => _tracker != null && _tracker.HasStops ? _route.stops[_tracker.Index].label : null;

        public void SetRoutes(QuestRunner questRunner, IEnumerable<QuestRoute> questRoutes)
        {
            runner = questRunner;
            routes = new List<QuestRoute>(questRoutes);
        }

        void Update()
        {
            if (_camera == null) _camera = Camera.main;
            if (_camera == null || runner == null) return;
            Vector3 position = _camera.transform.position;

            var progress = runner.CurrentProgress;
            Quest quest = progress != null ? progress.Quest : null;
            int objective = -1;
            if (progress != null)
                for (int i = 0; i < progress.ObjectiveCount && objective < 0; i++)
                    if (!progress.IsObjectiveComplete(i)) objective = i;

            if (quest != _quest || objective != _objective)
            {
                _quest = quest;
                _objective = objective;
                _route = routes.Find(r => r.quest == quest && r.objective == objective);
                _tracker = null;
                if (_route != null && quest != null)
                {
                    var stops = new Vector3[_route.stops.Length];
                    var held = new bool[stops.Length];
                    for (int i = 0; i < stops.Length; i++)
                    {
                        stops[i] = _route.stops[i].position;
                        held[i] = _route.stops[i].until != null;
                    }
                    _tracker = new RouteTracker(stops, reachRadius, position, held);
                }
            }
            else if (_tracker != null)
            {
                for (int i = 0; i < _route.stops.Length; i++)
                    if (_route.stops[i].until == null) _tracker.Release(i); // taken (a no-op for stops never held)
                _tracker.Advance(position);
            }
        }

        void OnGUI()
        {
            if (_tracker == null || !_tracker.HasStops || _camera == null) return;
            Vector3 target = _tracker.Current;
            Vector3 local = _camera.transform.InverseTransformPoint(target);
            string text = $"{_route.stops[_tracker.Index].label}   {local.magnitude:0} m";

            const float margin = 90f;
            float w = Screen.width, h = Screen.height;
            Vector3 screen = _camera.WorldToScreenPoint(target);
            bool onScreen = screen.z > 0f && screen.x > margin && screen.x < w - margin && screen.y > margin && screen.y < h - margin;

            Vector2 at;
            if (onScreen) at = new Vector2(screen.x, h - screen.y);
            else
            {
                // Off screen or behind: pin the marker to the edge on the side to turn toward.
                // Behind always means "turn", never "look up".
                var dir = local.z < 0f ? new Vector2(local.x >= 0f ? 1f : -1f, 0f) : new Vector2(local.x, -local.y);
                if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
                dir.Normalize();
                if (local.z < 0f) text += "   behind you";
                float t = Mathf.Min((w / 2f - margin) / Mathf.Max(Mathf.Abs(dir.x), 0.0001f), (h / 2f - margin) / Mathf.Max(Mathf.Abs(dir.y), 0.0001f));
                at = new Vector2(w / 2f, h / 2f) + dir * t;
                string arrow = Mathf.Abs(dir.x) > Mathf.Abs(dir.y) ? (dir.x > 0f ? ">>" : "<<") : (dir.y > 0f ? "vv" : "^^");
                text = dir.x > 0f && Mathf.Abs(dir.x) > Mathf.Abs(dir.y) ? text + "   " + arrow : arrow + "   " + text;
            }

            var amber = new Color(1f, 0.8f, 0.25f);
            var old = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(at.x - 8f, at.y - 8f, 16f, 16f), Texture2D.whiteTexture);
            GUI.color = amber;
            GUI.DrawTexture(new Rect(at.x - 6f, at.y - 6f, 12f, 12f), Texture2D.whiteTexture);
            GUI.color = old;

            var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15, fontStyle = FontStyle.Bold };
            var rect = new Rect(at.x - 200f, at.y + 10f, 400f, 24f);
            style.normal.textColor = Color.black;
            GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), text, style);
            style.normal.textColor = amber;
            GUI.Label(rect, text, style);
        }
    }
}
