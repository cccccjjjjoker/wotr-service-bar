using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace WotRServiceBar
{
    // Retain VA2's original objects and values, never accumulate corrections
    // across layout changes. The label's Y is driven by the layout group.
    internal sealed class TabAlignment
    {
        readonly TMP_Text label;
        readonly Vector4 margin;
        readonly VerticalAlignmentOptions vertical;
        readonly HorizontalLayoutGroup group;
        readonly RectOffset padding;
        readonly TextAnchor alignment;
        readonly RectTransform hover;
        readonly Vector2 position;

        internal TabAlignment(Transform button,TMP_Text caption=null)
        {
            label=caption!=null ? caption : button.Find("Label")?.GetComponent<TMP_Text>();
            if(label!=null)
            {
                margin=label.margin;
                vertical=label.verticalAlignment;
            }
            group=button.GetComponent<HorizontalLayoutGroup>();
            if(group!=null)
            {
                padding=group.padding;
                alignment=group.childAlignment;
                group.childAlignment=TextAnchor.MiddleCenter;
                group.padding=new RectOffset(padding.left,padding.right,0,0);
            }
            hover=button.Find("HoverImage") as RectTransform;
            if(hover!=null) position=hover.anchoredPosition;
        }

        internal void Fit(float height)
        {
            float y=Routing.InkOffset(height);
            if(label!=null)
            {
                // Geometry centers the generated glyph bounds. Opposite margins
                // translate them without reducing TMP's auto-sizing area.
                label.verticalAlignment=VerticalAlignmentOptions.Geometry;
                label.margin=new Vector4(margin.x,-y,margin.z,y);
            }
            if(hover!=null)
            {
                float anchor=Mathf.Lerp(hover.anchorMin.y,hover.anchorMax.y,hover.pivot.y);
                hover.anchoredPosition=new Vector2(position.x,
                    Routing.HoverY(height,anchor,hover.pivot.y,hover.rect.height));
            }
        }

        internal void Restore()
        {
            if(label!=null)
            {
                label.margin=margin;
                label.verticalAlignment=vertical;
            }
            if(group!=null)
            {
                group.padding=padding;
                group.childAlignment=alignment;
            }
            if(hover!=null) hover.anchoredPosition=position;
        }
    }
}
