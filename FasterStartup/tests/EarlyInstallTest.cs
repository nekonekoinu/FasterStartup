// EarlyInstall in a made-up game folder. Compiled together with EarlyInstall.cs and LocalInstall.cs; needs UnityEngine only to compile.
// Arguments: the installer's .early folder.
using System;using System.Collections.Generic;using System.IO;using System.Linq;using System.Security.Cryptography;
namespace FasterStartup{static class EarlyInstallTest{static int n,bad;static void Is(bool ok,string what){n++;if(!ok){bad++;Console.WriteLine("FAILED "+what);}}
static string Snap(string d){return string.Join("\n",Directory.GetFileSystemEntries(d,"*",SearchOption.AllDirectories).OrderBy(x=>x,StringComparer.Ordinal).Select(f=>f.Substring(d.Length)+" "+(File.Exists(f)?BitConverter.ToString(MD5.Create().ComputeHash(File.ReadAllBytes(f))):"dir")));}
static bool Fails(Action a){try{a();return false;}catch(Exception){return true;}}
static int Main(string[] a){string src=a[0],root=Path.Combine(Path.GetTempPath(),"fs_early_"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);int temp0=Directory.GetFiles(Path.GetTempPath(),"FasterStartup-*.old").Length;
try{int g=0;Func<string> game=()=>{var d=Path.Combine(root,"g"+g++);Directory.CreateDirectory(d+"/Cities2_Data/Managed");File.WriteAllText(d+"/Cities2.exe","exe");File.WriteAllText(d+"/UnityPlayer.dll","unity");File.WriteAllText(d+"/Cities2_Data/Managed/Game.dll","game");return d;};
 var d1=game();var s0=Snap(d1);var e=new EarlyInstall(d1);Is(e.Current==EarlyInstall.State.None&&!e.HasOurs,"nothing at first");e.Remove();Is(Snap(d1)==s0,"remove without install changes nothing");
 e.Install(src);Is(e.Current==EarlyInstall.State.Complete&&e.HasOurs,"installed: "+e.Current);Is(e.InstalledVersion==LocalInstall.VersionOf(src+"/"+EarlyInstall.MainFile),"version "+e.InstalledVersion);
 Is(Directory.GetFiles(d1,"*",SearchOption.AllDirectories).Length==3+4,"four files added, no leftovers");foreach(var f in new[]{"winhttp.dll","doorstop_config.ini"})Is(File.ReadAllBytes(d1+"/"+f).SequenceEqual(File.ReadAllBytes(src+"/"+f)),"content "+f);
 var s1=Snap(d1);e.Install(src);Is(Snap(d1)==s1,"install again: same result");e.Remove();Is(Snap(d1)==s0,"removed without a trace");
 // Another framework.
 var d2=game();File.WriteAllText(d2+"/doorstop_config.ini","[General]\nenabled=true\ntarget_assembly=BepInEx\\core\\BepInEx.Preloader.dll\n");File.Copy(src+"/winhttp.dll",d2+"/winhttp.dll");var s2=Snap(d2);var e2=new EarlyInstall(d2);
 Is(e2.Current==EarlyInstall.State.Foreign&&!e2.HasOurs,"BepInEx with the very same winhttp.dll: foreign");Is(Fails(()=>e2.Install(src))&&Snap(d2)==s2,"  not installed over");e2.Remove();Is(Snap(d2)==s2,"  remove leaves it alone");
 var d3=game();File.WriteAllText(d3+"/winhttp.dll","something else");var s3=Snap(d3);var e3=new EarlyInstall(d3);Is(e3.Current==EarlyInstall.State.Foreign&&Fails(()=>e3.Install(src))&&Snap(d3)==s3,"unknown winhttp.dll: foreign, untouched");e3.Remove();Is(Snap(d3)==s3,"  remove leaves it alone");
 // Installed, then taken over by another framework.
 var d4=game();var e4=new EarlyInstall(d4);e4.Install(src);File.WriteAllText(d4+"/doorstop_config.ini","target_assembly=BepInEx\\core\\BepInEx.Preloader.dll\n");File.WriteAllText(d4+"/winhttp.dll","theirs");Is(e4.Current==EarlyInstall.State.Foreign&&e4.HasOurs,"taken over: foreign, ours still there");e4.Remove();Is(File.ReadAllText(d4+"/winhttp.dll")=="theirs"&&File.ReadAllText(d4+"/doorstop_config.ini").Contains("BepInEx")&&!Directory.Exists(d4+"/FasterStartup"),"  only ours removed");
 // Damage and repair.
 var d5=game();var e5=new EarlyInstall(d5);e5.Install(src);foreach(var f in new[]{"winhttp.dll","doorstop_config.ini","FasterStartup/FasterStartup.Early.dll"}){File.Delete(d5+"/"+f);Is(e5.Current==EarlyInstall.State.Incomplete,"without "+f+": incomplete");e5.Install(src);Is(Snap(d5)==s1,"  repaired");}
 File.WriteAllText(d5+"/FasterStartup/FasterStartup.Early.dll","broken");Is(e5.Current==EarlyInstall.State.Incomplete,"damaged: incomplete");e5.Install(src);Is(Snap(d5)==s1,"  repaired");
 File.WriteAllText(d5+"/FasterStartup/mine.txt","x");e5.Remove();Is(File.Exists(d5+"/FasterStartup/mine.txt")&&Directory.GetFiles(d5+"/FasterStartup").Length==1&&!File.Exists(d5+"/winhttp.dll"),"a file of the player stays");
 // Failures on the way: nothing half-done.
 var d6=game();var s6=Snap(d6);var e6=new EarlyInstall(d6);var part=Path.Combine(root,"part");Directory.CreateDirectory(part);foreach(var f in Directory.GetFiles(src).Where(x=>!x.EndsWith("winhttp.dll")))File.Copy(f,part+"/"+Path.GetFileName(f));Is(Fails(()=>e6.Install(part))&&Snap(d6)==s6,"source incomplete: nothing written");
 Directory.CreateDirectory(d6+"/winhttp.dll.new");Is(Fails(()=>e6.Install(src)),"last file cannot be written");Directory.Delete(d6+"/winhttp.dll.new");Is(Snap(d6)==s6,"  everything taken back");
 Directory.CreateDirectory(d6+"/winhttp.dll");Is(Fails(()=>e6.Install(src)),"last file cannot be put in place");Directory.Delete(d6+"/winhttp.dll");Is(Snap(d6)==s6,"  everything taken back");
 // In use, as in the running game.
 var d7=game();var s7=Snap(d7);var e7=new EarlyInstall(d7);e7.Install(src);var h=LoadLibrary(Path.GetFullPath(d7+"/winhttp.dll"));Is(h!=IntPtr.Zero,"library loaded, error "+System.Runtime.InteropServices.Marshal.GetLastWin32Error());e7.Install(src);Is(e7.Current==EarlyInstall.State.Complete,"update while in use");e7.Remove();Is(Snap(d7)==s7&&e7.Current==EarlyInstall.State.None,"removed while in use");e7.Install(src);Is(Snap(d7)==s1,"  and installed again");FreeLibrary(h);
 Is(!EarlyInstall.IsWine(),"this is Windows");
}finally{foreach(var f in Directory.GetFiles(Path.GetTempPath(),"FasterStartup-*.old"))try{File.Delete(f);}catch{}Directory.Delete(root,true);}Console.WriteLine("early install: "+n+" checks, "+bad+" failed");return bad;}
[System.Runtime.InteropServices.DllImport("kernel32",CharSet=System.Runtime.InteropServices.CharSet.Unicode,SetLastError=true)]static extern IntPtr LoadLibraryW(string f);static IntPtr LoadLibrary(string f){return LoadLibraryW(f.Replace('/','\\'));}
[System.Runtime.InteropServices.DllImport("kernel32")]static extern bool FreeLibrary(IntPtr h);}}
