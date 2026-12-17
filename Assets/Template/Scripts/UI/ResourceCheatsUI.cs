using Game.Cheating;
using Game.GameResources;
using UnityEngine;
using Zenject;

/// <summary>
/// The admin rows of the settings window that add and take away the player's resources: one
/// <see cref="ResourceCheatRow"/> per resource of the config, in its order, copied from the template next to it. Seen
/// only in the admin mode — the <c>CheatingContentActivator</c> of the window switches this object — and a click while
/// the mode is off is refused anyway.
/// </summary>
public class ResourceCheatsUI : MonoBehaviour
{
    [Tooltip("Copied once per resource into its own parent. Keep it inactive.")]
    [SerializeField] private ResourceCheatRow _rowTemplate;

    [Tooltip("What the amount field of every row starts with.")]
    [SerializeField, Min(0f)] private float _defaultStep = 100f;

    private bool _isInited;

    // The rows are made on injection, not on Start: Start would come a frame after the window opens, and the window
    // would show without them for that frame.
    [Inject]
    private void Construct(IGameResources resources, ICheatingService cheatingService)
    {
        if (_isInited)
            return;

        _isInited = true;
        _rowTemplate.gameObject.SetActive(false);

        foreach (GameResource resource in resources.All)
        {
            ResourceCheatRow row = Instantiate(_rowTemplate, _rowTemplate.transform.parent);
            row.name = resource.Id + "Row";
            row.Init(resource, cheatingService, _defaultStep);
            row.gameObject.SetActive(true);
        }
    }

    private void Start()
    {
        if (!_isInited)
            Debug.LogError($"[ResourceCheatsUI] {name} was not injected, so it shows no resources. " +
                           "Put it in a scene with a SceneContext.", this);
    }
}
