using System;
using System.Linq;
using System.Reflection;

namespace ValheimInventory
{
    // Match the actual game callback shapes, independent of parameter names or
    // publicized reference assemblies. Also accept the older no-ItemData shape.
    internal static class DragCallbackSignature
    {
        internal static int PositionIndex(ParameterInfo[] p, Type grid, Type item, Type position)
        {
            if (p.Length < 2 || p[0].ParameterType != grid) return -1;
            int index = p[1].ParameterType == position ? 1 :
                p.Length >= 3 && p[1].ParameterType == item && p[2].ParameterType == position ? 2 : -1;
            if (index < 0 || p.Count(a => a.ParameterType == position) != 1) return -1;
            return index;
        }

        internal static bool OptionalTail(ParameterInfo[] p, int start)
        {
            return p.Skip(start).All(a => a.HasDefaultValue && a.DefaultValue != DBNull.Value && a.DefaultValue != Missing.Value);
        }

        internal static int RightClickArity(ParameterInfo[] p, Type grid, Type item, Type position)
        {
            if (p.Length < 2 || p[0].ParameterType != grid || p[1].ParameterType != item) return -1;
            int count = p.Length >= 3 && p[2].ParameterType == position ? 3 : 2;
            return OptionalTail(p, count) ? count : -1;
        }

        internal static object[] RightClickArguments(MethodInfo method, Type positionType, object grid, object item, object position)
        {
            var p = method.GetParameters();
            int count = RightClickArity(p, p[0].ParameterType, p[1].ParameterType, positionType);
            if (count < 0) throw new ArgumentException("Unsupported native right-click signature.");
            var args = new object[p.Length];
            args[0] = grid;
            args[1] = item;
            if (count == 3) args[2] = position;
            for (int i = count; i < p.Length; i++) args[i] = p[i].DefaultValue;
            return args;
        }
    }
}
