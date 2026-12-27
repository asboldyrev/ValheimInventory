using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ValheimInventory
{
    // Coordinates are independent of grid width, item identity, and save data.
    // Dormant coordinates are retained when rows/sidebar/settings change.
    internal static class SlotLockPolicy
    {
        internal static HashSet<int> Decode(string raw)
        {
            var result=new HashSet<int>();
            foreach(string token in (raw??"").Split(';'))
            {
                var parts=token.Split(',');
                if(parts.Length==2 && int.TryParse(parts[0],NumberStyles.Integer,CultureInfo.InvariantCulture,out int x) &&
                    int.TryParse(parts[1],NumberStyles.Integer,CultureInfo.InvariantCulture,out int y) &&
                    x>=0 && x<32 && y>=0 && y<32) result.Add(y*32+x);
            }
            return result;
        }

        internal static string Encode(IEnumerable<int> keys)
            => string.Join(";",(keys??Enumerable.Empty<int>()).Where(k=>k>=0 && k<1024).Distinct().OrderBy(k=>k)
                .Select(k=>(k%32).ToString(CultureInfo.InvariantCulture)+","+(k/32).ToString(CultureInfo.InvariantCulture)));

        internal static bool Eligible(SlotLayout layout,int x,int y,bool showEquipment)
            => layout.Contains(x,y) && (!showEquipment || y*layout.Width+x<layout.RegularCapacity);

        internal static int[] ActiveCells(string raw,SlotLayout layout,bool enabled,bool showEquipment)
        {
            if(!enabled) return new int[0];
            return Decode(raw).Where(k=>Eligible(layout,k%32,k/32,showEquipment))
                .Select(k=>(k/32)*layout.Width+k%32).OrderBy(k=>k).ToArray();
        }

        internal static string Toggle(string raw,SlotLayout layout,int x,int y,bool enabled,bool showEquipment)
        {
            if(!enabled || !Eligible(layout,x,y,showEquipment)) return raw;
            var keys=Decode(raw);
            int key=y*32+x;
            if(!keys.Remove(key)) keys.Add(key);
            return Encode(keys);
        }
    }
}
