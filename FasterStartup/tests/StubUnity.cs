// A copy of a Unity module whose native methods do nothing, so that the game's assemblies can be loaded outside the game.
using System;using System.Linq;using Colossal.Mono.Cecil;using Colossal.Mono.Cecil.Cil;
static class StubUnity{static void Main(string[] a){var r=new DefaultAssemblyResolver();r.AddSearchDirectory(a[2]);
 using(var asm=AssemblyDefinition.ReadAssembly(a[0],new ReaderParameters{AssemblyResolver=r})){int n=0;
 foreach(var t in asm.MainModule.GetTypes())foreach(var m in t.Methods.Where(x=>x.IsInternalCall)){m.IsInternalCall=false;m.IsIL=true;m.Body=new MethodBody(m);m.Body.InitLocals=true;var il=m.Body.GetILProcessor();
  if(m.ReturnType.FullName=="System.String")il.Emit(OpCodes.Ldstr,"C:/none");else if(m.ReturnType.FullName!="System.Void"){var v=new VariableDefinition(m.ReturnType);m.Body.Variables.Add(v);il.Emit(OpCodes.Ldloc,v);}il.Emit(OpCodes.Ret);n++;}
 asm.Write(a[1]);Console.WriteLine("stubbed "+n);}}}
