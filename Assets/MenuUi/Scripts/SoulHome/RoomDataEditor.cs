#if UNITY_EDITOR
using System.Collections.Generic;
using MenuUI.Scripts.SoulHome;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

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

    // Objects other than the room that the slot settings are read from (see RoomData.SlotSettings), so changing them makes the slots
    // out of date. The bounds' transforms are tracked too, because their positions are part of the settings.
    private static readonly string[] s_settingsObjects =
    {
        "_floorFurniturePoints", "_ceilingFurniturePoints",
        "_backWallBounds", "_rightSideWallBounds", "_rightSideWallMaxBounds", "_leftSideWallBounds", "_leftSideWallMaxBounds", "_ceilingBounds",
    };

    private HelpBox _status;
    private Button _generateButton;
    private VisualElement _settingsTrackers;

    /// <summary>
    /// Builds the inspector once when the room is selected. The status is only checked again when the room
    /// or one of the objects its slot settings are read from changes
    /// </summary>
    public override VisualElement CreateInspectorGUI()
    {
        VisualElement root = new();
        InspectorElement.FillDefaultInspector(root, serializedObject, this);

        Label header = new("Generated Furniture Slots");
        header.style.unityFontStyleAndWeight = FontStyle.Bold;
        header.style.marginTop = 10;
        root.Add(header);

        _status = new HelpBox();
        root.Add(_status);
        _generateButton = new Button(() => Generate((RoomData)target)) { text = UndoName };
        root.Add(_generateButton);

        // The trackers are empty elements, one for each tracked object, so they can be replaced when the room's references change.
        VisualElement roomTracker = new();
        root.Add(roomTracker);
        roomTracker.TrackSerializedObjectValue(serializedObject, _ =>
        {
            TrackSettingsObjects();
            UpdateStatus();
        });
        _settingsTrackers = new VisualElement();
        root.Add(_settingsTrackers);

        // Undo and redo restore the objects without the trackers noticing, so the status is checked again after them too.
        root.RegisterCallback<AttachToPanelEvent>(_ => Undo.undoRedoPerformed += OnUndoRedo);
        root.RegisterCallback<DetachFromPanelEvent>(_ => Undo.undoRedoPerformed -= OnUndoRedo);

        TrackSettingsObjects();
        UpdateStatus();
        return root;
    }

    private void OnUndoRedo()
    {
        TrackSettingsObjects();
        UpdateStatus();
    }

    private void TrackSettingsObjects()
    {
        _settingsTrackers.Clear();
        serializedObject.UpdateIfRequiredOrScript();
        foreach (string field in s_settingsObjects)
        {
            Object settingsObject = serializedObject.FindProperty(field)?.objectReferenceValue;
            if (settingsObject == null) continue;
            TrackSettingsObject(settingsObject);
            if (settingsObject is Component component and not Transform) TrackSettingsObject(component.transform);
        }
    }

    private void TrackSettingsObject(Object settingsObject)
    {
        VisualElement tracker = new();
        _settingsTrackers.Add(tracker);
        tracker.TrackSerializedObjectValue(new SerializedObject(settingsObject), _ => UpdateStatus());
    }

    private void UpdateStatus()
    {
        if (target == null) return;
        serializedObject.UpdateIfRequiredOrScript();

        List<string> missing = MissingFields(serializedObject);
        _generateButton.style.display = missing.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
        if (missing.Count > 0)
        {
            _status.messageType = HelpBoxMessageType.Error;
            _status.text = "Assign these before generating the slots: " + string.Join(", ", missing);
        }
        else if (((RoomData)target).FurnitureSlotsUpToDate)
        {
            _status.messageType = HelpBoxMessageType.Info;
            _status.text = "The furniture slots are generated and up to date.";
        }
        else
        {
            _status.messageType = HelpBoxMessageType.Warning;
            _status.text = "The furniture slots are missing or out of date. Until they are generated, every room creates its slots " +
                "while the soulhome is loading.";
        }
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
