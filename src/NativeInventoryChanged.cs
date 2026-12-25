using System;
using System.Reflection;

namespace ValheimInventory
{
    internal sealed class NativeInventoryChanged
    {
        private readonly MethodInfo method;
        private readonly object[] arguments;
        internal string Signature => method.ToString();

        private NativeInventoryChanged(MethodInfo method, object[] arguments)
        { this.method = method; this.arguments = arguments; }

        internal static NativeInventoryChanged Resolve(Type type)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var method = type.GetMethod("Changed", flags, null, new[] { typeof(bool), typeof(bool) }, null);
            if (method != null && method.ReturnType == typeof(void))
            {
                var parameters = method.GetParameters();
                // Use the actual game's optional defaults, not reference assembly guesses.
                if (parameters[0].DefaultValue is bool first && parameters[1].DefaultValue is bool second)
                    return new NativeInventoryChanged(method, new object[] { first, second });
            }
            method = type.GetMethod("Changed", flags, null, Type.EmptyTypes, null);
            return method != null && method.ReturnType == typeof(void)
                ? new NativeInventoryChanged(method, Array.Empty<object>())
                : null;
        }

        internal void Notify(object inventory) => method.Invoke(inventory, arguments);
    }
}
