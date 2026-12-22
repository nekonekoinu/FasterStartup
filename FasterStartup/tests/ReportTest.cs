// The problem report's zip made from the real logs (read only), in the output folder: nothing personal may be left in it.
// Arguments: folder of FasterStartup.dll, Managed, user data folder, output folder.
using System;using System.Collections.Generic;using System.Diagnostics;using System.IO;using System.IO.Compression;using System.Linq;using System.Reflection;using System.Text;using System.Text.RegularExpressions;
static class ReportTest{
 const BindingFlags F=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;static int bad;
 static void Is(bool ok,string what){if(!ok)bad++;Console.WriteLine((ok?"ok      ":"FAILED  ")+what);}
 static int Main(string[] a){AppDomain.CurrentDomain.AssemblyResolve+=(o,e)=>{string f=new AssemblyName(e.Name).Name+".dll";foreach(var d in new[]{AppDomain.CurrentDomain.BaseDirectory,a[0],a[1]}){var p=Path.Combine(d,f);if(File.Exists(p))return Assembly.LoadFrom(p);}return null;};
  var t=Assembly.LoadFrom(Path.Combine(a[0],"FasterStartup.dll")).GetType("FasterStartup.BugReport");
  string zip=Path.Combine(a[3],"report.zip");var w=Stopwatch.StartNew();
  t.GetMethod("WriteZip",F).Invoke(null,new object[]{zip,a[2],(Func<List<string>,string>)(n=>string.Join("\n",n)+"\nprobe C:\\Users\\"+Environment.UserName+"\\x "+Environment.MachineName+" someone@example.com 76561190000000000")});
  Console.WriteLine("made in {0:N1} s, {1:N0} KB",w.Elapsed.TotalSeconds,new FileInfo(zip).Length/1024);
  using(var z=ZipFile.OpenRead(zip))foreach(var e in z.Entries){string s;using(var r=new StreamReader(e.Open()))s=r.ReadToEnd();
   var hits=new[]{Regex.Escape(Environment.UserName),Regex.Escape(Environment.MachineName),@"7656119\d{10}",@"[A-Za-z0-9._%+-]+@[A-Za-z0-9-]+\.[A-Za-z]{2,}"}.Select(p=>Regex.Matches(s,p,RegexOptions.IgnoreCase).Count).ToArray();
   Is(hits.Sum()==0,e.FullName+" "+s.Length/1024+" KB, personal: "+string.Join("/",hits));if(e.FullName=="report.txt")Console.WriteLine(s);
   if(hits.Sum()>0)foreach(Match m in Regex.Matches(s,"(.{0,25})("+Regex.Escape(Environment.UserName)+")(.{0,12})",RegexOptions.IgnoreCase).Cast<Match>().Take(4))Console.WriteLine("    "+m.Value);}
  // A log over the limit: start and end are kept, whole lines, the middle marked.
  string big=Path.Combine(a[3],"big.log");File.WriteAllText(big,string.Join("\n",Enumerable.Range(0,900000).Select(i=>"行 "+i.ToString("D7"))));
  var args=new object[]{big,false};string b=(string)t.GetMethod("Read",F).Invoke(null,args);var L=b.Split('\n');
  Is((bool)args[1]&&L[0]=="行 0000000"&&L.Last()=="行 0899999"&&L.Count(x=>x=="[...]")==1&&L.All(x=>x=="[...]"||Regex.IsMatch(x,@"^行 \d{7}$")),"long log cut in the middle: "+L.Length+" of 900000 lines");File.Delete(big);
  Console.WriteLine("failures: "+bad);return bad;}}
