using System;
using System.Collections.Generic;
using System.Linq;
using Kingmaker.UI.MVVM._PCView.ServiceWindows.Menu;
using UnityEngine;
using UnityEngine.UI;
using static WotRServiceBar.NativeUI;
using Object = UnityEngine.Object;

namespace WotRServiceBar
{
    // React to canvas changes only. There is no Update loop or scene-wide object search.
    internal sealed class BarSize : MonoBehaviour
    {
        internal Action Resize;
        void OnRectTransformDimensionsChange() => Resize?.Invoke();
    }

    internal sealed class Bar : IDisposable
    {
        sealed class Slot
        {
            internal Module Mod;
            internal RectTransform Button, Cell, Badge;
            internal int Index;
            internal Vector2 Min,Max,Pivot,Size,Position;
            internal Transform Back, Separator;
            internal bool OldSeparator,OldBack;

            internal void Mount(RectTransform root)
            {
                Cell=Box(root,Mod.Key);
                Min=Button.anchorMin; Max=Button.anchorMax; Pivot=Button.pivot;
                Size=Button.sizeDelta; Position=Button.anchoredPosition;
                Back=Button.Find("DCE_VA2Row2Backdrop");
                Separator=Button.Find("Separator");
                if(Back!=null) { OldBack=Back.gameObject.activeSelf; Back.gameObject.SetActive(false); }
                if(Separator!=null) OldSeparator=Separator.gameObject.activeSelf;
                Button.SetParent(Cell,false);
                Button.pivot=new Vector2(.5f,.5f);
                Place(Button,0,0,1,1);
            }

            internal void Layout(bool show,float width,float x,bool separator)
            {
                Cell.gameObject.SetActive(show);
                if (!show) return;
                Place(Cell,0,0,0,1,x,0,x+width,0);
                if (Separator!=null) Separator.gameObject.SetActive(separator);
                bool emblem=Main.Config.Emblems && width>=205 && Mod.Emblem!=null;
                if (emblem && Badge==null)
                {
                    try
                    {
                        var sprite=Mod.Emblem();
                        if(sprite!=null)
                        {
                            Badge=Box(Cell,"Emblem");
                            var image=Paint(Badge,Color.white);
                            image.sprite=sprite;
                            image.preserveAspect=true;
                        }
                    }
                    catch(Exception ex) { Main.Error(ex); }
                }
                if (Badge!=null)
                {
                    Badge.gameObject.SetActive(emblem);
                    var dx=Mathf.Max(24,width*.5f-90);
                    Place(Badge,0,.5f,0,.5f,dx-15,-15,dx+15,15);
                }
            }

            internal void Restore(Transform top)
            {
                if (Button==null || Cell==null || Button.parent!=Cell) return;
                Button.SetParent(top,false);
                Button.SetSiblingIndex(Index);
                Button.anchorMin=Min; Button.anchorMax=Max; Button.pivot=Pivot;
                Button.sizeDelta=Size; Button.anchoredPosition=Position;
                if(Back!=null) Back.gameObject.SetActive(OldBack);
                if(Separator!=null) Separator.gameObject.SetActive(OldSeparator);
            }
        }

        readonly RectTransform top,windows;
        readonly Transform menu;
        readonly List<Slot> tabs=new List<Slot>();
        readonly Dictionary<RectTransform,Vector2> shifts=new Dictionary<RectTransform,Vector2>();
        readonly Dictionary<int,Page> pages=new Dictionary<int,Page>();
        readonly NativeUI ui;
        RectTransform row,options,host,previous,next;
        BarSize watcher;
        Page active;
        int selected,menuIndex,first,capacity;
        bool busy,disposed;
        float height;
        internal Bar(RectTransform top)
        {
            this.top=top;
            menu=top.parent;
            windows=(RectTransform)menu.parent;
            ui=new NativeUI(top);
        }

        internal bool Mount()
        {
            foreach(Transform child in top)
            {
                var view=child.GetComponent<ServiceWindowsMenuEntityPCView>();
                if (view==null || !child.gameObject.activeSelf) continue;
                var mod=Binding.Resolve(view);
                if (mod==null || (mod.Content!=null && windows.Find(mod.Content)==null)) continue;
                if(tabs.Any(t=>t.Mod.Key==mod.Key || t.Mod.Type==mod.Type))
                {
                    Main.Entry.Logger.Warning("Duplicate service tab ignored: "+mod.Key);
                    continue;
                }
                tabs.Add(new Slot { Mod=mod,Button=(RectTransform)child,Index=child.GetSiblingIndex() });
            }
            if (!tabs.Any(t=>t.Mod!=ServiceBar.Visual)) return false;
            menuIndex=menu.GetSiblingIndex();
            menu.SetAsLastSibling();
            tabs.Sort((a,b)=>Compare(a.Mod,b.Mod));
            row=Box(top,"WotR_ServiceBar",0,0,1,0);
            row.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;
            var source=top.GetComponent<Image>();
            if (source==null || source.sprite==null) source=top.Find("Background")?.GetComponent<Image>();
            if (source==null || source.sprite==null) source=menu.Find("Background")?.GetComponent<Image>();
            if (source==null || source.sprite==null) source=menu.GetComponent<Image>();
            Paint(row,new Color(.115f,.075f,.085f,1),null,true);
            if (source!=null && source.sprite!=null)
                Paint(Box(row,"Trim"),source.color,source);
            var edge=new Color(.63f,.49f,.30f,.94f);
            Place(Paint(Box(row,"UpperRule"),edge).rectTransform,0,1,1,1,0,-1,0,0);
            Place(Paint(Box(row,"LowerRule"),edge).rectTransform,0,0,1,0,0,0,0,2);
            foreach(var slot in tabs) slot.Mount(row);
            top.Find("Close")?.SetAsLastSibling();
            Place(ui.Text(row,"MOD",18,true).rectTransform,0,0,0,1,0,0,70,0);
            var settings=ui.ActionButton(row,"设置",ToggleOptions,18);
            Place((RectTransform)settings.transform,1,0,1,1,-74,6,-6,-6);
            previous=(RectTransform)ui.ActionButton(row,"‹",()=>Move(-1),24).transform;
            next=(RectTransform)ui.ActionButton(row,"›",()=>Move(1),24).transform;
            Place(previous,0,0,0,1,72,5,112,-5);
            Place(next,1,0,1,1,-120,5,-80,-5);
            LayoutRebuilder.ForceRebuildLayoutImmediate(top);
            watcher=row.gameObject.AddComponent<BarSize>();
            watcher.Resize=Resize;
            Resize();
            var summary=string.Join(", ",tabs.Select(t=>t.Mod.Key));
            if (lastSummary!=summary)
            {
                Main.Entry.Logger.Log("Second row: "+summary);
                lastSummary=summary;
            }
            return true;
        }
        static string lastSummary;

        static int Compare(Module a,Module b)
        {
            int c=a.Rank.CompareTo(b.Rank);
            if(c==0) c=a.Order.CompareTo(b.Order);
            return c==0 ? string.CompareOrdinal(a.Key,b.Key) : c;
        }

        void Resize()
        {
            if(disposed || busy || row==null) return;
            busy=true;
            try
            {
                height=Mathf.Clamp(top.rect.height,44,64);
                Place(row,0,0,1,0,0,-height,0,0);
                capacity=Routing.Capacity(Mathf.Max(320,top.rect.width),tabs.Count);
                Reveal();
                Layout();
                ReserveSpace();
            }
            catch(Exception ex) { Main.Error(ex); }
            finally { busy=false; }
        }

        void Reveal()
        {
            int index=tabs.FindIndex(s=>s.Mod.Type==selected);
            first=index<0 ? 0 : index/capacity*capacity;
        }

        void Move(int direction)
        {
            first=Mathf.Clamp(first+direction*capacity,0,(tabs.Count-1)/capacity*capacity);
            Layout();
        }

        void Layout()
        {
            bool paging=capacity<tabs.Count;
            previous.gameObject.SetActive(paging);
            next.gameObject.SetActive(paging);
            previous.GetComponent<Button>().interactable=first>0;
            next.GetComponent<Button>().interactable=first+capacity<tabs.Count;
            float margin=paging ? 124 : 76;
            int count=Math.Min(capacity,tabs.Count-first);
            float width=(Mathf.Max(320,top.rect.width)-margin*2)/count;
            for(int i=0;i<tabs.Count;i++)
            {
                int col=i-first;
                tabs[i].Layout(col>=0 && col<count,width,margin+width*col,col<count-1);
            }
        }

        // Modify only the upper offset, leaving the lower party bar and native anchors alone.
        // Both integrated pages already reserve part of the required height.
        void ReserveSpace()
        {
            UndoShifts();
            float full=windows.rect.height;
            if(full<200) return;
            float bottom=windows.rect.yMax-windows.InverseTransformPoint(top.TransformPoint(
                new Vector3(0,top.rect.yMin,0))).y + height;
            if(bottom<height || bottom>full*.35f) bottom=height*2;
            foreach(Transform child in windows)
            {
                if (!(child is RectTransform rt) || child==menu) continue;
                var adapter=tabs.Find(s=>s.Mod.Content==child.name);
                float delta=height;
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
            if(host!=null) Place(host,0,0,1,1,48,150,-48,-bottom-14);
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
            if(active!=null && selected!=type) HidePage();
            HideOtherRoots(type);
            selected=type;
            CloseOptions();
            // VA2 supplies its own toolbar in precisely this space while its editor is open.
            bool visual=type==50 && tabs.Any(t=>t.Mod==ServiceBar.Visual);
            row.gameObject.SetActive(!visual);
            if(visual) return;
            Reveal();
            Layout();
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

        void ToggleOptions()
        {
            if(options!=null) { CloseOptions(); return; }
            options=Box(row,"Settings");
            float h=Mathf.Min(126+tabs.Count*48,Mathf.Max(190,windows.rect.height-280));
            Place(options,1,0,1,0,-342,-h,-6,0);
            Paint(options,new Color(.13f,.09f,.11f,.99f),null,true);
            Place(ui.Text(options,"扩展菜单栏",22,true).rectTransform,0,1,1,1,0,-45,0,-4);
            var list=ui.List(options);
            Place((RectTransform)list.transform,0,0,1,1,10,62,-10,-47);
            for(int i=0;i<tabs.Count;i++)
            {
                int index=i;
                var item=Row(list);
                string title=tabs[i].Button.GetComponentInChildren<TMPro.TMP_Text>(true)?.text;
                Place(ui.Text(item,title??tabs[i].Mod.Key,19,true).rectTransform,0,0,.54f,1);
                var up=ui.ActionButton(item,"上移",()=>Swap(index,index-1),17);
                var down=ui.ActionButton(item,"下移",()=>Swap(index,index+1),17);
                up.interactable=i>0;
                down.interactable=i+1<tabs.Count;
                Place((RectTransform)up.transform,.55f,0,.76f,1);
                Place((RectTransform)down.transform,.78f,0,.99f,1);
            }
            Place((RectTransform)ui.ActionButton(options,Main.Config.Emblems?"隐藏徽记":"显示徽记",()=>
            {
                Main.Config.Emblems=!Main.Config.Emblems;
                Save();
            }).transform,0,0,.50f,0,10,10,-4,52);
            Place((RectTransform)ui.ActionButton(options,"完成",CloseOptions).transform,.50f,0,1,0,4,10,-10,52);
        }

        void Swap(int i,int j)
        {
            var tmp=tabs[i]; tabs[i]=tabs[j]; tabs[j]=tmp;
            var keys=tabs.Select(t=>t.Mod.Key).ToList();
            Main.Config.Order=keys.Concat(Main.Config.Order.Except(keys)).ToList();
            Save();
        }

        void Save()
        {
            CloseOptions();
            Reveal();
            Layout();
            ToggleOptions();
            try { Main.Config.Save(Main.Entry); } catch(Exception ex) { Main.Error(ex); }
        }

        void CloseOptions()
        {
            if(options==null) return;
            options.gameObject.SetActive(false);
            Object.Destroy(options.gameObject);
            options=null;
        }

        public void Dispose()
        {
            if(disposed) return;
            disposed=true;
            if(watcher!=null) watcher.Resize=null;
            HidePage();
            HideOtherRoots(0);
            UndoShifts();
            if(top!=null)
            {
                foreach(var slot in tabs.OrderBy(t=>t.Index)) slot.Restore(top);
                if(menu!=null) menu.SetSiblingIndex(menuIndex);
            }
            foreach(var obj in new[]{row,host})
                if(obj!=null) { obj.gameObject.SetActive(false); Object.Destroy(obj.gameObject); }
        }
    }
}
