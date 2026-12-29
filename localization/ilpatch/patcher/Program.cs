using System;using System.Collections.Generic;using System.IO;using System.Linq;
using Mono.Cecil;using Mono.Cecil.Cil;
class P{
 static ModuleDefinition mod; static TypeDefinition zhType; static Dictionary<string,MethodDefinition> zhMethods;
 static TypeReference Imp(TypeReference t){ if(t==null)return null; if(t.FullName=="SDVMobileControls.GardenZh")return zhType; return mod.ImportReference(t); }
 static object RemapOperand(object op, Dictionary<Instruction,Instruction> map, Dictionary<VariableDefinition,VariableDefinition> vmap, Dictionary<ParameterDefinition,ParameterDefinition> pmap, TypeDefinition srcType){
  if(op is Instruction ins) return map[ins];
  if(op is Instruction[] arr) return arr.Select(x=>map[x]).ToArray();
  if(op is VariableDefinition vd) return vmap[vd];
  if(op is ParameterDefinition pd) return pmap[pd];
  if(op is MethodReference mr){
    if(mr.DeclaringType.FullName=="SDVMobileControls.GardenZh"){
      var m=zhMethods.Values.FirstOrDefault(x=>x.Name==mr.Name&&x.Parameters.Count==mr.Parameters.Count);
      if(m==null)throw new Exception("zh method not found "+mr.FullName); return m; }
    return mod.ImportReference(mr); }
  if(op is FieldReference fr){
    if(fr.DeclaringType.FullName=="SDVMobileControls.GardenZh"){
      var f=zhType.Fields.FirstOrDefault(x=>x.Name==fr.Name); if(f==null)throw new Exception("zh field "+fr.Name); return f; }
    return mod.ImportReference(fr); }
  if(op is TypeReference tr) return Imp(tr);
  return op; }
 static TypeDefinition MergeHelper(string helperPath){
  var asm=AssemblyDefinition.ReadAssembly(helperPath);
  var src=asm.MainModule.Types.First(t=>t.Name=="GardenZh");
  zhType=new TypeDefinition(src.Namespace,src.Name,src.Attributes,mod.ImportReference(src.BaseType));
  mod.Types.Add(zhType); zhMethods=new Dictionary<string,MethodDefinition>();
  foreach(var f in src.Fields){ var nf=new FieldDefinition(f.Name,f.Attributes,Imp(f.FieldType)); zhType.Fields.Add(nf); }
  // first pass method shells
  var shells=new Dictionary<MethodDefinition,MethodDefinition>();
  foreach(var m in src.Methods){
    var nm=new MethodDefinition(m.Name,m.Attributes,Imp(m.ReturnType));
    foreach(var p in m.Parameters) nm.Parameters.Add(new ParameterDefinition(p.Name,p.Attributes,Imp(p.ParameterType)));
    zhType.Methods.Add(nm); shells[m]=nm; zhMethods[m.Name+"|"+m.Parameters.Count]=nm; }
  foreach(var prop in src.Properties){
    var np=new PropertyDefinition(prop.Name,prop.Attributes,Imp(prop.PropertyType));
    if(prop.GetMethod!=null)np.GetMethod=shells[prop.GetMethod];
    if(prop.SetMethod!=null)np.SetMethod=shells[prop.SetMethod];
    zhType.Properties.Add(np); }
  foreach(var m in src.Methods){
    var nm=shells[m]; if(!m.HasBody)continue;
    var body=new MethodBody(nm); nm.Body=body; body.InitLocals=m.Body.InitLocals; body.MaxStackSize=Math.Max(8,m.Body.MaxStackSize);
    var vmap=new Dictionary<VariableDefinition,VariableDefinition>();
    foreach(var v in m.Body.Variables){ var nv=new VariableDefinition(Imp(v.VariableType)); body.Variables.Add(nv); vmap[v]=nv; }
    var pmap=new Dictionary<ParameterDefinition,ParameterDefinition>();
    for(int i=0;i<m.Parameters.Count;i++)pmap[m.Parameters[i]]=nm.Parameters[i];
    var map=new Dictionary<Instruction,Instruction>();
    foreach(var ins in m.Body.Instructions){ var ni=Instruction.Create(OpCodes.Nop); map[ins]=ni; }
    foreach(var ins in m.Body.Instructions){ var ni=map[ins]; ni.OpCode=ins.OpCode; ni.Operand=RemapOperand(ins.Operand,map,vmap,pmap,src); body.Instructions.Add(ni); }
    foreach(var eh in m.Body.ExceptionHandlers){
      var ne=new ExceptionHandler(eh.HandlerType);
      if(eh.TryStart!=null)ne.TryStart=map[eh.TryStart]; if(eh.TryEnd!=null)ne.TryEnd=map[eh.TryEnd];
      if(eh.HandlerStart!=null)ne.HandlerStart=map[eh.HandlerStart]; if(eh.HandlerEnd!=null)ne.HandlerEnd=map[eh.HandlerEnd];
      if(eh.FilterStart!=null)ne.FilterStart=map[eh.FilterStart];
      if(eh.CatchType!=null)ne.CatchType=Imp(eh.CatchType);
      body.ExceptionHandlers.Add(ne); } }
  return zhType; }
 static MethodDefinition Z(string name,int argc){ return zhMethods[name+"|"+argc]; }
 static TypeDefinition FindType(string name){ return mod.Types.FirstOrDefault(t=>t.Name==name) ?? mod.Types.SelectMany(t=>t.NestedTypes).FirstOrDefault(t=>t.Name==name); }
 static MethodDefinition FindMethod(TypeDefinition t,string name){ return t?.Methods.FirstOrDefault(m=>m.Name==name); }
 static void ReplaceBody(MethodDefinition m, Action<ILProcessor> emit){
   var body=new MethodBody(m); m.Body=body; body.InitLocals=true; body.MaxStackSize=8; var il=body.GetILProcessor(); emit(il); }

 // Expand short-form instructions to long form before inserting code, so
 // inserted bytes can never overflow a short branch / short var index.
 // (Mono.Cecil.Rocks SimplifyMacros is not available in refs/.)
 static void Simplify(MethodDefinition m){
   if(!m.HasBody)return;
   foreach(var ins in m.Body.Instructions){
     var op=ins.OpCode;
     if(op==OpCodes.Br_S)ins.OpCode=OpCodes.Br;
     else if(op==OpCodes.Brfalse_S)ins.OpCode=OpCodes.Brfalse;
     else if(op==OpCodes.Brtrue_S)ins.OpCode=OpCodes.Brtrue;
     else if(op==OpCodes.Beq_S)ins.OpCode=OpCodes.Beq;
     else if(op==OpCodes.Bge_S)ins.OpCode=OpCodes.Bge;
     else if(op==OpCodes.Bge_Un_S)ins.OpCode=OpCodes.Bge_Un;
     else if(op==OpCodes.Bgt_S)ins.OpCode=OpCodes.Bgt;
     else if(op==OpCodes.Bgt_Un_S)ins.OpCode=OpCodes.Bgt_Un;
     else if(op==OpCodes.Ble_S)ins.OpCode=OpCodes.Ble;
     else if(op==OpCodes.Ble_Un_S)ins.OpCode=OpCodes.Ble_Un;
     else if(op==OpCodes.Blt_S)ins.OpCode=OpCodes.Blt;
     else if(op==OpCodes.Blt_Un_S)ins.OpCode=OpCodes.Blt_Un;
     else if(op==OpCodes.Bne_Un_S)ins.OpCode=OpCodes.Bne_Un;
     else if(op==OpCodes.Leave_S)ins.OpCode=OpCodes.Leave;
     else if(op==OpCodes.Ldarg_S)ins.OpCode=OpCodes.Ldarg;
     else if(op==OpCodes.Starg_S)ins.OpCode=OpCodes.Starg;
     else if(op==OpCodes.Ldarga_S)ins.OpCode=OpCodes.Ldarga;
     else if(op==OpCodes.Ldloc_S)ins.OpCode=OpCodes.Ldloc;
     else if(op==OpCodes.Stloc_S)ins.OpCode=OpCodes.Stloc;
     else if(op==OpCodes.Ldloca_S)ins.OpCode=OpCodes.Ldloca;
     else if(op==OpCodes.Ldc_I4_S){ins.OpCode=OpCodes.Ldc_I4;ins.Operand=(int)(sbyte)ins.Operand;}
     else if(op==OpCodes.Ldc_I4_M1){ins.OpCode=OpCodes.Ldc_I4;ins.Operand=-1;}
     else if(op==OpCodes.Ldc_I4_0){ins.OpCode=OpCodes.Ldc_I4;ins.Operand=0;}
     else if(op==OpCodes.Ldc_I4_1){ins.OpCode=OpCodes.Ldc_I4;ins.Operand=1;}
     else if(op==OpCodes.Ldc_I4_2){ins.OpCode=OpCodes.Ldc_I4;ins.Operand=2;}
     else if(op==OpCodes.Ldc_I4_3){ins.OpCode=OpCodes.Ldc_I4;ins.Operand=3;}
     else if(op==OpCodes.Ldc_I4_4){ins.OpCode=OpCodes.Ldc_I4;ins.Operand=4;}
     else if(op==OpCodes.Ldc_I4_5){ins.OpCode=OpCodes.Ldc_I4;ins.Operand=5;}
     else if(op==OpCodes.Ldc_I4_6){ins.OpCode=OpCodes.Ldc_I4;ins.Operand=6;}
     else if(op==OpCodes.Ldc_I4_7){ins.OpCode=OpCodes.Ldc_I4;ins.Operand=7;}
     else if(op==OpCodes.Ldc_I4_8){ins.OpCode=OpCodes.Ldc_I4;ins.Operand=8;}
     else if(op==OpCodes.Ldarg_0||op==OpCodes.Ldarg_1||op==OpCodes.Ldarg_2||op==OpCodes.Ldarg_3){
       int idx=op==OpCodes.Ldarg_0?0:op==OpCodes.Ldarg_1?1:op==OpCodes.Ldarg_2?2:3;
       ins.OpCode=OpCodes.Ldarg;
       ins.Operand=(idx==0&&!m.IsStatic)?(object)m.Body.ThisParameter:m.Parameters[idx-(m.IsStatic?0:1)]; }
     else if(op==OpCodes.Ldloc_0||op==OpCodes.Ldloc_1||op==OpCodes.Ldloc_2||op==OpCodes.Ldloc_3){
       int idx=op==OpCodes.Ldloc_0?0:op==OpCodes.Ldloc_1?1:op==OpCodes.Ldloc_2?2:3;
       ins.OpCode=OpCodes.Ldloc; ins.Operand=m.Body.Variables[idx]; }
     else if(op==OpCodes.Stloc_0||op==OpCodes.Stloc_1||op==OpCodes.Stloc_2||op==OpCodes.Stloc_3){
       int idx=op==OpCodes.Stloc_0?0:op==OpCodes.Stloc_1?1:op==OpCodes.Stloc_2?2:3;
       ins.OpCode=OpCodes.Stloc; ins.Operand=m.Body.Variables[idx]; }
   } }
 static MethodDefinition curMethod;
 static Instruction Ldarg(int idx){
   if(idx==0)return Instruction.Create(OpCodes.Ldarg_0); if(idx==1)return Instruction.Create(OpCodes.Ldarg_1);
   if(idx==2)return Instruction.Create(OpCodes.Ldarg_2); if(idx==3)return Instruction.Create(OpCodes.Ldarg_3);
   int off=curMethod.IsStatic?0:1; return Instruction.Create(OpCodes.Ldarg_S,curMethod.Parameters[idx-off]); }
 static Instruction Starg(int idx){ int off=curMethod.IsStatic?0:1; return Instruction.Create(OpCodes.Starg_S,curMethod.Parameters[idx-off]); }
 static int ArgIndex(MethodDefinition m,string paramName){
   int off=m.IsStatic?0:1;
   for(int i=0;i<m.Parameters.Count;i++) if(m.Parameters[i].Name==paramName) return i+off;
   return -1; }
 static bool PatchEntryLabel(string typeName,string methodName,string paramName){
   var t=FindType(typeName); var m=FindMethod(t,methodName); if(m==null||!m.HasBody){Console.WriteLine("MISS "+typeName+"."+methodName);return false;}
   int idx=ArgIndex(m,paramName); if(idx<0){Console.WriteLine("MISS param "+typeName+"."+methodName+" "+paramName+" params="+string.Join(",",m.Parameters.Select(p=>p.Name)));return false;}
   curMethod=m; Simplify(m); var il=m.Body.GetILProcessor(); var first=m.Body.Instructions[0];
   il.InsertBefore(first,Ldarg(idx)); il.InsertBefore(first,Instruction.Create(OpCodes.Call,Z("Label",1))); il.InsertBefore(first,Starg(idx));
   Console.WriteLine("entry-label "+typeName+"."+methodName+" arg"+idx); return true; }
 static void PatchGardenLang(){
   var gl=FindType("GardenLang"); if(gl==null){Console.WriteLine("no GardenLang");return;}
   var L=FindMethod(gl,"L"); if(L!=null)ReplaceBody(L,il=>{il.Append(Ldarg(0));il.Append(Ldarg(1));il.Append(Instruction.Create(OpCodes.Call,Z("Pick",2)));il.Append(Instruction.Create(OpCodes.Ret));});
   var rf=gl.Methods.FirstOrDefault(m=>m.Name=="Refresh");
   if(rf!=null)ReplaceBody(rf,il=>{ if(rf.Parameters.Count>0)il.Append(Ldarg(0)); else il.Append(Instruction.Create(OpCodes.Ldnull)); il.Append(Instruction.Create(OpCodes.Call,Z("Refresh",1))); il.Append(Instruction.Create(OpCodes.Ret));});
   var isvi=FindMethod(gl,"get_IsVi"); if(isvi!=null)ReplaceBody(isvi,il=>{il.Append(Instruction.Create(OpCodes.Call,Z("get_IsVi",0)));il.Append(Instruction.Create(OpCodes.Ret));});
   var ascii=FindMethod(gl,"ToAsciiSafe"); if(ascii!=null)ReplaceBody(ascii,il=>{il.Append(Ldarg(0));il.Append(Instruction.Create(OpCodes.Call,Z("AsciiSafe",1)));il.Append(Instruction.Create(OpCodes.Ret));});
   // add IsZh + L3 + Zh
   if(FindMethod(gl,"get_IsZh")==null){
     var g=new MethodDefinition("get_IsZh",MethodAttributes.Public|MethodAttributes.Static|MethodAttributes.HideBySig|MethodAttributes.SpecialName,mod.TypeSystem.Boolean);
     gl.Methods.Add(g); ReplaceBody(g,il=>{il.Append(Instruction.Create(OpCodes.Call,Z("get_IsZh",0)));il.Append(Instruction.Create(OpCodes.Ret));});
     var prop=new PropertyDefinition("IsZh",PropertyAttributes.None,mod.TypeSystem.Boolean){GetMethod=g}; gl.Properties.Add(prop); }
   if(FindMethod(gl,"L3")==null){
     var m=new MethodDefinition("L3",MethodAttributes.Public|MethodAttributes.Static|MethodAttributes.HideBySig,mod.TypeSystem.String);
     m.Parameters.Add(new ParameterDefinition("en",ParameterAttributes.None,mod.TypeSystem.String));
     m.Parameters.Add(new ParameterDefinition("vi",ParameterAttributes.None,mod.TypeSystem.String));
     m.Parameters.Add(new ParameterDefinition("zh",ParameterAttributes.None,mod.TypeSystem.String));
     gl.Methods.Add(m); ReplaceBody(m,il=>{il.Append(Ldarg(0));il.Append(Ldarg(1));il.Append(Ldarg(2));il.Append(Instruction.Create(OpCodes.Call,Z("Pick3",3)));il.Append(Instruction.Create(OpCodes.Ret));}); }
   Console.WriteLine("GardenLang patched"); }
 static void PatchLanFallback(){
   var t=FindType("LanCoopHelper"); var m=FindMethod(t,"DrawBilingualText"); if(m==null){Console.WriteLine("MISS LanCoop.DrawBilingualText");return;}
   int en=ArgIndex(m,"enText"),vi=ArgIndex(m,"viText"),ascii=ArgIndex(m,"asciiFallback");
   Console.WriteLine($"LanCoop args en={en} vi={vi} ascii={ascii} params="+string.Join(",",m.Parameters.Select(p=>p.Name)));
   if(en<0||vi<0||ascii<0)return;
   curMethod=m; Simplify(m); var il=m.Body.GetILProcessor(); var first=m.Body.Instructions[0];
   il.InsertBefore(first,Ldarg(en)); il.InsertBefore(first,Ldarg(vi)); il.InsertBefore(first,Ldarg(ascii));
   il.InsertBefore(first,Instruction.Create(OpCodes.Call,Z("Fallback",3))); il.InsertBefore(first,Starg(ascii));
   Console.WriteLine("LanCoop fallback patched"); }
 static int PatchLdstr(){
   int count=0; var log=new List<string>();
   foreach(var t in mod.Types.ToList()){
     if(t.Name=="GardenZh")continue;
     foreach(var m in t.Methods.ToList()){
       if(!m.HasBody)continue; if(t.Name=="GardenLang")continue;
       // only simplify methods that actually contain a candidate ldstr
       bool hasCand=m.Body.Instructions.Any(x=>x.OpCode==OpCodes.Ldstr&&x.Operand is string cs&&cs.Length>=6&&cs.Contains(" "));
       if(!hasCand)continue;
       Simplify(m);
       var ehBounds=new HashSet<Instruction>();
       foreach(var eh in m.Body.ExceptionHandlers){ if(eh.TryStart!=null)ehBounds.Add(eh.TryStart); if(eh.TryEnd!=null)ehBounds.Add(eh.TryEnd); if(eh.HandlerStart!=null)ehBounds.Add(eh.HandlerStart); if(eh.HandlerEnd!=null)ehBounds.Add(eh.HandlerEnd); if(eh.FilterStart!=null)ehBounds.Add(eh.FilterStart); }
       var retarget=new Dictionary<Instruction,Instruction>();
       var ins=m.Body.Instructions.ToList();
       for(int i=0;i<ins.Count;i++){
         if(ins[i].OpCode!=OpCodes.Ldstr)continue;
         string s=ins[i].Operand as string; if(string.IsNullOrEmpty(s))continue;
         bool hasSpace=s.Contains(" "); bool braces=s.Contains("{")&&s.Contains("}");
         if(!((hasSpace&&s.Length>=6)||braces))continue;
         if(s.Contains("/")||s.Contains("\\")||s.Contains(".json")||s.Contains(".dll")||s.Contains(".cfg"))continue;
         if(s.All(c=>char.IsUpper(c)||char.IsDigit(c)||c=='_'||c==' '))continue;
         // skip L(en,vi) argument pairs
         bool nearL=false;
         for(int j=i+1;j<Math.Min(ins.Count,i+3);j++){ if(ins[j].Operand is MethodReference mr&&mr.Name=="L"&&mr.DeclaringType.Name=="GardenLang")nearL=true; }
         if(nearL)continue;
         // skip comparisons / string ops
         if(i+1<ins.Count){ var nx=ins[i+1];
           if(nx.OpCode==OpCodes.Ceq)continue;
           if(nx.Operand is MethodReference mr2&&new[]{"Equals","Contains","StartsWith","EndsWith","IndexOf","Replace","Split","Compare","CompareTo"}.Contains(mr2.Name))continue; }
         if(i+1>=ins.Count)continue;
         var nextIns=ins[i+1];
         if(ehBounds.Contains(nextIns))continue; // inserting here would move an EH boundary; leave untranslated
         var il=m.Body.GetILProcessor();
         var callIns=Instruction.Create(OpCodes.Call,Z("Label",1));
         il.InsertAfter(ins[i],callIns);
         if(nextIns.OpCode!=OpCodes.Ldstr)retarget[nextIns]=callIns;
         count++; log.Add(t.Name+"."+m.Name+": "+s.Replace("\n","\\n"));
       }
       if(retarget.Count>0){
         foreach(var x in m.Body.Instructions){
           if(x.Operand is Instruction tgt&&retarget.TryGetValue(tgt,out var nt))x.Operand=nt;
           else if(x.Operand is Instruction[] arr){ for(int k=0;k<arr.Length;k++) if(retarget.TryGetValue(arr[k],out var nt2))arr[k]=nt2; }
         } }
       } }
   File.WriteAllLines("ldstr-patched.log",log);
   Console.WriteLine("ldstr patched "+count); return count; }
 // TouchControls: reroute OverlayFont.DrawCenteredString non-ascii to Game1.smallFont
 static TypeReference FindTypeRef(string full){ return mod.GetTypeReferences().FirstOrDefault(t=>t.FullName==full); }
 static void PatchOverlayFont(){
   var t=FindType("OverlayFont"); if(t==null){Console.WriteLine("no OverlayFont");return;}
   foreach(var m in t.Methods)Console.WriteLine("OverlayFont."+m.Name+"("+string.Join(",",m.Parameters.Select(p=>p.ParameterType.Name+" "+p.Name))+") -> "+m.ReturnType.Name);
   var game1=FindTypeRef("StardewValley.Game1");
   var spriteFont=FindTypeRef("Microsoft.Xna.Framework.Graphics.SpriteFont");
   if(spriteFont==null){ var mg=mod.AssemblyReferences.FirstOrDefault(a=>a.Name.StartsWith("MonoGame")); if(mg!=null)spriteFont=new TypeReference("Microsoft.Xna.Framework.Graphics","SpriteFont",mod,mg); }
   var spriteBatch=FindTypeRef("Microsoft.Xna.Framework.Graphics.SpriteBatch");
   var vector2=FindTypeRef("Microsoft.Xna.Framework.Vector2");
   var rectangle=FindTypeRef("Microsoft.Xna.Framework.Rectangle");
   var color=FindTypeRef("Microsoft.Xna.Framework.Color");
   var spriteEffects=FindTypeRef("Microsoft.Xna.Framework.Graphics.SpriteEffects");
   if(game1==null){ var sv=mod.AssemblyReferences.FirstOrDefault(a=>a.Name.Contains("Stardew")&&!a.Name.Contains("Modding"));
     if(sv==null){ sv=new AssemblyNameReference("Stardew Valley",new Version(1,6,15,24354)); mod.AssemblyReferences.Add(sv); }
     game1=new TypeReference("StardewValley","Game1",mod,sv); }
   if(spriteEffects==null){ var mg2=mod.AssemblyReferences.FirstOrDefault(a=>a.Name.StartsWith("MonoGame")); if(mg2!=null)spriteEffects=new TypeReference("Microsoft.Xna.Framework.Graphics","SpriteEffects",mod,mg2); }
   Console.WriteLine("asmrefs="+string.Join(",",mod.AssemblyReferences.Select(a=>a.Name)));
   Console.WriteLine($"refs game1={game1!=null} sf={spriteFont!=null} sb={spriteBatch!=null} v2={vector2!=null} rect={rectangle!=null} color={color!=null} fx={spriteEffects!=null}");
   if(game1==null||spriteFont==null||spriteBatch==null||vector2==null||rectangle==null||color==null||spriteEffects==null)return;
   var smallFont=new FieldReference("smallFont",spriteFont,game1);
   var measure=new MethodReference("MeasureString",vector2,spriteFont){HasThis=true};
   measure.Parameters.Add(new ParameterDefinition(mod.TypeSystem.String));
   var drawStr=new MethodReference("DrawString",mod.TypeSystem.Void,spriteBatch){HasThis=true};
   drawStr.Parameters.Add(new ParameterDefinition(spriteFont));
   drawStr.Parameters.Add(new ParameterDefinition(mod.TypeSystem.String));
   drawStr.Parameters.Add(new ParameterDefinition(vector2));
   drawStr.Parameters.Add(new ParameterDefinition(color));
   drawStr.Parameters.Add(new ParameterDefinition(mod.TypeSystem.Single));
   drawStr.Parameters.Add(new ParameterDefinition(vector2));
   drawStr.Parameters.Add(new ParameterDefinition(mod.TypeSystem.Single));
   drawStr.Parameters.Add(new ParameterDefinition(spriteEffects));
   drawStr.Parameters.Add(new ParameterDefinition(mod.TypeSystem.Single));
   var v2ctor=new MethodReference(".ctor",mod.TypeSystem.Void,vector2){HasThis=true};
   v2ctor.Parameters.Add(new ParameterDefinition(mod.TypeSystem.Single));
   v2ctor.Parameters.Add(new ParameterDefinition(mod.TypeSystem.Single));
   var v2zero=new MethodReference("get_Zero",vector2,vector2); // property, not field (runtime MonoGame)
   // SpriteEffects.None is literal: emit ldc.i4.0 like C# does
   Func<string,FieldReference> rectField=n=>new FieldReference(n,mod.TypeSystem.Int32,rectangle);
   Func<string,FieldReference> v2Field=n=>new FieldReference(n,mod.TypeSystem.Single,vector2);
   foreach(var m in t.Methods.Where(x=>x.Name=="DrawCenteredString"||x.Name=="DrawString").ToList()){
     // find string param and Rectangle param and Color param and SpriteBatch param
     int sIdx=-1,rIdx=-1,cIdx=-1,sbIdx=-1; int off=m.IsStatic?0:1;
     for(int i=0;i<m.Parameters.Count;i++){ var p=m.Parameters[i];
       if(p.ParameterType.FullName=="System.String")sIdx=i+off;
       if(p.ParameterType.FullName=="Microsoft.Xna.Framework.Rectangle")rIdx=i+off;
       if(p.ParameterType.FullName=="Microsoft.Xna.Framework.Color")cIdx=i+off;
       if(p.ParameterType.FullName=="Microsoft.Xna.Framework.Graphics.SpriteBatch")sbIdx=i+off; }
     Console.WriteLine($"patch {m.Name} s={sIdx} r={rIdx} c={cIdx} sb={sbIdx}");
     if(sIdx<0||sbIdx<0||cIdx<0)continue;
     // text = Label(text)
     curMethod=m; Simplify(m); var il=m.Body.GetILProcessor(); var first=m.Body.Instructions[0];
     il.InsertBefore(first,Ldarg(sIdx)); il.InsertBefore(first,Instruction.Create(OpCodes.Call,Z("Label",1))); il.InsertBefore(first,Starg(sIdx));
     if(rIdx<0)continue;
     // if HasNonAscii(text) && Game1.smallFont!=null -> draw centered with smallFont, return
     // locals: sz(Vector2), scale(float), pos(Vector2)
     var szVar=new VariableDefinition(vector2); var scVar=new VariableDefinition(mod.TypeSystem.Single); var posVar=new VariableDefinition(vector2); var hVar=new VariableDefinition(mod.TypeSystem.Single);
     m.Body.Variables.Add(szVar); m.Body.Variables.Add(scVar); m.Body.Variables.Add(posVar); m.Body.Variables.Add(hVar);
     m.Body.InitLocals=true; if(m.Body.MaxStackSize<10)m.Body.MaxStackSize=10;
     var origFirst=first; var entryFirst=m.Body.Instructions[0];
     var seq=new List<Instruction>();
     Action<OpCode> A=o=>seq.Add(Instruction.Create(o));
     Action<OpCode,object> AO=(o,op)=>{ Instruction ins;
       if(op is MethodReference mr)ins=Instruction.Create(o,mr);
       else if(op is FieldReference fr)ins=Instruction.Create(o,fr);
       else if(op is VariableDefinition vd)ins=Instruction.Create(o,vd);
       else if(op is float fv)ins=Instruction.Create(o,fv);
       else if(op is int iv)ins=Instruction.Create(o,iv);
       else if(op is Instruction ti)ins=Instruction.Create(o,ti);
       else throw new Exception("AO operand "+op.GetType());
       seq.Add(ins); };
     curMethod=m; var tryStart=Ldarg(sIdx);
     seq.Add(tryStart);
     AO(OpCodes.Call,Z("HasNonAscii",1));
     var brFalse=Instruction.Create(OpCodes.Brfalse,origFirst); seq.Add(brFalse);
     AO(OpCodes.Ldsfld,smallFont); seq.Add(Instruction.Create(OpCodes.Brfalse,origFirst));
     AO(OpCodes.Ldsfld,smallFont); seq.Add(Ldarg(sIdx));
     AO(OpCodes.Callvirt,measure); AO(OpCodes.Stloc,szVar);
     // scale = min( (r.Width-4)/sz.X , (r.Height-2)/sz.Y ); clamp 0.3..1.0 ; if sz.X<=0 goto orig
     AO(OpCodes.Ldloca,szVar); AO(OpCodes.Ldfld,v2Field("X")); AO(OpCodes.Ldc_R4,0.5f); seq.Add(Instruction.Create(OpCodes.Ble,origFirst));
     seq.Add(Instruction.Create(OpCodes.Ldarga_S,m.Parameters[rIdx-(m.IsStatic?0:1)])); AO(OpCodes.Ldfld,rectField("Width")); AO(OpCodes.Ldc_I4,4); A(OpCodes.Sub); A(OpCodes.Conv_R4);
     AO(OpCodes.Ldloca,szVar); AO(OpCodes.Ldfld,v2Field("X")); A(OpCodes.Div); AO(OpCodes.Stloc,scVar);
     seq.Add(Instruction.Create(OpCodes.Ldarga_S,m.Parameters[rIdx-(m.IsStatic?0:1)])); AO(OpCodes.Ldfld,rectField("Height")); AO(OpCodes.Ldc_I4,2); A(OpCodes.Sub); A(OpCodes.Conv_R4);
     AO(OpCodes.Ldloca,szVar); AO(OpCodes.Ldfld,v2Field("Y")); A(OpCodes.Div); AO(OpCodes.Stloc,hVar);
     AO(OpCodes.Ldloc,hVar); AO(OpCodes.Ldloc,scVar); var brScale=Instruction.Create(OpCodes.Bge,Instruction.Create(OpCodes.Nop)); seq.Add(brScale);
     AO(OpCodes.Ldloc,hVar); AO(OpCodes.Stloc,scVar); var afterScale=Instruction.Create(OpCodes.Nop); seq.Add(afterScale); brScale.Operand=afterScale;
     // clamp scale <=1.1 (fit min((W-4)/szX,(H-2)/szY) already bounds text inside button; cap only limits short labels)
     AO(OpCodes.Ldloc,scVar); AO(OpCodes.Ldc_R4,1.1f); var brClamp=Instruction.Create(OpCodes.Ble,Instruction.Create(OpCodes.Nop)); seq.Add(brClamp);
     AO(OpCodes.Ldc_R4,1.1f); AO(OpCodes.Stloc,scVar); var afterClamp=Instruction.Create(OpCodes.Nop); seq.Add(afterClamp); brClamp.Operand=afterClamp;
     // pos.x = r.X + (r.Width - sz.X*scale)/2 ; pos.y = r.Y + (r.Height - sz.Y*scale)/2
     seq.Add(Instruction.Create(OpCodes.Ldarga_S,m.Parameters[rIdx-(m.IsStatic?0:1)])); AO(OpCodes.Ldfld,rectField("X")); A(OpCodes.Conv_R4);
     seq.Add(Instruction.Create(OpCodes.Ldarga_S,m.Parameters[rIdx-(m.IsStatic?0:1)])); AO(OpCodes.Ldfld,rectField("Width")); A(OpCodes.Conv_R4);
     AO(OpCodes.Ldloca,szVar); AO(OpCodes.Ldfld,v2Field("X")); AO(OpCodes.Ldloc,scVar); A(OpCodes.Mul); A(OpCodes.Sub);
     AO(OpCodes.Ldc_R4,2.0f); A(OpCodes.Div); A(OpCodes.Add);
     seq.Add(Instruction.Create(OpCodes.Ldarga_S,m.Parameters[rIdx-(m.IsStatic?0:1)])); AO(OpCodes.Ldfld,rectField("Y")); A(OpCodes.Conv_R4);
     seq.Add(Instruction.Create(OpCodes.Ldarga_S,m.Parameters[rIdx-(m.IsStatic?0:1)])); AO(OpCodes.Ldfld,rectField("Height")); A(OpCodes.Conv_R4);
     AO(OpCodes.Ldloca,szVar); AO(OpCodes.Ldfld,v2Field("Y")); AO(OpCodes.Ldloc,scVar); A(OpCodes.Mul); A(OpCodes.Sub);
     AO(OpCodes.Ldc_R4,2.0f); A(OpCodes.Div); A(OpCodes.Add);
     AO(OpCodes.Newobj,v2ctor); AO(OpCodes.Stloc,posVar);
     // sb.DrawString(smallFont,text,pos,color,0,Vector2.Zero,scale,SpriteEffects.None,0)
     seq.Add(Ldarg(sbIdx));
     AO(OpCodes.Ldsfld,smallFont);
     seq.Add(Ldarg(sIdx));
     AO(OpCodes.Ldloc,posVar);
     seq.Add(Ldarg(cIdx));
     AO(OpCodes.Ldc_R4,0.0f); AO(OpCodes.Call,v2zero); AO(OpCodes.Ldloc,scVar); AO(OpCodes.Ldc_I4,0); AO(OpCodes.Ldc_R4,0.0f);
     AO(OpCodes.Callvirt,drawStr);
     var leaveRet=Instruction.Create(OpCodes.Leave,Instruction.Create(OpCodes.Ret)); seq.Add(leaveRet);
     var handlerStart=Instruction.Create(OpCodes.Pop); seq.Add(handlerStart);
     var leaveOrig=Instruction.Create(OpCodes.Leave,origFirst); seq.Add(leaveOrig);
     var retIns=(Instruction)leaveRet.Operand; seq.Add(retIns);
     // fix scale stack bug: brScale path leaves hScale on stack; insert Pop as target
     foreach(var ins in seq)il.InsertBefore(entryFirst,ins);
     var eh=new ExceptionHandler(ExceptionHandlerType.Catch){TryStart=tryStart,TryEnd=handlerStart,HandlerStart=handlerStart,HandlerEnd=retIns,CatchType=mod.TypeSystem.Object};
     m.Body.ExceptionHandlers.Add(eh);
     Console.WriteLine("OverlayFont "+m.Name+" reroute patched");
   } }
 static void PatchPadBridge(){ PatchCenteredReroute("PadBridge","DrawCenteredString"); }
 static void PatchCenteredReroute(string typeName,string methodName){
   var t=FindType(typeName); if(t==null){Console.WriteLine("no "+typeName);return;}
   var m=FindMethod(t,methodName); if(m==null){Console.WriteLine("no "+typeName+"."+methodName);return;}
   Console.WriteLine(typeName+"."+methodName+"("+string.Join(",",m.Parameters.Select(p=>p.ParameterType.Name+" "+p.Name))+") static="+m.IsStatic);
   // temporarily route through OverlayFont patcher by renaming? Instead: entry label + smallfont reroute copied via reflection of PatchOverlayFont is complex.
   // Entry label only here; reroute handled below by shared code path flag.
   curMethod=m; Simplify(m); int sIdx=ArgIndex(m,"text"); if(sIdx<0)sIdx=ArgIndex(m,"label");
   var bodyFirst=m.Body.Instructions[0];
   if(sIdx>=0){ var il=m.Body.GetILProcessor(); var first=m.Body.Instructions[0];
     il.InsertBefore(first,Ldarg(sIdx)); il.InsertBefore(first,Instruction.Create(OpCodes.Call,Z("Label",1))); il.InsertBefore(first,Starg(sIdx));
     Console.WriteLine(typeName+" entry-label arg"+sIdx); }
   RerouteCentered(m,bodyFirst);
 }
 static void RerouteCentered(MethodDefinition m,Instruction bodyFirst){
   var game1=FindTypeRef("StardewValley.Game1");
   var spriteFont=FindTypeRef("Microsoft.Xna.Framework.Graphics.SpriteFont");
   if(spriteFont==null){ var mg=mod.AssemblyReferences.FirstOrDefault(a=>a.Name.StartsWith("MonoGame")); if(mg!=null)spriteFont=new TypeReference("Microsoft.Xna.Framework.Graphics","SpriteFont",mod,mg); }
   var spriteBatch=FindTypeRef("Microsoft.Xna.Framework.Graphics.SpriteBatch");
   var vector2=FindTypeRef("Microsoft.Xna.Framework.Vector2");
   var rectangle=FindTypeRef("Microsoft.Xna.Framework.Rectangle");
   var color=FindTypeRef("Microsoft.Xna.Framework.Color");
   var spriteEffects=FindTypeRef("Microsoft.Xna.Framework.Graphics.SpriteEffects");
   if(game1==null){ var sv=mod.AssemblyReferences.FirstOrDefault(a=>a.Name.Contains("Stardew")&&!a.Name.Contains("Modding"));
     if(sv==null){ sv=new AssemblyNameReference("Stardew Valley",new Version(1,6,15,24354)); mod.AssemblyReferences.Add(sv); }
     game1=new TypeReference("StardewValley","Game1",mod,sv); }
   if(spriteEffects==null){ var mg2=mod.AssemblyReferences.FirstOrDefault(a=>a.Name.StartsWith("MonoGame")); if(mg2!=null)spriteEffects=new TypeReference("Microsoft.Xna.Framework.Graphics","SpriteEffects",mod,mg2); }
   if(game1==null||spriteFont==null||spriteBatch==null||vector2==null||rectangle==null||color==null||spriteEffects==null){Console.WriteLine("reroute refs missing");return;}
   int sIdx=-1,rIdx=-1,cIdx=-1,sbIdx=-1; int off=m.IsStatic?0:1;
   for(int i=0;i<m.Parameters.Count;i++){ var p=m.Parameters[i];
     if(p.ParameterType.FullName=="System.String")sIdx=i+off;
     if(p.ParameterType.FullName=="Microsoft.Xna.Framework.Rectangle")rIdx=i+off;
     if(p.ParameterType.FullName=="Microsoft.Xna.Framework.Color")cIdx=i+off;
     if(p.ParameterType.FullName=="Microsoft.Xna.Framework.Graphics.SpriteBatch")sbIdx=i+off; }
   Console.WriteLine($"reroute {m.DeclaringType.Name}.{m.Name} s={sIdx} r={rIdx} c={cIdx} sb={sbIdx}");
   if(sIdx<0||rIdx<0||cIdx<0||sbIdx<0)return;
   var smallFont=new FieldReference("smallFont",spriteFont,game1);
   var measure=new MethodReference("MeasureString",vector2,spriteFont){HasThis=true};
   measure.Parameters.Add(new ParameterDefinition(mod.TypeSystem.String));
   var drawStr=new MethodReference("DrawString",mod.TypeSystem.Void,spriteBatch){HasThis=true};
   drawStr.Parameters.Add(new ParameterDefinition(spriteFont)); drawStr.Parameters.Add(new ParameterDefinition(mod.TypeSystem.String));
   drawStr.Parameters.Add(new ParameterDefinition(vector2)); drawStr.Parameters.Add(new ParameterDefinition(color));
   drawStr.Parameters.Add(new ParameterDefinition(mod.TypeSystem.Single)); drawStr.Parameters.Add(new ParameterDefinition(vector2));
   drawStr.Parameters.Add(new ParameterDefinition(mod.TypeSystem.Single)); drawStr.Parameters.Add(new ParameterDefinition(spriteEffects));
   drawStr.Parameters.Add(new ParameterDefinition(mod.TypeSystem.Single));
   var v2ctor=new MethodReference(".ctor",mod.TypeSystem.Void,vector2){HasThis=true};
   v2ctor.Parameters.Add(new ParameterDefinition(mod.TypeSystem.Single)); v2ctor.Parameters.Add(new ParameterDefinition(mod.TypeSystem.Single));
   var v2zero=new MethodReference("get_Zero",vector2,vector2); // property, not field (runtime MonoGame)
   // SpriteEffects.None is literal: emit ldc.i4.0 like C# does
   Func<string,FieldReference> rectField=n=>new FieldReference(n,mod.TypeSystem.Int32,rectangle);
   Func<string,FieldReference> v2Field=n=>new FieldReference(n,mod.TypeSystem.Single,vector2);
   curMethod=m;
   var il=m.Body.GetILProcessor(); var origFirst=bodyFirst; var entryFirst=m.Body.Instructions[0];
   var szVar=new VariableDefinition(vector2); var scVar=new VariableDefinition(mod.TypeSystem.Single); var posVar=new VariableDefinition(vector2); var hVar=new VariableDefinition(mod.TypeSystem.Single);
   m.Body.Variables.Add(szVar); m.Body.Variables.Add(scVar); m.Body.Variables.Add(posVar); m.Body.Variables.Add(hVar);
   m.Body.InitLocals=true; if(m.Body.MaxStackSize<10)m.Body.MaxStackSize=10;
   var seq=new List<Instruction>();
   Action<OpCode> A=o=>seq.Add(Instruction.Create(o));
   Action<OpCode,object> AO=(o,op)=>{ Instruction ins;
     if(op is MethodReference mr)ins=Instruction.Create(o,mr);
     else if(op is FieldReference fr)ins=Instruction.Create(o,fr);
     else if(op is VariableDefinition vd)ins=Instruction.Create(o,vd);
     else if(op is float fv)ins=Instruction.Create(o,fv);
     else if(op is int iv)ins=Instruction.Create(o,iv);
     else if(op is Instruction ti)ins=Instruction.Create(o,ti);
     else throw new Exception("AO operand "+op.GetType());
     seq.Add(ins); };
   var tryStart=Ldarg(sIdx); seq.Add(tryStart);
   AO(OpCodes.Call,Z("HasNonAscii",1));
   seq.Add(Instruction.Create(OpCodes.Brfalse,origFirst));
   AO(OpCodes.Ldsfld,smallFont); seq.Add(Instruction.Create(OpCodes.Brfalse,origFirst));
   AO(OpCodes.Ldsfld,smallFont); seq.Add(Ldarg(sIdx));
   AO(OpCodes.Callvirt,measure); AO(OpCodes.Stloc,szVar);
   AO(OpCodes.Ldloca,szVar); AO(OpCodes.Ldfld,v2Field("X")); AO(OpCodes.Ldc_R4,0.5f); seq.Add(Instruction.Create(OpCodes.Ble,origFirst));
   seq.Add(Instruction.Create(OpCodes.Ldarga_S,m.Parameters[rIdx-off])); AO(OpCodes.Ldfld,rectField("Width")); AO(OpCodes.Ldc_I4,4); A(OpCodes.Sub); A(OpCodes.Conv_R4);
   AO(OpCodes.Ldloca,szVar); AO(OpCodes.Ldfld,v2Field("X")); A(OpCodes.Div); AO(OpCodes.Stloc,scVar);
   seq.Add(Instruction.Create(OpCodes.Ldarga_S,m.Parameters[rIdx-off])); AO(OpCodes.Ldfld,rectField("Height")); AO(OpCodes.Ldc_I4,2); A(OpCodes.Sub); A(OpCodes.Conv_R4);
   AO(OpCodes.Ldloca,szVar); AO(OpCodes.Ldfld,v2Field("Y")); A(OpCodes.Div); AO(OpCodes.Stloc,hVar);
   AO(OpCodes.Ldloc,hVar); AO(OpCodes.Ldloc,scVar); var brScale=Instruction.Create(OpCodes.Bge,Instruction.Create(OpCodes.Nop)); seq.Add(brScale);
   AO(OpCodes.Ldloc,hVar); AO(OpCodes.Stloc,scVar); var afterScale=Instruction.Create(OpCodes.Nop); seq.Add(afterScale);
   AO(OpCodes.Ldloc,scVar); AO(OpCodes.Ldc_R4,1.1f); var brClamp=Instruction.Create(OpCodes.Ble,Instruction.Create(OpCodes.Nop)); seq.Add(brClamp);
   AO(OpCodes.Ldc_R4,1.1f); AO(OpCodes.Stloc,scVar); var afterClamp=Instruction.Create(OpCodes.Nop); seq.Add(afterClamp); brClamp.Operand=afterClamp;
   seq.Add(Instruction.Create(OpCodes.Ldarga_S,m.Parameters[rIdx-off])); AO(OpCodes.Ldfld,rectField("X")); A(OpCodes.Conv_R4);
   seq.Add(Instruction.Create(OpCodes.Ldarga_S,m.Parameters[rIdx-off])); AO(OpCodes.Ldfld,rectField("Width")); A(OpCodes.Conv_R4);
   AO(OpCodes.Ldloca,szVar); AO(OpCodes.Ldfld,v2Field("X")); AO(OpCodes.Ldloc,scVar); A(OpCodes.Mul); A(OpCodes.Sub);
   AO(OpCodes.Ldc_R4,2.0f); A(OpCodes.Div); A(OpCodes.Add);
   seq.Add(Instruction.Create(OpCodes.Ldarga_S,m.Parameters[rIdx-off])); AO(OpCodes.Ldfld,rectField("Y")); A(OpCodes.Conv_R4);
   seq.Add(Instruction.Create(OpCodes.Ldarga_S,m.Parameters[rIdx-off])); AO(OpCodes.Ldfld,rectField("Height")); A(OpCodes.Conv_R4);
   AO(OpCodes.Ldloca,szVar); AO(OpCodes.Ldfld,v2Field("Y")); AO(OpCodes.Ldloc,scVar); A(OpCodes.Mul); A(OpCodes.Sub);
   AO(OpCodes.Ldc_R4,2.0f); A(OpCodes.Div); A(OpCodes.Add);
   AO(OpCodes.Newobj,v2ctor); AO(OpCodes.Stloc,posVar);
   seq.Add(Ldarg(sbIdx)); AO(OpCodes.Ldsfld,smallFont); seq.Add(Ldarg(sIdx)); AO(OpCodes.Ldloc,posVar); seq.Add(Ldarg(cIdx));
   AO(OpCodes.Ldc_R4,0.0f); AO(OpCodes.Call,v2zero); AO(OpCodes.Ldloc,scVar); AO(OpCodes.Ldc_I4,0); AO(OpCodes.Ldc_R4,0.0f);
   AO(OpCodes.Callvirt,drawStr);
   var leaveRet=Instruction.Create(OpCodes.Leave,Instruction.Create(OpCodes.Ret)); seq.Add(leaveRet);
   var handlerStart=Instruction.Create(OpCodes.Pop); seq.Add(handlerStart);
   seq.Add(Instruction.Create(OpCodes.Leave,origFirst));
   var retIns=(Instruction)leaveRet.Operand; seq.Add(retIns);
   brScale.Operand=afterScale;
   foreach(var ins in seq)il.InsertBefore(entryFirst,ins);
   m.Body.ExceptionHandlers.Add(new ExceptionHandler(ExceptionHandlerType.Catch){TryStart=tryStart,TryEnd=handlerStart,HandlerStart=handlerStart,HandlerEnd=retIns,CatchType=mod.TypeSystem.Object});
   Console.WriteLine("reroute patched "+m.DeclaringType.Name+"."+m.Name);
 }
 static void PatchWeaponDoubleSwing(){
   var t=FindType("TouchDelegatingModHooks");
   if(t==null){ Console.WriteLine("skip weapon-double-swing (no TouchDelegatingModHooks)"); return; }
   var m=FindMethod(t,"OnGame1_UpdateControlInput");
   if(m==null||!m.HasBody) throw new Exception("weapon-double-swing: missing OnGame1_UpdateControlInput");
   Simplify(m);
   var instrs=m.Body.Instructions;
   // 1. Locate freshButtonX local: stloc between ldfld _prevButtonX and stfld _prevButtonX
   int idxLdPrev=-1, idxStPrev=-1;
   for(int i=0;i<instrs.Count;i++){
     if(instrs[i].OpCode==OpCodes.Ldfld && instrs[i].Operand is FieldReference fr1 && fr1.Name=="_prevButtonX"){ idxLdPrev=i; break; }
   }
   if(idxLdPrev<0) throw new Exception("weapon-double-swing: missing ldfld _prevButtonX");
   for(int i=idxLdPrev+1;i<instrs.Count;i++){
     if(instrs[i].OpCode==OpCodes.Stfld && instrs[i].Operand is FieldReference fr2 && fr2.Name=="_prevButtonX"){ idxStPrev=i; break; }
   }
   if(idxStPrev<0) throw new Exception("weapon-double-swing: missing stfld _prevButtonX");
   VariableDefinition freshVar=null;
   for(int i=idxLdPrev+1;i<idxStPrev;i++){
     if(instrs[i].OpCode==OpCodes.Stloc && instrs[i].Operand is VariableDefinition vd){ freshVar=vd; }
   }
   if(freshVar==null || freshVar.VariableType.FullName!="System.Boolean")
     throw new Exception("weapon-double-swing: failed to resolve freshButtonX local");

   // 2. Locate wasUsingToolBeforeBase local: stloc after get_UsingTool between stfld _prevButtonX and base.OnGame1_UpdateControlInput
   VariableDefinition wasUsingVar=null;
   for(int i=idxStPrev+1;i<instrs.Count;i++){
     if(instrs[i].OpCode==OpCodes.Call && instrs[i].Operand is MethodReference mrBase && mrBase.Name=="OnGame1_UpdateControlInput") break;
     if(instrs[i].OpCode==OpCodes.Callvirt && instrs[i].Operand is MethodReference mrUse && mrUse.Name=="get_UsingTool"){
       for(int j=i+1;j<Math.Min(i+8,instrs.Count);j++){
         if(instrs[j].OpCode==OpCodes.Stloc && instrs[j].Operand is VariableDefinition vd){ wasUsingVar=vd; break; }
       }
       if(wasUsingVar!=null) break;
     }
   }
   if(wasUsingVar==null || wasUsingVar.VariableType.FullName!="System.Boolean")
     throw new Exception("weapon-double-swing: failed to resolve wasUsingToolBeforeBase local");

   // 3. Locate SetAnotherClick and the preceding UsingTool brfalse guard
   int idxSetAc=-1;
   for(int i=0;i<instrs.Count;i++){
     if(instrs[i].OpCode==OpCodes.Call && instrs[i].Operand is MethodReference mrAc && mrAc.Name=="SetAnotherClick"){ idxSetAc=i; break; }
   }
   if(idxSetAc<0) throw new Exception("weapon-double-swing: missing SetAnotherClick");
   Instruction brExitIns=null;
   for(int i=idxSetAc-1;i>=Math.Max(0,idxSetAc-10);i--){
     if(instrs[i].OpCode==OpCodes.Brfalse && i>0 &&
        instrs[i-1].OpCode==OpCodes.Callvirt && instrs[i-1].Operand is MethodReference mrG && mrG.Name=="get_UsingTool"){
       brExitIns=instrs[i];
       break;
     }
   }
   if(brExitIns==null || !(brExitIns.Operand is Instruction exitTarget))
     throw new Exception("weapon-double-swing: missing brfalse after get_UsingTool before SetAnotherClick");

   var ehSnap=m.Body.ExceptionHandlers.Select(e=>new{e.TryStart,e.TryEnd,e.HandlerStart,e.HandlerEnd}).ToList();
   var il=m.Body.GetILProcessor();
   var i1=Instruction.Create(OpCodes.Ldloc,freshVar);
   var i2=Instruction.Create(OpCodes.Brfalse,exitTarget);
   var i3=Instruction.Create(OpCodes.Ldloc,wasUsingVar);
   var i4=Instruction.Create(OpCodes.Brfalse,exitTarget);
   il.InsertAfter(brExitIns,i1);
   il.InsertAfter(i1,i2);
   il.InsertAfter(i2,i3);
   il.InsertAfter(i3,i4);
   for(int k=0;k<ehSnap.Count;k++){
     var e=m.Body.ExceptionHandlers[k];
     if(e.TryStart!=ehSnap[k].TryStart||e.TryEnd!=ehSnap[k].TryEnd||e.HandlerStart!=ehSnap[k].HandlerStart||e.HandlerEnd!=ehSnap[k].HandlerEnd)
       throw new Exception("weapon-double-swing: EH boundary mutated unexpectedly");
   }
   Console.WriteLine($"weapon-double-swing patched: freshVar=V_{freshVar.Index} wasUsingVar=V_{wasUsingVar.Index}");
 }
 static void PatchSmartCombat(){
   var t=FindType("AutoToolAndCombat");
   if(t==null) throw new Exception("smart-combat: missing AutoToolAndCombat");
   var mAttack=FindMethod(t,"TryAutoAttack");
   var mNear=FindMethod(t,"FindMonsterNear");
   var mBest=FindMethod(t,"FindBestWeaponSlot");
   if(mAttack==null||mNear==null||mBest==null)
     throw new Exception("smart-combat: missing target methods on AutoToolAndCombat");

   var vec2=FindTypeRef("Microsoft.Xna.Framework.Vector2");
   if(vec2==null) throw new Exception("smart-combat: missing Vector2 TypeRef");
   var v2X=new FieldReference("X",mod.TypeSystem.Single,vec2);
   var v2Y=new FieldReference("Y",mod.TypeSystem.Single,vec2);

   var monsterRef=FindTypeRef("StardewValley.Monsters.Monster");
   if(monsterRef==null){
     var sv=mod.AssemblyReferences.FirstOrDefault(a=>a.Name.Contains("Stardew")&&!a.Name.Contains("Modding"));
     if(sv==null) throw new Exception("smart-combat: missing Stardew Valley assembly ref");
     monsterRef=new TypeReference("StardewValley.Monsters","Monster",mod,sv);
   }

   ReplaceBody(mAttack,il=>{
     il.Append(Instruction.Create(OpCodes.Ldarg_0));
     il.Append(Instruction.Create(OpCodes.Ldarg_1));
     il.Append(Instruction.Create(OpCodes.Ldarg_2));
     il.Append(Instruction.Create(OpCodes.Ldarg_3));
     il.Append(Instruction.Create(OpCodes.Call,Z("TryAutoAttackSmart",4)));
     il.Append(Instruction.Create(OpCodes.Ret));
   });

   ReplaceBody(mNear,il=>{
     il.Append(Instruction.Create(OpCodes.Ldarg_0));
     il.Append(Instruction.Create(OpCodes.Ldarga_S,mNear.Parameters[1]));
     il.Append(Instruction.Create(OpCodes.Ldfld,v2X));
     il.Append(Instruction.Create(OpCodes.Ldarga_S,mNear.Parameters[1]));
     il.Append(Instruction.Create(OpCodes.Ldfld,v2Y));
     il.Append(Instruction.Create(OpCodes.Ldarg_2));
     il.Append(Instruction.Create(OpCodes.Call,Z("FindMonsterNearSmart",4)));
     il.Append(Instruction.Create(OpCodes.Castclass,monsterRef));
     il.Append(Instruction.Create(OpCodes.Ret));
   });

   ReplaceBody(mBest,il=>{
     il.Append(Instruction.Create(OpCodes.Ldarg_0));
     il.Append(Instruction.Create(OpCodes.Call,Z("FindBestWeaponSlotSmart",1)));
     il.Append(Instruction.Create(OpCodes.Ret));
   });

   Console.WriteLine("smart-combat patched: TryAutoAttack + FindMonsterNear + FindBestWeaponSlot");
 }
 static void Main(string[] args){
   string mode=args[0], target=args[1], helper=args[2], output=args[3];
   var asm=AssemblyDefinition.ReadAssembly(target); mod=asm.MainModule;
   MergeHelper(helper);
   if(mode=="mobile"){
     PatchGardenLang();
     PatchEntryLabel("PixelUi","DrawPixelPill","label");
     PatchEntryLabel("PixelUi","DrawCustomKeyButton","label");
     PatchEntryLabel("PixelUi","DrawPixelMedallion","label");
     PatchEntryLabel("PixelUi","DrawCenteredSmallFontSafe","text");
     PatchEntryLabel("PixelUi","DrawNativeButton","text");
     PatchEntryLabel("MobileControlsEngine","ShowSaveToast","text");
     PatchLanFallback();
     PatchLdstr();
     PatchPadBridge();
     PatchSmartCombat();
   }else if(mode=="touch"){
     PatchOverlayFont();
     PatchLdstr();
     PatchWeaponDoubleSwing();
   }
   asm.Write(output);
   Console.WriteLine("wrote "+output+" "+new FileInfo(output).Length);
 }
}
