// Applies every patch to the real game assemblies, outside the game (nothing of the game is run).
using System;using System.IO;using System.Linq;using System.Reflection;using System.Collections;
static class PatchTest{static int Main(string[] a){
 AppDomain.CurrentDomain.AssemblyResolve+=(o,e)=>{string n=new AssemblyName(e.Name).Name+".dll";foreach(var d in a.Take(2)){var p=Path.Combine(d,n);if(File.Exists(p))return Assembly.LoadFrom(p);}return null;};
 return Run(Path.Combine(a[0],"FasterStartup.Early.dll"),a[2]);}
 static int Run(string dll,string mode){int bad=0;var asm=Assembly.LoadFrom(dll);const BindingFlags F=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
 var h=new HarmonyLib.Harmony("test");var tp=asm.GetType("FasterStartup.TimingPatches");
 foreach(object t in (IEnumerable)tp.GetMethod("Targets",F).Invoke(null,new object[]{true})){string n=(string)t.GetType().GetField("Name").GetValue(t);try{var m=((Func<MethodInfo>)t.GetType().GetField("Find").GetValue(t))();Console.WriteLine("found  "+m.DeclaringType.Name+"."+m.Name+"("+string.Join(", ",m.GetParameters().Select(p=>p.ParameterType.Name))+")");if(mode=="patch"){tp.GetMethod("Patch",F).Invoke(null,new[]{h,t});Console.WriteLine("  patched");}}catch(Exception e){bad++;Console.WriteLine("FAILED "+n+": "+(e.InnerException??e).ToString().Split('\n')[0]);}}
 if(mode=="patch"){var lp=asm.GetType("FasterStartup.LookupPatches");foreach(var n in new[]{"PatchRegistration","PatchPackages","PatchExists","PatchLoading"})try{lp.GetMethod(n,F).Invoke(null,new object[]{h});Console.WriteLine("OK "+n);}catch(Exception e){bad++;Console.WriteLine("FAILED "+n+": "+(e.InnerException??e));}}
 if(mode=="patch")try{asm.GetType("FasterStartup.WaitPatches").GetMethod("Patch",F).Invoke(null,new object[]{h});Console.WriteLine("OK WaitPatches");}catch(Exception e){bad++;Console.WriteLine("FAILED WaitPatches: "+(e.InnerException??e));}
 Console.WriteLine("failures: "+bad);return bad;}}
