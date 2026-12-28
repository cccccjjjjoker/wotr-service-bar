using System;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Kingmaker.PubSubSystem;
using Kingmaker.UI;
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
        static readonly ConditionalWeakTable<ServiceWindowsMenuVM,List<Bar>> Bars =
            new ConditionalWeakTable<ServiceWindowsMenuVM,List<Bar>>();

        // Multiple scene views may be bound to a menu while a map is changing.
        // Only the visible owner may take over VA2 or open a hosted page.
        static Bar Current(ServiceWindowsMenuVM menu)
        {
            if(menu==null || !Bars.TryGetValue(menu,out var bars)) return null;
            return bars.Find(b=>b.Visible) ?? bars.Find(b=>!b.Disposed);
        }

        static readonly ConditionalWeakTable<Item,Module> Created = new ConditionalWeakTable<Item,Module>();
        static readonly System.Reflection.MethodInfo Add = AccessTools.Method(typeof(ServiceWindowsMenuVM),"AddDisposable",new[]{typeof(IDisposable)});
        static Module requested;
        static ServiceWindowsType activeType;

        static Module ForKey(ServiceWindowsMenuVM menu,string key)
        {
            if(menu?.SelectionGroup==null) return null;
            foreach(var item in menu.SelectionGroup.EntitiesCollection)
                if(item!=null && Created.TryGetValue(item,out var page) && page.Key==key) return page;
            return null;
        }

        // The game may build the menu inside HandleOpenWindowOfType. Resolve the
        // final number only once that menu's actual entities exist.
        internal static bool Request(Module module,ServiceWindowsVM windows)
        {
            if (module.Enabled!=null && !module.Enabled()) return false;
            var previous=requested;
            requested=module;
            try
            {
                var id=(ServiceWindowsType)module.Type;
                if(windows==null)
                {
                    EventBus.RaiseEvent<INewServiceWindowUIHandler>(h=>h.HandleOpenWindowOfType(id));
                    return true;
                }
                var actual=ForKey(windows.ServiceWindowsMenuVM.Value,module.Key);
                if(actual!=null && (int)windows.CurrentWindow==actual.Type) return true;
                windows.HandleOpenWindowOfType(id);
                actual=ForKey(windows.ServiceWindowsMenuVM.Value,module.Key);
                return actual!=null && (int)windows.CurrentWindow==actual.Type;
            }
            finally { requested=previous; }
        }

        [HarmonyPrefix,HarmonyPatch(typeof(ServiceWindowsMenuVM),"SelectWindow")]
        static bool ResolveRequest(ServiceWindowsMenuVM __instance,ref ServiceWindowsType type)
        {
            if(requested==null || requested.Type!=(int)type) return true;
            var effective=ForKey(__instance,requested.Key);
            if(effective==null) return false;
            type=(ServiceWindowsType)effective.Type;
            return true;
        }

        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        [HarmonyPatch(typeof(ServiceWindowsMenuVM),"CreateEntities")]
        static void RegisterPages(ServiceWindowsMenuVM __instance, List<Item> ___m_EntitiesList)
        {
            // VA2 rebinds Last() in its selector postfix. Restore the tail if
            // another provider appended a native entry after VA2.
            int visual=___m_EntitiesList.FindIndex(e=>(int)e.ServiceWindowsType==50);
            if(visual>=0 && visual<___m_EntitiesList.Count-1)
            {
                var item=___m_EntitiesList[visual];
                ___m_EntitiesList.RemoveAt(visual);
                ___m_EntitiesList.Add(item);
            }
            foreach(var registration in ServiceBar.Pages.ToArray())
            {
                try
                {
                    if(registration.Enabled!=null && !registration.Enabled()) continue;
                    if(___m_EntitiesList.Any(e=>Created.TryGetValue(e,out var used) && used.Key==registration.Key)) continue;
                    var ids = ___m_EntitiesList.Select(e=>(int)e.ServiceWindowsType).ToList();
                    int slot=Routing.Allocate(registration.Type,ids,ServiceBar.Reserved);
                    var page=registration.ForMenu(slot);
                    if(slot!=registration.Type) Main.Entry?.Logger.Log(page.Key+" reassigned to "+slot);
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

        sealed class SelectorState
        {
            internal List<Tab> Views;
            internal SelectionGroupRadioVM<Item> Group;
            internal UniRx.ReactiveCollection<Item> Original,Projection;

            internal void IsolateVisual(SelectionGroupRadioVM<Item> group)
            {
                Group=group;
                Original=group.EntitiesCollection;
                Projection=new UniRx.ReactiveCollection<Item>(Original.ToList());
                Group.EntitiesCollection=Projection;
            }
        }

        // Let DCE update its original list first. The game consumes exactly one view per
        // visible entity, so omit LocalMap on the world map and keep VA2 last.
        [HarmonyPrefix, HarmonyPriority(Priority.Last), HarmonyAfter("DCE.MechServiceWindow.BindMenu")]
        [HarmonyPatch(typeof(Selector),"BindViewImplementation")]
        static void Align(Selector __instance, ref List<Tab> ___m_MenuEntities, out SelectorState __state)
        {
            __state=null;
            try
            {
                if (!(__instance.GetViewModel() is SelectionGroupRadioVM<Item> group)) return;
                var top=__instance.transform;
                var items=group.EntitiesCollection.Where(e=>e.ServiceWindowsType!=ServiceWindowsType.Equipment &&
                    e.ServiceWindowsType!=ServiceWindowsType.SmartItem).ToArray();
                if (!items.Any(e=>(int)e.ServiceWindowsType==50 || Created.TryGetValue(e,out _) || ServiceBar.Find((int)e.ServiceWindowsType)!=null ||
                    (int)e.ServiceWindowsType==51 && top.Find("Spheres")!=null)) return;
                var views=___m_MenuEntities.Where(v=>v!=null).Distinct().ToList();
                var template=top.Find("Inventory")?.GetComponent<Tab>();
                var ids=items.Select(i=>(int)i.ServiceWindowsType).ToArray();
                var names=new Dictionary<int,string>();
                bool legacy=Routing.LegacySphere(ids,views.Select(v=>v.name).ToArray());
                foreach(var item in items)
                {
                    var id=(int)item.ServiceWindowsType;
                    bool added=Created.TryGetValue(item,out var module);
                    var existing=ServiceBar.Find(id);
                    string name=added ? module.Button : id==50 ? "Map(Clone)" :
                        id==51 && legacy ? "Spheres" : existing?.Build==null ? existing?.Button : null;
                    if (name==null) continue;
                    names[id]=name;
                    var view=top.Find(name)?.GetComponent<Tab>();
                    if (added && view==null && template!=null)
                    {
                        view=UnityEngine.Object.Instantiate(template,top,false);
                        view.name=name;
                        view.gameObject.SetActive(false);
                    }
                    if (view!=null && !views.Contains(view)) views.Add(view);
                }
                var plan=Routing.Order(ids,views.Select(v=>v.name).ToArray(),id=>names.TryGetValue(id,out var n)?n:null);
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
                __state=new SelectorState { Views=___m_MenuEntities };
                if(ids.Contains(50) && top.Find("Map(Clone)")!=null)
                {
                    // VA2 appends Last() again in its selector postfix. Keep that
                    // duplicate out of the live collection: RemoveAt on the real
                    // group would dispose the very same entity. A rebind must
                    // still consume exactly one view for each item.
                    __state.IsolateVisual(group);
                }
                ___m_MenuEntities=views;
            }
            catch(Exception ex) { Main.Error(ex); }
        }

        [HarmonyFinalizer, HarmonyPatch(typeof(Selector),"BindViewImplementation")]
        static void RestoreList(ref List<Tab> ___m_MenuEntities,SelectorState __state)
        {
            if(__state==null) return;
            ___m_MenuEntities=__state.Views;
            if(__state.Group==null || __state.Projection==null) return;
            __state.Group.EntitiesCollection=__state.Original;
            foreach(var added in __state.Projection.Except(__state.Original).ToArray())
                __state.Original.Add(added);
            __state.Projection.Dispose();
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
                __instance.GetComponent<BarOwner>()?.Current?.Dispose();
                bar=new Bar(top,vm);
                if (!bar.Mount()) return;
                var bars=Bars.GetOrCreateValue(vm);
                bars.RemoveAll(b=>b.Disposed);
                bars.Add(bar);
                var selected=vm.SelectionGroup?.SelectedEntity.Value;
                if(selected!=null) bar.Select((int)selected.ServiceWindowsType);
            }
            catch(Exception ex) { bar?.Dispose(); Main.Error(ex); }
        }

        [HarmonyPrefix, HarmonyPatch(typeof(ServiceWindowMenuPCView),"DestroyViewImplementation")]
        static void Detach(ServiceWindowMenuPCView __instance)
        {
            var bar=__instance.GetComponent<BarOwner>()?.Current;
            if(bar==null) return;
            if(__instance.GetViewModel() is ServiceWindowsMenuVM vm && Bars.TryGetValue(vm,out var bars))
            {
                bars.Remove(bar);
                if(bars.Count==0) Bars.Remove(vm);
            }
            try { bar.Dispose(); } catch(Exception ex) { Main.Error(ex); }
        }

        [HarmonyPrefix,HarmonyPatch(typeof(ServiceWindowsVM),"OnSelectWindow")]
        static void EnterVisual(ServiceWindowsVM __instance,ServiceWindowsType type,out Action __state)
        {
            __state=null;
            var vm=__instance.ServiceWindowsMenuVM.Value;
            if((int)type==50) __state=Current(vm)?.Scope();
        }

        [HarmonyFinalizer,HarmonyPatch(typeof(ServiceWindowsVM),"OnSelectWindow")]
        static void RestoreVisual(Action __state) => __state?.Invoke();

        [HarmonyPostfix, HarmonyPriority(Priority.Last), HarmonyAfter("VisualAdjustments2")]
        [HarmonyPatch(typeof(ServiceWindowsVM),"OnSelectWindow")]
        static void Selected(ServiceWindowsVM __instance)
        {
            var vm=__instance.ServiceWindowsMenuVM.Value;
            var bar=Current(vm);
            if(bar==null) return;
            try { bar.Select((int)__instance.CurrentWindow); } catch(Exception ex) { Main.Error(ex); }
        }

        [HarmonyPrefix, HarmonyPatch(typeof(ServiceWindowsVM),"HideWindow")]
        static void Hide(ServiceWindowsVM __instance,ServiceWindowsType type,out Action __state)
        {
            __state=null;
            var vm=__instance.ServiceWindowsMenuVM.Value;
            var bar=Current(vm);
            if(bar==null) return;
            if((int)type==50) __state=bar.Scope();
            bar.Leaving();
        }

        [HarmonyFinalizer,HarmonyPatch(typeof(ServiceWindowsVM),"HideWindow")]
        static void RestoreHide(Action __state) => __state?.Invoke();

        [HarmonyPostfix,HarmonyPatch(typeof(ServiceWindowsMenuVM),"OnUnitChanged")]
        static void Unit(ServiceWindowsMenuVM __instance)
        {
            Current(__instance)?.Refresh();
        }

        [HarmonyPrefix,HarmonyPatch(typeof(ServiceWindowsVM),"ShowWindow")]
        static void BeforeShow(ServiceWindowsVM __instance,ServiceWindowsType type)
        {
            activeType=ServiceWindowsType.None;
            var group=__instance.ServiceWindowsMenuVM.Value?.SelectionGroup;
            if(group==null) return;
            foreach(var item in group.EntitiesCollection)
                if(item!=null && item.ServiceWindowsType==type && Created.TryGetValue(item,out _))
                {
                    activeType=type;
                    break;
                }
        }

        [HarmonyPostfix,HarmonyPatch(typeof(ServiceWindowsVM),"GetFullScreenUIType")]
        static void Screen(ServiceWindowsType type, ref FullScreenUIType __result)
        {
            if (activeType!=ServiceWindowsType.None && type==activeType && __result==FullScreenUIType.Unknown)
                __result=FullScreenUIType.SpellBook;
        }

        internal static Module Resolve(Tab tab)
        {
            if (!(tab.GetViewModel() is Item item)) return null;
            if (Created.TryGetValue(item,out var custom)) return custom;
            int id=(int)item.ServiceWindowsType;
            if(id==51 && tab.name=="Spheres" && tab.transform.parent.Find("DCE_MechAugmentTab")==null)
                return ServiceBar.OldSpheres;
            var mod=id==50 ? ServiceBar.Visual : ServiceBar.Find(id);
            return mod?.Build==null && mod?.Button==tab.name ? mod : null;
        }
    }
}
