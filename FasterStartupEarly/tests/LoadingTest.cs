// The index while libraries are loaded, over real mod folders (read only): the answers must stay those of the game's own
// code when entries come and go, on other threads and after a failure. Nothing is deleted from disk (RemoveEntry only
// forgets the entry). Arguments: folder of FasterStartup.Early.dll (.early), Managed, pdx_mods, parts, part, queries.
using System;using System.Collections.Generic;using System.IO;using System.Linq;using System.Reflection;using System.Threading;
using Colossal;using Colossal.IO.AssetDatabase;using HarmonyLib;
class Src:FileSystemDataSource
{
    public Src(string root):base("test",root,DefaultAssetFactory.instance,0L){}
    public void Add(string dir){int s=Path.GetDirectoryName(dir).Length+1;PopulateFromDirectory(dir,true,CancellationToken.None,null,s).Wait();PopulateFromDirectory(dir,false,CancellationToken.None,null,s).Wait();}
    public void Forget(Hash128 guid){RemoveEntry(guid);}
    public IReadOnlyDictionary<Hash128,EntryInfo> All{get{return GetEntries();}}
}
static class LoadingTest
{
    const BindingFlags F=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
    static int bad,n;static Type lp;
    static void Is(bool ok,string what){n++;if(!ok)bad++;Console.WriteLine((ok?"ok      ":"FAILED  ")+what);}
    static object Get(string f){return lp.GetField(f,F).GetValue(null);}
    static object Call(string m,params object[] a){return lp.GetMethod(m,F).Invoke(null,a);}
    static int Main(string[] a){AppDomain.CurrentDomain.AssemblyResolve+=(o,e)=>{string f=new AssemblyName(e.Name).Name+".dll";foreach(var d in new[]{AppDomain.CurrentDomain.BaseDirectory,a[0],a[1]}){var p=Path.Combine(d,f);if(File.Exists(p))return Assembly.LoadFrom(p);}return null;};return Run(a);}
    static int Run(string[] a)
    {
        var src=new Src(a[2]);var dirs=Directory.GetDirectories(a[2]).Where((d,i)=>i%int.Parse(a[3])==int.Parse(a[4])).Select(d=>d.Replace('\\','/')).ToList();
        foreach(var d in dirs)src.Add(d);Console.WriteLine("{0} mods, {1} files",dirs.Count,src.All.Count);
        lp=Assembly.LoadFrom(Path.Combine(a[0],"FasterStartup.Early.dll")).GetType("FasterStartup.LookupPatches");
        Call("PatchExists",new Harmony("t"));Call("PatchLoading",new Harmony("t"));
        var rnd=new Random(5);var q=new List<Tuple<AssetDataPath,Type>>();
        foreach(var e in src.All.Values.Where(x=>x.type==typeof(ExecutableAsset)||x.type==typeof(PackageAsset)||rnd.Next(300)==0))
        {
            string sub=Path.GetDirectoryName(e.relativePath).Replace('\\','/');
            q.Add(Tuple.Create(AssetDataPath.Create(sub,e.fileName,EscapeStrategy.None),e.type));
            q.Add(Tuple.Create(AssetDataPath.Create(sub,e.fileName+"_win_x86_64",EscapeStrategy.None),typeof(ExecutableAsset))); // what LoadAssemblyImpl asks
        }
        q=q.OrderBy(x=>rnd.Next()).Take(int.Parse(a[5])).ToList();
        Func<List<string>> ask=()=>q.Select(x=>{Hash128 g;bool f=src.Exists(x.Item1,x.Item2,out g);return f+" "+g;}).ToList();
        Func<List<string>> game=()=>{bool s=(bool)Get("s_Active");lp.GetField("s_Active",F).SetValue(null,false);var r=ask();lp.GetField("s_Active",F).SetValue(null,s);return r;};
        Func<int> served=()=>(int)Get("s_Queries");
        var truth=ask();Is(served()==0,"outside of the loading: the game's own code");
        Call("InitializePrefix");ask();Is(served()==0,"between two libraries (OnLoad of a mod): the game's own code");
        var st=new object[]{false};lp.GetMethod("LoadPrefix",F).Invoke(null,st);var st2=new object[]{true};lp.GetMethod("LoadPrefix",F).Invoke(null,st2);
        Is(!(bool)st[0]&&(bool)st2[0],"nested loading remembers its caller");Call("LoadFinalizer",st2[0]);Is((bool)Get("s_Active"),"still on after the inner one");
        Is(ask().SequenceEqual(truth),"same answers: "+q.Count+" queries, "+truth.Count(x=>x[0]=='T')+" found");Is(served()==q.Count-3,"index used for all but 3");
        int s0=served();List<string> other=null;var t=new Thread(()=>other=ask());t.Start();t.Join();Is(other.SequenceEqual(truth)&&served()==s0,"another thread: the game's own code, same answers");
        // Entries that were found disappear.
        var found=truth.Where(x=>x[0]=='T').Select(x=>x.Substring(5)).Distinct().ToList();var byId=src.All.ToDictionary(k=>k.Key.ToString(),k=>k);
        var gone=found.Take(15).Select(x=>byId[x]).ToList();foreach(var g in gone)src.Forget(g.Key);
        var now=game();Is(!now.SequenceEqual(truth),"15 entries forgotten: the game answers differently");Is(ask().SequenceEqual(now),"  and so does the index");
        // They come back, with as many others gone: the number of entries is the same as when the index was built.
        int count=src.All.Count;var others=found.Skip(15).Take(400).Select(x=>byId[x]).Where(k=>!k.Value.isPackaged&&k.Value.type!=typeof(PackageAsset)).Take(5).ToList();
        foreach(var g in gone.Select(k=>k.Value.path).Distinct())src.Add(Path.GetDirectoryName(g).Replace('\\','/').Substring(0,dirs[0].LastIndexOf('/')+1)+g.Substring(dirs[0].LastIndexOf('/')+1).Split('/')[0]);
        now=game();Is(ask().SequenceEqual(now),"entries registered again ("+count+" -> "+src.All.Count+"): same answers");
        count=src.All.Count;ask();foreach(var o in others)src.Forget(o.Key);foreach(var o in others)src.AddEntry(AssetDataPath.Create(o.Value.path.Substring(0,o.Value.path.LastIndexOf('/')),o.Value.fileNameWithExtension,true,EscapeStrategy.None),o.Value.type,Hash128.CreateGuid("x"+o.Key));
        now=game();var idx=ask();Is(others.Count>0&&src.All.Count==count,"same number of entries, "+others.Count+" of them exchanged");Is(!now.SequenceEqual(truth)&&idx.SequenceEqual(now),"  the index notices");
        // Changes from another thread while asking.
        bool stop=false;var w=new Thread(()=>{int i=0;while(!stop){var o=others[i++%others.Count];src.AddEntry(AssetDataPath.Create("fs_test_"+i,"nothing.dll",true,EscapeStrategy.None),typeof(ExecutableAsset),Hash128.CreateGuid("y"+i));Thread.Sleep(20);}});w.Start();var busy=ask();stop=true;w.Join();Is(busy.SequenceEqual(now),"entries added by another thread meanwhile: same answers, no failure");
        Is(!(bool)Get("s_Failed"),"no failure so far");
        Call("LoadFinalizer",st[0]);Call("InitializeFinalizer");Is(!(bool)Get("s_Active")&&!(bool)Get("s_Initializing")&&Get("s_Caches")==null,"everything released at the end");
        Is(typeof(FileSystemDataSource).GetField("onModified",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(src)==null,"no listener left at the data source");
        // A failure inside the index.
        var ef=lp.GetField("s_EntriesField",F);object keep=ef.GetValue(null);Call("ResolvePrefix");ef.SetValue(null,null);now=game();Is(ask().SequenceEqual(now)&&(bool)Get("s_Failed"),"failure: the game's own code, same answers");ef.SetValue(null,keep);
        Call("ResolveFinalizer");Call("InitializePrefix");Is(!(bool)Get("s_Initializing"),"  and off for the rest of the session");
        Console.WriteLine("{0} checks, failures: {1}",n,bad);return bad;
    }
}
