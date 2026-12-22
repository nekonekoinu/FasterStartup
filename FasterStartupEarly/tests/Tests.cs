using System;using System.Collections.Generic;using System.IO;using System.Linq;using System.Diagnostics;
namespace FasterStartup{static class Tests{
 struct E{public string path,file;public bool pk;}
 // The loop of FileSystemDataSource.Exists, line by line.
 static bool Naive(List<E> es,string text,string text2,string value,bool flag,out int key){for(int i=0;i<es.Count;i++){var e=es[i];if(e.path.Equals(text2,StringComparison.OrdinalIgnoreCase)){if(flag&&!e.pk){key=i;return true;}if(e.file.Equals(value,StringComparison.OrdinalIgnoreCase)){key=i;return true;}}else if(e.path.Equals(text,StringComparison.OrdinalIgnoreCase)){key=i;return true;}}key=0;return false;}
 static int Main(string[] a){
  if(a[0]=="fp"){Console.WriteLine(Fingerprint.Of(a[1],a[2],a[3]));return 0;}
  int bad=0,hits=0,n=0;var r=new Random(7);
  for(int round=0;round<400;round++){var es=new List<E>();string[] d={"m1","M1","m2/x"},f={"a","B","b","c"};int c=r.Next(1,40);
   for(int i=0;i<c;i++){string dir=d[r.Next(3)],nm=f[r.Next(4)];int k=r.Next(3);es.Add(k==0?new E{path=dir+"/"+nm+".dll",file=nm+".dll"}:k==1?new E{path=dir+"/"+nm+".cok",file=nm+".cok"}:new E{path=dir+"/"+nm+".cok",file=f[r.Next(4)]+(r.Next(2)==0?".dll":".Prefab"),pk=true});}
   var ix=new PathIndex<int>();for(int i=0;i<es.Count;i++)ix.Add(i,es[i].path,es[i].file,es[i].pk);
   foreach(var dir in d)foreach(var nm in f)foreach(var flag in new[]{false,true}){string b=dir+"/"+nm,t=b+(flag?".cok":".dll"),t2=b+".cok",v=flag?null:nm+".dll";int k1,k2;bool x=Naive(es,t,t2,v,flag,out k1),y=ix.TryFind(t,t2,v,flag,out k2);n++;if(x)hits++;if(x!=y||(x&&k1!=k2))bad++;}}
  Console.WriteLine("lookup random: {0} queries, {1} hits, {2} differences",n,hits,bad);
  // Real files: every 40th mod folder against all paths.
  var L=File.ReadAllLines(a[1]).Select(l=>l.Split('\t')).ToList();var mods=L.Select(l=>l[0]).Distinct().ToList();var paths=L.Select(l=>l[1]).ToList();int pb=0;long tn=0,tf=0;int m=0;
  for(int i=0;i<mods.Count;i+=70){string p=a[2]+mods[i]+"/";var s=Stopwatch.StartNew();var x=new List<int>();for(int k=0;k<paths.Count;k++)if(paths[k].StartsWith(p))x.Add(k);tn+=s.ElapsedTicks;s.Restart();var y=new List<int>();for(int k=0;k<paths.Count;k++)if(PathPrefix.StartsWith(paths[k],p))y.Add(k);tf+=s.ElapsedTicks;m++;if(!x.SequenceEqual(y)||x.Count==0)pb++;}
  Console.WriteLine("prefix real: {0} mods x {1} files, {2} differences, {3:N0} ms -> {4:N0} ms per 100 mods",m,paths.Count,pb,tn*1e5/Stopwatch.Frequency/m,tf*1e5/Stopwatch.Frequency/m);
  return bad+pb;}}}
