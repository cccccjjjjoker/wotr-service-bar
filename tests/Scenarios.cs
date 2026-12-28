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
        foreach(int width in new[]{640,960,1280,1920,2560,3840})
            for(int count=1;count<=20;count++)
            {
                var n=Routing.Capacity(width,count);
                Check(n>=1 && n<=count && (width-(count>n?248:152))/n>=186);
            }
        foreach(int height in new[]{720,900,1080,1440,2160})
        {
            var gap=Routing.Inset(height,height*.095f,108);
            Check(gap>=0 && height*.095f+gap*.905f>=117.99f);
        }
        Console.WriteLine(checks+" layout and routing assertions OK");
    }
}
