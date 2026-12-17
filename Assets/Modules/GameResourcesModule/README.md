# Game Resources Module

The registry of the game's resources (coins, gems, water…) and the player's amounts of them: counting,
adding, spending, saving. Every resource is an entry in one config; the amounts are reached through Zenject as
`IGameResources` and saved through the `SaveSystem` module by themselves.

Assembly `Game.GameResources`: needs `Game.SaveSystem`, Zenject and Odin Inspector. No game code.

---

## How it works

```
 GameResourcesConfig (asset)          GameResourcesService : IGameResources        SaveManager
 ├─ GameResourceDefinition  ───────►  ├─ GameResource "Coins"  (amount, events)  ◄──► GameResourcesData
 │  id, name, Int/Float, icon,  build ├─ GameResource "Water"                         "game_resources_data"
 │  prefab, start amount, max         └─ Changed, Has / Add / TrySpend / Set
 └─ "Generate ids" ──► GameResourceIds.cs        ▲ IsDirty
                                                 └─ GameResourcesAutoSave (LateTick, focus lost, quit)
```

* **The id is a string, not an enum.** The save stores it, so adding, removing or reordering resources never shifts the
  others (an enum is saved as a number — reordering it swaps everybody's coins and gems), and a new resource needs no
  change to the module. What an enum gives — no typos, autocompletion — comes from `GameResourceIds`, the constants
  the config's **Generate ids** button writes. In the inspector a `GameResourceId` field is a dropdown of the config's
  ids.
* **Int or Float per resource.** All amounts are `double` (whole numbers stay exact up to 2⁵³); an `Int` resource rounds
  every amount passed in to whole units, so it never holds 2.5 coins.
* **Never below 0, never above Max.** `TrySpend` takes the amount only if all of it is there; `Add` past the max keeps
  the max and returns how much was really added. A negative `Add` throws — spend with `TrySpend`.
* **Prices are paid whole.** `TrySpend(cost)` with several resources pays all of them or none; the same resource may be
  in a price twice, its parts are summed.
* **An unknown id throws** `KeyNotFoundException`: a typo is a bug. `TryGet` is there for ids that may be missing.
* **Saving.** A change only marks the data dirty. `GameResourcesAutoSave` writes it at most once per
  `Auto Save Interval` (1 s) and at once when the game loses focus or quits. `Save()` writes now.
  Amounts of resources that are no longer in the config are kept in the save and come back with them.

## Using it

### Registering a resource

1. Open `Assets/Resources/Configs/GameResourcesConfig.asset`, add an entry: id (`Apples`), name, `Int` or `Float`,
   icon, prefab, start amount, max.
2. Press **Code generation → Generate ids**: `Assets/Gameplay/Scripts/GameResources/GameResourceIds.cs` gets
   `GameResourceIds.Apples`.

Never rename an id that has shipped: it is the key of the players' amounts.

### In code

```csharp
public class AppleSeller
{
    private readonly IGameResources _resources;

    public AppleSeller(IGameResources resources) => _resources = resources;   // or [Inject] on a MonoBehaviour

    public void Sell(int apples)
    {
        if (_resources.TrySpend(GameResourceIds.Apples, apples))
            _resources.Add(GameResourceIds.Coins, apples * 5);
    }
}

int coins = _resources.GetInt(GameResourceIds.Coins);
float water = _resources.GetFloat(GameResourceIds.Water);

GameResource coins = _resources.Get(GameResourceIds.Coins);   // keep it to read every frame or listen
coins.Changed += change => _label.text = change.Resource.Format();
_icon.sprite = coins.Definition.Icon;
Instantiate(coins.Definition.Prefab, position, Quaternion.identity);
```

### Prices and rewards in other configs

```csharp
[SerializeField] private List<GameResourceAmount> _cost;   // drawn as [dropdown of ids | amount] rows

if (_resources.TrySpend(_cost)) Upgrade();
```

### Debugging

Add `GameResourcesDebugView` to any object of a scene with a SceneContext: in Play mode it shows a table of the amounts
with icons and has Add / Spend / Save / Reset buttons.

## In the template

* `GameSaveKeys` registers `GameResourcesData` under `"game_resources_data"`.
* `BootInstaller` calls `GameResourcesInstaller.Install(Container, _configsContainer.GameResources)` after binding the
  `SaveManager`; the config sits in `ConfigsContainer` on the `ProjectContext` prefab.
* The saved amounts are put back in `BootInitialize` (`IBootStrapService` of the SaveSystem), not when the service is
  built: `GameBoot` calls it once the saves can be read. Until then every resource is at its initial amount.
* "Reset game" (`SettingsManager.RemoveSaves`) deletes the save file; the amounts in memory reset on the next start.
* In the admin mode the settings window has a row per resource to add and take away any amount (`ResourceCheatsUI`
  in `Assets/Template/Scripts/UI/`): new resources of the config get their row by themselves.

## Files

| File | What |
|---|---|
| `Runtime/Config/GameResourcesConfig.cs` | The registry asset, validation, id code generation |
| `Runtime/Config/GameResourceDefinition.cs` | One resource: id, name, Int/Float, icon, prefab, start, max |
| `Runtime/Config/GameResourceId.cs` | The id; a dropdown in the inspector, a string in code |
| `Runtime/Api/IGameResources.cs` | What the game injects |
| `Runtime/Api/GameResourceAmount.cs` · `GameResourceChange.cs` | A price or reward part · a change event |
| `Runtime/Core/GameResource.cs` | One resource's amount and its rules |
| `Runtime/Core/GameResourcesService.cs` | All resources, prices, load and save |
| `Runtime/Save/GameResourcesData.cs` | The save data |
| `Runtime/DI/GameResourcesInstaller.cs` · `GameResourcesAutoSave.cs` | Zenject bindings · when the save is written |
| `Runtime/DI/GameResourcesDebugView.cs` | Play-mode table and buttons |
| `Tests/` | EditMode tests (assembly `Game.GameResources.Tests`) |
