using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class Isolate
{
    private static int Main(string[] args)
    {
        if (args.Length != 2) return 2;
        try
        {
            PatchFile(args[0], args[1]);
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    internal static void PatchFile(string assemblyPath, string savePath)
    {
        string file = Path.GetFullPath(assemblyPath);
        string saves = Path.GetFullPath(savePath);
        Directory.CreateDirectory(saves);
        using (var module = ModuleDefinition.ReadModule(file, new ReaderParameters { InMemory = true }))
            Patch(module, saves, file + ".isolated");
        File.Replace(file + ".isolated", file, null);
    }

    private static void Patch(ModuleDefinition module, string saves, string output)
    {
        var desktop = module.GetType("DesktopPlatform");
        var awake = desktop.Methods.Single(m => m.Name == "Awake");
        var moddedSave = module.GetType("GameManager").Methods.Single(m => m.Name == "ModdedSavePath");
        if (!UsesUnityPath(awake) || !UsesUnityPath(moddedSave))
            throw new InvalidOperationException("Unexpected Hollow Knight desktop save paths.");

        var marker = new TypeDefinition("GodhomeMaskScale", "IsolatedBuild",
            TypeAttributes.NotPublic | TypeAttributes.Abstract | TypeAttributes.Sealed, module.TypeSystem.Object);
        marker.Fields.Add(new FieldDefinition("MultiplierFile", FieldAttributes.Public | FieldAttributes.Static | FieldAttributes.Literal | FieldAttributes.HasDefault,
            module.TypeSystem.String) { Constant = Path.Combine(saves, "Multipliers.txt") });
        var wrappers = new Dictionary<string, MethodDefinition>();
        foreach (var method in module.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody))
        {
            foreach (var instruction in method.Body.Instructions)
            {
                var call = instruction.Operand as MethodReference;
                if (call == null) continue;
                if (IsUnityPath(call))
                {
                    instruction.OpCode = OpCodes.Ldstr;
                    instruction.Operand = saves;
                }
                else if (call.DeclaringType.FullName == "UnityEngine.PlayerPrefs" && call.Name != "Save")
                {
                    MethodDefinition wrapper;
                    if (!wrappers.TryGetValue(call.FullName, out wrapper))
                    {
                        wrapper = WrapPlayerPrefs(module, call);
                        marker.Methods.Add(wrapper);
                        wrappers.Add(call.FullName, wrapper);
                    }
                    instruction.Operand = wrapper;
                }
            }
        }
        ReturnImmediately(desktop.Methods.Single(m => m.Name == "CreateOnlineSubsystem"));
        SkipStartupSplash(module);
        if (Path.GetFileName(saves) == "SmokeSaves") AddSmokeTrace(module);
        module.Types.Add(marker);
        module.Write(output);
        Console.WriteLine("Private desktop saves and mod data: " + saves);
    }

    private static bool IsUnityPath(MethodReference call)
    {
        return call.FullName == "System.String UnityEngine.Application::get_persistentDataPath()";
    }

    private static void SkipStartupSplash(ModuleDefinition module)
    {
        var start = module.GetType("StartManager").Methods.Single(m => m.Name == "Start");
        var load = module.GetType("GameManager").Methods.Where(m => m.HasBody)
            .SelectMany(m => m.Body.Instructions).Select(i => i.Operand as MethodReference)
            .FirstOrDefault(i => i != null && i.FullName == "System.Void UnityEngine.SceneManagement.SceneManager::LoadScene(System.String)");
        if (load == null)
        {
            var unity = module.AssemblyReferences.Single(r => r.Name == "UnityEngine.CoreModule");
            var sceneManager = new TypeReference("UnityEngine.SceneManagement", "SceneManager", module, unity);
            load = new MethodReference("LoadScene", module.TypeSystem.Void, sceneManager);
            load.Parameters.Add(new ParameterDefinition(module.TypeSystem.String));
        }
        start.Body.Instructions.Clear();
        var il = start.Body.GetILProcessor();
        il.Emit(OpCodes.Ldstr, "Menu_Title");
        il.Emit(OpCodes.Call, load);
        il.Emit(OpCodes.Ldnull);
        il.Emit(OpCodes.Ret);
    }

    private static void AddSmokeTrace(ModuleDefinition module)
    {
        var log = module.GetType("HeroController").Methods.SelectMany(m => m.HasBody ? m.Body.Instructions : Enumerable.Empty<Instruction>())
            .Select(i => i.Operand as MethodReference).First(i => i != null && i.FullName == "System.Void UnityEngine.Debug::Log(System.Object)");
        var app = new TypeReference("UnityEngine", "Application", module, log.DeclaringType.Scope);
        var setter = new MethodReference("set_runInBackground", module.TypeSystem.Void, app);
        setter.Parameters.Add(new ParameterDefinition(module.TypeSystem.Boolean));
        foreach (var target in new[] { "StartManager", "GameManager", "OnScreenDebugInfo", "UIManager" })
        {
            foreach (var method in module.GetType(target).Methods.Where(m => m.HasBody && (m.Name == "Awake" || m.Name == "Start")))
            {
                var first = method.Body.Instructions[0];
                var il = method.Body.GetILProcessor();
                il.InsertBefore(first, Instruction.Create(OpCodes.Ldstr, "[GodhomeSmoke] " + target + "." + method.Name));
                il.InsertBefore(first, Instruction.Create(OpCodes.Call, log));
                if (target == "StartManager")
                {
                    il.InsertBefore(first, Instruction.Create(OpCodes.Ldc_I4_1));
                    il.InsertBefore(first, Instruction.Create(OpCodes.Call, setter));
                }
            }
        }
    }

    private static bool UsesUnityPath(MethodDefinition method)
    {
        return method.Body.Instructions.Select(i => i.Operand as MethodReference).Any(m => m != null && IsUnityPath(m));
    }

    private static void ReturnImmediately(MethodDefinition method)
    {
        if (method.ReturnType.FullName != "System.Void") throw new InvalidOperationException(method.FullName);
        method.Body.Instructions.Clear();
        method.Body.Variables.Clear();
        method.Body.ExceptionHandlers.Clear();
        method.Body.GetILProcessor().Emit(OpCodes.Ret);
    }

    private static MethodDefinition WrapPlayerPrefs(ModuleDefinition module, MethodReference call)
    {
        var wrapper = new MethodDefinition(call.Name, MethodAttributes.Assembly | MethodAttributes.Static, call.ReturnType);
        foreach (var parameter in call.Parameters)
            wrapper.Parameters.Add(new ParameterDefinition(parameter.Name, parameter.Attributes, parameter.ParameterType));

        var il = wrapper.Body.GetILProcessor();
        if (call.Name != "DeleteAll")
        {
            if (call.Parameters.Count == 0 || call.Parameters[0].ParameterType.FullName != "System.String")
                throw new InvalidOperationException("Unexpected PlayerPrefs method: " + call.FullName);
            il.Emit(OpCodes.Ldstr, "GodhomeMaskScale.");
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, module.ImportReference(typeof(string).GetMethod("Concat", new[] { typeof(string), typeof(string) })));
            for (int index = 1; index < wrapper.Parameters.Count; index++)
                il.Emit(OpCodes.Ldarg, wrapper.Parameters[index]);
            il.Emit(OpCodes.Call, call);
        }
        il.Emit(OpCodes.Ret);
        return wrapper;
    }
}
