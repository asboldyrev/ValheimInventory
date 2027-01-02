using System;
using System.Collections.Generic;

namespace ValheimInventory
{
    // One entry per native ingredient identity; output quantity is converted
    // to operations before material totals are calculated.
    internal sealed class CraftMaterialTotals
    {
        private readonly Dictionary<string,long> required=new Dictionary<string,long>(StringComparer.Ordinal);
        internal IReadOnlyDictionary<string,long> Required=>required;
        internal void Add(string identity,int perOperation,int operations)
        {
            if(string.IsNullOrEmpty(identity)||perOperation<=0||operations<=0)return;
            required.TryGetValue(identity,out long existing);
            long addition=(long)perOperation*operations;
            required[identity]=existing>long.MaxValue-addition?long.MaxValue:existing+addition;
        }
        internal static long Missing(long required,long available)
            =>Math.Max(0,required-Math.Min(required,Math.Max(0,available)));
    }
    internal static class CraftDeliveryPolicy
    {
        // Count actual output once, irrespective of recipe batch size, Shift
        // multiplier or extra output. The net increase is a fallback for
        // direct stack changes; do not add it to observed AddItem deliveries.
        internal static long DeliveredQuantity(long delivered,long before,long after,bool normalReturn,bool creation)
            =>creation&&normalReturn?Math.Max(Math.Max(0,delivered),Math.Max(0,after-Math.Max(0,before))):0;
    }
}
