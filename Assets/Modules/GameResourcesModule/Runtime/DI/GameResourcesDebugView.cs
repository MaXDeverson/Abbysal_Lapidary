using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
using Zenject;

namespace Game.GameResources
{
    /// <summary>
    /// The player's resources in the inspector, in Play mode: a table of the amounts and buttons to add, spend and
    /// reset. Put it on any object of a scene with a SceneContext; it does nothing in a build but show nothing.
    /// </summary>
    public sealed class GameResourcesDebugView : MonoBehaviour
    {
        [ShowInInspector, HideInEditorMode]
        [TableList(IsReadOnly = true, AlwaysExpanded = true), LabelText("Resources")]
        private IReadOnlyList<GameResource> Resources => _resources?.All;

        [InfoBox("The resources show up in Play mode.")]
        [ShowInInspector, HideInPlayMode, HideLabel, DisplayAsString]
        private string Hint => string.Empty;

        private IGameResources _resources;

        [Inject]
        private void Construct(IGameResources resources)
        {
            _resources = resources;
        }

        [HideInEditorMode, ButtonGroup("Amount"), Button]
        private void Add(GameResourceId id, double amount = 100)
        {
            _resources.Add(id, amount);
        }

        [HideInEditorMode, ButtonGroup("Amount"), Button]
        private void Spend(GameResourceId id, double amount = 100)
        {
            if (!_resources.TrySpend(id, amount))
                Debug.Log($"[GameResources] Not enough {id}: {_resources.GetAmount(id)} < {amount}.", this);
        }

        [HideInEditorMode, ButtonGroup("Save"), Button]
        private void SaveNow()
        {
            _resources.Save();
        }

        [HideInEditorMode, ButtonGroup("Save"), Button, GUIColor(1f, 0.6f, 0.6f)]
        private void ResetAll()
        {
            _resources.ResetAll();
        }
    }
}
