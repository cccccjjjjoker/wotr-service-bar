using UnityEngine;
using UnityEngine.UI;
using static WotRServiceBar.NativeUI;

namespace WotRServiceBar
{
    // One textured pass and one white-texture pass. Vertex colors on the
    // latter are independent of the brightness of the leather underneath.
    internal sealed class WingGraphic : MaskableGraphic
    {
        Texture table;
        Rect uv;
        bool trim;
        public override Texture mainTexture => table!=null ? table : base.mainTexture;

        internal static WingGraphic Create(RectTransform row,RectTransform full)
        {
            var root=Box(row,"Hanging");
            NativeFrame.Ignore(root);
            root.SetAsFirstSibling();
            var skin=root.gameObject.AddComponent<WingGraphic>();
            skin.raycastTarget=false;
            var source=full.Find("Leather")?.GetComponent<RawImage>();
            if(source!=null)
            {
                skin.table=source.texture;
                skin.uv=source.uvRect;
            }
            var edge=Box(root,"IronAndShadow").gameObject.AddComponent<WingGraphic>();
            edge.raycastTarget=false;
            edge.trim=true;
            return skin;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect=rectTransform.rect;
            float w=rect.width,h=rect.height;
            if(w<=0 || h<=0) return;
            float taper=Routing.WingInset(w,h);
            // Local coordinates start at the lower left. Map both axes
            // linearly, including the recessed ends of the lower rail.
            void Vertex(float x,float y,Color c)
            {
                vh.AddVert(new Vector3(rect.xMin+x,rect.yMin+y,0),c,
                    new Vector2(uv.x+uv.width*x/w,uv.y+uv.height*y/h));
            }
            void Finish()
            {
                int i=vh.currentVertCount-4;
                vh.AddTriangle(i,i+1,i+2);
                vh.AddTriangle(i,i+2,i+3);
            }
            float slope=taper/h;
            float projection=Mathf.Sqrt(1+slope*slope);
            float iron=4*projection,bronze=1.2f*projection;
            if(!trim)
            {
                Color tint=table!=null ? Color.white : new Color32(33,16,14,255);
                // Begin beneath the opaque iron so the outside AA stays transparent.
                float inset=Mathf.Min(iron*.5f,(w-2*taper)*.25f);
                Vertex(taper+inset,0,tint);
                Vertex(inset,h,tint);
                Vertex(w-inset,h,tint);
                Vertex(w-taper-inset,0,tint);
                Finish();
                return;
            }

            float fall=Mathf.Min(9,(w-2*taper)*.25f);
            Color shadow=new Color(0,0,0,.34f);
            Vertex(taper+fall,-fall,Color.clear);
            Vertex(taper,0,shadow);
            Vertex(w-taper,0,shadow);
            Vertex(w-taper-fall,-fall,Color.clear);
            Finish();

            float pixel=projection/Mathf.Max(.01f,canvas!=null ? canvas.rootCanvas.scaleFactor : 1f);
            float feather=Mathf.Min(iron*.5f,pixel);
            Color metal=new Color32(26,25,26,255),copper=new Color32(147,101,54,255);
            Color clearMetal=new Color(metal.r,metal.g,metal.b,0);
            Color clearCopper=new Color(copper.r,copper.g,copper.b,0);
            void Band(float outer,float inner,Color a,Color b)
            {
                Vertex(taper+outer,0,a); Vertex(outer,h,a);
                Vertex(inner,h,b); Vertex(taper+inner,0,b);
                Finish();
                Vertex(w-taper-inner,0,b); Vertex(w-inner,h,b);
                Vertex(w-outer,h,a); Vertex(w-taper-outer,0,a);
                Finish();
            }
            float blend=Mathf.Min(bronze*.5f,pixel*.5f);
            Band(0,feather,clearMetal,metal);
            Band(feather,iron-blend,metal,metal);
            Band(iron-blend,iron+blend,metal,copper);
            Band(iron+blend,iron+bronze-blend,copper,copper);
            Band(iron+bronze-blend,iron+bronze+blend,copper,clearCopper);
        }
    }
}
