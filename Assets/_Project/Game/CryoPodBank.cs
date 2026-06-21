using UnityEngine;

namespace Ship
{
    /// Greybox pod filler: at Start, spawns a grid of pod primitives along this bank's
    /// two side walls (rows along the hall x tiers stacked up). Visual only (no colliders).
    /// The hall runs along this object's local +Z; the two walls are at +/- hallWidth/2 on local X.
    public sealed class CryoPodBank : MonoBehaviour
    {
        [SerializeField] int rows = 22;
        [SerializeField] int tiers = 3;
        [SerializeField] float rowSpacing = 1.2f;
        [SerializeField] float tierHeight = 1.5f;
        [SerializeField] float hallWidth = 7f;
        [SerializeField] float firstTierY = 0.8f;
        [SerializeField] Vector3 podScale = new Vector3(0.7f, 1.3f, 0.5f);
        [SerializeField] Material podMaterial;

        void Start()
        {
            var root = new GameObject("Pods").transform;
            root.SetParent(transform, false);
            float wall = hallWidth * 0.5f - 0.4f;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int r = 0; r < rows; r++)
                {
                    for (int t = 0; t < tiers; t++)
                    {
                        var pod = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        pod.name = "Pod";
                        var col = pod.GetComponent<Collider>(); if (col) Destroy(col);
                        pod.transform.SetParent(root, false);
                        pod.transform.localScale = podScale;
                        pod.transform.localPosition = new Vector3(side * wall, firstTierY + t * tierHeight, 1.5f + r * rowSpacing);
                        pod.transform.localRotation = Quaternion.Euler(0f, side * 90f, 0f);
                        if (podMaterial) pod.GetComponent<Renderer>().sharedMaterial = podMaterial;
                    }
                }
            }
        }
    }
}
