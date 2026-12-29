using System;using System.Collections.Generic;using System.IO;using System.Linq;
using Mono.Cecil;using Mono.Cecil.Cil;
// Full IL legality validator: branch targets on instruction boundaries,
// short-branch range, EH ranges, stack-depth balance (reachable-path sim),
// ldstr operand validity. Usage: validator <dll> [dll...]
// Exit code 0 iff zero errors.
class V{
 static int errors=0, methods=0, instrs=0; static List<string> badMethods=new List<string>();
 static void Err(string m,string msg){ errors++; if(!badMethods.Contains(m))badMethods.Add(m); Console.WriteLine("ERR "+m+": "+msg); }
 static int Size(Instruction ins){
   int s=ins.OpCode.Size;
   switch(ins.OpCode.OperandType){
     case OperandType.InlineNone: break;
     case OperandType.ShortInlineI: case OperandType.ShortInlineVar: case OperandType.ShortInlineBrTarget: case OperandType.ShortInlineArg: s+=1; break;
     case OperandType.InlineVar: case OperandType.InlineArg: s+=2; break;
     case OperandType.InlineI: case OperandType.ShortInlineR: case OperandType.InlineBrTarget:
     case OperandType.InlineField: case OperandType.InlineMethod: case OperandType.InlineType:
     case OperandType.InlineTok: case OperandType.InlineString: case OperandType.InlineSig: s+=4; break;
     case OperandType.InlineI8: case OperandType.InlineR: s+=8; break;
     case OperandType.InlineSwitch: s+=4+4*((Instruction[])ins.Operand).Length; break;
     default: s+=4; break;
   } return s; }
 static bool IsShortBranch(OpCode op){ return op.OperandType==OperandType.ShortInlineBrTarget; }
 static bool IsBranch(OpCode op){ return op.OperandType==OperandType.ShortInlineBrTarget||op.OperandType==OperandType.InlineBrTarget; }
 static int PopCount(Instruction ins,MethodDefinition m){
   var op=ins.OpCode;
   if(op==OpCodes.Call||op==OpCodes.Callvirt){
     var mr=(MethodReference)ins.Operand; return mr.Parameters.Count+(mr.HasThis?1:0); }
   if(op==OpCodes.Newobj){ var mr=(MethodReference)ins.Operand; return mr.Parameters.Count; }
   if(op==OpCodes.Calli){ var cs=(CallSite)ins.Operand; return cs.Parameters.Count+(cs.HasThis?1:0); }
   if(op==OpCodes.Ret) return m.ReturnType.FullName=="System.Void"?0:1;
   switch(op.StackBehaviourPop){
     case StackBehaviour.Pop0: return 0;
     case StackBehaviour.Pop1: case StackBehaviour.Popi: case StackBehaviour.Popref: return 1;
     case StackBehaviour.Pop1_pop1: case StackBehaviour.Popi_pop1: case StackBehaviour.Popi_popi:
     case StackBehaviour.Popi_popi8: case StackBehaviour.Popi_popr4: case StackBehaviour.Popi_popr8:
     case StackBehaviour.Popref_pop1: case StackBehaviour.Popref_popi: return 2;
     case StackBehaviour.Popi_popi_popi: case StackBehaviour.Popref_popi_popi:
     case StackBehaviour.Popref_popi_popr4: case StackBehaviour.Popref_popi_popr8:
     case StackBehaviour.Popref_popi_popref: return 3;
     default: return 0; } }
 static int PushCount(Instruction ins){
   var op=ins.OpCode;
   if(op==OpCodes.Call||op==OpCodes.Callvirt){ var mr=(MethodReference)ins.Operand; return mr.ReturnType.FullName=="System.Void"?0:1; }
   if(op==OpCodes.Newobj) return 1;
   if(op==OpCodes.Calli){ var cs=(CallSite)ins.Operand; return cs.ReturnType.FullName=="System.Void"?0:1; }
   switch(op.StackBehaviourPush){
     case StackBehaviour.Push0: return 0;
     case StackBehaviour.Push1: case StackBehaviour.Pushi: case StackBehaviour.Pushi8:
     case StackBehaviour.Pushr4: case StackBehaviour.Pushr8: case StackBehaviour.Pushref: return 1;
     case StackBehaviour.Push1_push1: return 2;
     default: return 0; } }
 static IEnumerable<TypeDefinition> AllTypes(ModuleDefinition mod){
   foreach(var t in mod.Types){ yield return t; foreach(var n in Nested(t))yield return n; } }
 static IEnumerable<TypeDefinition> Nested(TypeDefinition t){
   foreach(var n in t.NestedTypes){ yield return n; foreach(var x in Nested(n))yield return x; } }
 static void CheckMethod(MethodDefinition m){
   if(!m.HasBody)return; methods++;
   string name=m.DeclaringType.FullName+"::"+m.Name;
   var body=m.Body; var list=body.Instructions.ToList(); instrs+=list.Count;
   if(list.Count==0){Err(name,"empty body");return;}
   var set=new HashSet<Instruction>(list);
   var index=new Dictionary<Instruction,int>();
   for(int i=0;i<list.Count;i++)index[list[i]]=i;
   // offset sequence sanity
   int expect=0;
   foreach(var ins in list){
     if(ins.Offset!=expect)Err(name,$"offset mismatch at {ins.OpCode} file={ins.Offset} computed={expect}");
     expect=ins.Offset+Size(ins);
   }
   int codeSize=expect;
   // branch targets
   foreach(var ins in list){
     if(IsBranch(ins.OpCode)){
       var tgt=ins.Operand as Instruction;
       if(tgt==null){Err(name,$"branch {ins.OpCode} @{ins.Offset} operand null/not instruction");continue;}
       if(!set.Contains(tgt)){Err(name,$"branch {ins.OpCode} @{ins.Offset} target not in body (target offset {tgt.Offset})");continue;}
       int delta=tgt.Offset-(ins.Offset+Size(ins));
       if(IsShortBranch(ins.OpCode)&&(delta<-128||delta>127))
         Err(name,$"short branch {ins.OpCode} @{ins.Offset} delta {delta} out of range -> @{tgt.Offset}");
     }
     if(ins.OpCode==OpCodes.Switch){
       var arr=ins.Operand as Instruction[];
       if(arr==null){Err(name,"switch operand null");continue;}
       foreach(var tgt in arr) if(tgt==null||!set.Contains(tgt))Err(name,$"switch @{ins.Offset} bad target");
     }
     if(ins.OpCode==OpCodes.Ldstr && !(ins.Operand is string))Err(name,$"ldstr @{ins.Offset} operand not string");
     if((ins.OpCode==OpCodes.Ldloc_S||ins.OpCode==OpCodes.Stloc_S||ins.OpCode==OpCodes.Ldloca_S)){
       var vd=ins.Operand as VariableDefinition;
       if(vd!=null&&body.Variables.IndexOf(vd)>255)Err(name,$"{ins.OpCode} @{ins.Offset} var index >255");
     }
     if((ins.OpCode==OpCodes.Ldarg_S||ins.OpCode==OpCodes.Starg_S||ins.OpCode==OpCodes.Ldarga_S)){
       var pd=ins.Operand as ParameterDefinition;
       if(pd!=null){int idx=m.Parameters.IndexOf(pd)+(m.IsStatic?0:1); if(idx>255)Err(name,$"{ins.OpCode} @{ins.Offset} arg index >255");}
     }
   }
   // EH ranges
   foreach(var eh in body.ExceptionHandlers){
     foreach(var pair in new[]{("TryStart",eh.TryStart),("TryEnd",eh.TryEnd),("HandlerStart",eh.HandlerStart),("HandlerEnd",eh.HandlerEnd),("FilterStart",eh.FilterStart)}){
       if(pair.Item2!=null&&!set.Contains(pair.Item2))Err(name,$"EH {pair.Item1} not in body");
     }
     if(eh.TryStart!=null&&eh.TryEnd!=null&&eh.TryEnd.Offset<=eh.TryStart.Offset)Err(name,"EH try range empty/inverted");
     if(eh.HandlerStart!=null&&eh.HandlerEnd!=null&&eh.HandlerEnd.Offset<=eh.HandlerStart.Offset)Err(name,"EH handler range empty/inverted");
   }
   // stack simulation
   var depth=new Dictionary<Instruction,int>();
   var work=new Queue<Instruction>();
   Action<Instruction,int> seed=(ins,d)=>{
     if(ins==null)return;
     if(depth.TryGetValue(ins,out int old)){ if(old!=d)Err(name,$"stack depth mismatch @{ins.Offset} {ins.OpCode}: {old} vs {d}"); return; }
     depth[ins]=d; work.Enqueue(ins); };
   seed(list[0],0);
   foreach(var eh in body.ExceptionHandlers){
     if(eh.HandlerType==ExceptionHandlerType.Catch||eh.HandlerType==ExceptionHandlerType.Filter)seed(eh.HandlerStart,1);
     else seed(eh.HandlerStart,0);
     if(eh.FilterStart!=null)seed(eh.FilterStart,1);
   }
   while(work.Count>0){
     var ins=work.Dequeue(); int d=depth[ins]; int i=index[ins];
     var op=ins.OpCode;
     Instruction next=i+1<list.Count?list[i+1]:null;
     if(op==OpCodes.Leave||op==OpCodes.Leave_S){ seed(ins.Operand as Instruction,0); continue; }
     if(op==OpCodes.Endfinally)continue;
     if(op==OpCodes.Endfilter){ if(d<1)Err(name,$"endfilter stack underflow @{ins.Offset}"); continue; }
     int pops=PopCount(ins,m), pushes=PushCount(ins);
     if(d<pops){Err(name,$"stack underflow @{ins.Offset} {op} depth {d} pops {pops}"); continue;}
     int nd=d-pops+pushes;
     if(op==OpCodes.Ret||op==OpCodes.Throw||op==OpCodes.Rethrow)continue;
     if(op==OpCodes.Br||op==OpCodes.Br_S){ seed(ins.Operand as Instruction,nd); continue; }
     if(op==OpCodes.Switch){ foreach(var t in (Instruction[])ins.Operand)seed(t,nd); seed(next,nd); continue; }
     if(IsBranch(op)){ seed(ins.Operand as Instruction,nd); seed(next,nd); continue; }
     if(next==null){Err(name,$"fallthrough past end @{ins.Offset} {op}");continue;}
     seed(next,nd);
   }
 }
 // ---- member resolution audit ----
 static Dictionary<string,ModuleDefinition> universe=new Dictionary<string,ModuleDefinition>();
 static Dictionary<string,string> forwarders=new Dictionary<string,string>();
 static HashSet<string> baselineSigs=new HashSet<string>();
 static int memberChecked=0, memberResolved=0, memberExternal=0;
 static string Norm(TypeReference t){
   if(t==null)return "?";
   if(t is GenericParameter)return "!";
   if(t is GenericInstanceType g)return Norm(g.ElementType)+"<"+string.Join(",",g.GenericArguments.Select(Norm))+">";
   if(t is ArrayType a)return Norm(a.ElementType)+"[]";
   if(t is ByReferenceType b)return Norm(b.ElementType)+"&";
   if(t is PointerType p)return Norm(p.ElementType)+"*";
   if(t is RequiredModifierType r)return Norm(r.ElementType);
   if(t is OptionalModifierType o)return Norm(o.ElementType);
   return t.FullName; }
 static string FieldSig(FieldReference f)=>"F "+Norm(f.DeclaringType)+"::"+f.Name+":"+Norm(f.FieldType);
 static string MethodSig(MethodReference m)=>"M "+Norm(m.ReturnType)+" "+Norm(m.DeclaringType)+"::"+m.Name+"("+string.Join(",",m.Parameters.Select(p=>Norm(p.ParameterType)))+")";
 static string TypeSig(TypeReference t)=>"T "+Norm(t);
 static string ScopeName(TypeReference t,ModuleDefinition cur){
   var et=t is GenericInstanceType g?g.ElementType:t;
   if(et.Scope is AssemblyNameReference an)return an.Name;
   return cur.Assembly.Name.Name; }
 static TypeDefinition FindTypeDef(ModuleDefinition mod,string full){
   return AllTypes(mod).FirstOrDefault(x=>x.FullName==full); }
 static ModuleDefinition ScopeModule(TypeReference t,ModuleDefinition cur){
   string sn=ScopeName(t,cur);
   if(sn==cur.Assembly.Name.Name)return cur;
   return universe.TryGetValue(sn,out var m)?m:null; }
 static ModuleDefinition ResolveTypeModule(TypeReference t,ModuleDefinition cur){
   var et=t is GenericInstanceType g?g.ElementType:t;
   string sn=ScopeName(et,cur);
   for(int hop=0;hop<8;hop++){
     if(sn==cur.Assembly.Name.Name)return cur;
     if(!universe.TryGetValue(sn,out var mod))return null;
     if(FindTypeDef(mod,et.FullName)!=null)return mod;
     if(forwarders.TryGetValue(sn+"|"+et.FullName,out var tgt)){sn=tgt;continue;}
     int slash=et.FullName.IndexOf('/');
     if(slash>0&&forwarders.TryGetValue(sn+"|"+et.FullName.Substring(0,slash),out var tgt2)){sn=tgt2;continue;}
     return mod; }
   return null; }
 static IEnumerable<(ModuleDefinition,TypeDefinition)> TypeChain(TypeReference t,ModuleDefinition cur){
   var seen=new HashSet<string>(); var queue=new Queue<(TypeReference,ModuleDefinition)>();
   queue.Enqueue((t,cur));
   while(queue.Count>0){
     var (tr,cm)=queue.Dequeue();
     var et=tr is GenericInstanceType g?g.ElementType:tr;
     string key=ScopeName(et,cm)+"|"+et.FullName;
     if(!seen.Add(key))continue;
     var mod=ResolveTypeModule(et,cm); if(mod==null)continue;
     var def=FindTypeDef(mod,et.FullName); if(def==null)continue;
     yield return (mod,def);
     if(def.BaseType!=null)queue.Enqueue((def.BaseType,mod));
     foreach(var i in def.Interfaces)queue.Enqueue((i.InterfaceType,mod));
   } }
 static void CheckFieldRef(FieldReference fr,ModuleDefinition cur,string where,OpCode op){
   memberChecked++;
   var mod=ResolveTypeModule(fr.DeclaringType,cur);
   if(mod==null){
     if(baselineSigs.Contains(FieldSig(fr))){memberExternal++;return;}
     Err(where,"unresolvable field (scope assembly absent, not in baseline): "+FieldSig(fr)+" scope="+ScopeName(fr.DeclaringType,cur)); return; }
   foreach(var (m2,def) in TypeChain(fr.DeclaringType,cur)){
     var f=def.Fields.FirstOrDefault(x=>x.Name==fr.Name);
     if(f==null)continue;
     if(Norm(f.FieldType)!=Norm(fr.FieldType)){Err(where,"field type mismatch "+FieldSig(fr)+" actual "+Norm(f.FieldType));return;}
     if(f.HasConstant&&(op==OpCodes.Ldsfld||op==OpCodes.Ldfld||op==OpCodes.Stsfld||op==OpCodes.Stfld)){
       Err(where,"literal/const field accessed via "+op+": "+FieldSig(fr)); return; }
     if((op==OpCodes.Ldsfld||op==OpCodes.Stsfld)&&!f.IsStatic){Err(where,"ldsfld on instance field "+FieldSig(fr));return;}
     if((op==OpCodes.Ldfld||op==OpCodes.Stfld)&&f.IsStatic){Err(where,"ldfld on static field "+FieldSig(fr));return;}
     memberResolved++; return; }
   Err(where,"field not found: "+FieldSig(fr)+" scope="+ScopeName(fr.DeclaringType,cur)); }
 static void CheckMethodRef(MethodReference mr,ModuleDefinition cur,string where){
   memberChecked++;
   if(mr.DeclaringType is ArrayType){memberResolved++;return;} // runtime pseudo-methods .ctor/Get/Set
   var mod=ResolveTypeModule(mr.DeclaringType,cur);
   if(mod==null){
     if(baselineSigs.Contains(MethodSig(mr))){memberExternal++;return;}
     Err(where,"unresolvable method (scope assembly absent, not in baseline): "+MethodSig(mr)+" scope="+ScopeName(mr.DeclaringType,cur)); return; }
   foreach(var (m2,def) in TypeChain(mr.DeclaringType,cur)){
     foreach(var cand in def.Methods.Where(x=>x.Name==mr.Name&&x.Parameters.Count==mr.Parameters.Count)){
       if(Norm(cand.ReturnType)!=Norm(mr.ReturnType))continue;
       bool ok=true;
       for(int i=0;i<cand.Parameters.Count;i++)
         if(Norm(cand.Parameters[i].ParameterType)!=Norm(mr.Parameters[i].ParameterType)){ok=false;break;}
       if(ok){memberResolved++;return;} } }
   Err(where,"method not found: "+MethodSig(mr)+" scope="+ScopeName(mr.DeclaringType,cur)); }
 static void CheckTypeRef(TypeReference tr,ModuleDefinition cur,string where){
   if(tr is GenericParameter)return;
   var et=tr is GenericInstanceType g?g.ElementType:tr;
   if(et is ArrayType||et is ByReferenceType||et is PointerType){CheckTypeRef(((TypeSpecification)et).ElementType,cur,where);return;}
   memberChecked++;
   var mod=ResolveTypeModule(et,cur);
   if(mod==null){
     if(baselineSigs.Contains(TypeSig(et))){memberExternal++;return;}
     Err(where,"unresolvable type (scope assembly absent, not in baseline): "+TypeSig(et)+" scope="+ScopeName(et,cur)); return; }
   if(FindTypeDef(mod,et.FullName)!=null){memberResolved++;return;}
   Err(where,"type not found: "+TypeSig(et)+" scope="+ScopeName(et,cur)); }
 static void CollectBaseline(string path){
   var asm=AssemblyDefinition.ReadAssembly(path); var mod=asm.MainModule;
   foreach(var tr in mod.GetTypeReferences())baselineSigs.Add(TypeSig(tr is GenericInstanceType g?g.ElementType:tr));
   foreach(var t in AllTypes(mod))foreach(var m in t.Methods){if(!m.HasBody)continue;
     foreach(var ins in m.Body.Instructions){
       if(ins.Operand is FieldReference fr)baselineSigs.Add(FieldSig(fr));
       else if(ins.Operand is MethodReference mr)baselineSigs.Add(MethodSig(mr));
       else if(ins.Operand is TypeReference tr)baselineSigs.Add(TypeSig(tr is GenericInstanceType g2?g2.ElementType:tr));
     } } }
 static void CheckMembers(ModuleDefinition mod,string file){
   memberChecked=0;memberResolved=0;memberExternal=0;
   var seenF=new HashSet<string>(); var seenM=new HashSet<string>(); var seenT=new HashSet<string>();
   foreach(var tr in mod.GetTypeReferences()){
     var et=tr is GenericInstanceType g?g.ElementType:tr;
     if(seenT.Add(TypeSig(et)+"|"+ScopeName(et,mod)))CheckTypeRef(et,mod,file); }
   foreach(var t in AllTypes(mod))foreach(var m in t.Methods){if(!m.HasBody)continue;
     string where=t.FullName+"::"+m.Name;
     foreach(var ins in m.Body.Instructions){
       if(ins.Operand is FieldReference fr){
         if(seenF.Add(FieldSig(fr)+"|"+ins.OpCode))CheckFieldRef(fr,mod,where,ins.OpCode); }
       else if(ins.Operand is MethodReference mr){
         if(seenM.Add(MethodSig(mr)))CheckMethodRef(mr,mod,where); }
       else if(ins.Operand is TypeReference tr){
         var et=tr is GenericInstanceType g2?g2.ElementType:tr;
         if(seenT.Add(TypeSig(et)+"|"+ScopeName(et,mod)))CheckTypeRef(et,mod,where); }
     } }
   Console.WriteLine($"MEMBERS {file}: checked={memberChecked} resolved={memberResolved} externalBaseline={memberExternal}"); }
 static int Main(string[] args){
   var targets=new List<string>(); string runtimeDir=null; var baselines=new List<string>();
   for(int i=0;i<args.Length;i++){
     if(args[i]=="--runtime")runtimeDir=args[++i];
     else if(args[i]=="--baseline")baselines.AddRange(args[++i].Split(','));
     else targets.Add(args[i]); }
   if(runtimeDir!=null){
     foreach(var f in Directory.GetFiles(runtimeDir,"*.dll",SearchOption.AllDirectories)){
       try{ var a=AssemblyDefinition.ReadAssembly(f);
         if(!universe.ContainsKey(a.Name.Name))universe[a.Name.Name]=a.MainModule;
         foreach(var et in a.MainModule.ExportedTypes)
           if(et.IsForwarder&&et.Scope is AssemblyNameReference an)
             forwarders[a.Name.Name+"|"+et.FullName]=an.Name;
       }catch{} }
     Console.WriteLine("runtime universe assemblies: "+universe.Count);
     foreach(var b in baselines)CollectBaseline(b);
     Console.WriteLine("baseline signatures: "+baselineSigs.Count);
   }
   foreach(var path in targets){
     errors=0;methods=0;instrs=0;badMethods.Clear();
     Console.WriteLine("== "+path);
     AssemblyDefinition asm;
     try{ asm=AssemblyDefinition.ReadAssembly(path); }
     catch(Exception e){ Console.WriteLine("READ FAIL: "+e.GetType().Name+" "+e.Message); return 2; }
     foreach(var t in AllTypes(asm.MainModule))
       foreach(var m in t.Methods){
         try{CheckMethod(m);}catch(Exception e){Err(m.DeclaringType.FullName+"::"+m.Name,"validator exception "+e.GetType().Name+" "+e.Message);}
       }
     if(runtimeDir!=null){
       // target itself takes precedence in universe for self-scope lookups
       universe[asm.Name.Name]=asm.MainModule;
       try{CheckMembers(asm.MainModule,Path.GetFileName(path));}
       catch(Exception e){Err(path,"member check exception "+e.GetType().Name+" "+e.Message);}
     }
     Console.WriteLine($"RESULT {Path.GetFileName(path)}: methods={methods} instructions={instrs} errors={errors} badMethods={badMethods.Count}");
     foreach(var b in badMethods)Console.WriteLine("  BAD "+b);
     if(errors>0)return 1;
   }
   return 0;
 }
}
