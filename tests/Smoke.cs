// Standalone CLR process. No Unity player, native UI, game startup or UMM entry point.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Collections.Generic;

class Smoke
{
    static Type Get(Assembly assembly,string name) { return assembly.GetType(name,true); }
    static void Assert(bool ok,string msg) { if(!ok) throw new Exception(msg); }
    static object Field(Type t,string name) { return t.GetField(name,BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static).GetRawConstantValue(); }
    static void Main(string[] args)
    {
        try { Run(args); }
        catch(Exception ex) {
            for(;ex!=null;ex=ex.InnerException) {
                Console.Error.WriteLine(ex.GetType().FullName);
                try { Console.Error.WriteLine(ex.Message); } catch {}
                try { Console.Error.WriteLine(ex.StackTrace); } catch {}
            }
            Environment.ExitCode=1;
        }
    }
    static void Run(string[] args)
    {
        string managed=Path.Combine(args[0],"Wrath_Data","Managed");
        Scenarios.Run();
        string umm=Path.Combine(managed,"UnityModManager");
        var harmony=Assembly.LoadFrom(Path.Combine(umm,"0Harmony.dll"));
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object sender, ResolveEventArgs e) {
            var file = new AssemblyName(e.Name).Name+".dll";
            if(file=="0Harmony.dll") return harmony;
            foreach(var dir in new[]{umm,managed}) {
                string path=Path.Combine(dir,file);
                if(File.Exists(path)) return Assembly.LoadFrom(path);
            }
            return null;
        };
        var dll=Assembly.LoadFrom(args[1]);
        var game=Assembly.LoadFrom(Path.Combine(managed,"Assembly-CSharp.dll"));
        VerifyLayering(dll);
        VerifyState(game,dll);
        if(args.Length>=6)
        {
            var va=Assembly.LoadFrom(args[5]);
            var patch=Get(va,"VisualAdjustments2.ServiceWindowsVM_ShowWindow_Patch");
            var editor=Get(va,"VisualAdjustments2.UI.ServiceWindowsPCViewModified");
            Assert(patch.GetField("swPCView").FieldType==editor,"VA2 editor field");
            Assert(patch.GetField("pcview").FieldType==editor.GetField("m_ServiceWindowMenuPcView").FieldType,"VA2 menu field");
            Console.WriteLine("VA2 optional editor and toolbar contracts OK");
        }
        var merge=Get(harmony,"HarmonyLib.HarmonyMethodExtensions").GetMethod("GetMergedFromMethod");
        var original=Get(harmony,"HarmonyLib.PatchTools").GetMethod("GetOriginalMethod",BindingFlags.NonPublic|BindingFlags.Static);
        void VerifyPatches(Type owner,int targetCount,int hookCount) {
        var targets=new HashSet<MethodInfo>();
        var hooks=0;
        foreach(var method in owner.GetMethods(BindingFlags.NonPublic|BindingFlags.Static)) {
            if (!method.CustomAttributes.Any(a=>a.AttributeType.Name=="HarmonyPatch")) continue;
            var info=merge.Invoke(null,new object[]{method});
            var mt=info.GetType().GetField("methodType");
            if(mt.GetValue(info)==null) mt.SetValue(info,Enum.ToObject(Get(harmony,"HarmonyLib.MethodType"),0));
            var target=(MethodInfo)original.Invoke(null,new object[]{info});
            Assert(target!=null,"Cannot resolve "+method.Name);
            foreach(var p in method.GetParameters()) {
                var type=p.ParameterType.IsByRef?p.ParameterType.GetElementType():p.ParameterType;
                if(p.Name=="__state") continue;
                if(p.Name=="__instance") Assert(type==target.DeclaringType,"Instance mismatch");
                else if(p.Name=="__result") Assert(type==target.ReturnType,"Result mismatch");
                else if(p.Name.StartsWith("___")) Assert(type==target.DeclaringType.GetField(p.Name.Substring(3),BindingFlags.Instance|BindingFlags.NonPublic).FieldType,"Field mismatch");
                else Assert(target.GetParameters().Any(a=>a.Name==p.Name && a.ParameterType==type),"Parameter mismatch");
            }
            targets.Add(target);
            hooks++;
            Console.WriteLine("Resolved "+method.Name+" -> "+target.DeclaringType.Name+"."+target.Name);
        }
        Assert(targets.Count==targetCount && hooks==hookCount,"Wrong number of patch targets");
        }
        VerifyPatches(Get(dll,"WotRServiceBar.Binding"),11,15);
        var full="Kingmaker.UI.MVVM._VM.ServiceWindows.";
        Type window=Get(game,full+"ServiceWindowsType");
        var routing=Get(dll,"WotRServiceBar.Routing");
        var flags=BindingFlags.NonPublic|BindingFlags.Static;
        var native=(Dictionary<int,string>)routing.GetField("Native",flags).GetValue(null);
        foreach(var id in new[]{2,4,5,6,7,8,9}) {
            var n=Enum.GetName(window,id);
            Assert(native[id]==(n=="CharacterInfo"?"Character":n=="LocalMap"?"Map":n),n);
        }
        var api=Get(dll,"WotRServiceBar.ServiceBar");
        var register=api.GetMethod("RegisterExisting");
        var key=new object[]{"thirdparty.one",125,"Custom","Body",80,null};
        register.Invoke(null,key);
        try { register.Invoke(null,key); throw new Exception("Duplicate key accepted"); }
        catch(TargetInvocationException ex){Assert(ex.InnerException is ArgumentException,"Invalid duplicate failure");}
        Assert(Get(dll,"WotRServiceBar.Binding").GetField("Add",flags).GetValue(null)!=null,"Missing AddDisposable");
        if(args.Length>=5) {
            var example=Get(Assembly.LoadFrom(args[4]),"Example.Workshop");
            example.GetMethod("Register").Invoke(null,null);
            var find=api.GetMethod("Find",flags);
            foreach(var pair in new Dictionary<int,string>{{51,"dce.mech"},{52,"cotw.spheres"},{12000,"example.workshop"}}) {
                var item=find.Invoke(null,new object[]{pair.Key});
                var field=item.GetType().GetField("Key",BindingFlags.Instance|BindingFlags.NonPublic);
                Assert((string)field.GetValue(item)==pair.Value,"Page registration mismatch");
            }
            Console.WriteLine("Verified sample page registration and both adapters.");
        }
        if(args.Length>=4) {
            var dce=Assembly.LoadFrom(args[2]);
            var cotw=Assembly.LoadFrom(args[3]);
            var mech=Get(dce,"DCE.Modules.MechAscension.MechServiceWindowPatches");
            Assert((string)Field(mech,"MenuTabObjectName")==native[51],"DCE tab mismatch");
            Assert(!dce.GetReferencedAssemblies().Any(r=>r.Name=="WotRServiceBar"),"DCE has a hard dependency");
            if(mech.GetMethod("Connect",flags)!=null) {
                VerifyPatches(mech,8,10);
                var connect=mech.GetMethod("Connect",flags);
                Assert(connect.Invoke(null,new object[]{null})==null,"No framework");
                Assert(connect.Invoke(null,new object[]{typeof(object)})==null,"Incompatible API");
                Assert(connect.Invoke(null,new object[]{api})==null,"Framework not initialized");
                Get(dll,"WotRServiceBar.Main").GetProperty("Ready",flags).SetValue(null,true);
                var launcher=connect.Invoke(null,new object[]{api}) as Action;
                Assert(launcher!=null,"DCE registration failed");
                Assert(api.GetMethod("Find",flags).Invoke(null,new object[]{51})==null,"Legacy DCE still registered");
                try { connect.Invoke(null,new object[]{api}); throw new Exception("DCE registered twice"); }
                catch(TargetInvocationException ex) { Assert(ex.GetBaseException() is ArgumentException,"Duplicate handler"); }
                Console.WriteLine("DCE optional handshake OK");
                RunMenus(game,dll,dce,mech,launcher);
            }
            Assert((string)Field(mech,"WindowObjectName")=="DCE_MechAugmentWindowPCView","DCE content");
            Assert(Get(dce,"DCE.Core.IconLoader").GetMethod("Load",new[]{typeof(string),typeof(string)})!=null,"DCE icon");
            var sphere=Get(cotw,"CallOfTheWild.Wrath.Prototype.SpheresUI");
            Assert((int)Field(sphere,"SpheresWindowType") is 51 or 52,"CotW tab mismatch");
            Assert(Get(cotw,"CallOfTheWild.Wrath.Prototype.SphereCreation").GetField("iconBase",flags)!=null,"CotW icon");
            Console.WriteLine("Verified both archived mod DLLs.");
        }
        Console.WriteLine("Offline smoke OK");
    }

    // Inspect the built assembly without invoking Unity native methods.
    static void VerifyLayering(Assembly dll)
    {
        using var file=File.OpenRead(dll.Location);
        using var pe=new PEReader(file);
        var md=pe.GetMetadataReader();
        var refs=md.MemberReferences.ToLookup(h=>md.GetString(md.GetMemberReference(h).Name));
        Assert(!refs.Contains("set_overrideSorting") && !refs.Contains("set_sortingOrder"),"Unexpected canvas override");
        Assert(!md.TypeReferences.Any(h=>md.GetString(md.GetTypeReference(h).Name)=="GraphicRaycaster"),"Extra raycaster");
        Assert(!md.MethodDefinitions.Any(h=>md.GetString(md.GetMethodDefinition(h).Name)=="Update"),"Frame polling");
        Assert(!dll.GetReferencedAssemblies().Any(a=>a.Name=="VisualAdjustments2"),"VA2 hard dependency");
        var bar=Get(dll,"WotRServiceBar.Bar");
        const BindingFlags instance=BindingFlags.NonPublic|BindingFlags.Instance;
        var bytes=bar.GetMethod("Mount",instance).GetMethodBody().GetILAsByteArray();
        // ldfld Bar.dock followed by callvirt Transform.SetAsLastSibling.
        int dock=bar.GetField("dock",instance).MetadataToken;
        int last=MetadataTokens.GetToken(refs["SetAsLastSibling"].Single());
        byte[] move=[0x7b,..BitConverter.GetBytes(dock),0x6f,..BitConverter.GetBytes(last)];
        Assert(bytes.AsSpan().IndexOf(move)>=0,"Second row must draw after Top");
        Assert(Get(dll,"WotRServiceBar.WingGraphic").BaseType.Name=="MaskableGraphic","Hanging mesh base");
        Console.WriteLine("Dock order, inherited canvases, hanging mesh and event-driven UI OK");
    }

    static void VerifyState(Assembly game,Assembly dll)
    {
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
        var settings=Get(dll,"WotRServiceBar.Settings");
        var serializer=new System.Xml.Serialization.XmlSerializer(settings);
        var old=serializer.Deserialize(new StringReader("<Settings><Emblems>true</Emblems><Order><string>dce.mech</string></Order></Settings>"));
        settings.GetMethod("Normalize",flags).Invoke(old,null);
        Assert((int)settings.GetField("HeightPercent").GetValue(old)==92,"Migration height");
        Assert(((List<string>)settings.GetField("Order").GetValue(old)).Single()=="dce.mech","Migration order");
        var tab=settings.GetMethod("Get",flags).Invoke(old,new object[]{"va2.visual"});
        tab.GetType().GetField("Alias").SetValue(tab,"My Visual");
        tab.GetType().GetField("Hidden").SetValue(tab,true);
        var writer=new StringWriter();
        serializer.Serialize(writer,old);
        var copy=serializer.Deserialize(new StringReader(writer.ToString()));
        var saved=settings.GetMethod("Get",flags).Invoke(copy,new object[]{"va2.visual"});
        Assert((bool)saved.GetType().GetField("Hidden").GetValue(saved) &&
            (string)saved.GetType().GetField("Alias").GetValue(saved)=="My Visual","Settings round trip");
        Console.WriteLine("Legacy order and UMM XML round trip OK");

        const string ns="Kingmaker.UI.MVVM._VM.ServiceWindows.Menu.";
        var menu=Get(game,ns+"ServiceWindowsMenuVM");
        var item=Get(game,ns+"ServiceWindowsMenuEntityVM");
        var id=item.GetField("ServiceWindowsType");
        var elements=(System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(item));
        foreach(int n in new[]{2,4,5,6,7,8,9,51,52,12000,50})
            elements.Add(Activator.CreateInstance(item,Enum.ToObject(id.FieldType,n)));
        var radio=Activator.CreateInstance(menu.GetField("SelectionGroup").FieldType,elements,null,true);
        var binding=Get(dll,"WotRServiceBar.Binding");
        var scope=Get(dll,"WotRServiceBar.Binding+SelectorState");
        var collection=radio.GetType().GetField("EntitiesCollection");
        var original=(System.Collections.IList)collection.GetValue(radio);
        for(int pass=0;pass<3;pass++)
        {
            var state=Activator.CreateInstance(scope);
            scope.GetMethod("IsolateVisual",flags).Invoke(state,new[]{radio});
            var projected=(System.Collections.IList)collection.GetValue(radio);
            projected.Add(elements[elements.Count-1]);
            binding.GetMethod("RestoreList",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{null,state});
            Assert(ReferenceEquals(original,collection.GetValue(radio)) && original.Count==11,"VA2 duplicate escaped");
        }
        Console.WriteLine("3 VA2 duplicate/rebind cycles OK");
        var model=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(menu);
        menu.GetField("m_EntitiesList",flags).SetValue(model,elements);
        menu.GetField("m_SelectedEntity",flags).SetValue(model,radio.GetType().GetField("SelectedEntity").GetValue(radio));
        foreach(int target in new[]{2,4,5,6,7,8,9,51,52,12000,50,9,50,2})
        {
            var entry=elements.Cast<object>().Single(e=>(int)id.GetValue(e)==target);
            if(target>=50) item.GetMethod("SetSelectedFromView").Invoke(entry,new object[]{true});
            else menu.GetMethod("SelectWindow").Invoke(model,new[]{Enum.ToObject(id.FieldType,target)});
            foreach(var e in elements)
            {
                var state=item.GetField("IsSelected").GetValue(e);
                Assert((bool)state.GetType().GetProperty("Value").GetValue(state)==(e==entry),"Radio selection "+target);
            }
        }
        Console.WriteLine("14 native radio transitions OK");
    }

    // Only substitute the menu constructor (it calls Game.Instance). Use the actual
    // game's entity and list types, and both built assemblies' registration hooks.
    static void RunMenus(Assembly game, Assembly bar, Assembly dce, Type mech, Action launcher)
    {
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Static;
        const string ns="Kingmaker.UI.MVVM._VM.ServiceWindows.";
        var model=Get(game,ns+"Menu.ServiceWindowsMenuVM");
        var entity=Get(game,ns+"Menu.ServiceWindowsMenuEntityVM");
        var id=entity.GetField("ServiceWindowsType");
        var binding=Get(bar,"WotRServiceBar.Binding");
        var settings=Activator.CreateInstance(Get(dce,"DCE.Settings"));
        Get(dce,"DCE.Main").GetProperty("Settings").SetValue(null,settings);
        var api=Get(bar,"WotRServiceBar.ServiceBar");
        var module=((System.Collections.IEnumerable)api.GetProperty("Pages",flags).GetValue(null))
            .Cast<object>().Single(m=>(string)m.GetType().GetField("Key",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(m)=="dce.mech");
        int preferred=(int)module.GetType().GetField("Type",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(module);
        object EnumId(int i)=>Enum.ToObject(id.FieldType,i);
        int cases=0;
        foreach(int sphere in new[]{0,51,52})
        for(int mask=0;mask<32;mask++)
        {
            bool hosted=(mask&1)!=0, global=(mask&2)!=0, visual=(mask&4)!=0, collision=(mask&8)!=0, enabled=(mask&16)!=0;
            var menu=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(model);
            model.BaseType.GetField("m_Disposables",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(menu,new List<IDisposable>());
            var ids=new List<int>{1,2,3,4,5,6,7,8};
            if(!global) ids.Add(9);
            if(sphere==51) ids.Add(51);
            if(sphere==52) ids.Insert(ids.IndexOf(6)+1,52);
            int preferredSlot=hosted ? preferred : 15100;
            if(collision) ids.Add(preferredSlot);
            if(visual) ids.Add(50);
            var entries=(System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(entity));
            foreach(int n in ids) entries.Add(Activator.CreateInstance(entity,EnumId(n)));
            var existing=entries.Cast<object>().ToArray();
            settings.GetType().GetField("EnableMechServiceTab").SetValue(settings,enabled);
            mech.GetField("openHosted",flags).SetValue(null,hosted?launcher:null);
            for(int pass=0;pass<2;++pass)
            {
                mech.GetMethod("AddStandalone",flags).Invoke(null,new[]{menu,entries});
                if(hosted) binding.GetMethod("RegisterPages",flags).Invoke(null,new[]{menu,entries});
            }
            var added=entries.Cast<object>().Except(existing).ToList();
            Assert(entries.Cast<object>().Where(existing.Contains).SequenceEqual(existing),"Changed foreign order");
            Assert(entries.Cast<object>().Select(e=>(int)id.GetValue(e)).Distinct().Count()==entries.Count,"Duplicate allocation");
            Assert(!visual || (int)id.GetValue(entries[entries.Count-1])==50,"Lost VA2 tail");
            var groupField=model.GetField("SelectionGroup");
            var group=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(groupField.FieldType);
            var list=groupField.FieldType.GetField("EntitiesCollection");
            list.SetValue(group,Activator.CreateInstance(list.FieldType,entries));
            groupField.SetValue(menu,group);
            object[] parameters={menu,EnumId(preferredSlot)};
            bool result;
            if(hosted)
            {
                binding.GetField("requested",flags).SetValue(null,module);
                result=(bool)binding.GetMethod("ResolveRequest",flags).Invoke(null,parameters);
                binding.GetField("requested",flags).SetValue(null,null);
                Assert(!added.Any(e=>(int)id.GetValue(e)==15100),"Standalone leaked into hosted menu");
            }
            else
            {
                mech.GetField("opening",flags).SetValue(null,true);
                result=(bool)mech.GetMethod("RouteRequest",flags).Invoke(null,parameters);
                mech.GetField("opening",flags).SetValue(null,false);
                Assert(added.Count==(enabled?1:0),"Standalone duplicates");
            }
            Assert(result==enabled,"Wrong enabled state");
            if(enabled)
            {
                int actual=(int)parameters[1];
                Assert(added.Count(e=>(int)id.GetValue(e)==actual)==1 && !ids.Contains(actual),"Wrong direct route");
                Assert(collision==(actual!=preferredSlot),"Wrong reassignment");
                var allocated=entries.Cast<object>().Select(e=>(int)id.GetValue(e)).ToArray();
                var visible=allocated.Where(n=>n!=1 && n!=3).ToArray();
                var names=new List<string>{"Inventory","Character","Mythic","Spellbook","Journal","Encyclopedia","Map"};
                if(sphere==51) names.Add("Spheres");
                if(sphere==52) names.Insert(4,"Spheres");
                if(collision) names.Add("ThirdParty");
                if(visual) names.Add("Map(Clone)");
                string own=hosted?"WSB_Tab_"+preferred:"DCE_MechAugmentTab";
                if(hosted)
                {
                    var custom=added.ToDictionary(a=>(int)id.GetValue(a),a=>(int)id.GetValue(a)==actual?own:"Example");
                    names.AddRange(custom.Values);
                    bool legacy=WotRServiceBar.Routing.LegacySphere(visible,names.ToArray());
                    Assert(legacy==(sphere==51),"Legacy sphere detection");
                    var order=WotRServiceBar.Routing.Order(visible,names.ToArray(),n=>
                        legacy && n==51?"Spheres":custom.TryGetValue(n,out var name)?name:null);
                    Assert(order!=null,"Incomplete menu plan");
                    names=order.Select(i=>names[i]).ToList();
                }
                else
                {
                    var index=Get(dce,"DCE.Modules.MechAscension.MechMenuRoute").GetMethod("VisibleIndex",flags);
                    if(global) names.Remove("Map");
                    names.Insert((int)index.Invoke(null,new object[]{allocated,actual}),own);
                }
                Assert(names.Count==visible.Length && names.Distinct().Count()==visible.Length,"Missing or duplicate buttons");
                Assert(names[Array.IndexOf(visible,6)]=="Spellbook" && names[Array.IndexOf(visible,actual)]==own,"Spellbook lost");
                if(sphere!=0) Assert(names[Array.IndexOf(visible,sphere)]=="Spheres","Spheres lost");
                if(visual) Assert(names.Last()=="Map(Clone)","VA2 moved");

                // Exercise the actual full-screen routing when another page has the
                // preferred ID. The hook may only claim the item it registered.
                var vmType=Get(game,ns+"ServiceWindowsVM");
                var vm=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(vmType);
                var menuField=vmType.GetField("ServiceWindowsMenuVM");
                menuField.SetValue(vm,Activator.CreateInstance(menuField.FieldType,menu));
                var router=hosted ? binding : mech;
                var screen=router.GetMethod("Screen",flags);
                var mode=screen.GetParameters()[1].ParameterType.GetElementType();
                foreach(int target in new[]{actual,6,51,52,actual,2,preferredSlot})
                {
                    router.GetMethod("BeforeShow",flags).Invoke(null,new[]{vm,EnumId(target)});
                    object[] output={EnumId(target),Enum.Parse(mode,"Unknown")};
                    screen.Invoke(null,output);
                    Assert(output[1].ToString()==(target==actual?"SpellBook":"Unknown"),"Full-screen route leaked");
                }
            }
            ++cases;
        }
        Console.WriteLine(cases+" registration and launcher scenarios OK");
    }
}
