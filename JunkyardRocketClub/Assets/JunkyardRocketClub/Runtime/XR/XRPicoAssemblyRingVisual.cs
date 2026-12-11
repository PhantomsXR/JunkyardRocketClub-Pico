using UnityEngine;
using UnityEngine.Rendering;

namespace JunkyardRocketClub
{
    // Leave the document's strokes and hit target in UI Toolkit. Draw the
    // low-opacity fill through the MR world renderer.
    public sealed class XRPicoAssemblyRingVisual : MonoBehaviour
    {
        static readonly int Fill = Shader.PropertyToID("_Fill");
        static readonly int Radius = Shader.PropertyToID("_Radius");
        Mesh mesh;
        MeshRenderer visual;
        Material material;

        internal void Setup(Shader shader, float fillRadius)
        {
            const float documentUnitsPerMetre = 500f;
            const float halfSize = 275f;
            float halfExtent = halfSize / documentUnitsPerMetre;
            mesh = new Mesh
            {
                name = "Assembly ring quad",
                vertices = new[]
                {
                    new Vector3(-halfExtent, -halfExtent, 0), new Vector3(-halfExtent, halfExtent, 0),
                    new Vector3(halfExtent, halfExtent, 0), new Vector3(halfExtent, -halfExtent, 0)
                },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            mesh.UploadMeshData(true);

            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            visual = gameObject.AddComponent<MeshRenderer>();
            visual.enabled = false;
            visual.shadowCastingMode = ShadowCastingMode.Off;
            visual.receiveShadows = false;
            visual.lightProbeUsage = LightProbeUsage.Off;
            visual.reflectionProbeUsage = ReflectionProbeUsage.Off;
            material = new Material(shader);
            material.SetFloat(Radius, fillRadius / (2 * halfSize));
            visual.sharedMaterial = material;
        }

        internal void SetInk(Color fill) => material.SetColor(Fill, fill);

        internal void SetVisible(bool visible) => visual.enabled = visible;

        void OnDestroy()
        {
            Destroy(material);
            Destroy(mesh);
        }
    }
}
