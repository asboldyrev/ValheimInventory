using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ValheimInventory
{
    // Recipe names are already localized by the native game. Match every
    // whitespace-delimited term, regardless of case or combining accents.
    internal static class CraftSearchText
    {
        internal static string Fold(string value)
        {
            if(string.IsNullOrEmpty(value))return "";
            string decomposed;
            try { decomposed=value.Normalize(NormalizationForm.FormD); }
            catch(ArgumentException) { decomposed=value; }
            var b=new StringBuilder(decomposed.Length);
            foreach(char c in decomposed)
            {
                var category=CharUnicodeInfo.GetUnicodeCategory(c);
                if(category!=UnicodeCategory.NonSpacingMark && category!=UnicodeCategory.SpacingCombiningMark &&
                    category!=UnicodeCategory.EnclosingMark)b.Append(char.ToUpperInvariant(c));
            }
            return b.ToString();
        }
        internal static string[] Terms(string query)=>Fold(query).Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
        internal static bool Matches(string name,string[] terms)
        {
            if(terms==null || terms.Length==0)return true;
            var folded=Fold(name);
            foreach(var term in terms)
                if(folded.IndexOf(term,StringComparison.Ordinal)<0)return false;
            return true;
        }
        internal static bool Same(string[] a,string[] b)
        {
            if(a.Length!=b.Length)return false;
            for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return false;
            return true;
        }
        internal static List<T> Filter<T>(List<T> source,string[] terms,Func<T,string> localizedName)
        {
            if(source==null || terms.Length==0)return source;
            var result=new List<T>(source.Count);
            foreach(var entry in source)
            {
                string name=localizedName(entry);
                // Unknown metadata must not silently remove modded recipes.
                if(string.IsNullOrEmpty(name) || Matches(name,terms))result.Add(entry);
            }
            return result;
        }
    }
}
