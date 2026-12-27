using System;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Kingmaker.UI.FullScreenUITypes;
using Kingmaker.UI.MVVM._PCView.ServiceWindows.Menu;
using Kingmaker.UI.MVVM._VM.ServiceWindows;
using Kingmaker.UI.MVVM._VM.ServiceWindows.Menu;
using Owlcat.Runtime.UI.SelectionGroup;
using UnityEngine;
using Tab = Kingmaker.UI.MVVM._PCView.ServiceWindows.Menu.ServiceWindowsMenuEntityPCView;
using Item = Kingmaker.UI.MVVM._VM.ServiceWindows.Menu.ServiceWindowsMenuEntityVM;
using Selector = Kingmaker.UI.MVVM._PCView.ServiceWindows.Menu.ServiceWindowMenuSelectorPCView;

namespace WotRServiceBar
{
    [HarmonyPatch]
    internal static class Binding
    {
        static readonly ConditionalWeakTable<ServiceWindowsMenuVM,Bar> Bars = new ConditionalWeakTable<ServiceWindowsMenuVM,Bar>();
        static readonly ConditionalWeakTable<Item,Module> Created = new ConditionalWeakTable<Item,Module>();
        static readonly System.Reflection.MethodInfo Add = AccessTools.Method(typeof(ServiceWindowsMenuVM),"AddDisposable",new[]{typeof(IDisposable)});

        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        [HarmonyPatch(typeof(ServiceWindowsMenuVM),"CreateEntities")]
        static void RegisterPages(ServiceWindowsMenuVM __instance, List<Item> ___m_EntitiesList)
        {
            foreach(var page in ServiceBar.Pages)
            {
                try
                {
                    var ids = ___m_EntitiesList.Select(e=>(int)e.ServiceWindowsType).ToList();
                    if (ids.Contains(page.Type))
                    {
                        Main.Entry.Logger.Warning("Window ID already in use: "+page.Key);
                        continue;
                    }
                    var item = new Item((ServiceWindowsType)page.Type);
                    Add.Invoke(__instance,new object[]{item});
                    Created.Add(item,page);
                    ___m_EntitiesList.Insert(Routing.InsertBeforeVisual(ids),item);
                }
                catch(Exception ex) { Main.Error(ex); }
            }
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Tab),"BindViewImplementation")]
        static void Title(Tab __instance, TMPro.TextMeshProUGUI ___m_Label)
        {
            if (__instance.GetViewModel() is Item item && Created.TryGetValue(item,out var page))
            {
                try { ___m_Label.text = page.Title() ?? page.Key; }
                catch(Exception ex) { ___m_Label.text = page.Key; Main.Error(ex); }
            }
        }

        // Let DCE update its original list first. The game consumes exactly one view per
        // visible entity, so omit LocalMap on the world map and keep VA2 last.
        [HarmonyPrefix, HarmonyPriority(Priority.Last), HarmonyAfter("DCE.MechServiceWindow.BindMenu")]
        [HarmonyPatch(typeof(Selector),"BindViewImplementation")]
        static void Align(Selector __instance, ref List<Tab> ___m_MenuEntities, out List<Tab> __state)
        {
            __state=null;
            try
            {
                if (!(__instance.GetViewModel() is SelectionGroupRadioVM<Item> group)) return;
                var top=__instance.transform;
                var items=group.EntitiesCollection.Where(e=>e.ServiceWindowsType!=ServiceWindowsType.Equipment &&
                    e.ServiceWindowsType!=ServiceWindowsType.SmartItem).ToArray();
                if (!items.Any(e=>ServiceBar.Find((int)e.ServiceWindowsType)!=null)) return;
                var views=___m_MenuEntities.Where(v=>v!=null).Distinct().ToList();
                var template=top.Find("Spellbook")?.GetComponent<Tab>();
                foreach(var item in items)
                {
                    var id=(int)item.ServiceWindowsType;
                    bool added=Created.TryGetValue(item,out var module);
                    string name=added ? module.Button : (id==50 ? "Map(Clone)" : ServiceBar.Find(id)?.Button);
                    if (name==null) continue;
                    var view=top.Find(name)?.GetComponent<Tab>();
                    if (added && view==null && template!=null)
                    {
                        view=UnityEngine.Object.Instantiate(template,top,false);
                        view.name=name;
                        view.gameObject.SetActive(false);
                        top.Find("Close")?.SetAsLastSibling();
                    }
                    if (view!=null && !views.Contains(view)) views.Add(view);
                }
                var plan=Routing.Order(items.Select(i=>(int)i.ServiceWindowsType).ToArray(),
                    views.Select(v=>v.name).ToArray(), id=>ServiceBar.Find(id)?.Button);
                if (plan==null)
                {
                    Main.Entry.Logger.Warning("Unrecognized selector. Keeping provider order.");
                    // Still supply any framework-created views at the matching indices.
                    for(int i=0;i<items.Length;i++)
                        if (Created.TryGetValue(items[i],out var p))
                        {
                            var v=views.Find(x=>x.name==p.Button);
                            if (v==null) return;
                            views.Remove(v);
                            views.Insert(Math.Min(i,views.Count),v);
                        }
                    if (views.Count<items.Length) return;
                }
                else
                {
                    var matched=plan.Select(i=>views[i]).ToList();
                    foreach(var other in views.Except(matched)) other.gameObject.SetActive(false);
                    views=matched;
                }
                __state=___m_MenuEntities;
                ___m_MenuEntities=views;
            }
            catch(Exception ex) { Main.Error(ex); }
        }

        [HarmonyFinalizer, HarmonyPatch(typeof(Selector),"BindViewImplementation")]
        static void RestoreList(ref List<Tab> ___m_MenuEntities,List<Tab> __state)
        {
            if (__state!=null) ___m_MenuEntities=__state;
        }

        // The parent binds after all selector postfixes (including DCE's VA2 layout).
        [HarmonyPostfix, HarmonyPatch(typeof(ServiceWindowMenuPCView),"BindViewImplementation")]
        static void Attach(ServiceWindowMenuPCView __instance)
        {
            if (!(__instance.GetViewModel() is ServiceWindowsMenuVM vm)) return;
            Bar bar=null;
            try
            {
                var top=__instance.transform.Find("Top") as RectTransform;
                if (top==null) return;
                bar=new Bar(top);
                if (!bar.Mount()) return;
                Bars.Add(vm,bar);
            }
            catch(Exception ex) { bar?.Dispose(); Main.Error(ex); }
        }

        [HarmonyPrefix, HarmonyPatch(typeof(ServiceWindowMenuPCView),"DestroyViewImplementation")]
        static void Detach(ServiceWindowMenuPCView __instance)
        {
            if (!(__instance.GetViewModel() is ServiceWindowsMenuVM vm) || !Bars.TryGetValue(vm,out var bar)) return;
            Bars.Remove(vm);
            try { bar.Dispose(); } catch(Exception ex) { Main.Error(ex); }
        }

        [HarmonyPostfix, HarmonyPriority(Priority.Last), HarmonyPatch(typeof(ServiceWindowsVM),"OnSelectWindow")]
        static void Selected(ServiceWindowsVM __instance)
        {
            var vm=__instance.ServiceWindowsMenuVM.Value;
            if (vm==null || !Bars.TryGetValue(vm,out var bar)) return;
            try { bar.Select((int)__instance.CurrentWindow); } catch(Exception ex) { Main.Error(ex); }
        }

        [HarmonyPrefix, HarmonyPatch(typeof(ServiceWindowsVM),"HideWindow")]
        static void Hide(ServiceWindowsVM __instance)
        {
            var vm=__instance.ServiceWindowsMenuVM.Value;
            if (vm!=null && Bars.TryGetValue(vm,out var bar)) bar.HidePage();
        }

        [HarmonyPostfix,HarmonyPatch(typeof(ServiceWindowsMenuVM),"OnUnitChanged")]
        static void Unit(ServiceWindowsMenuVM __instance)
        {
            if (Bars.TryGetValue(__instance,out var bar)) bar.Refresh();
        }

        [HarmonyPostfix,HarmonyPatch(typeof(ServiceWindowsVM),"GetFullScreenUIType")]
        static void Screen(ServiceWindowsType type, ref FullScreenUIType __result)
        {
            if (ServiceBar.Find((int)type)?.Build!=null && __result==FullScreenUIType.Unknown)
                __result=FullScreenUIType.SpellBook;
        }

        internal static Module Resolve(Tab tab)
        {
            if (!(tab.GetViewModel() is Item item)) return null;
            if (Created.TryGetValue(item,out var custom)) return custom;
            int id=(int)item.ServiceWindowsType;
            var mod=id==50 ? ServiceBar.Visual : ServiceBar.Find(id);
            return mod?.Build==null && mod?.Button==tab.name ? mod : null;
        }
    }
}
