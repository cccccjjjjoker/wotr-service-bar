using System;
using System.Reflection;
using System.Collections.Generic;
using Kingmaker.UI.MVVM._VM.Tooltip.Templates;
using Kingmaker.UI.MVVM._VM.Tooltip.Utils;
using Owlcat.Runtime.UI.Controls.Button;
using Owlcat.Runtime.UI.MVVM;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace WotRServiceBar
{
    // VA2 1.2.11.3 keeps the last initialized views in two static fields.
    // Scope its own show/hide callbacks to this ServiceWindowsPCView. Never
    // keep the previous pair past the matching Harmony finalizer.
    internal sealed class VisualRow : IDisposable
    {
        readonly Component editor,toolbar;
        readonly FieldInfo menuField,editorField;
        readonly RectTransform sub,close;
        readonly HorizontalLayoutGroup layout;
        readonly Vector2 min,max,pivot,size,position;
        readonly RectOffset padding;
        readonly Image replacement;
        readonly bool hadImage,wasVisible;
        readonly List<(LayoutElement element,float width,float height,float preferred)> sizes=
            new List<(LayoutElement,float,float,float)>();
        readonly List<NativeFrame.Divider> dividers=new List<NativeFrame.Divider>();
        readonly List<TabAlignment> captions=new List<TabAlignment>();
        Transform endSeparator;
        bool showEnd;
        RectTransform exit,frame;
        IDisposable tooltip;
        internal RectTransform Sub => sub;
        internal bool Bound => sub!=null && layout!=null && toolbar!=null && toolbar is IHasViewModel model && model.GetViewModel()!=null;

        internal static VisualRow Find(RectTransform windows,RectTransform top,Action back)
        {
            var root=windows.Find("ParentThing");
            if(root==null) return null;
            var editor=Array.Find(root.GetComponents<Component>(),c=>c!=null &&
                c.GetType().FullName=="VisualAdjustments2.UI.ServiceWindowsPCViewModified");
            if(editor==null) return null;
            var toolbar=editor.GetType().GetField("m_ServiceWindowMenuPcView")?.GetValue(editor) as Component;
            if(toolbar==null || toolbar.transform.parent!=windows.parent.parent) return null;
            var sub=toolbar.transform.Find("Top") as RectTransform;
            if(sub==null || sub.GetComponent<HorizontalLayoutGroup>()==null) return null;
            var result=new VisualRow(editor,toolbar,sub,top.Find("Close") as RectTransform);
            try { result.Setup(windows,top,back); return result; }
            catch(Exception ex) { result.Dispose(); Main.Error(ex); return null; }
        }

        VisualRow(Component editor,Component toolbar,RectTransform sub,RectTransform close)
        {
            this.editor=editor;
            this.toolbar=toolbar;
            this.sub=sub;
            this.close=close;
            var patch=editor.GetType().Assembly.GetType("VisualAdjustments2.ServiceWindowsVM_ShowWindow_Patch");
            menuField=patch?.GetField("pcview");
            editorField=patch?.GetField("swPCView");
            min=sub.anchorMin; max=sub.anchorMax; pivot=sub.pivot;
            size=sub.sizeDelta; position=sub.anchoredPosition;
            layout=sub.GetComponent<HorizontalLayoutGroup>();
            padding=layout.padding;
            replacement=sub.GetComponent<Image>();
            hadImage=replacement!=null && replacement.enabled;
            wasVisible=sub.gameObject.activeSelf;
        }

        void Setup(RectTransform windows,RectTransform top,Action back)
        {
            sub.gameObject.SetActive(false);
            // VA2 inherits Inventory's minHeight (68.5). Allow its children to shrink too.
            foreach(Transform child in sub)
            {
                var element=child.GetComponent<LayoutElement>();
                var separator=child.Find("Separator") as RectTransform;
                if(element==null || element.ignoreLayout) continue;
                captions.Add(new TabAlignment(child));
                sizes.Add((element,element.minWidth,element.minHeight,element.preferredHeight));
                element.minHeight=element.preferredHeight=0;
                if(separator==null) continue;
                dividers.Add(new NativeFrame.Divider(separator));
                endSeparator=separator;
            }
            if(endSeparator!=null)
            {
                showEnd=endSeparator.gameObject.activeSelf;
                endSeparator.gameObject.SetActive(false);
            }
            frame=NativeFrame.Create(sub,windows,top);
            RowHitRegion.Backing(frame);
            if(replacement!=null) replacement.enabled=false;
            if(close==null || close.GetComponent<OwlcatButton>()==null)
            {
                Main.Entry.Logger.Warning("Top/Close missing. Return via a first-row tab.");
                return;
            }
            exit=Object.Instantiate(close,sub,false);
            exit.name="Row2ExitButton";
            exit.gameObject.SetActive(false);
            NativeFrame.Ignore(exit);
            var hits=exit.gameObject.AddComponent<RowHitRegion>();
            hits.Area=sub;
            hits.Inside=true;
            var button=exit.GetComponent<OwlcatButton>();
            // Top/Close has no serialized calls. Its runtime subscription belongs to the original.
            button.OnLeftClick.RemoveAllListeners();
            button.OnLeftClick.AddListener(()=>back());
            tooltip=button.SetTooltip(new TooltipTemplateSimple(Options.Chinese ?
                "退出当前模组子页 / 返回模组栏" : "Exit this page / Return to mod tabs"));
        }

        internal Action EnterScope()
        {
            if(toolbar==null || editor==null || menuField==null || editorField==null) return null;
            var previousMenu=menuField.GetValue(null);
            var previousEditor=editorField.GetValue(null);
            menuField.SetValue(null,toolbar);
            editorField.SetValue(null,editor);
            return ()=>
            {
                menuField.SetValue(null,previousMenu);
                editorField.SetValue(null,previousEditor);
            };
        }

        internal void Visible(bool show)
        {
            if(exit!=null) exit.gameObject.SetActive(show);
            if(sub!=null) sub.gameObject.SetActive(show);
        }

        // VA2 parents its clone outside Background/Windows and offsets it by 50.
        // Convert through world coordinates so neither that offset nor UI scale is applied twice.
        internal void Align(RectTransform dock)
        {
            if(sub==null || layout==null || frame==null) return;
            if(!(sub.parent is RectTransform parent) || sub.localScale.x<=0 || sub.localScale.y<=0) return;
            var a=parent.InverseTransformPoint(dock.TransformPoint(dock.rect.min));
            var b=parent.InverseTransformPoint(dock.TransformPoint(dock.rect.max));
            sub.anchorMin=sub.anchorMax=sub.pivot=new Vector2(.5f,.5f);
            sub.localPosition=(a+b)*.5f;
            sub.sizeDelta=new Vector2((b.x-a.x)/sub.localScale.x,(b.y-a.y)/sub.localScale.y);
            foreach(var divider in dividers) divider.Fit(sub.rect.height);
            foreach(var caption in captions) caption.Fit(sub.rect.height);
            if(exit==null || close==null) return;
            var left=sub.InverseTransformPoint(close.TransformPoint(close.rect.min));
            var right=sub.InverseTransformPoint(close.TransformPoint(close.rect.max));
            exit.anchorMin=exit.anchorMax=exit.pivot=new Vector2(.5f,.5f);
            exit.localScale=Vector3.one;
            exit.sizeDelta=new Vector2(right.x-left.x,right.y-left.y);
            exit.localPosition=new Vector3((left.x+right.x)*.5f,0,0);
            // SelectedImage extends 30 units beyond the last button.
            int reserve=Mathf.CeilToInt(sub.rect.xMax-left.x)+30;
            layout.padding=new RectOffset(padding.left,Math.Max(padding.right,reserve),padding.top,padding.bottom);
            float share=Mathf.Max(0,sub.rect.width-layout.padding.horizontal)/Math.Max(1,sizes.Count);
            foreach(var item in sizes)
                if(item.element!=null) item.element.minWidth=Mathf.Min(item.width,share);
        }

        public void Dispose()
        {
            tooltip?.Dispose();
            foreach(var caption in captions) caption.Restore();
            foreach(var divider in dividers) divider.Restore();
            if(endSeparator!=null) endSeparator.gameObject.SetActive(showEnd);
            foreach(var item in sizes)
            {
                if(item.element==null) continue;
                item.element.minHeight=item.height;
                item.element.preferredHeight=item.preferred;
                item.element.minWidth=item.width;
            }
            if(exit!=null) { exit.gameObject.SetActive(false); Object.Destroy(exit.gameObject); }
            if(frame!=null) { frame.gameObject.SetActive(false); Object.Destroy(frame.gameObject); }
            if(replacement!=null) replacement.enabled=hadImage;
            if(layout!=null) layout.padding=padding;
            if(sub==null) return;
            sub.anchorMin=min; sub.anchorMax=max; sub.pivot=pivot;
            sub.sizeDelta=size; sub.anchoredPosition=position;
            // Esc and the native close action can dispose us mid-fade.
            // The parent's animation must never change the child's saved activeSelf.
            sub.gameObject.SetActive(wasVisible);
        }
    }
}
