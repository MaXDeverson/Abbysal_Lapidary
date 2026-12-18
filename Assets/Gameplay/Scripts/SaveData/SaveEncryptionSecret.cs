using System;

/// <summary>
/// The secret every save is encrypted with (<see cref="Game.SaveSystem.SaveCipher"/>). Empty in the template: each game
/// makes its own once, with Tools → Saves → Create Encryption Secret, before its first release.
/// </summary>
/// <remarks>
/// Once the game is released NEVER change it: the saves of every player were encrypted with it, and with another one none
/// of them can be read — the game would start over. In code and not in an asset: Obfuz encrypts this string in the builds
/// (ConstEncrypt), while an asset's values stay readable with AssetStudio.
/// </remarks>
public static class SaveEncryptionSecret
{
    // 32 random bytes, base64. Written by Tools → Saves → Create Encryption Secret.
    private const string Value = "JqJwa1QgDhGv4K055J3CQhhOX88HLjwLXg+Xk7Opqdc=";

    /// <summary>False until the game has a secret of its own: its saves are plain JSON until then.</summary>
    public static bool IsSet => !string.IsNullOrEmpty(Value);

    public static byte[] Bytes()
    {
        if (!IsSet)
            throw new InvalidOperationException(
                "[SaveEncryptionSecret] The game has no secret yet: Tools → Saves → Create Encryption Secret.");

        return Convert.FromBase64String(Value);
    }
}
