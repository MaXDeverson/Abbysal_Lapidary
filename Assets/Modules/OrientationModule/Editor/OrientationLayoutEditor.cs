using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.Orientation.EditorTools
{
    /// <summary>The buttons of <see cref="OrientationLayout"/>: show a layout to work on it, and save it.</summary>
    [CustomEditor(typeof(OrientationLayout))]
    internal sealed class OrientationLayoutEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var layout = (OrientationLayout)target;

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "Set the Game view to a landscape size, arrange the window, Save Landscape. Then a portrait size, " +
                "Show Portrait, arrange, Save Portrait. Show puts a saved layout back; what was not saved is lost (Undo " +
                "brings it back). Saved: rects, layout groups and elements, the canvas scaler, text size and alignment.",
                MessageType.Info);

            DrawRow(layout, ScreenLayout.Landscape);
            DrawRow(layout, ScreenLayout.Portrait);
        }

        private static void DrawRow(OrientationLayout layout, ScreenLayout kind)
        {
            bool isSaved = layout.IsSaved(kind);
            string state = isSaved ? $"{layout.SavedCount(kind)} objects" : "not saved";
            if (layout.Applied == kind)
                state += ", shown";

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(kind.ToString(), state);

                using (new EditorGUI.DisabledScope(!isSaved))
                {
                    if (GUILayout.Button("Show", GUILayout.Width(60f)))
                        Show(layout, kind);
                }

                using (new EditorGUI.DisabledScope(Application.isPlaying))
                {
                    if (GUILayout.Button("Save", GUILayout.Width(60f)))
                        Save(layout, kind);
                }
            }
        }

        private static void Show(OrientationLayout layout, ScreenLayout kind)
        {
            Object[] changed = layout.GetComponentsInChildren<Component>(true)
                .Where(component => component != null)
                .SelectMany(component => new Object[] { component, component.gameObject })
                .Distinct()
                .ToArray();

            Undo.RecordObjects(changed, $"Show {kind} layout");
            layout.Apply(kind);

            // An instance of a prefab keeps what was written past the inspector only when told so.
            foreach (Object item in changed)
            {
                if (PrefabUtility.IsPartOfPrefabInstance(item))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(item);
            }
        }

        private static void Save(OrientationLayout layout, ScreenLayout kind)
        {
            Undo.RecordObject(layout, $"Save {kind} layout");
            layout.Save(kind);
            EditorUtility.SetDirty(layout);
            PrefabUtility.RecordPrefabInstancePropertyModifications(layout);
        }
    }
}
