using System;
using Game.SaveSystem;
using UnityEngine;

/// <summary>
/// Where the game's saves live, picked at boot (<see cref="BootInitialize"/>, the first of the boot services): the files
/// of the device. Every save is encrypted once the game has its <see cref="SaveEncryptionSecret"/>.
/// </summary>
/// <remarks>
/// Before the pick nothing can be read or written, and trying throws: a service that does is started too early, and
/// reading it from the wrong place, or writing over a save not read yet, would start the player over. A platform whose
/// saves live elsewhere (a web portal's data module, a cloud save) picks its storage here, once GameBoot has waited for
/// it.
/// </remarks>
public sealed class GameSaveStorage : IDataStorage, IBootStrapService
{
    private IDataStorage _storage;

    public void BootInitialize()
    {
        if (_storage == null)
            _storage = Create();
    }

    public void Save(string key, byte[] data) => Storage.Save(key, data);

    public byte[] Load(string key) => Storage.Load(key);

    public void Delete(string key) => Storage.Delete(key);

    private IDataStorage Storage => _storage ?? throw new InvalidOperationException(
        "[GameSaveStorage] A save is used before the boot has picked where the saves live: read and write it in " +
        "IBootStrapService.BootInitialize or later.");

    private static IDataStorage Create()
    {
        // A new game from the template has no secret yet. Its plain saves are encrypted once it gets one.
        if (!SaveEncryptionSecret.IsSet)
            return new FileStorage(Application.persistentDataPath);

        // The plain saves of the versions before are still read, each once: it is encrypted on the spot, and a plain
        // file under its key is refused after that. In the editor plain saves are always read, so a save can be edited
        // by hand (Tools → Saves → Decrypt shows them as JSON).
        return new EncryptedStorage(
            new FileStorage(Application.persistentDataPath),
            new SaveCipher(SaveEncryptionSecret.Bytes()),
#if UNITY_EDITOR
            new OpenPlainSaveGate());
#else
            new PlayerPrefsPlainSaveGate());
#endif
    }
}
