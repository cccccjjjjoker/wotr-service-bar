using System;
using System.Linq;
using System.Collections.Generic;
using WotRServiceBar;

static class Scenarios
{
    static int checks;
    static void Check(bool value)
    {
        if(!value) throw new Exception("Routing failure at check "+checks);
        checks++;
    }
    public static void Run()
    {
        Check(Routing.Allocate(12000,new[]{12000,12001,12003},new[]{12002,12004})==12005);
        Check(Routing.Allocate(12000,new[]{51,52},new[]{12000})==12000);
        Check(!Routing.LegacySphere(new[]{51,52},new[]{"Spheres","DCE_MechAugmentTab"}));
        Check(!Routing.LegacySphere(new[]{51},new[]{"Spheres","DCE_MechAugmentTab"}));
        for(int mask=0;mask<32;mask++)
        {
            var ids=new List<int>{2,4,5,6,7,8};
            if((mask&1)!=0) ids.Add(9);
            if((mask&2)!=0) ids.Add(50);
            if((mask&4)!=0) ids.Insert(ids.IndexOf(5)+1,51);
            if((mask&8)!=0) ids.Insert(ids.IndexOf(6)+1,52);
            if((mask&16)!=0) ids.Insert(Routing.InsertBeforeVisual(ids),12000);
            if(ids.Contains(50)) Check(ids.Last()==50);
            string Name(int id)=>id==12000 ? "Example" : Routing.Native[id];
            var views=ids.Select(Name).ToList();
            if(!ids.Contains(9)) views.Add("Map");
            views.Reverse();
            var order=Routing.Order(ids.ToArray(),views.ToArray(),x=>x==12000 ? "Example" : null);
            Check(order!=null && order.Select(i=>views[i]).SequenceEqual(ids.Select(Name)));
            Check(order.Distinct().Count()==ids.Count);
        }
        Check(Routing.Order(new[]{51,51},new[]{"DCE_MechAugmentTab","Spheres"},_=>null)==null);
        Check(Routing.Order(new[]{52},new[]{"Foreign"},_=>null)==null);
        Check(Routing.ReturnTarget(9,i=>i!=9)==2);
        Check(Routing.ReturnTarget(5,i=>false)==2);
        Check(Routing.ReturnTarget(50,i=>true)==2);
        Check(Routing.ReturnTarget(0,i=>true)==2);
        foreach(int native in new[]{2,4,5,6,7,8,9}) Check(Routing.ReturnTarget(native,i=>true)==native);
        Check(Routing.Caption("va2.visual","VISUAL","",true)=="外观调整");
        Check(Routing.Caption("va2.visual","Visual",null,false)=="Visual");
        Check(Routing.Caption("dce.mech","Augments","",true)=="义体改造");
        Check(Routing.Caption("cotw.spheres","Spheres","  自定  ",true)=="自定");
        Check(Routing.Caption("other.example","VISUAL","",true)=="VISUAL");
        // UI_BackgroundTable ends its top rail at y=486.75. The rest of
        // Top (down to y=471.5) is transparent but still receives clicks.
        foreach(float scale in new[]{.75f,1f,1.25f,1.5f,2f,3f})
        foreach(int percent in Enumerable.Range(85,16))
        {
            var row=new Routing.RowGeometry(68.5f,percent,scale);
            float upper=540-row.Drop;
            float bottom=upper-row.Height;
            Check(Math.Abs((upper-486.75f)*scale-2f)<.001f);
            Check(Math.Abs(row.Height-53.25f*percent/100f)<.001f);
            Check(Math.Abs(471.5f-bottom-row.Extra)<.001f);
            Check(row.Extra>0 && row.Extra<row.Height);
        }
        var normal=new Routing.RowGeometry(68.5f,92,1);
        Check(Math.Abs(normal.Height-48.99f)<.001f);
        Check(Math.Abs(normal.Drop-51.25f)<.001f);
        Check(Math.Abs(normal.Extra-31.74f)<.001f);
        Check(!Routing.TakeOver(50,null));
        Check(!Routing.TakeOver(50,false));
        Check(Routing.TakeOver(50,true));
        foreach(int other in new[]{0,2,4,5,6,7,8,9,51,52,12000})
            Check(!Routing.TakeOver(other,true));
        foreach(int width in new[]{320,640,960,1280,1920,2560,3440,3840})
        foreach(LayoutMode mode in Enum.GetValues(typeof(LayoutMode)))
            for(int count=0;count<=60;count++)
            {
                var p=new Routing.Plan(width,257.14285f,count,mode);
                Check(p.Hanging==(mode==LayoutMode.Hanging || (mode==LayoutMode.Auto && count<=3)));
                Check(p.Equal==(!p.Hanging && count>=4));
                Check(p.Capacity<=count && p.Capacity>=(count==0 ? 0 : 1));
                Check(p.Paging==(p.Capacity<count));
                Check(2*p.Inset+p.Width*p.Capacity<=width+.01f);
                if(count>0 && width>=640) Check(p.Width>=155.99f);
                if(count>0 && count<=3 && width>=960) Check(Math.Abs(p.Width-257.14285f)<.01f);
                if(p.Equal) Check(Math.Abs(p.Width*p.Capacity+2*p.Inset-width)<.01f);
            }
        foreach(int height in new[]{720,900,1080,1440,2160})
        {
            var gap=Routing.Inset(height,height*.095f,108);
            Check(gap>=0 && height*.095f+gap*.905f>=117.99f);
        }
        Console.WriteLine(checks+" layout and routing assertions OK");
    }
}
