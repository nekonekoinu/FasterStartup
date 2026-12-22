using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading.Tasks;

using Colossal.Core;

using Game.SceneFlow;

using HarmonyLib;

namespace FasterStartup
{
    /// <summary>
    /// While the mods of the playset are switched on one by one, the game waits four frames after each of them (and after
    /// each 128 prefabs). New prefabs are initialized once per frame (PrefabSystem.OnUpdate runs the PrefabUpdate phase),
    /// so one frame is enough for the next mod to find them ready. Only during the start: later changes of the playset
    /// keep the game's own waits.
    /// </summary>
    internal static class WaitPatches
    {
        private const int Expected = 2;

        private static int s_Replaced;

        public static bool Applied { get; private set; }

        public static void Apply(Harmony harmony)
        {
            try
            {
                Patch(harmony);
                Applied = true;
                Mod.Log.Info("Shorter waits between mods: on");
            }
            catch (Exception exception)
            {
                Mod.Log.Warn($"Shorter waits between mods: off, the game's own code is used ({exception.Message})");
            }
        }

        internal static void Patch(Harmony harmony)
        {
            MethodInfo moveNext = AccessTools.Method(FindStateMachine(), "MoveNext");
            s_Replaced = 0;
            harmony.Patch(moveNext, transpiler: new HarmonyMethod(AccessTools.Method(typeof(WaitPatches), nameof(Transpiler))));
            if (s_Replaced != Expected)
            {
                harmony.Unpatch(moveNext, HarmonyPatchType.Transpiler, harmony.Id);
                throw new NotSupportedException($"{s_Replaced} waits instead of {Expected}");
            }
        }

        // A local function inside a lambda of GameManager.RegisterPdxSdk: its class has a compiler-made name.
        private static Type FindStateMachine()
        {
            var open = new Stack<Type>(new[] { typeof(GameManager) });
            var found = new List<Type>();
            while (open.Count > 0)
            {
                foreach (Type type in open.Pop().GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
                {
                    open.Push(type);
                    if (type.Name.Contains("RegisterPdxSdk") && type.Name.Contains("OnEntryIsInActivePlaysetChanged"))
                    {
                        found.Add(type);
                    }
                }
            }
            return found.Single();
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo original = AccessTools.Method(typeof(MainThreadDispatcher), nameof(MainThreadDispatcher.WaitXFrames));
            MethodInfo replacement = AccessTools.Method(typeof(WaitPatches), nameof(Wait));
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(original))
                {
                    instruction.operand = replacement;
                    s_Replaced++;
                }
                yield return instruction;
            }
        }

        private static Task Wait(int frames)
        {
            return MainThreadDispatcher.WaitXFrames(StartupTimer.Loading ? 1 : frames);
        }
    }
}
