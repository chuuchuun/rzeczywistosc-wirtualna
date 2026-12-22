#nullable enable
using Glinianka.Craft;
using UnityEngine;

namespace Glinianka.CraftView
{
    /// <summary>
    /// Siatka gliny w Unity (Etap III: ClayMesh.Rebuild, LodLevel). Geometrie liczy <see cref="ClayMeshData"/>
    /// (tylko zmienione pierscienie); ten komponent kopiuje tablice do Mesh i wybiera poziom LOD wedlug odleglosci kamery.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class ClayMeshView : MonoBehaviour
    {
        /// <summary>Progi LOD w metrach "gliny" (odleglosc kamery podzielona przez skale): blizej = LOD0, dalej = LOD1, LOD2.</summary>
        public float Lod1Distance = 1.2f;
        public float Lod2Distance = 2.5f;

        /// <summary>Kamera do wyboru LOD (np. srodkowe oko rigu VR). Pusta = Camera.main.</summary>
        public Camera? LodCamera;

        private ClayMeshData? _data;
        private Mesh? _mesh;
        private Vector3[] _vertices = System.Array.Empty<Vector3>();
        private Vector3[] _normals = System.Array.Empty<Vector3>();
        private int _lod = -1;

        public int CurrentLod => _lod;
        public ClayMeshData? Data => _data;

        public void Bind(ClayProfile profile, Material material)
        {
            _data = new ClayMeshData(profile);
            int n = _data.VertexCount;
            _vertices = new Vector3[n];
            _normals = new Vector3[n];

            _mesh = new Mesh { name = "Glinianka.Clay" };
            _mesh.MarkDynamic();
            CopyGeometry();
            _mesh.vertices = _vertices;
            _mesh.normals = _normals;
            var uv = new Vector2[n];
            for (int i = 0; i < n; i++) uv[i] = new Vector2(_data.Uv[i].X, _data.Uv[i].Y);
            _mesh.uv = uv;
            SetLod(0);
            _mesh.RecalculateBounds();

            GetComponent<MeshFilter>().sharedMesh = _mesh;
            GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private void LateUpdate()
        {
            if (_data == null || _mesh == null) return;
            if (_data.Update())
            {
                CopyGeometry();
                _mesh.vertices = _vertices;
                _mesh.normals = _normals;
                _mesh.RecalculateBounds();
            }
            UpdateLod();
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
        }

        private void CopyGeometry()
        {
            if (_data == null) return;
            System.Numerics.Vector3[] v = _data.Vertices, nrm = _data.Normals;
            for (int i = 0; i < v.Length; i++)
            {
                _vertices[i] = new Vector3(v[i].X, v[i].Y, v[i].Z);
                _normals[i] = new Vector3(nrm[i].X, nrm[i].Y, nrm[i].Z);
            }
        }

        private void UpdateLod()
        {
            Camera? cam = LodCamera != null ? LodCamera : Camera.main;
            if (cam == null) return;
            float scale = Mathf.Max(1e-3f, transform.lossyScale.x);
            float distance = Vector3.Distance(cam.transform.position, transform.position) / scale;
            int lod = distance < Lod1Distance ? 0 : (distance < Lod2Distance ? 1 : 2);
            if (lod != _lod) SetLod(lod);
        }

        private void SetLod(int lod)
        {
            if (_data == null || _mesh == null) return;
            _lod = lod;
            _mesh.SetTriangles(_data.Triangles(lod), 0, false);
        }
    }
}
