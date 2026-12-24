using System;
using System.Linq;
using CrowdPunch.Configuration;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace CrowdPunch.Editor
{
    [CustomEditor(typeof(DemoCampaign))]
    internal sealed class DemoCampaignEditor : UnityEditor.Editor
    {
        private ReorderableList list;

        private void OnEnable()
        {
            var ids = serializedObject.FindProperty("levelIds");
            var catalog = AssetDatabase.LoadAssetAtPath<CampaignCatalog>(CampaignBuildRegistration.CatalogPath);
            if (catalog == null) return;
            string[] labels = catalog.levels.Select(l => $"{l.id}   {l.title}").ToArray();
            list = new ReorderableList(serializedObject, ids, true, true, true, true);
            list.drawHeaderCallback = rect => EditorGUI.LabelField(rect, $"Play order (1-{DemoCampaign.Capacity} levels)");
            list.drawElementCallback = (rect, index, active, focused) =>
            {
                var id = ids.GetArrayElementAtIndex(index);
                int current = Array.FindIndex(catalog.levels, l => l.id == id.stringValue);
                rect.height = EditorGUIUtility.singleLineHeight;
                int selected = EditorGUI.Popup(rect, current < 0 ? $"Unknown: {id.stringValue}" : $"Level {index + 1}", current, labels);
                if (selected >= 0 && selected != current) id.stringValue = catalog.Get(selected).id;
            };
            list.onCanAddCallback = _ => ids.arraySize < DemoCampaign.Capacity;
            list.onAddCallback = _ =>
            {
                var next = catalog.levels.First(l => l.Available &&
                    !Enumerable.Range(0, ids.arraySize).Any(i => ids.GetArrayElementAtIndex(i).stringValue == l.id));
                ids.arraySize++;
                ids.GetArrayElementAtIndex(ids.arraySize - 1).stringValue = next.id;
            };
        }

        public override void OnInspectorGUI()
        {
            if (list == null) { DrawDefaultInspector(); return; }
            serializedObject.Update();
            list.DoLayoutList();
            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.HelpBox("Drag to reorder. The last entry ends the demo. Rebuild with Crowd Punch > Build > Windows Demo.", MessageType.Info);
        }
    }
}
