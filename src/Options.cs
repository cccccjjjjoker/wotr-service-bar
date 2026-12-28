using System;
using System.Collections.Generic;
using System.Linq;
using Kingmaker.Localization;
using Kingmaker.Localization.Shared;
using UnityEngine;
using UnityModManagerNet;

namespace WotRServiceBar
{
    public sealed class TabSetting
    {
        public string Key, Alias="";
        public bool Hidden;
    }

    public sealed class Settings : UnityModManager.ModSettings
    {
        public List<string> Order = new List<string>();
        public List<TabSetting> Tabs = new List<TabSetting>();
        public LayoutMode Layout;
        public int HeightPercent=92;
        public bool AlignToTabs;

        internal void Normalize()
        {
            Order=(Order ?? new List<string>()).Where(k=>!string.IsNullOrWhiteSpace(k)).Distinct().ToList();
            Tabs=(Tabs ?? new List<TabSetting>()).Where(t=>!string.IsNullOrWhiteSpace(t?.Key))
                .GroupBy(t=>t.Key).Select(g=>g.First()).ToList();
            HeightPercent=Math.Max(85,Math.Min(100,HeightPercent));
        }

        internal TabSetting Get(string key)
        {
            var tab=Tabs.Find(t=>t.Key==key);
            if(tab==null) Tabs.Add(tab=new TabSetting { Key=key });
            return tab;
        }

        public override void Save(UnityModManager.ModEntry entry) => Save(this,entry);
    }

    internal static class Options
    {
        // Keep only strings and order hints between menus, never views or callbacks from providers.
        static readonly Dictionary<string,(string title,int order)> known=new Dictionary<string,(string,int)>();
        internal static bool Chinese => LocalizationManager.CurrentLocale==Locale.zhCN;
        internal static event Action Changed;

        internal static void Remember(Module mod,string label)
        {
            known[mod.Key]=(Routing.Caption(mod.Key,label,null,Chinese),mod.Order);
        }

        internal static void Apply(UnityModManager.ModEntry entry)
        {
            Main.Config.Save(entry);
            Changed?.Invoke();
        }

        internal static void Draw(UnityModManager.ModEntry entry)
        {
            var c=Main.Config;
            bool zh=Chinese;
            GUILayout.Label(zh ? "第二排布局" : "Second row");
            c.Layout=(LayoutMode)GUILayout.SelectionGrid((int)c.Layout,zh ?
                new[]{"自动（≤3 居中悬挂 / ≥4 全宽均分）","始终全宽","始终居中悬挂"} :
                new[]{"Auto (1–3 centered, 4+ full width)","Always full width","Always centered"},1);
            c.AlignToTabs=GUILayout.SelectionGrid(c.AlignToTabs?1:0,zh ?
                new[]{"屏幕水平正中","对齐第一排页签区域中心"} :
                new[]{"Screen center","Center of first-row tabs"},2)==1;
            GUILayout.BeginHorizontal();
            GUILayout.Label((zh?"高度 ":"Height ")+c.HeightPercent+"%",GUILayout.Width(115));
            c.HeightPercent=Mathf.RoundToInt(GUILayout.HorizontalSlider(c.HeightPercent,85,100));
            GUILayout.EndHorizontal();
            GUILayout.Label(zh ? "首次打开服务窗口后列出页签。取消勾选可隐藏入口，别名留空可恢复原名。"
                : "Open the service window to discover tabs. Uncheck to hide a tab. Clear its alias to reset.");
            var keys=c.Order.Concat(known.OrderBy(p=>p.Value.order).ThenBy(p=>p.Key,StringComparer.Ordinal)
                .Select(p=>p.Key)).Concat(c.Tabs.Select(t=>t.Key)).Distinct().ToList();
            for(int i=0;i<keys.Count;i++)
            {
                var key=keys[i];
                var tab=c.Get(key);
                GUILayout.BeginHorizontal();
                tab.Hidden=!GUILayout.Toggle(!tab.Hidden,known.TryGetValue(key,out var k)?k.title:key,GUILayout.Width(190));
                tab.Alias=GUILayout.TextField(tab.Alias??"",48,GUILayout.MinWidth(140));
                if(GUILayout.Button(zh?"上移":"Up",GUILayout.Width(70)) && i>0)
                    Move(keys,i,i-1);
                if(GUILayout.Button(zh?"下移":"Down",GUILayout.Width(70)) && i+1<keys.Count)
                    Move(keys,i,i+1);
                GUILayout.EndHorizontal();
            }
            if(GUILayout.Button(zh?"应用并保存":"Apply and save")) Apply(entry);
        }

        static void Move(List<string> keys,int from,int to)
        {
            var ordered=keys.ToList();
            ordered.RemoveAt(from);
            ordered.Insert(to,keys[from]);
            Main.Config.Order=ordered;
        }
    }
}
