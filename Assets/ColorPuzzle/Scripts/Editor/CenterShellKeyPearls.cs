#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ColorPuzzle.Editor
{
    public static class CenterShellKeyPearls
    {
        [MenuItem("Color Puzzle/Center Puzzle 1 Pearls %#k")]
        private static void Apply()
        {
            if (EditorApplication.isPlaying) return;
            string folder = "Assets/ColorPuzzle/Prefabs/Gameplay/ShellPuzzle/";
            string[] paths = { folder + "Shell Key Base.prefab", folder + "Shell Key 01.prefab",
                folder + "Shell Key 02.prefab", folder + "Shell Key 03.prefab", folder + "Shell Key 04.prefab",
                "Assets/ColorPuzzle/Prefabs/Level/CampaignStages/OceanStage01.prefab" };
            foreach (string path in paths)
            {
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    bool changed = false;
                    foreach (ShellPuzzlePiece piece in root.GetComponentsInChildren<ShellPuzzlePiece>(true))
                        changed |= Center(piece, false);
                    if (changed) PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            // Respect scene-instance overrides too. Leave these Undo-able and unsaved.
            foreach (ShellPuzzlePiece piece in Object.FindObjectsByType<ShellPuzzlePiece>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (piece.gameObject.scene.IsValid() && piece.gameObject.scene.isLoaded && Center(piece, true))
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(piece.transform.Find("Color Pearl"));
                    EditorSceneManager.MarkSceneDirty(piece.gameObject.scene);
                }
            AssetDatabase.SaveAssets();
            Debug.Log("PEARL CENTERING COMPLETE: matched shell mesh bounds in each key's local X/Z plane; retained pearl height and all key transforms.");
        }

        private static bool Center(ShellPuzzlePiece piece, bool undo)
        {
            if (piece.Kind != ShellPuzzlePiece.PieceKind.Key) return false;
            Transform pearl = piece.transform.Find("Color Pearl");
            Transform shell = piece.transform.Find("Beige Cube");
            if (pearl == null || shell == null || !shell.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
                return false;
            // Bounds are in mesh space: account for the imported model's pivot,
            // authored rotation, and scale before comparing with the pearl.
            Vector3 center = piece.transform.InverseTransformPoint(shell.TransformPoint(filter.sharedMesh.bounds.center));
            Vector3 current = piece.transform.InverseTransformPoint(pearl.position);
            Vector3 desired = new Vector3(center.x, current.y, center.z);
            if ((desired - current).sqrMagnitude < 0.0000000001f) return false;
            if (undo) Undo.RecordObject(pearl, "Center shell pearl");
            Debug.Log($"PEARL CENTER {piece.name}: {current:F5} -> {desired:F5}");
            pearl.position = piece.transform.TransformPoint(desired);
            return true;
        }
    }
}
#endif
