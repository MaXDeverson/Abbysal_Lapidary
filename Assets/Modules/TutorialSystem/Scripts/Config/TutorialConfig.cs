using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using Sirenix.Serialization;
using UnityEngine;

namespace Game.TutorialSystem
{
    /// <summary>
    /// Designer-facing data asset listing the ordered steps of one tutorial. Designers edit steps, actions and
    /// tasks entirely through Odin dropdowns, with no code changes — a new tutorial is just a new asset. The list
    /// takes any kind of step: a <see cref="TutorialStep"/> with actions and tasks
    /// or any other <see cref="TutorialStepBase"/>, in whatever order they should play.
    /// </summary>
    [CreateAssetMenu(fileName = "TutorialConfig", menuName = "Tutorial System/Tutorial Config")]
    public class TutorialConfig : SerializedScriptableObject
    {
        [Title("Identity")]
        [Tooltip("Stable id this tutorial is reported under in analytics. Leave it empty to fall back to the asset " +
                 "name — but then renaming the asset renames the tutorial in every report.")]
        [SerializeField]
        private string _id;

        [Title("Steps")]
        [OdinSerialize, TypeFilter(nameof(GetStepTypes))]
        [ListDrawerSettings(ListElementLabelName = nameof(TutorialStepBase.EditorListLabel))]
        private List<TutorialStepBase> _steps = new();

        /// <summary>
        /// Stable id of this tutorial for analytics and logs: the <c>Id</c> field, or the asset name when that is empty.
        /// </summary>
        public string Id => string.IsNullOrEmpty(_id) ? name : _id;

        /// <summary>Ordered steps of this tutorial.</summary>
        public IReadOnlyList<TutorialStepBase> Steps => _steps;

        private static List<Type> GetStepTypes() => TutorialTypeUtility.GetConcreteSubTypes<TutorialStepBase>();

#if UNITY_EDITOR
        /// <summary>
        /// Keeps every step aware of its position in the list, so a collapsed row can label itself with its index and
        /// id (<see cref="TutorialStepBase.EditorListLabel"/>) rather than the index alone. Runs before the list is
        /// drawn, so the labels stay right through reordering, adding and removing.
        /// </summary>
        [OnInspectorGUI, PropertyOrder(-100)]
        private void SyncStepEditorIndices()
        {
            for (int i = 0; i < _steps.Count; i++)
                _steps[i]?.SetEditorIndex(i);
        }
#endif
    }
}
