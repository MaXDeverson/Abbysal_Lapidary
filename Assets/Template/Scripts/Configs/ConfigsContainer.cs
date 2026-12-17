using Game.GameResources;
using UnityEngine;

/// <summary>
/// Holds the game's config assets so the installer can bind them; add a field here for every new config.
/// </summary>
public class ConfigsContainer : MonoBehaviour
{
    [SerializeField] private GameResourcesConfig _gameResources;

    public GameResourcesConfig GameResources => _gameResources;
}
