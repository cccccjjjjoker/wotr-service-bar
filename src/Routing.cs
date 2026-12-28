using System;
using System.Collections.Generic;
using System.Linq;

namespace WotRServiceBar
{
    // The selector binds by index, including when LocalMap disappears on the world map.
    internal static class Routing
    {
        internal static readonly Dictionary<int,string> Native = new Dictionary<int,string> {
            {2,"Inventory"}, {4,"Character"}, {5,"Mythic"}, {6,"Spellbook"},
            {7,"Journal"}, {8,"Encyclopedia"}, {9,"Map"}, {50,"Map(Clone)"},
            {51,"DCE_MechAugmentTab"}, {52,"Spheres"}
        };

        internal static int Allocate(int preferred,IEnumerable<int> used,IEnumerable<int> reserved)
        {
            var occupied=new HashSet<int>(used);
            if(!occupied.Contains(preferred)) return preferred;
            occupied.UnionWith(reserved);
            int next=preferred+1;
            while(occupied.Contains(next)) ++next;
            return next;
        }

        internal static bool LegacySphere(int[] ids,string[] buttons) =>
            ids.Contains(51) && !ids.Contains(52) && buttons.Contains("Spheres") &&
            !buttons.Contains("DCE_MechAugmentTab");

        // Reserve named views before consuming any unknown third-party entries.
        internal static int[] Order(int[] ids, string[] names, Func<int,string> custom)
        {
            var result = Enumerable.Repeat(-1, ids.Length).ToArray();
            var taken = new bool[names.Length];
            var reserved = new HashSet<string>(Native.Values);
            for (int i=0; i<ids.Length; ++i)
            {
                var name = custom(ids[i]);
                if (name == null && !Native.TryGetValue(ids[i], out name)) continue;
                reserved.Add(name);
                int j = Array.IndexOf(names, name);
                if (j < 0 || taken[j]) return null;
                result[i] = j;
                taken[j] = true;
            }
            int k = 0;
            for (int i=0; i<result.Length; ++i)
            {
                if (result[i] >= 0) continue;
                while (k < names.Length && (taken[k] || reserved.Contains(names[k]))) ++k;
                if (k == names.Length) return null;
                result[i] = k++;
            }
            return result;
        }

        internal static int Capacity(float width, int count)
        {
            int slots = Math.Max(1, (int)((width - 152) / 186));
            return Math.Min(count, count <= slots ? slots : Math.Max(1, (int)((width - 248) / 186)));
        }
        internal static int InsertBeforeVisual(List<int> ids)
        {
            int pos = ids.IndexOf(50);
            return pos < 0 ? ids.Count : pos;
        }
        internal static float Inset(float height, float clearance, float rowBottom)
            => Math.Max(0, rowBottom + 10 - clearance) * Math.Max(1, height / Math.Max(1, height-clearance));
    }
}
