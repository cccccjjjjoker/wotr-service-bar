using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace WotRServiceBar
{
    // Templates belong to the current service window. Do not cache fonts across scene changes.
    public sealed class NativeUI
    {
        readonly TMP_Text label;
        readonly Image button;
        internal NativeUI(RectTransform top)
        {
            label = top.Find("Spellbook/Label")?.GetComponent<TMP_Text>() ??
                top.Find("Inventory")?.GetComponentInChildren<TMP_Text>(true);
            var windows=top.parent.parent;
            button=windows.Find("InventoryPCView/Inventory/SmartItemButton/FrameImage/Button")?.GetComponent<Image>();
            if (button==null || button.sprite==null)
                button=windows.Find("MythicInfoPCView/MainContainer/LeftBlock/SpellbookButton")?.GetComponent<Image>();
        }

        public static RectTransform Box(Transform parent,string name,float left=0,float bottom=0,float right=1,float top=1)
        {
            var rt=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            rt.SetParent(parent,false);
            Place(rt,left,bottom,right,top);
            return rt;
        }

        public static void Place(RectTransform rt,float left,float bottom,float right,float top,
            float x1=0,float y1=0,float x2=0,float y2=0)
        {
            rt.anchorMin=new Vector2(left,bottom);
            rt.anchorMax=new Vector2(right,top);
            rt.offsetMin=new Vector2(x1,y1);
            rt.offsetMax=new Vector2(x2,y2);
        }

        public static Image Paint(RectTransform rt,Color tint,Image source=null,bool hit=false)
        {
            var image=rt.gameObject.AddComponent<Image>();
            if (source!=null && source.sprite!=null)
            {
                image.sprite=source.sprite;
                image.type=source.type;
                image.material=source.material;
            }
            image.color=tint;
            image.raycastTarget=hit;
            return image;
        }

        public TextMeshProUGUI Text(Transform parent,string value,float size=21,bool light=false,
            TextAlignmentOptions align=TextAlignmentOptions.Center)
        {
            var t=Box(parent,"Label").gameObject.AddComponent<TextMeshProUGUI>();
            if (label!=null && label.font!=null)
            {
                t.font=label.font;
                t.fontSharedMaterial=light ? label.fontSharedMaterial : label.font.material;
            }
            t.fontStyle=FontStyles.Normal;
            t.fontWeight=FontWeight.Regular;
            t.fontSize=size;
            t.color=light ? new Color(1,.91f,.76f) : new Color(.23f,.14f,.10f);
            t.alignment=align;
            t.raycastTarget=false;
            t.text=value;
            return t;
        }

        public Button ActionButton(Transform parent,string caption,Action click,float size=20)
        {
            var rt=Box(parent,"Button");
            var bg=Paint(rt,button!=null && button.sprite!=null ? button.color : new Color(.22f,.16f,.19f),button,true);
            var b=rt.gameObject.AddComponent<Button>();
            b.targetGraphic=bg;
            var colors=b.colors;
            colors.highlightedColor=new Color(1.25f,1.17f,1.1f);
            colors.pressedColor=new Color(.7f,.57f,.53f);
            b.colors=colors;
            var text=Text(rt,caption,size,true);
            text.enableWordWrapping=false;
            text.enableAutoSizing=true;
            text.fontSizeMin=14;
            text.fontSizeMax=size;
            text.overflowMode=TextOverflowModes.Ellipsis;
            b.onClick.AddListener(()=>click?.Invoke());
            return b;
        }

        public RectTransform[] Columns(Transform parent,float left=.25f,float right=.61f)
        {
            if (!(0<left && left<right && right<1)) throw new ArgumentOutOfRangeException();
            var bounds=new[]{0,left,right,1};
            var columns=new RectTransform[3];
            for(int i=0;i<3;i++)
            {
                var rt=columns[i]=Box(parent,"Column"+i,bounds[i],0,bounds[i+1],1);
                rt.offsetMin=new Vector2(10,0);
                rt.offsetMax=new Vector2(-10,0);
                if(i==0) continue;
                var line=Box(parent,"Divider",bounds[i],0,bounds[i],1);
                line.sizeDelta=new Vector2(1,0);
                Paint(line,new Color(.45f,.30f,.15f,.5f));
            }
            return columns;
        }

        public ScrollRect List(Transform parent,float spacing=4)
        {
            var root=Box(parent,"Scroll");
            Paint(root,Color.clear,null,true);
            var view=Box(root,"Viewport");
            view.gameObject.AddComponent<RectMask2D>();
            var body=Box(view,"Content",0,1,1,1);
            body.pivot=new Vector2(.5f,1);
            var layout=body.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing=spacing;
            layout.childForceExpandHeight=false;
            layout.childControlHeight=true;
            layout.childControlWidth=true;
            body.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            var scroll=root.gameObject.AddComponent<ScrollRect>();
            scroll.viewport=view;
            scroll.content=body;
            scroll.horizontal=false;
            scroll.movementType=ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity=40;
            return scroll;
        }

        public static RectTransform Row(ScrollRect list,float height=44)
        {
            var row=Box(list.content,"Row");
            row.gameObject.AddComponent<LayoutElement>().preferredHeight=height;
            return row;
        }

        public TMP_InputField Search(Transform parent,string hint,Action<string> changed)
        {
            var root=Box(parent,"Search");
            root.gameObject.SetActive(false);
            var bg=Paint(root,new Color(.98f,.91f,.77f,.85f),null,true);
            var viewport=Box(root,"Text Area");
            viewport.offsetMin=new Vector2(8,0);
            viewport.offsetMax=new Vector2(-8,0);
            viewport.gameObject.AddComponent<RectMask2D>();
            var input=Text(viewport,"",20,false,TextAlignmentOptions.MidlineLeft);
            input.richText=false;
            var placeholder=Text(viewport,hint,20,false,TextAlignmentOptions.MidlineLeft);
            placeholder.alpha=.6f;
            var field=root.gameObject.AddComponent<TMP_InputField>();
            field.targetGraphic=bg;
            field.textViewport=viewport;
            field.textComponent=input;
            field.placeholder=placeholder;
            field.onValueChanged.AddListener(s=>changed?.Invoke(s));
            root.gameObject.SetActive(true);
            return field;
        }

        public RectTransform Tabs(Transform parent,string[] names,int initial,Action<int> selected)
        {
            if (names==null || initial<0 || initial>=names.Length) throw new ArgumentOutOfRangeException(nameof(initial));
            var root=Box(parent,"Tabs");
            var marks=new RectTransform[names.Length];
            int current=initial;
            for(int i=0;i<names.Length;++i)
            {
                int index=i;
                var button=ActionButton(root,names[i],()=>
                {
                    if (current==index) return;
                    marks[current].gameObject.SetActive(false);
                    current=index;
                    marks[index].gameObject.SetActive(true);
                    selected?.Invoke(index);
                });
                Place((RectTransform)button.transform,(float)i/names.Length,0,(float)(i+1)/names.Length,1,2,0,-2,0);
                var mark=marks[i]=Box(button.transform,"Selected");
                Place(mark,0,0,1,0,4,1,-4,4);
                Paint(mark,new Color(.95f,.76f,.43f));
                mark.gameObject.SetActive(i==current);
            }
            return root;
        }

        public RectTransform Stepper(Transform parent,int initial,int min,int max,Action<int> changed)
        {
            if(min>max) throw new ArgumentOutOfRangeException(nameof(max));
            int value=Mathf.Clamp(initial,min,max);
            var root=Box(parent,"Stepper");
            var display=Text(root,value.ToString());
            Button fewer=null, more=null;
            void Sync()
            {
                display.text=value.ToString();
                fewer.interactable=value>min;
                more.interactable=value<max;
            }
            void Step(int delta) { value+=delta; Sync(); changed?.Invoke(value); }
            fewer=ActionButton(root,"−",()=>Step(-1));
            more=ActionButton(root,"+",()=>Step(1));
            Place((RectTransform)fewer.transform,0,0,.30f,1);
            Place((RectTransform)more.transform,.70f,0,1,1);
            Sync();
            return root;
        }

        public RectTransform Confirm(Transform parent,string question,string yes,string no,Action accept)
        {
            var overlay=Box(parent,"Confirmation");
            Paint(overlay,new Color(.07f,.04f,.04f,.66f),null,true);
            var panel=Box(overlay,"Dialog",.25f,.34f,.75f,.66f);
            Paint(panel,new Color(.91f,.84f,.72f),null,true);
            Place(Text(panel,question,23).rectTransform,0,.4f,1,1,16,0,-16,-10);
            void Close() { overlay.gameObject.SetActive(false); UnityEngine.Object.Destroy(overlay.gameObject); }
            Place((RectTransform)ActionButton(panel,yes,()=>{ Close(); accept?.Invoke(); }).transform,.1f,.10f,.47f,.34f);
            Place((RectTransform)ActionButton(panel,no,Close).transform,.53f,.10f,.90f,.34f);
            return overlay;
        }
    }
}
