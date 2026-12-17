using System;
using System.Collections.Generic;
using System.Reflection;

namespace Game.TutorialSystem
{
    /// <summary>
    /// Reflection helper backing the Odin <c>[TypeFilter]</c> dropdowns used by the polymorphic
    /// <see cref="TutorialAction"/> / <see cref="TutorialTask"/> / <see cref="TutorialStepBase"/> lists.
    /// </summary>
    internal static class TutorialTypeUtility
    {
        /// <summary>Returns every non-abstract, non-generic type in the current app domain assignable to <typeparamref name="TBase"/>.</summary>
        public static List<Type> GetConcreteSubTypes<TBase>()
        {
            var baseType = typeof(TBase);
            var result = new List<Type>();

            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try
                {
                    types = assembly.GetTypes();
                }
                catch (ReflectionTypeLoadException e)
                {
                    // A plugin assembly that fails to fully load must not take the whole dropdown down with it —
                    // keep whatever types did resolve and skip the rest.
                    types = Array.FindAll(e.Types, t => t != null);
                }

                foreach (var type in types)
                {
                    if (type.IsAbstract || type.IsInterface || type.IsGenericTypeDefinition)
                        continue;

                    if (baseType.IsAssignableFrom(type))
                        result.Add(type);
                }
            }

            result.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.Ordinal));
            return result;
        }
    }
}
