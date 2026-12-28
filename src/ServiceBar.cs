using System;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using Kingmaker;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UI.MVVM._VM.ServiceWindows;
using Kingmaker.UI.MVVM._VM.ServiceWindows.Menu;
using UnityEngine;
using UnityModManagerNet;

namespace WotRServiceBar
{
    public sealed class Settings : UnityModManager.ModSettings
    {
        public bool Emblems = true;
        public List<string> Order = new List<string>();
        public override void Save(UnityModManager.ModEntry entry) => Save(this,entry);
    }

    public static class Main
    {
        internal static Settings Config;
        internal static bool Ready { get; private set; }
        internal static UnityModManager.ModEntry Entry;
        internal static void Error(Exception ex)
        {
            if(Entry==null) throw new InvalidOperationException("Service Bar not initialized",ex);
            Entry.Logger.Error(ex.ToString());
        }
        public static bool Load(UnityModManager.ModEntry entry)
        {
            Entry = entry;
            Config = UnityModManager.ModSettings.Load<Settings>(entry) ?? new Settings();
            if (Config.Order == null) Config.Order = new List<string>();
            var harmony = new Harmony(entry.Info.Id);
            try
            {
                harmony.PatchAll(typeof(Main).Assembly);
                entry.OnSaveGUI = e => Config.Save(e);
                entry.Logger.Log("Service Bar 0.2.0 ready (PC).");
                Ready=true;
                return true;
            }
            catch(Exception ex)
            {
                harmony.UnpatchAll(entry.Info.Id);
                Error(ex);
                return false;
            }
        }
    }

    public sealed class Page
    {
        public RectTransform Root { get; internal set; }
        public NativeUI UI { get; internal set; }
        public UnitEntityData Unit => Game.Instance?.SelectionCharacter?.SelectedUnit?.Value.Value;
        public Action Refresh { get; set; }
        public Action Closed { get; set; }
    }

    internal sealed class Module
    {
        internal string Key, Button, Content;
        internal int Type, Order;
        internal Func<Sprite> Emblem;
        internal Func<string> Title;
        internal Action<Page> Build;
        internal Func<bool> Enabled;
        internal Module ForMenu(int id)
        {
            var copy=(Module)MemberwiseClone();
            copy.Type=id;
            return copy;
        }
        internal int Rank
        {
            get
            {
                var index = Main.Config.Order.IndexOf(Key);
                return index < 0 ? int.MaxValue : index;
            }
        }
    }

    public static class ServiceBar
    {
        private static readonly List<Module> Modules = new List<Module>();
        private static int nextType = 12000;
        internal static readonly Module OldSpheres;
        static ServiceBar()
        {
            RegisterExisting("cotw.spheres",52,"Spheres","CotW_SpheresServicePage",20, () =>
                Type.GetType("CallOfTheWild.Wrath.Prototype.SphereCreation, CallOfTheWild.Wrath.Prototype")?
                    .GetField("iconBase",System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)?
                    .GetValue(null) as Sprite);
            OldSpheres=Find(52).ForMenu(51);
            RegisterExisting("dce.mech",51,"DCE_MechAugmentTab","DCE_MechAugmentWindowPCView",30,() =>
                Type.GetType("DCE.Core.IconLoader, DCE")?.GetMethod("Load",new[]{typeof(string),typeof(string)})?
                    .Invoke(null,new object[]{"implant_system",null}) as Sprite);
        }

        // Register once on the Unity thread, before opening the menu. Keys, not numbers, are persistent.
        public static void Register(string key, Func<string> title, Action<Page> build, int order=100, Func<Sprite> emblem=null)
        {
            RegisterPage(key,title,build,order,emblem,null,false);
        }

        // The signature is intentionally limited to BCL and Unity types. Optional providers
        // may bind it at runtime without referencing this assembly in their metadata.
        public static Action RegisterHosted(string key, Func<string> title, Func<bool> enabled,
            Action<RectTransform> refresh, Action<RectTransform> close, int order, Func<Sprite> emblem)
        {
            if(!Main.Ready) return null;
            if(refresh==null) throw new ArgumentNullException(nameof(refresh));
            var module=RegisterPage(key,title,page=>
            {
                page.Refresh=()=>refresh(page.Root);
                page.Closed=()=>close?.Invoke(page.Root);
            },order,emblem,enabled,true);
            return ()=>Binding.Request(module,null);
        }

        private static Module RegisterPage(string key, Func<string> title, Action<Page> build, int order,
            Func<Sprite> emblem, Func<bool> enabled, bool hosted)
        {
            var prior=Modules.Find(m=>m.Key==key);
            bool upgrade=hosted && key=="dce.mech" && prior!=null && prior.Type==51 &&
                prior.Build==null && prior.Button=="DCE_MechAugmentTab";
            if(!upgrade) CheckKey(key);
            if (title == null || build == null) throw new ArgumentNullException(title == null ? nameof(title) : nameof(build));
            while (Find(nextType) != null) ++nextType;
            int type = nextType++;
            var page=new Module { Key=key, Title=title, Build=build, Type=type, Order=order,
                Enabled=enabled, Emblem=emblem, Button="WSB_Tab_"+type };
            if(upgrade) Modules[Modules.IndexOf(prior)]=page;
            else Modules.Add(page);
            return page;
        }

        public static void RegisterExisting(string key, int windowType, string buttonName, string contentName,
            int order=100, Func<Sprite> emblem=null)
        {
            CheckKey(key);
            if (windowType <= 9 || windowType == 50 || Find(windowType) != null ||
                string.IsNullOrWhiteSpace(buttonName) || string.IsNullOrWhiteSpace(contentName) ||
                Modules.Any(m=>m.Button==buttonName || m.Content==contentName) ||
                Routing.Native.Any(x=>x.Value==buttonName && x.Key!=windowType))
                throw new ArgumentException("Invalid or duplicate window, button or content");
            Modules.Add(new Module { Key=key, Type=windowType, Button=buttonName, Content=contentName,
                Order=order, Emblem=emblem });
        }

        public static bool Open(string key, ServiceWindowsVM windows)
        {
            var mod = Modules.FirstOrDefault(m=>m.Key==key);
            if (mod==null || windows==null || mod.Build==null) return false;
            return Binding.Request(mod,windows);
        }

        private static void CheckKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key) || !key.Contains(".") || key==Visual.Key || Modules.Any(m=>m.Key==key))
                throw new ArgumentException("Expected a unique mod.page key", nameof(key));
        }

        internal static Module Find(int id) => Modules.Find(m=>m.Type==id);
        internal static IEnumerable<int> Reserved => Modules.Select(m=>m.Type);
        internal static IEnumerable<Module> Pages => Modules.Where(m=>m.Build!=null);
        internal static readonly Module Visual = new Module { Key="va2.visual",Type=50,Button="Map(Clone)",Order=10 };
    }
}
