using System;
using System.Collections.Generic;
using System.Linq;
using Kingmaker.UI.MVVM._PCView.ServiceWindows.Menu;
using Kingmaker.UI.MVVM._VM.ServiceWindows;
using Kingmaker.UI.MVVM._VM.ServiceWindows.Menu;
using Owlcat.Runtime.UI.Controls.Button;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static WotRServiceBar.NativeUI;
using Object = UnityEngine.Object;
using Tab = Kingmaker.UI.MVVM._PCView.ServiceWindows.Menu.ServiceWindowsMenuEntityPCView;

namespace WotRServiceBar
{
    // Lives on the menu, outside the cloned Top. Keep one watcher across rebinds.
    internal sealed class BarOwner : MonoBehaviour
    {
        internal Bar Current;
        void OnRectTransformDimensionsChange() => Current?.Resize();
        void OnDestroy() => Current?.Dispose();
    }

    // The upper row yields only the painted portion of the overlap. Keep
    // both close buttons in their own rows even when their rects intersect.
    internal sealed class RowHitRegion : MonoBehaviour, ICanvasRaycastFilter
    {
        [NonSerialized] internal RectTransform Area;
        [NonSerialized] internal bool Inside,Hanging;

        internal static RowHitRegion Backing(RectTransform row)
        {
            // Block click-through between buttons, never in the transparent corners.
            var block=Box(row,"RowHitArea");
            NativeFrame.Ignore(block);
            block.SetAsFirstSibling();
            Paint(block,Color.clear,null,true);
            var hits=block.gameObject.AddComponent<RowHitRegion>();
            hits.Area=row;
            hits.Inside=true;
            return hits;
        }

        public bool IsRaycastLocationValid(Vector2 point,Camera camera)
        {
            if(Area==null || !Area.gameObject.activeInHierarchy ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(Area,point,camera,out var local))
                return !Inside;
            var r=Area.rect;
            return Routing.Covers(Hanging,r.width,r.height,local.x-r.xMin,r.yMax-local.y)==Inside;
        }
    }

    internal sealed class Bar : IDisposable
    {
        sealed class Slot
        {
            internal Module Mod;
            internal Tab Source,View;
            internal LayoutElement Element;
            internal RectTransform Separator;
            internal NativeFrame.Divider Divider;
            internal TabAlignment Alignment;
            internal TMP_Text Label;
            internal string Original;
            internal TabSetting Setting;

            internal void Mount(Tab template,RectTransform row)
            {
                // Leave legacy anchors, offsets, ignoreLayout and backdrops on the
                // hidden provider view. Only the entity is shared with its new view.
                Source.gameObject.SetActive(false);
                View=Object.Instantiate(template,row,false);
                View.name=Mod.Button;
                View.Bind((ServiceWindowsMenuEntityVM)Source.GetViewModel());
                Element=View.GetComponent<LayoutElement>() ?? View.gameObject.AddComponent<LayoutElement>();
                Element.ignoreLayout=false;
                Element.layoutPriority=10;
                Element.minHeight=Element.preferredHeight=0;
                Element.flexibleHeight=1;
                View.transform.localScale=Vector3.one;
                View.RectTransform.anchoredPosition=Vector2.zero;
                Separator=View.transform.Find("Separator") as RectTransform;
                if(Separator!=null) Divider=new NativeFrame.Divider(Separator);
                Label=View.transform.Find("Label")?.GetComponent<TMP_Text>();
                Alignment=new TabAlignment(View.transform,Label);
                Original=Source.transform.Find("Label")?.GetComponent<TMP_Text>()?.text;
                if(string.IsNullOrWhiteSpace(Original)) Original=Label?.text;
                if(Label!=null)
                {
                    Label.enableWordWrapping=false;
                    Label.overflowMode=TextOverflowModes.Ellipsis;
                    var bounds=Label.GetComponent<LayoutElement>() ?? Label.gameObject.AddComponent<LayoutElement>();
                    bounds.minWidth=0;
                    bounds.layoutPriority=10;
                }
                Setting=Main.Config.Get(Mod.Key);
                Options.Remember(Mod,Original);
            }

            internal void Release()
            {
                if(View!=null) View.Unbind();
                if(Source!=null && Source.IsBinded) Source.gameObject.SetActive(true);
            }
        }

        readonly RectTransform top,windows,menu;
        readonly ServiceWindowsMenuVM vm;
        readonly List<Slot> tabs=new List<Slot>(),visible=new List<Slot>();
        readonly List<RectTransform> vanilla=new List<RectTransform>();
        readonly Dictionary<RectTransform,Vector2> shifts=new Dictionary<RectTransform,Vector2>();
        readonly Dictionary<int,Page> pages=new Dictionary<int,Page>();
        readonly NativeUI ui;
        RectTransform dock,row,host,frame,previous,next,inventory;
        RowHitRegion upperHits,lowerHits;
        WingGraphic wing;
        TabAlignment previousFit,nextFit;
        HorizontalLayoutGroup layout;
        ContentSizeFitter fitter;
        BarOwner owner;
        VisualRow visual;
        Transform lastSeparator;
        bool originalSeparator,busy,disposed,takeover;
        Page active;
        int selected,lastNative,first,menuIndex;
        float extraHeight;
        Routing.Plan plan;

        internal Bar(RectTransform top,ServiceWindowsMenuVM vm)
        {
            this.top=top;
            this.vm=vm;
            menu=(RectTransform)top.parent;
            windows=(RectTransform)menu.parent;
            menuIndex=menu.GetSiblingIndex();
            ui=new NativeUI(top);
        }

        internal bool Mount()
        {
            var template=top.Find("Inventory")?.GetComponent<Tab>();
            if(template==null) return false;
            inventory=template.RectTransform;
            foreach(Transform child in top)
            {
                var view=child.GetComponent<Tab>();
                if(view==null || !child.gameObject.activeSelf || !(view.GetViewModel() is ServiceWindowsMenuEntityVM item)) continue;
                if(Routing.Vanilla((int)item.ServiceWindowsType)) vanilla.Add(view.RectTransform);
                var mod=Binding.Resolve(view);
                if(mod==null || (mod.Content!=null && windows.Find(mod.Content)==null)) continue;
                if(tabs.Any(t=>t.Mod.Key==mod.Key || t.Mod.Type==mod.Type)) continue;
                tabs.Add(new Slot { Mod=mod,Source=view });
            }
            if(tabs.Count==0) return false;
            owner=menu.GetComponent<BarOwner>() ?? menu.gameObject.AddComponent<BarOwner>();
            menu.SetSiblingIndex(windows.childCount-1);
            dock=Box(menu,"WotR_ServiceBar");
            dock.gameObject.SetActive(false);
            // Native tab canvases inherit sorting. Draw over their lower claws
            // in the same canvas, without reordering any buttons.
            dock.SetAsLastSibling();
            // Inactive staging prevents the copied provider controls from receiving input
            // or running Awake. Top itself retains its native HorizontalLayoutGroupWorkaround.
            row=Object.Instantiate(top,dock,false);
            row.name="SecondRow";
            foreach(Transform child in row)
            {
                child.gameObject.SetActive(false);
                Object.Destroy(child.gameObject);
            }
            var selector=row.GetComponent<ServiceWindowMenuSelectorPCView>();
            if(selector!=null) { selector.enabled=false; Object.Destroy(selector); }
            foreach(var mask in row.GetComponents<Mask>()) { mask.enabled=false; Object.Destroy(mask); }
            foreach(var mask in row.GetComponents<RectMask2D>()) { mask.enabled=false; Object.Destroy(mask); }
            layout=row.GetComponent<HorizontalLayoutGroup>() ?? row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment=TextAnchor.MiddleCenter;
            layout.childControlWidth=layout.childControlHeight=layout.childForceExpandHeight=true;
            layout.spacing=0;
            fitter=row.GetComponent<ContentSizeFitter>() ?? row.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit=ContentSizeFitter.FitMode.Unconstrained;
            frame=NativeFrame.Create(row,windows,top);
            upperHits=top.GetComponent<RowHitRegion>() ?? top.gameObject.AddComponent<RowHitRegion>();
            wing=WingGraphic.Create(row,frame);
            lowerHits=RowHitRegion.Backing(row);
            foreach(var tab in tabs) tab.Mount(template,row);
            lastSeparator=vanilla.LastOrDefault()?.Find("Separator");
            if(lastSeparator!=null && top.Cast<Transform>().LastOrDefault(t=>t.gameObject.activeSelf && t.GetComponent<Tab>()!=null)==lastSeparator.parent)
            {
                originalSeparator=lastSeparator.gameObject.activeSelf;
                lastSeparator.gameObject.SetActive(false);
            }
            else lastSeparator=null;
            LayoutRebuilder.ForceRebuildLayoutImmediate(top);
            if(tabs.Any(t=>t.Mod==ServiceBar.Visual)) visual=VisualRow.Find(windows,top,Back);
            Configure();
            owner.Current=this;
            Options.Changed+=Configure;
            return true;
        }

        void Configure()
        {
            if(disposed || row==null) return;
            tabs.Sort((a,b)=>
            {
                int c=a.Mod.Rank.CompareTo(b.Mod.Rank);
                if(c==0) c=a.Mod.Order.CompareTo(b.Mod.Order);
                return c!=0 ? c : string.CompareOrdinal(a.Mod.Key,b.Mod.Key);
            });
            visible.Clear();
            int index=frame.GetSiblingIndex()+1;
            foreach(var tab in tabs)
            {
                // Only configuration changes ordering. Selection never moves a button.
                tab.View.transform.SetSiblingIndex(index++);
                if(tab.Label!=null) tab.Label.text=Routing.Caption(tab.Mod.Key,tab.Original,tab.Setting.Alias,Options.Chinese);
                if(!tab.Setting.Hidden) visible.Add(tab);
                else tab.View.gameObject.SetActive(false);
            }
            Resize();
        }

        float Center()
        {
            if(Main.Config.AlignToTabs && vanilla.Count!=0)
            {
                var left=vanilla[0];
                var right=vanilla[vanilla.Count-1];
                return (dock.InverseTransformPoint(left.TransformPoint(left.rect.min)).x+
                    dock.InverseTransformPoint(right.TransformPoint(right.rect.max)).x)*.5f;
            }
            var canvas=top.GetComponentInParent<Canvas>()?.rootCanvas;
            var root=canvas!=null ? canvas.transform as RectTransform : null;
            return root==null ? 0 : dock.InverseTransformPoint(root.TransformPoint(root.rect.center)).x;
        }

        internal void Resize()
        {
            if(disposed || busy || row==null || top==null || inventory==null || top.rect.width<=0 || top.rect.height<=0) return;
            busy=true;
            try
            {
                var canvas=top.GetComponentInParent<Canvas>()?.rootCanvas;
                var geometry=new Routing.RowGeometry(top.rect.height,Main.Config.HeightPercent,
                    canvas!=null ? canvas.scaleFactor : 1f);
                extraHeight=geometry.Extra;
                dock.anchorMin=dock.anchorMax=new Vector2(.5f,.5f);
                dock.pivot=new Vector2(.5f,1);
                dock.sizeDelta=new Vector2(top.rect.width,geometry.Height);
                dock.localPosition=menu.InverseTransformPoint(top.TransformPoint(
                    new Vector3(top.rect.center.x,top.rect.yMax-geometry.Drop,0)));
                visual?.Align(dock);
                dock.gameObject.SetActive(!takeover && visible.Count>0);
                visual?.Visible(takeover);
                upperHits.Area=takeover ? visual.Sub : row;
                upperHits.Hanging=false;
                if(visible.Count!=0)
                {
                    plan=new Routing.Plan(dock.rect.width,inventory.rect.width,visible.Count,Main.Config.Layout);
                    int index=visible.FindIndex(t=>t.Mod.Type==selected);
                    first=Math.Max(0,index)/plan.Capacity*plan.Capacity;
                    Layout();
                }
                ReserveSpace();
            }
            catch(Exception ex) { Main.Error(ex); }
            finally { busy=false; }
        }

        RectTransform Arrow(int direction,out TabAlignment fit)
        {
            var button=Object.Instantiate(inventory,row,false);
            button.name=direction<0 ? "Previous" : "Next";
            NativeFrame.Ignore(button);
            Object.Destroy(button.GetComponent<Tab>());
            var inner=button.GetComponent<HorizontalLayoutGroup>();
            if(inner!=null) inner.padding=new RectOffset();
            button.Find("Separator")?.gameObject.SetActive(false);
            var selectedImage=button.Find("SelectedImage");
            if(selectedImage!=null)
            {
                selectedImage.gameObject.SetActive(false);
                var graphic=selectedImage.GetComponent<Graphic>();
                if(graphic!=null) graphic.enabled=false;
            }
            var label=button.Find("Label")?.GetComponent<TMP_Text>() ??
                button.GetComponentInChildren<TMP_Text>(true);
            var control=button.GetComponent<OwlcatMultiButton>();
            string text=direction<0 ? "‹" : "›";
            void Move()
            {
                if(disposed || plan.Capacity==0 || visible.Count==0) return;
                first=Mathf.Clamp(first+direction*plan.Capacity,0,(visible.Count-1)/plan.Capacity*plan.Capacity);
                Layout();
            }
            if(label==null || control==null)
            {
                button.gameObject.SetActive(false);
                Object.Destroy(button.gameObject);
                var fallback=Box(row,direction<0 ? "Previous" : "Next");
                NativeFrame.Ignore(fallback);
                var hit=Paint(fallback,Color.clear,null,true);
                var click=fallback.gameObject.AddComponent<Button>();
                click.targetGraphic=hit;
                click.onClick.AddListener(Move);
                var source=top.GetComponentInChildren<TMP_Text>(true);
                if(source!=null)
                {
                    var caption=Object.Instantiate(source,fallback,false);
                    caption.text=text;
                    caption.raycastTarget=false;
                    Place(caption.rectTransform,0,0,1,1);
                }
                fit=new TabAlignment(fallback,fallback.GetComponentInChildren<TMP_Text>(true));
                return fallback;
            }
            fit=new TabAlignment(button,label);
            label.text=text;
            control.SetActiveLayer("Normal");
            control.OnLeftClick.RemoveAllListeners();
            control.OnLeftClick.AddListener(Move);
            return button;
        }

        void Layout()
        {
            int count=Math.Min(plan.Capacity,visible.Count-first);
            float span=plan.Inset*2+plan.Width*count;
            float room=Mathf.Max(0,(dock.rect.width-span)*.5f);
            float center=plan.Equal ? 0 : Mathf.Clamp(Center(),-room,room);
            fitter.horizontalFit=plan.Hanging ? ContentSizeFitter.FitMode.PreferredSize : ContentSizeFitter.FitMode.Unconstrained;
            if(plan.Hanging) Place(row,.5f,0,.5f,1,center-span*.5f,0,center+span*.5f,0);
            else Place(row,0,0,1,1);
            int offset=plan.Hanging ? 0 : Mathf.RoundToInt(center);
            layout.padding=new RectOffset(plan.Inset+offset,plan.Inset-offset,0,0);
            layout.childForceExpandWidth=plan.Equal;
            frame.gameObject.SetActive(!plan.Hanging);
            wing.gameObject.SetActive(plan.Hanging);
            lowerHits.Hanging=plan.Hanging;
            upperHits.Hanging=!takeover && plan.Hanging;
            for(int i=0;i<visible.Count;i++)
            {
                var tab=visible[i];
                bool show=i>=first && i<first+count;
                tab.View.gameObject.SetActive(show);
                if(!show) continue;
                tab.Alignment.Fit(dock.rect.height);
                tab.Element.minWidth=tab.Element.preferredWidth=plan.Equal ? 0 : plan.Width;
                tab.Element.flexibleWidth=plan.Equal ? 1 : 0;
                if(tab.Separator!=null)
                {
                    tab.Divider.Fit(dock.rect.height);
                    tab.Separator.gameObject.SetActive(i<first+count-1);
                }
            }
            if(plan.Paging && previous==null) { previous=Arrow(-1,out previousFit); next=Arrow(1,out nextFit); }
            if(previous==null) return;
            previous.gameObject.SetActive(plan.Paging && first>0);
            next.gameObject.SetActive(plan.Paging && first+count<visible.Count);
            previousFit.Fit(dock.rect.height);
            nextFit.Fit(dock.rect.height);
            float width=plan.ArrowWidth;
            Place(previous,0,0,0,1,plan.Inset-width,0,plan.Inset,0);
            Place(next,1,0,1,1,-plan.Inset,0,width-plan.Inset,0);
        }

        internal Action Scope() => disposed ? null : visual?.EnterScope();
        internal bool Visible => !disposed && menu!=null && menu.gameObject.activeInHierarchy;
        internal bool Disposed => disposed;

        void Back()
        {
            if(disposed || !takeover || selected!=50 || vm.SelectionGroup?.SelectedEntity.Value?.ServiceWindowsType!=(ServiceWindowsType)50) return;
            bool Available(int id) => vm.SelectionGroup.EntitiesCollection.Any(i=>
                i!=null && (int)i.ServiceWindowsType==id && i.IsAvailable.Value);
            int target=Routing.ReturnTarget(lastNative,Available);
            if(Available(target)) vm.SelectWindow((ServiceWindowsType)target);
        }

        internal void Leaving()
        {
            HidePage();
            takeover=false;
            visual?.Visible(false);
        }

        // Modify only the upper offset, leaving the lower party bar and native anchors alone.
        // Both integrated pages already reserve part of the required height.
        void ReserveSpace()
        {
            UndoShifts();
            bool reserve=takeover || visible.Count>0;
            float full=windows.rect.height;
            if(full<200) return;
            float bottom=windows.rect.yMax-windows.InverseTransformPoint(top.TransformPoint(
                new Vector3(0,top.rect.yMin,0))).y;
            if(bottom<0 || bottom>full*.35f) bottom=top.rect.height;
            if(reserve) bottom+=extraHeight;
            if(reserve) ShiftPages(full,bottom);
            if(host!=null) Place(host,0,0,1,1,48,150,-48,-bottom-14);
        }

        void ShiftPages(float full,float bottom)
        {
            foreach(Transform child in windows)
            {
                if (!(child is RectTransform rt) || child==menu) continue;
                var adapter=tabs.Find(s=>s.Mod.Content==child.name);
                float delta=extraHeight;
                if (adapter!=null)
                {
                    if(adapter.Mod.Key=="dce.mech") delta=Mathf.Max(0,bottom+8-106);
                    if(adapter.Mod.Key=="cotw.spheres") delta=Routing.Inset(full,full*.095f,bottom);
                }
                else if(!IsGamePage(child)) continue;
                if (delta<=0 || rt.anchorMax.y-rt.anchorMin.y<.5f) continue;
                shifts[rt]=new Vector2(rt.offsetMax.y,rt.offsetMax.y-delta);
                rt.offsetMax-=Vector2.up*delta;
            }
        }

        static bool IsGamePage(Transform child)
        {
            switch(child.name)
            {
                case "InventoryPCView": case "CharacterInfoPCView": case "MythicInfoPCView":
                case "SpellbookPCView": case "JournalPCView": case "EncyclopediaPCView":
                case "LocalMapPCView": return true;
                default: return false;
            }
        }

        void UndoShifts()
        {
            foreach(var p in shifts)
                if(p.Key!=null && Mathf.Abs(p.Key.offsetMax.y-p.Value.y)<.05f)
                    p.Key.offsetMax=new Vector2(p.Key.offsetMax.x,p.Value.x);
            shifts.Clear();
        }

        // Third-party providers own their activation and teardown. Never turn on a
        // legacy root ourselves. Clear residual visibility only in this menu.
        private void HideOtherRoots(int type)
        {
            if(windows==null) return;
            foreach(var slot in tabs)
            {
                if(slot.Mod.Content==null || slot.Mod.Type==type) continue;
                var content=windows.Find(slot.Mod.Content);
                if(content!=null && content.gameObject.activeSelf)
                    content.gameObject.SetActive(false);
            }
        }

        internal void Select(int type)
        {
            if(disposed || windows==null) return;
            if(active!=null && selected!=type) HidePage();
            HideOtherRoots(type);
            selected=type;
            if(Routing.Vanilla(type)) lastNative=type;
            takeover=Routing.TakeOver(type,visual?.Bound);
            Resize();
            var mod=tabs.Find(t=>t.Mod.Type==type)?.Mod;
            if (mod?.Build==null) return;
            if (host==null)
            {
                host=Box(windows,"WotR_ServicePages");
                host.SetSiblingIndex(menu.GetSiblingIndex());
                ReserveSpace();
            }
            if (!pages.TryGetValue(type,out var page))
            {
                page=new Page { UI=ui,Root=Box(host,mod.Key) };
                page.Root.gameObject.SetActive(false);
                try { mod.Build(page); }
                catch(Exception ex)
                {
                    Main.Error(ex);
                    Object.Destroy(page.Root.gameObject);
                    page=new Page { UI=ui,Root=Box(host,mod.Key) };
                    ui.Text(page.Root,mod.Key+" 加载失败，请查看 UMM 日志。");
                }
                pages.Add(type,page);
            }
            active=page;
            active.Root.gameObject.SetActive(true);
            Refresh();
        }

        internal void Refresh()
        {
            var page=active;
            try { page?.Refresh?.Invoke(); }
            catch(Exception ex)
            {
                Main.Error(ex);
                if(page!=active || host==null) return;
                HidePage();
                pages.Remove(selected);
                if(page.Root!=null) Object.Destroy(page.Root.gameObject);
                active=new Page { UI=ui,Root=Box(host,"Error") };
                ui.Text(active.Root,"页面刷新失败，请切换标签重试。");
                var message=active.Root;
                active.Closed=()=>Object.Destroy(message.gameObject);
            }
        }

        internal void HidePage()
        {
            var page=active;
            active=null;
            if (page==null) return;
            try { page.Closed?.Invoke(); } catch(Exception ex) { Main.Error(ex); }
            finally { if(page.Root!=null) page.Root.gameObject.SetActive(false); }
        }

        public void Dispose()
        {
            if(disposed) return;
            disposed=true;
            Options.Changed-=Configure;
            if(owner!=null && owner.Current==this) owner.Current=null;
            HidePage();
            HideOtherRoots(0);
            UndoShifts();
            if(upperHits!=null) upperHits.Area=null;
            visual?.Dispose();
            if(lastSeparator!=null) lastSeparator.gameObject.SetActive(originalSeparator);
            foreach(var tab in tabs) tab.Release();
            if(menu!=null) menu.SetSiblingIndex(menuIndex);
            foreach(var obj in new[]{dock,host})
                if(obj!=null) { obj.gameObject.SetActive(false); Object.Destroy(obj.gameObject); }
        }
    }
}
