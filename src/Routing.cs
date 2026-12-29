using System;
using System.Collections.Generic;
using System.Linq;

namespace WotRServiceBar
{
    public enum LayoutMode { Auto, Full, Hanging }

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

        internal static bool Vanilla(int id) => id==2 || (id>=4 && id<=9);

        internal static int ReturnTarget(int last,Func<int,bool> available) =>
            Vanilla(last) && available(last) ? last : 2;

        internal static string Caption(string key,string original,string alias,bool chinese)
        {
            if(!string.IsNullOrWhiteSpace(alias)) return alias.Trim();
            if(chinese)
            {
                if(key=="va2.visual") return "外观调整";
                if(key=="dce.mech") return "义体改造";
                if(key=="cotw.spheres") return "魔域";
            }
            return string.IsNullOrWhiteSpace(original) ? key : original;
        }

        internal static bool TakeOver(int type,bool? bound) => type==50 && bound==true;

        internal readonly struct RowGeometry
        {
            internal readonly float Drop,Height,Extra;
            internal RowGeometry(float topHeight,int percent,float scale)
            {
                // y=540 at Top's upper edge. The native table starts at 546.25
                // and its lower rail ends 119 texture pixels (59.5 units) down.
                float painted=topHeight*(53.25f/68.5f);
                float seam=Math.Min(painted,2f/Math.Max(.01f,scale));
                Drop=painted-seam;
                Height=painted*percent/100f;
                Extra=Math.Max(0,Drop+Height-topHeight);
            }
        }

        // Top-origin pixel rows of UI_BackgroundTable. The 2px overlap lies
        // entirely inside the upper bevel, so it moves the whole row only.
        internal const float CropTop=36, CropEnd=119, LeatherTop=47, LeatherEnd=103;
        internal static float InkOffset(float height) =>
            height*(.5f-((LeatherTop+LeatherEnd)*.5f-CropTop)/(CropEnd-CropTop));

        internal static float HoverY(float height,float anchor,float pivot,float hoverHeight) =>
            InkOffset(height)+(.5f-anchor)*height+(pivot-.5f)*hoverHeight;

        internal static float Taper(float height) => Math.Max(24f,Math.Min(42f,.72f*height));
        internal static float WingInset(float width,float height) => Math.Min(Taper(height),width*.35f);

        // x from left and depth from top, in row-local coordinates.
        internal static bool Covers(bool hanging,float width,float height,float x,float depth)
        {
            if(height<=0 || depth<0 || depth>=height) return false;
            float inset=hanging ? WingInset(width,height)*depth/height : 0;
            return x>=inset && x<width-inset;
        }

        internal readonly struct Plan
        {
            internal readonly bool Hanging,Equal,Paging;
            internal readonly int Capacity,Inset;
            internal readonly float Width;
            internal float ArrowWidth => Math.Min(54,Hanging ? Math.Max(0,Inset-50) : Inset*.48f);
            internal Plan(float available,float native,int count,LayoutMode mode)
            {
                Hanging=mode==LayoutMode.Hanging || (mode==LayoutMode.Auto && count<=3);
                Equal=!Hanging && count>=4;
                // Keep room for the 30-unit overhang on either side of SelectedImage.
                // Hanging needs room for up to 42 units of taper plus the metal trim.
                int edge=Hanging ? Math.Min(60,Math.Max(0,(int)((available-1)/2))) :
                    Math.Min(60,(int)(available*.12f));
                float inner=Math.Max(1,available-2*edge);
                const int minimum=156;
                Paging=count>Math.Max(1,(int)(inner/minimum));
                Inset=edge+(Paging ? Math.Min(62,(int)(inner*.2f)) : 0);
                inner=Math.Max(1,available-2*Inset);
                Capacity=Math.Min(count,Math.Max(1,(int)(inner/minimum)));
                float share=inner/Math.Max(1,Capacity);
                Width=Equal ? share : Math.Min(native,share);
            }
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
