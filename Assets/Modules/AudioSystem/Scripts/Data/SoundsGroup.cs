using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Game.Audio
{
    /// <summary>
    /// A themed bundle of <see cref="SoundDefinition"/> assets — the UI bank, the portal bank, the music bank.
    /// Groups exist so the library can be split between people and levels without one giant asset that everybody
    /// has to touch; the <see cref="AudioSystemConfig"/> simply lists the groups it wants loaded.
    /// </summary>
    /// <remarks>
    /// A group carries no behaviour of its own. The service flattens every listed group into one id lookup at
    /// startup, so which group a sound sits in never changes how it plays — only who owns the file.
    /// </remarks>
    [CreateAssetMenu(fileName = "SoundsGroup", menuName = "Audio/Sounds Group")]
    public class SoundsGroup : ScriptableObject
    {
        [Title("Sounds Group")]
        [TextArea(1, 3), LabelText("Notes")]
        [Tooltip("What belongs in this group, for whoever opens it next.")]
        [SerializeField] private string _notes;

        [InfoBox("Two definitions in this group claim the same Sound Id. Only one of them will ever be heard.",
            InfoMessageType.Error, nameof(HasDuplicateIds))]
        [InfoBox("There are empty slots in the list. Fill them in or remove them.",
            InfoMessageType.Warning, nameof(HasEmptySlots))]
        [ListDrawerSettings(ShowIndexLabels = false, DraggableItems = true)]
        [InlineEditor(InlineEditorObjectFieldModes.Foldout)]
        [LabelText("Sounds")]
        [SerializeField] private List<SoundDefinition> _sounds = new List<SoundDefinition>();

        /// <summary>The definitions in this group, empty slots included — the service skips those itself.</summary>
        public IReadOnlyList<SoundDefinition> Sounds => _sounds;

        private bool HasEmptySlots
        {
            get
            {
                for (int i = 0; i < _sounds.Count; i++)
                {
                    if (_sounds[i] == null)
                        return true;
                }

                return false;
            }
        }

        private bool HasDuplicateIds
        {
            get
            {
                var seen = new HashSet<SoundId>();
                for (int i = 0; i < _sounds.Count; i++)
                {
                    SoundDefinition definition = _sounds[i];
                    if (definition != null && !seen.Add(definition.Id))
                        return true;
                }

                return false;
            }
        }

#if UNITY_EDITOR
        /// <summary>
        /// Creates a definition for <paramref name="id"/> as a child asset of this group and adds it to the list.
        /// Keeping definitions inside their group means the Project window shows one file per bank instead of one
        /// file per sound, and a group can be moved or deleted without leaving orphans behind.
        /// </summary>
        [PropertySpace(10)]
        [Button("Create Sound", ButtonSizes.Medium)]
        private void CreateSound(SoundId id)
        {
            if (id == SoundId.None)
            {
                Debug.LogWarning("[AudioSystem] Pick a Sound Id other than None before creating a definition.", this);
                return;
            }

            string assetPath = UnityEditor.AssetDatabase.GetAssetPath(this);
            if (string.IsNullOrEmpty(assetPath))
            {
                Debug.LogError("[AudioSystem] Save this group as an asset before adding sounds to it.", this);
                return;
            }

            var definition = CreateInstance<SoundDefinition>();
            definition.name = id.ToString();
            definition.SetIdFromEditor(id);

            UnityEditor.AssetDatabase.AddObjectToAsset(definition, this);
            _sounds.Add(definition);

            UnityEditor.EditorUtility.SetDirty(definition);
            UnityEditor.EditorUtility.SetDirty(this);
            UnityEditor.AssetDatabase.SaveAssets();
            UnityEditor.AssetDatabase.ImportAsset(assetPath);
            UnityEditor.Selection.activeObject = definition;
        }

        [Button("Sort By Id")]
        private void SortById()
        {
            _sounds.RemoveAll(definition => definition == null);
            _sounds.Sort((left, right) => ((int)left.Id).CompareTo((int)right.Id));
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif
    }
}
