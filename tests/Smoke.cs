// Standalone CLR process. No Unity player, native UI, game startup or UMM entry point.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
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
        var merge=Get(harmony,"HarmonyLib.HarmonyMethodExtensions").GetMethod("GetMergedFromMethod");
        var original=Get(harmony,"HarmonyLib.PatchTools").GetMethod("GetOriginalMethod",BindingFlags.NonPublic|BindingFlags.Static);
        var targets=new HashSet<MethodInfo>();
        var hooks=0;
        foreach(var method in Get(dll,"WotRServiceBar.Binding").GetMethods(BindingFlags.NonPublic|BindingFlags.Static)) {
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
        Assert(targets.Count==9 && hooks==10,"Wrong number of patch targets");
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
            Assert((int)Field(mech,"MechServiceWindowType")==51 && (string)Field(mech,"MenuTabObjectName")==native[51],"DCE tab mismatch");
            Assert((string)Field(mech,"WindowObjectName")=="DCE_MechAugmentWindowPCView","DCE content");
            Assert(Get(dce,"DCE.Core.IconLoader").GetMethod("Load",new[]{typeof(string),typeof(string)})!=null,"DCE icon");
            var sphere=Get(cotw,"CallOfTheWild.Wrath.Prototype.SpheresUI");
            Assert((int)Field(sphere,"SpheresWindowType")==52,"CotW tab mismatch");
            Assert(Get(cotw,"CallOfTheWild.Wrath.Prototype.SphereCreation").GetField("iconBase",flags)!=null,"CotW icon");
            Console.WriteLine("Verified both archived mod DLLs.");
        }
        Console.WriteLine("Offline smoke OK");
    }
}
