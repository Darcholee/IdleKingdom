#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.Collections.Generic;

[CustomEditor(typeof(TownManager))]
public class TownManagerEditor : Editor
{
    private bool showTally = true;
    private bool showBreakdown = false;

    // Columns: display name + the matching serialized field on UniqueNPCData
    private static readonly string[] TimeLabels =
        { "Night", "Morning", "Afternoon", "Evening", "Victory", "Defeat" };

    private static readonly string[] FieldNames =
        { "nightLocation", "morningLocation", "afternoonLocation",
          "eveningLocation", "victoryLocation", "defeatLocation" };

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.Space(8);
        DrawTally();
    }

    private void DrawTally()
    {
        var npcsProp      = serializedObject.FindProperty("npcs");
        var buildingsProp = serializedObject.FindProperty("buildings");

        // Which TownLocations actually have a building assigned?
        var builtLocations = new HashSet<int>();
        for (int i = 0; i < buildingsProp.arraySize; i++)
        {
            var b   = buildingsProp.GetArrayElementAtIndex(i);
            var obj = b.FindPropertyRelative("buildingObject");
            var loc = b.FindPropertyRelative("location");
            if (obj.objectReferenceValue != null)
                builtLocations.Add(loc.intValue);
        }

        showTally = EditorGUILayout.BeginFoldoutHeaderGroup(showTally, "NPC Location Tally");
        if (!showTally) { EditorGUILayout.EndFoldoutHeaderGroup(); return; }

        EditorGUI.indentLevel++;

        // ---- header row ----
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Location", EditorStyles.boldLabel, GUILayout.Width(110));
        foreach (var label in TimeLabels)
            EditorGUILayout.LabelField(label, EditorStyles.boldLabel, GUILayout.Width(58));
        EditorGUILayout.EndHorizontal();

        // ---- one row per location ----
        var locations = (TownManager.TownLocation[])System.Enum.GetValues(typeof(TownManager.TownLocation));
        var warnings  = new List<string>();

        foreach (var loc in locations)
        {
            if (loc == TownManager.TownLocation.None) continue;

            bool hasBuilding = builtLocations.Contains((int)loc);

            EditorGUILayout.BeginHorizontal();
            var labelStyle = hasBuilding ? EditorStyles.label : EditorStyles.miniLabel;
            var labelColor = hasBuilding ? GUI.contentColor : new Color(1f, 0.6f, 0.2f);
            var prev = GUI.contentColor;
            GUI.contentColor = labelColor;
            EditorGUILayout.LabelField(loc.ToString(), labelStyle, GUILayout.Width(110));
            GUI.contentColor = prev;

            bool anyAssignedHere = false;
            foreach (var field in FieldNames)
            {
                int count = CountNPCsAt(npcsProp, field, (int)loc);
                if (count > 0) anyAssignedHere = true;
                EditorGUILayout.LabelField(count.ToString(), GUILayout.Width(58));
            }
            EditorGUILayout.EndHorizontal();

            if (anyAssignedHere && !hasBuilding)
                warnings.Add($"'{loc}' has NPCs assigned but no Building is tagged with that location.");
        }

        // ---- per-NPC breakdown (optional) ----
        EditorGUILayout.Space(4);
        showBreakdown = EditorGUILayout.Foldout(showBreakdown, "Per-NPC breakdown");
        if (showBreakdown)
        {
            EditorGUI.indentLevel++;
            for (int i = 0; i < npcsProp.arraySize; i++)
            {
                var npc     = npcsProp.GetArrayElementAtIndex(i);
                var prefab  = npc.FindPropertyRelative("npcPrefab");
                string name = prefab.objectReferenceValue != null
                    ? prefab.objectReferenceValue.name
                    : $"(NPC {i} — no prefab)";

                EditorGUILayout.LabelField(name, EditorStyles.boldLabel);

                EditorGUI.indentLevel++;
                for (int f = 0; f < FieldNames.Length; f++)
                {
                    var locField = npc.FindPropertyRelative(FieldNames[f]);
                    var locValue = (TownManager.TownLocation)locField.intValue;
                    if (locValue == TownManager.TownLocation.None) continue;

                    EditorGUILayout.LabelField($"{TimeLabels[f]}: {locValue}");
                }
                EditorGUI.indentLevel--;
            }
            EditorGUI.indentLevel--;
        }

        // ---- warnings ----
        if (warnings.Count > 0)
        {
            EditorGUILayout.Space(4);
            EditorGUILayout.HelpBox(string.Join("\n", warnings), MessageType.Warning);
        }

        EditorGUI.indentLevel--;
        EditorGUILayout.EndFoldoutHeaderGroup();
    }

    private int CountNPCsAt(SerializedProperty npcsProp, string locationFieldName, int locationValue)
    {
        int count = 0;
        for (int i = 0; i < npcsProp.arraySize; i++)
        {
            var npc    = npcsProp.GetArrayElementAtIndex(i);
            var prefab = npc.FindPropertyRelative("npcPrefab");
            if (prefab.objectReferenceValue == null) continue; // empty slot

            var locField = npc.FindPropertyRelative(locationFieldName);
            if (locField.intValue == locationValue) count++;
        }
        return count;
    }
}
#endif