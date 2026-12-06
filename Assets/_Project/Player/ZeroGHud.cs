using UnityEngine;

namespace Ship.Player
{
    /// Greybox suit readout: reticle, air and thruster bars, speed, and what the hands can do right now.
    [RequireComponent(typeof(ZeroGController), typeof(SuitLifeSupport))]
    public sealed class ZeroGHud : MonoBehaviour
    {
        ZeroGController _controller;
        SuitLifeSupport _suit;

        void Awake()
        {
            _controller = GetComponent<ZeroGController>();
            _suit = GetComponent<SuitLifeSupport>();
            _survey = GetComponent<SurveyMode>();
        }

        SurveyMode _survey;

        void OnGUI()
        {
            if (_suit.Oxygen == null || _controller.Thruster == null) return;
            float cx = Screen.width / 2f, cy = Screen.height / 2f;
            GUI.Box(new Rect(cx - 3f, cy - 3f, 6f, 6f), GUIContent.none); // reticle

            var label = new GUIStyle(GUI.skin.label) { fontSize = 15, richText = true };
            var centred = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };

            // Suit panel, bottom-left.
            float x = 20f, y = Screen.height - 130f, w = 260f;
            GUI.Box(new Rect(x - 8f, y - 8f, w + 16f, 118f), GUIContent.none);
            float o2 = _suit.Oxygen.Fraction;
            var o2Colour = o2 < 0.25f ? new Color(1f, 0.25f, 0.2f) : (o2 < 0.5f ? new Color(1f, 0.8f, 0.2f) : new Color(0.4f, 0.8f, 1f));
            GUI.Label(new Rect(x, y, w, 22f), $"<b>O2</b>  {_suit.Oxygen.Seconds:0}s   {(_suit.InAir ? "<color=#7CFC7C>AIR</color>" : "<color=#FF6A5A>VACUUM</color>")}", label);
            Bar(new Rect(x, y + 24f, w, 12f), o2, o2Colour);
            GUI.Label(new Rect(x, y + 42f, w, 22f), $"<b>THRUSTER</b>{(_controller.IsThrusting ? "  burning" : "")}", label);
            Bar(new Rect(x, y + 66f, w, 12f), _controller.Thruster.Fraction, new Color(1f, 0.6f, 0.2f));
            GUI.Label(new Rect(x, y + 82f, w, 22f), $"Speed {_controller.Speed:0.0} m/s    Deaths {_suit.Deaths}", label);

            if (_survey != null)
                GUI.Label(new Rect(300f, Screen.height - 30f, 760f, 24f), _survey.On
                    ? "<color=#FFD060><b>SURVEY MODE</b></color>  unlimited air, fast thruster   [F1] off   [F2] " + (_survey.Outside ? "back inside" : "view from outside") + (_controller.Walking ? "   GRAVITY ON [F3]" : "   [F3] gravity")
                    : _controller.Walking ? "<color=#FFD060><b>GRAVITY ON</b></color>  [WASD] walk  [Shift] run  [Space] jump   [F3] off"
                    : "[F1] survey mode   [F2] view from outside   [F3] gravity", label);

            // What the hands can do, under the reticle.
            string hint = null;
            if (_controller.State == ZeroGState.Gripping)
                hint = "HOLDING   [WASD] crawl   hold [Space] to charge a push, release to launch";
            else if (_controller.SurfaceInReach && !_controller.Walking)
                hint = "hold [Shift] to grab";
            if (hint != null) GUI.Label(new Rect(cx - 320f, cy + 52f, 640f, 24f), hint, centred); // below the interaction prompt

            if (_controller.State == ZeroGState.Gripping && _controller.PushCharge01 > 0f)
                Bar(new Rect(cx - 80f, cy + 80f, 160f, 10f), _controller.PushCharge01, Color.white);

            if (!_suit.InAir && o2 < 0.25f)
                GUI.Label(new Rect(cx - 200f, cy - 90f, 400f, 28f), "<color=#FF4030><b>LOW OXYGEN</b></color>", centred);
            if (_suit.SecondsSinceDeath < 4f)
                GUI.Label(new Rect(cx - 320f, cy - 130f, 640f, 28f), "<b>You ran out of air.</b>  Back to the last pocket.", centred);
        }

        static void Bar(Rect r, float fraction, Color colour)
        {
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = colour;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(fraction), r.height), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
