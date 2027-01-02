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
    internal static class UpgradeDeliveryPolicy
    {
        // A successful upgrade either changes the selected instance in place
        // or consumes it and delivers a replacement of higher quality.
        // Never advance because an upgraded item already existed.
        internal static int ConfirmedQuality(int from,int max,bool normalReturn,bool sourceStillPresent,int sourceQuality,
            IReadOnlyDictionary<int,long> before,IReadOnlyDictionary<int,long> after)
        {
            if(!normalReturn||from<1||max<=from)return 0;
            if(sourceStillPresent)return sourceQuality>from&&sourceQuality<=max?sourceQuality:0;
            if(before==null||after==null)return 0;
            before.TryGetValue(from,out long sourceBefore);after.TryGetValue(from,out long sourceAfter);
            if(sourceBefore<=sourceAfter)return 0;
            int confirmed=0;
            foreach(var pair in after)
            {
                if(pair.Key<=from||pair.Key>max)continue;
                before.TryGetValue(pair.Key,out long old);
                if(pair.Value<=old)continue;
                if(confirmed!=0)return 0; // Ambiguous replacement, fail closed.
                confirmed=pair.Key;
            }
            return confirmed;
        }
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
