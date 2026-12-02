#if UNITY_EDITOR
using ColorPuzzle.Rendering;
using UnityEditor;
using UnityEngine;

namespace ColorPuzzle.Editor
{
    public static class FinalPuzzleFrames
    {
        private const string StagePath = "Assets/ColorPuzzle/Prefabs/Level/CampaignStages/OceanStage04.prefab";
        private const string MaterialPath = "Assets/ColorPuzzle/Materials/ShellPuzzle/Final Puzzle Grey Frame.mat";
        private const string RingMeshPath = "Assets/ColorPuzzle/Materials/ShellPuzzle/Final Puzzle Circular Frame.asset";

        [MenuItem("Color Puzzle/Add Final Puzzle Frames %#j")]
        private static void Apply()
        {
            if (EditorApplication.isPlaying) return;
            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                Material source = AssetDatabase.LoadAssetAtPath<Material>(
                    "Assets/ColorPuzzle/Materials/ShellPuzzle/Keyhole Rim Grey.mat");
                material = new Material(source) { name = "Final Puzzle Grey Frame" };
                Color grey = new Color(0.38f, 0.38f, 0.38f);
                if (material.HasProperty("_Color")) material.SetColor("_Color", grey);
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", grey);
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            GameObject root = PrefabUtility.LoadPrefabContents(StagePath);
            try
            {
                int keys = 0, slots = 0;
                foreach (ShellPuzzlePiece piece in root.GetComponentsInChildren<ShellPuzzlePiece>(true))
                {
                    if (piece.Kind != ShellPuzzlePiece.PieceKind.Key) continue;
                    SerializedObject properties = new SerializedObject(piece);
                    properties.FindProperty("finalPuzzleKey").boolValue = true;
                    properties.ApplyModifiedPropertiesWithoutUndo();
                    Transform stone = piece.transform.Find("Beige Cube");
                    if (stone == null) throw new System.InvalidOperationException($"Missing stone on {piece.name}");
                    AddFrame(stone, material, 0.5f, 0.6f);
                    keys++;
                }
                foreach (FinalDialKeySlot slot in root.GetComponentsInChildren<FinalDialKeySlot>(true))
                {
                    AddFrame(slot.transform, material, 1f, 0.15f);
                    slots++;
                }
                if (keys != 4 || slots != 4) throw new System.InvalidOperationException($"Expected 4 keys and slots; found {keys}/{slots}");
                PrefabUtility.SaveAsPrefabAsset(root, StagePath);
                AssetDatabase.SaveAssets();
                Debug.Log("FINAL FRAMES: saved 4 framed keys and 4 matching slots; existing transforms and patterns preserved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void AddFrame(Transform surface, Material material, float faceY, float height)
        {
            Transform existing = surface.Find("Grey Frame");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);
            GameObject frame = new GameObject("Grey Frame");
            frame.transform.SetParent(surface, false);
            frame.transform.localPosition = new Vector3(0f, faceY, 0f);
            frame.transform.localScale = new Vector3(1f, height, 1f) * 0.6f;
            frame.AddComponent<MeshFilter>().sharedMesh = GetRingMesh();
            Renderer renderer = frame.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            frame.AddComponent<DualViewMaterial>().ConfigureMaterialSets(new[] { material }, new[] { material });
        }

        private static Mesh GetRingMesh()
        {
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(RingMeshPath);
            if (mesh != null) return mesh;
            // One open-centred circular rim, wide enough to surround the existing
            // square stone without obscuring its corners or marked face.
            const int segments = 64;
            const float innerRadius = 0.715f;
            const float outerRadius = 0.805f;
            Vector2[] section = { new(innerRadius, -0.5f), new(outerRadius, -0.5f),
                new(outerRadius, 0.5f), new(innerRadius, 0.5f) };
            Vector3[] vertices = new Vector3[(segments + 1) * 8];
            Vector3[] normals = new Vector3[vertices.Length];
            int[] triangles = new int[segments * 24];
            for (int segment = 0; segment <= segments; segment++)
            {
                float angle = segment * Mathf.PI * 2f / segments;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                for (int face = 0; face < 4; face++)
                {
                    int index = segment * 8 + face * 2;
                    Vector2 a = section[face], b = section[(face + 1) % 4];
                    vertices[index] = radial * a.x + Vector3.up * a.y;
                    vertices[index + 1] = radial * b.x + Vector3.up * b.y;
                    Vector3 normal = face == 0 ? Vector3.down : face == 1 ? radial : face == 2 ? Vector3.up : -radial;
                    normals[index] = normals[index + 1] = normal;
                    if (segment == segments) continue;
                    int t = segment * 24 + face * 6;
                    triangles[t] = index;
                    triangles[t + 1] = index + 9;
                    triangles[t + 2] = index + 8;
                    triangles[t + 3] = index;
                    triangles[t + 4] = index + 1;
                    triangles[t + 5] = index + 9;
                }
            }
            mesh = new Mesh { name = "Final Puzzle Circular Frame", vertices = vertices, normals = normals, triangles = triangles };
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, RingMeshPath);
            return mesh;
        }
    }
}
#endif
