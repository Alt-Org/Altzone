#if UNITY_EDITOR
using System.Collections.Generic;
using MenuUI.Scripts.SoulHome;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Bakes soulhome room furniture slots into the room prefab
/// Generate the slots again after changing the slot settings or bounds of the room; the inspector tells when they are out of date.
/// </summary>
[CustomEditor(typeof(RoomData))]
public class RoomDataEditor : Editor
{
    private const string UndoName = "Generate Furniture Slots";

    // Fields the slot generation needs. The transforms are where the generated slots go, so their old children are removed.
    private static readonly string[] s_requiredFields =
    {
        "_furnitureSlotPrefab",
        "_floorFurniturePoints", "_wallBackFurniturePoints", "_wallRightFurniturePoints", "_wallLeftFurniturePoints", "_ceilingFurniturePoints",
        "_backWallBounds", "_rightSideWallBounds", "_rightSideWallMaxBounds", "_leftSideWallBounds", "_leftSideWallMaxBounds", "_ceilingBounds",
    };

    private static readonly string[] s_movedTransforms = { "_wallBackFurniturePoints", "_wallRightFurniturePoints", "_wallLeftFurniturePoints" };

    private static readonly string[] s_slotParents =
        { "_floorFurniturePoints", "_wallBackFurniturePoints", "_wallRightFurniturePoints", "_wallLeftFurniturePoints", "_ceilingFurniturePoints" };

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Generated Furniture Slots", EditorStyles.boldLabel);

        RoomData room = (RoomData)target;
        serializedObject.Update();
        List<string> missing = MissingFields(serializedObject);
        if (missing.Count > 0)
        {
            EditorGUILayout.HelpBox("Assign these before generating the slots: " + string.Join(", ", missing), MessageType.Error);
            return;
        }

        if (room.FurnitureSlotsUpToDate)
            EditorGUILayout.HelpBox("The furniture slots are generated and up to date.", MessageType.Info);
        else
            EditorGUILayout.HelpBox("The furniture slots are missing or out of date. Until they are generated, every room creates its slots " +
                "while the soulhome is loading.", MessageType.Warning);

        if (GUILayout.Button(UndoName)) Generate(room);
    }

    [MenuItem("ALT-Zone/Tools/SoulHome/Generate Furniture Slots")]
    private static void GenerateFromMenu()
    {
        string roomDataScript = RoomDataScriptPath();
        string[] prefabs = AssetDatabase.FindAssets("t:Prefab");
        int generated = 0;
        try
        {
            for (int i = 0; i < prefabs.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(prefabs[i]);
                if (EditorUtility.DisplayCancelableProgressBar(UndoName, path, (float)i / prefabs.Length)) break;
                // Checked from the dependencies so every prefab in the project doesn't have to be loaded.
                if (System.Array.IndexOf(AssetDatabase.GetDependencies(path, false), roomDataScript) < 0) continue;
                if (GenerateInPrefabAsset(path)) generated++;
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
        Debug.Log($"Generated the furniture slots in {generated} room prefab(s).");
    }

    private static string RoomDataScriptPath()
    {
        foreach (string guid in AssetDatabase.FindAssets("RoomData t:MonoScript"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
            if (script != null && script.GetClass() == typeof(RoomData)) return path;
        }
        return null;
    }

    private static void Generate(RoomData room)
    {
        if (PrefabStageUtility.GetPrefabStage(room.gameObject) != null || !PrefabUtility.IsPartOfAnyPrefab(room))
        {
            // Opened in prefab mode, or a room that isn't a prefab: generated in place and saved together with the rest of the changes.
            GenerateInPlace(room);
        }
        else
        {
            // A prefab asset or an instance of one: generated into the prefab asset so every instance gets the slots.
            string path = PrefabUtility.IsPartOfPrefabAsset(room)
                ? AssetDatabase.GetAssetPath(room)
                : PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(room);
            GenerateInPrefabAsset(path);
        }
    }

    private static void GenerateInPlace(RoomData room)
    {
        SerializedObject serializedRoom = new(room);
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(UndoName);

        Undo.RecordObject(room, UndoName);
        foreach (string field in s_movedTransforms) Undo.RecordObject(serializedRoom.FindProperty(field).objectReferenceValue, UndoName);

        room.GenerateFurnitureSlots(InstantiateSlot, Undo.DestroyObjectImmediate);

        foreach (string field in s_slotParents)
        {
            foreach (Transform group in (Transform)serializedRoom.FindProperty(field).objectReferenceValue)
            {
                Undo.RegisterCreatedObjectUndo(group.gameObject, UndoName);
            }
        }
        Undo.CollapseUndoOperations(undoGroup);

        EditorUtility.SetDirty(room);
        if (room.gameObject.scene.IsValid()) EditorSceneManager.MarkSceneDirty(room.gameObject.scene);
    }

    private static bool GenerateInPrefabAsset(string path)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            bool generated = false;
            foreach (RoomData room in root.GetComponentsInChildren<RoomData>(true))
            {
                List<string> missing = MissingFields(new SerializedObject(room));
                if (missing.Count > 0)
                {
                    Debug.LogError($"{path}: can't generate the furniture slots of {room.name}, these aren't assigned: {string.Join(", ", missing)}");
                    continue;
                }
                room.GenerateFurnitureSlots(InstantiateSlot, DestroyImmediate);
                generated = true;
            }
            if (generated) PrefabUtility.SaveAsPrefabAsset(root, path);
            return generated;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // The slots stay linked to the slot prefab, so changes to it (like the validity sprite) still reach every slot.
    private static GameObject InstantiateSlot(GameObject prefab, Transform parent) => (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);

    private static List<string> MissingFields(SerializedObject room)
    {
        List<string> missing = new();
        foreach (string field in s_requiredFields)
        {
            SerializedProperty property = room.FindProperty(field);
            if (property == null || property.objectReferenceValue == null) missing.Add(field);
        }
        return missing;
    }
}
#endif
