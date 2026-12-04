using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Ship.Player.EditorTools
{
    /// Finding the placeholder greybox in the open scene, and drawing a map of it.
    public static class GreyboxTools
    {
        [MenuItem("Ship/Greybox/Select All Greybox")]
        public static void SelectAll() => Selection.objects = Parts().Select(p => (Object)p.gameObject).ToArray();

        [MenuItem("Ship/Greybox/Select Greybox Props and Fixtures")]
        public static void SelectProps() => Selection.objects = Parts()
            .Where(p => p.kind == GreyboxKind.Prop || p.kind == GreyboxKind.Fixture).Select(p => (Object)p.gameObject).ToArray();

        [MenuItem("Ship/Greybox/Count Greybox")]
        public static void LogReport() => Debug.Log("[Greybox] " + Report());

        public static string Report()
        {
            var parts = Parts();
            return parts.Length + " greybox objects: " + string.Join(", ",
                parts.GroupBy(p => p.kind).OrderBy(k => k.Key).Select(k => k.Count() + " " + k.Key));
        }

        static GreyboxPart[] Parts() => Object.FindObjectsByType<GreyboxPart>(FindObjectsInactive.Include);

        [MenuItem("Ship/Greybox/Save Deck Plan (Temp folder)")]
        public static void SavePlanMenu()
        {
            Debug.Log("[Greybox] Saved " + SaveView("Temp/ship_plan.png", false, float.NegativeInfinity, float.PositiveInfinity, 6f));
            Debug.Log("[Greybox] Saved " + SaveView("Temp/ship_side.png", true, float.NegativeInfinity, float.PositiveInfinity, 6f));
        }

        /// Renders the open scene from a point, looking at another, as it is lit.
        public static string SaveShot(string path, Vector3 from, Vector3 lookAt, float fieldOfView = 50f, int width = 1600, int height = 900)
        {
            var camGo = new GameObject("Shot camera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = fieldOfView;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 4000f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.01f, 0.012f, 0.02f);
            camGo.transform.position = from;
            camGo.transform.rotation = Quaternion.LookRotation(lookAt - from, Vector3.up);
            var labels = Object.FindObjectsByType<TextMesh>().Select(t => t.GetComponent<Renderer>()).Where(r => r.enabled).ToArray();
            foreach (var r in labels) r.enabled = false;

            var rt = new RenderTexture(width, height, 24);
            cam.targetTexture = rt;
            cam.Render();
            var old = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = old;
            File.WriteAllBytes(path, tex.EncodeToPNG());

            foreach (var r in labels) r.enabled = true;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(camGo);
            return Path.GetFullPath(path);
        }

        /// Renders a cut-away drawing of the greybox between two z positions: a deck plan (looking down
        /// from just above the keel line, bow to the right, port up) or a side view (looking to port from
        /// the centreline, bow to the right).
        public static string SaveView(string path, bool side, float zMin, float zMax, float pixelsPerMetre, float cut = 0.5f)
        {
            var renderers = Parts().Select(p => p.GetComponent<MeshRenderer>()).Where(r => r != null && r.GetComponent<TextMesh>() == null).ToArray();
            if (renderers.Length == 0) return "nothing to draw";
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            zMin = Mathf.Max(zMin, bounds.min.z - 2f);
            zMax = Mathf.Min(zMax, bounds.max.z + 2f);
            float vMin = (side ? bounds.min.y : bounds.min.x) - 2f, vMax = (side ? bounds.max.y : bounds.max.x) + 2f;

            var camGo = new GameObject("Plan camera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = (vMax - vMin) / 2f;
            cam.aspect = (zMax - zMin) / (vMax - vMin);
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 400f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            float zMid = (zMin + zMax) / 2f, vMid = (vMin + vMax) / 2f;
            if (side) { camGo.transform.position = new Vector3(cut, vMid, zMid); camGo.transform.rotation = Quaternion.LookRotation(Vector3.left, Vector3.up); }
            else { camGo.transform.position = new Vector3(vMid, cut, zMid); camGo.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.left); }

            var sunGo = new GameObject("Plan light") { hideFlags = HideFlags.HideAndDontSave };
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.6f;
            sunGo.transform.rotation = camGo.transform.rotation;
            var lamps = Object.FindObjectsByType<Light>().Where(l => l != sun && l.enabled).ToArray();
            foreach (var l in lamps) l.enabled = false;

            // Lay the labels flat in front of the camera, bigger, for the length of the render.
            var labels = Object.FindObjectsByType<TextMesh>();
            var saved = labels.Select(t => (t.transform.position, t.transform.rotation, t.characterSize, t.GetComponent<Renderer>().enabled)).ToArray();
            foreach (var t in labels)
            {
                var p = t.transform.position;
                var roomCentre = t.transform.parent != null ? t.transform.parent.position : p;
                var room = t.transform.parent != null ? t.transform.parent.GetComponent<Collider>() : null;
                float half = side ? 3.5f : Mathf.Max(3.5f, t.transform.localPosition.y + 1f); // the label hangs under the ceiling
                bool show = side ? Mathf.Abs(roomCentre.x) < 3.5f : Mathf.Abs(roomCentre.y - cut) < half; // only rooms the cut passes through
                t.GetComponent<Renderer>().enabled = show;
                t.transform.position = side ? new Vector3(cut - 0.3f, roomCentre.y, p.z) : new Vector3(p.x, cut - 0.3f, p.z);
                t.transform.rotation = camGo.transform.rotation;
                t.characterSize = Mathf.Max(t.characterSize, 0.12f) * 2.2f;
            }

            int w = Mathf.Clamp(Mathf.RoundToInt((zMax - zMin) * pixelsPerMetre), 16, 8192);
            int h = Mathf.Clamp(Mathf.RoundToInt((vMax - vMin) * pixelsPerMetre), 16, 8192);
            var rt = new RenderTexture(w, h, 24);
            cam.targetTexture = rt;
            cam.Render();
            var old = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = old;
            File.WriteAllBytes(path, tex.EncodeToPNG());

            for (int i = 0; i < labels.Length; i++)
            {
                labels[i].transform.SetPositionAndRotation(saved[i].position, saved[i].rotation);
                labels[i].characterSize = saved[i].characterSize;
                labels[i].GetComponent<Renderer>().enabled = saved[i].enabled;
            }
            foreach (var l in lamps) l.enabled = true;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(sunGo);
            Object.DestroyImmediate(camGo);
            return Path.GetFullPath(path) + $" ({w}x{h})";
        }
    }
}
