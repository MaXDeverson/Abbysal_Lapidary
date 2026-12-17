using System.Runtime.CompilerServices;

// The tests fill the config through internal hooks instead of SerializedObject.
[assembly: InternalsVisibleTo("Game.GameResources.Tests")]
