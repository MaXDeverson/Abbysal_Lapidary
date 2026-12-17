using System;
using System.Security.Cryptography;
using Obfuz.Settings;
using Obfuz.Unity;
using UnityEditor;
using UnityEngine;

namespace Game.Obfuscation
{
    /// <summary>
    /// Gives a game made from the template its own obfuscation keys and turns the obfuscation on. The template itself
    /// has Obfuz's public defaults and the obfuscation off, so that no two games share their keys.
    /// </summary>
    internal static class ObfuscationKeysMenu
    {
        [MenuItem("Tools/Obfuscation/Create Keys")]
        private static void CreateKeys()
        {
            ObfuzSettings settings = ObfuzSettings.Instance;
            if (!ObfuscationPreflight.HasDefaultKeys(settings))
            {
                EditorUtility.DisplayDialog("Obfuscation keys", "This game already has its own keys.", "OK");
                return;
            }

            settings.secretSettings.defaultStaticSecretKey = RandomKey();
            settings.secretSettings.defaultDynamicSecretKey = RandomKey();
            settings.secretSettings.randomSeed = RandomSeed();
            settings.encryptionVMSettings.codeGenerationSecretKey = RandomKey();
            settings.buildPipelineSettings.enable = true;
            ObfuzSettings.Save();

            // The key file first: generating the VM recompiles the scripts.
            ObfuzMenu.SaveSecretFile();
            ObfuzMenu.GenerateEncryptionVM();

            Debug.Log("[Obfuscation] The game has its own keys and the obfuscation is on. Commit ProjectSettings/Obfuz.asset, " +
                      $"{settings.secretSettings.staticSecretKeyOutputPath} and {settings.encryptionVMSettings.codeOutputPath}.");
        }

        private static string RandomKey() => Convert.ToBase64String(RandomBytes(24));

        private static int RandomSeed() => BitConverter.ToInt32(RandomBytes(4), 0) & int.MaxValue;

        private static byte[] RandomBytes(int count)
        {
            var bytes = new byte[count];
            using (var random = new RNGCryptoServiceProvider())
                random.GetBytes(bytes);
            return bytes;
        }
    }
}
