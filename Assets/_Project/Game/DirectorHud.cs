using UnityEngine;

namespace Ship
{
    /// Throwaway IMGUI: current objective top-centre, AI subtitles one-at-a-time
    /// at the bottom. Replaced by diegetic UI + VO later.
    public sealed class DirectorHud : MonoBehaviour
    {
        [SerializeField] MissionDirectorHost director;
        [SerializeField, Min(1f)] float secondsPerLine = 4f;

        string _line = "";
        float _lineTimer;

        void Update()
        {
            if (director == null) return;
            _lineTimer -= Time.deltaTime;
            if (_lineTimer <= 0f && director.Subtitles.Count > 0)
            {
                _line = director.Subtitles.Dequeue();
                _lineTimer = secondsPerLine;
            }
            else if (_lineTimer <= 0f)
            {
                _line = "";
            }
        }

        void OnGUI()
        {
            if (director == null) return;

            var objective = director.IsComplete ? "MISSION COMPLETE — souls held" : director.CurrentObjective;
            var objStyle = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
            GUI.Box(new Rect(Screen.width / 2f - 220f, 12f, 440f, 30f), $"OBJECTIVE:  {objective}", objStyle);

            if (!string.IsNullOrEmpty(_line))
            {
                var subStyle = new GUIStyle(GUI.skin.box) { fontSize = 15, alignment = TextAnchor.MiddleCenter, wordWrap = true };
                GUI.Box(new Rect(Screen.width / 2f - 320f, Screen.height - 90f, 640f, 60f), $"AI:  {_line}", subStyle);
            }
        }
    }
}
