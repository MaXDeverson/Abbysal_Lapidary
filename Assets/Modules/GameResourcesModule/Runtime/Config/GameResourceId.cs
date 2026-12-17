using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Game.GameResources
{
    /// <summary>
    /// The key of a resource. A string, not an enum: it is what the saves store, so adding, removing or reordering
    /// resources never shifts the others, and new resources need no change to the module's code.
    /// <para>
    /// In the inspector it is a dropdown of the ids in <see cref="GameResourcesConfig"/>. In code use the constants that
    /// the config generates (<c>GameResourceIds.Coins</c>): a string converts to an id by itself.
    /// </para>
    /// </summary>
    [Serializable, InlineProperty]
    public struct GameResourceId : IEquatable<GameResourceId>
    {
        [HideLabel, ValueDropdown(nameof(EditorIds), AppendNextDrawer = true)]
        [SerializeField] private string _value;

        public GameResourceId(string value)
        {
            _value = value;
        }

        public string Value => _value ?? string.Empty;

        public bool IsEmpty => string.IsNullOrEmpty(_value);

        public static implicit operator GameResourceId(string value) => new GameResourceId(value);

        public static bool operator ==(GameResourceId left, GameResourceId right) => left.Equals(right);

        public static bool operator !=(GameResourceId left, GameResourceId right) => !left.Equals(right);

        public bool Equals(GameResourceId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

        public override bool Equals(object obj) => obj is GameResourceId other && Equals(other);

        public override int GetHashCode() => Value.GetHashCode();

        public override string ToString() => Value;

        private static IEnumerable<ValueDropdownItem<string>> EditorIds()
        {
#if UNITY_EDITOR
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(GameResourcesConfig)))
            {
                var config = AssetDatabase.LoadAssetAtPath<GameResourcesConfig>(AssetDatabase.GUIDToAssetPath(guid));
                if (config == null)
                    continue;

                foreach (GameResourceDefinition definition in config.Definitions)
                {
                    if (!definition.Id.IsEmpty)
                        yield return new ValueDropdownItem<string>(definition.DisplayName, definition.Id.Value);
                }
            }
#else
            yield break;
#endif
        }
    }
}
