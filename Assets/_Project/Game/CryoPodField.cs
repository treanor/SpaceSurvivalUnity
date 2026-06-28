using System.Collections.Generic;
using UnityEngine;

namespace Ship
{
    /// Greybox cryo-pod field: GPU-instanced pods lining both walls of one hall,
    /// in rows (along the hall, local +Z) x tiers (up) x depth (toward centre).
    /// ~1500 pods per field; place four (rotated N/S/E/W) for the four banks = ~6000.
    /// Visual set dressing — drawn via Graphics.DrawMeshInstanced, no GameObjects.
    public sealed class CryoPodField : MonoBehaviour
    {
        [SerializeField] Material material;
        [SerializeField] int rows = 25;
        [SerializeField] int tiers = 10;
        [SerializeField] int depth = 3;
        [SerializeField] float rowSpacing = 1.2f;
        [SerializeField] float tierSpacing = 1.1f;
        [SerializeField] float depthSpacing = 0.6f;
        [SerializeField] float hallHalfWidth = 5.4f;
        [SerializeField] float firstY = 1f;
        [SerializeField] float startZ = 8f;
        [SerializeField] Vector3 podScale = new Vector3(0.6f, 1.0f, 0.5f);

        Mesh _mesh;
        readonly List<Matrix4x4[]> _batches = new List<Matrix4x4[]>();
        public int Count { get; private set; }

        void Awake()
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _mesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);

            var all = new List<Matrix4x4>();
            for (int side = -1; side <= 1; side += 2)
                for (int r = 0; r < rows; r++)
                    for (int t = 0; t < tiers; t++)
                        for (int d = 0; d < depth; d++)
                        {
                            float x = side * (hallHalfWidth - d * depthSpacing);
                            var local = new Vector3(x, firstY + t * tierSpacing, startZ + r * rowSpacing);
                            var world = transform.TransformPoint(local);
                            all.Add(Matrix4x4.TRS(world, transform.rotation, podScale));
                        }
            Count = all.Count;
            for (int i = 0; i < all.Count; i += 1023)
            {
                int n = Mathf.Min(1023, all.Count - i);
                var arr = new Matrix4x4[n];
                all.CopyTo(i, arr, 0, n);
                _batches.Add(arr);
            }
        }

        void Update()
        {
            if (_mesh == null || material == null) return;
            for (int i = 0; i < _batches.Count; i++)
                Graphics.DrawMeshInstanced(_mesh, 0, material, _batches[i]);
        }
    }
}
