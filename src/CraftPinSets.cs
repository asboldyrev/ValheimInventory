using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ValheimInventory
{
    // Saved definitions never share mutable Pin instances with active progress.
    // Stable IDs allow a set to be renamed without changing its identity.
    internal sealed class CraftPinSets
    {
        internal const int MaxNameLength=64;
        private static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
        internal enum NameResult { Valid, Empty, Invalid, Duplicate }
        internal sealed class Entry
        {
            internal string Id {get;}
            internal string Name {get;}
            internal string Snapshot {get;}
            internal int Count {get;}
            internal Entry(string id,string name,string snapshot,int count)
            {Id=id;Name=name;Snapshot=snapshot;Count=count;}
        }
        private readonly List<Entry> sets=new List<Entry>();
        internal IReadOnlyList<Entry> Items=>sets;
        internal Entry Find(string id)=>sets.Find(s=>s.Id==id);
        private static NameResult Validate(string name,IEnumerable<Entry> entries,string exceptId)
        {
            name=(name??"").Trim();
            if(name.Length==0)return NameResult.Empty;
            if(name.Length>MaxNameLength||name.Any(char.IsControl))return NameResult.Invalid;
            try{Utf8.GetByteCount(name);}catch(EncoderFallbackException){return NameResult.Invalid;}
            return entries.Any(s=>s.Id!=exceptId&&string.Equals(s.Name,name,StringComparison.OrdinalIgnoreCase))
                ?NameResult.Duplicate:NameResult.Valid;
        }
        internal NameResult CheckName(string name,string exceptId=null)=>Validate(name,sets,exceptId);
        private static bool Snapshot(string value,out CraftPins pins)
        {
            pins=new CraftPins();return pins.Restore(value)&&pins.Items.Count>0;
        }
        internal bool Create(string name,string snapshot)
        {
            if(CheckName(name)!=NameResult.Valid||!Snapshot(snapshot,out var pins))return false;
            sets.Add(new Entry(Guid.NewGuid().ToString("N"),name.Trim(),pins.Serialize(),pins.Items.Count));return true;
        }
        internal bool Rename(string id,string name)
        {
            var entry=Find(id);
            if(entry==null||CheckName(name,id)!=NameResult.Valid)return false;
            sets[sets.IndexOf(entry)]=new Entry(entry.Id,name.Trim(),entry.Snapshot,entry.Count);return true;
        }
        internal bool Remove(string id)
        {
            var entry=Find(id);return entry!=null&&sets.Remove(entry);
        }
        private static string Encode(string value)=>Convert.ToBase64String(Utf8.GetBytes(value));
        private static string Decode(string value)=>Utf8.GetString(Convert.FromBase64String(value));
        internal string Serialize()=>sets.Count==0?"":"v1|"+string.Join(",",sets.Select(s=>s.Id+":"+Encode(s.Name)+":"+Encode(s.Snapshot)));
        internal bool Restore(string value)
        {
            if(string.IsNullOrEmpty(value)){sets.Clear();return true;}
            if(!value.StartsWith("v1|",StringComparison.Ordinal))return false;
            var parsed=new List<Entry>();var seen=new HashSet<string>(StringComparer.Ordinal);
            try
            {
                foreach(var field in value.Substring(3).Split(','))
                {
                    var parts=field.Split(':');
                    if(parts.Length!=3||!Guid.TryParseExact(parts[0],"N",out var id))return false;
                    string key=id.ToString("N"),name=Decode(parts[1]),snapshot=Decode(parts[2]);
                    if(!seen.Add(key)||name!=name.Trim()||Validate(name,parsed,null)!=NameResult.Valid||!Snapshot(snapshot,out var pins))return false;
                    parsed.Add(new Entry(key,name,pins.Serialize(),pins.Items.Count));
                }
                sets.Clear();sets.AddRange(parsed);return true;
            }
            catch(Exception){return false;}
        }
    }
}
