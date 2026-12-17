using System;
using System.Collections.Generic;
using UnityEngine;
using Zenject;

namespace Game.Orientation
{
    /// <summary>
    /// One window, two layouts: where everything under this object sits on a landscape screen and where on a portrait
    /// one. Puts the right one on as the window wakes up and whenever the screen is turned.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Both layouts are of the same objects, so the window's script and its references know nothing of them. They are
    /// saved in the editor with the buttons of this component: arrange, <b>Save</b>, switch, arrange, <b>Save</b>. A
    /// layout not saved yet is not put on: the window stays as the prefab has it.
    /// </para>
    /// <para>
    /// A part that has to be built differently, not only moved, goes in <b>Landscape Only</b> and <b>Portrait Only</b>.
    /// Whether an object is on is never saved with a layout: that is the game's to decide.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class OrientationLayout : MonoBehaviour
    {
        [Serializable]
        internal struct Entry
        {
            public RectTransform Target;
            public ElementLayout Layout;
        }

        [Tooltip("Switched on on a landscape screen only. For a part built differently there; nothing else may switch it.")]
        [SerializeField] private GameObject[] _landscapeOnly = new GameObject[0];

        [Tooltip("Switched on on a portrait screen only. For a part built differently there; nothing else may switch it.")]
        [SerializeField] private GameObject[] _portraitOnly = new GameObject[0];

        // Written by Save, shown by the component's editor as a count.
        [SerializeField, HideInInspector] private List<Entry> _landscape = new List<Entry>();
        [SerializeField, HideInInspector] private List<Entry> _portrait = new List<Entry>();

        [InjectOptional] private IOrientationService _orientation;

        /// <summary>The layout put on last; none before the first.</summary>
        public ScreenLayout? Applied { get; private set; }

        /// <summary>A layout was put on: for a window that places something by code.</summary>
        public event Action<ScreenLayout> LayoutApplied;

        private void OnEnable()
        {
            if (_orientation != null)
                _orientation.Changed += Apply;

            // Turned while this was off, or made without Zenject: the size of the screen answers then.
            ScreenLayout layout = _orientation?.Current
                                  ?? OrientationService.Read(new Vector2Int(Screen.width, Screen.height));
            if (Applied != layout)
                Apply(layout);
        }

        private void OnDisable()
        {
            if (_orientation != null)
                _orientation.Changed -= Apply;
        }

        /// <summary>Puts a layout on.</summary>
        public void Apply(ScreenLayout layout)
        {
            foreach (Entry entry in Entries(layout))
            {
                // Deleted from the window since it was saved.
                if (entry.Target != null)
                    entry.Layout.Apply(entry.Target);
            }

            SetActive(_landscapeOnly, layout == ScreenLayout.Landscape);
            SetActive(_portraitOnly, layout == ScreenLayout.Portrait);

            Applied = layout;
            LayoutApplied?.Invoke(layout);
        }

        /// <summary>Saves how everything under this object is laid out now. For the editor: the buttons, or a tool.</summary>
        public void Save(ScreenLayout layout)
        {
            List<Entry> entries = Entries(layout);
            entries.Clear();
            foreach (RectTransform target in Targets())
                entries.Add(new Entry { Target = target, Layout = ElementLayout.Capture(target) });

            Applied = layout;
        }

        public bool IsSaved(ScreenLayout layout) => Entries(layout).Count > 0;

        internal int SavedCount(ScreenLayout layout) => Entries(layout).Count;

        /// <summary>This object and everything under it, down to a window part with two layouts of its own.</summary>
        internal IEnumerable<RectTransform> Targets()
        {
            foreach (RectTransform target in GetComponentsInChildren<RectTransform>(true))
            {
                if (target.GetComponentInParent<OrientationLayout>(true) == this)
                    yield return target;
            }
        }

        private List<Entry> Entries(ScreenLayout layout) =>
            layout == ScreenLayout.Portrait ? _portrait : _landscape;

        private static void SetActive(GameObject[] objects, bool isActive)
        {
            foreach (GameObject item in objects)
            {
                if (item != null)
                    item.SetActive(isActive);
            }
        }
    }
}
