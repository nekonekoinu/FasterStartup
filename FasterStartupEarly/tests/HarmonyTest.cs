// The Harmony inside FasterStartup.Early.dll must not be in the way of the one the mods bring (issue #1). The early part is
// started as UnityDoorstop does it and patches the game; then a newer 0Harmony is loaded the way the game does it, and a
// "mod" (NewMod.cs.txt, compiled against that 0Harmony) uses what only the newer one has.
// Arguments: FasterStartup.Early.dll, folder of the stubbed Unity module, Managed, a 0Harmony.dll of 2.3 or later, NewMod.dll
using System;using System.IO;using System.Linq;using System.Reflection;
static class HarmonyTest{
 static int bad;static void Is(bool ok,string what){Console.WriteLine((ok?"OK     ":"FAILED ")+what);if(!ok)bad++;}
 static Exception In(Exception e){return e is TargetInvocationException?e.InnerException:e;}
 static int Main(string[] a){
  AppDomain.CurrentDomain.AssemblyResolve+=(o,e)=>{string n=new AssemblyName(e.Name).Name+".dll";foreach(var d in new[]{a[1],a[2]}){var p=Path.Combine(d,n);if(File.Exists(p))return Assembly.LoadFrom(p);}return null;};
  const BindingFlags F=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
  var early=Assembly.LoadFrom(a[0]);early.GetType("Doorstop.Entrypoint").GetMethod("Start",F).Invoke(null,null);
  var patches=early.GetType("FasterStartup.LookupPatches");
  foreach(var n in new[]{"PatchRegistration","PatchPackages","PatchExists","PatchLoading"})try{var m=patches.GetMethod(n,F);m.Invoke(null,new[]{Activator.CreateInstance(m.GetParameters()[0].ParameterType,"early")});Is(true,n);}catch(Exception e){Is(false,n+": "+In(e));}
  var mine=AppDomain.CurrentDomain.GetAssemblies().Where(x=>x.GetType("HarmonyLib.Harmony",false)!=null).Select(x=>x.GetName().Name+" "+x.GetName().Version).ToArray();
  Is(!mine.Any(x=>x.StartsWith("0Harmony")),"loaded before the mods: "+string.Join(", ",mine));
  string version=Assembly.Load(File.ReadAllBytes(a[3])).GetName().Version.ToString();
  try{string got=(string)Assembly.Load(File.ReadAllBytes(a[4])).GetType("NewMod").GetMethod("Run").Invoke(null,null);Is(got==version+" patched","the mod, made for "+version+", gets "+got);}catch(Exception e){Is(false,"the mod: "+In(e).GetType().Name+": "+In(e).Message);}
  Console.WriteLine("failures: "+bad);Console.Out.Flush();return bad;}}
