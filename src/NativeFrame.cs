using UnityEngine;
using UnityEngine.UI;
using static WotRServiceBar.NativeUI;

namespace WotRServiceBar
{
    // Both PC prefabs use a transparent Top. The brass ends are part of the
    // table itself. Sample its existing texture without allocating a Sprite,
    // reading pixels or depending on VA2's replacement image.
    internal static class NativeFrame
    {
        static bool warned;
        internal static void Ignore(RectTransform node)
        {
            var element=node.GetComponent<LayoutElement>() ?? node.gameObject.AddComponent<LayoutElement>();
            element.ignoreLayout=true;
        }

        // Inventory's divider is 56.5 high and 5.75 above center to compensate
        // for Top's invisible bottom strip. The fitted row has no such strip.
        internal readonly struct Divider
        {
            readonly RectTransform rect;
            readonly Vector2 position;
            readonly Vector3 scale;
            readonly float height;

            internal Divider(RectTransform rect)
            {
                this.rect=rect;
                position=rect.anchoredPosition;
                scale=rect.localScale;
                height=rect.rect.height;
            }

            internal void Fit(float rowHeight)
            {
                if(rect==null || height<=0) return;
                float factor=Mathf.Min(1,rowHeight/height);
                rect.anchoredPosition=new Vector2(position.x,0);
                rect.localScale=new Vector3(scale.x*factor,scale.y*factor,scale.z);
            }

            internal void Restore()
            {
                if(rect==null) return;
                rect.anchoredPosition=position;
                rect.localScale=scale;
            }
        }

        internal static RectTransform Create(RectTransform parent,RectTransform windows,RectTransform top)
        {
            var background=windows.parent;
            var image=background!=null ? background.Find("Background")?.GetComponent<Image>() : null;
            var sprite=image!=null ? image.sprite : null;
            if(background!=null && (sprite==null || sprite.name!="UI_BackgroundTable"))
            {
                sprite=null;
                foreach(var candidate in background.GetComponentsInChildren<Image>(true))
                    if(candidate!=null && candidate.sprite!=null && candidate.sprite.name=="UI_BackgroundTable")
                    { sprite=candidate.sprite; break; }
            }
            var frame=Box(parent,"NativeTableTrim");
            Ignore(frame);
            frame.SetAsFirstSibling();
            if(sprite!=null && sprite.texture!=null && !sprite.packed)
            {
                var rect=sprite.rect;
                var tex=sprite.texture;
                // Source coordinates from UI_BackgroundTable (3863 x 2185).
                // Skip the perforated top rail. Row one already supplies the divider.
                const float leatherTop=36f, lowerEdge=119f;
                void Strip(string name,float a,float b,float x1,float x2,float u1,float u2)
                {
                    var piece=Box(frame,name);
                    Place(piece,a,0,b,1,x1,0,x2,0);
                    var raw=piece.gameObject.AddComponent<RawImage>();
                    raw.raycastTarget=false;
                    raw.texture=tex;
                    raw.uvRect=new Rect((rect.x+rect.width*u1/3863f)/tex.width,
                        (rect.yMax-rect.height*lowerEdge/2185f)/tex.height,
                        rect.width*(u2-u1)/3863f/tex.width,rect.height*(lowerEdge-leatherTop)/2185f/tex.height);
                }
                // Fixed ends retain the metalwork even when only one tab is visible.
                const int cap=88;
                Strip("Leather",0,1,cap-1,1-cap,212,3651);
                Strip("Left",0,0,0,cap,12,212);
                Strip("Right",1,1,-cap,0,3651,3851);
                return frame;
            }

            if(!warned)
            {
                warned=true;
                Main.Entry?.Logger.Warning("UI_BackgroundTable trim unavailable or atlas-packed. Using native header/selector fallback.");
            }
            var header=top.GetComponent<Image>();
            if(header==null || header.sprite==null) header=top.Find("Background")?.GetComponent<Image>();
            if(header!=null && header.sprite!=null) Paint(frame,header.color,header);
            var ornament=top.Find("Inventory/Separator")?.GetComponent<Image>();
            if(ornament!=null && ornament.sprite!=null)
            {
                foreach(int side in new[]{0,1})
                {
                    var end=Box(frame,"Trim",side,0,side,1);
                    end.sizeDelta=new Vector2(ornament.rectTransform.rect.width,0);
                    Paint(end,ornament.color,ornament);
                }
            }
            return frame;
        }

        internal static RectTransform Shadow(RectTransform row,Image source)
        {
            var root=Box(row,"Shadow");
            Ignore(root);
            root.SetAsFirstSibling();
            for(int i=1;i<=6;i++)
            {
                var strip=Box(root,"Falloff");
                Place(strip,0,0,1,0,i,-i*1.5f,-i,0);
                Paint(strip,new Color(0,0,0,.065f),source);
            }
            return root;
        }
    }
}
