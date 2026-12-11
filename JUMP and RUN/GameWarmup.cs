using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;

namespace JUMP_and_RUN
{
    internal static class GameWarmup
    {
        private static bool _prepared;
        internal static void Prepare()
        {
            if (_prepared) return;
            // Nur kompilieren, keine Probeschritte oder künstlichen Eingaben:
            // seltene Sprung-/Dash-Zweige sollen nicht erst im laufenden Frame JITten.
            foreach (Type type in new[]{typeof(Form1),typeof(GameAudio),typeof(GameArt),typeof(WorldArt),typeof(FrameTimer),typeof(AchievementStore)})
                PrepareType(type);
            ThreadPool.QueueUserWorkItem(_=>{});
            _prepared=true;
        }
        private static void PrepareType(Type type)
        {
            if (type.ContainsGenericParameters) return;
            foreach (var method in type.GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static|BindingFlags.DeclaredOnly))
                if (!method.IsAbstract && !method.ContainsGenericParameters && method.GetMethodBody()!=null)
                    RuntimeHelpers.PrepareMethod(method.MethodHandle);
            foreach (var nested in type.GetNestedTypes(BindingFlags.Public|BindingFlags.NonPublic)) PrepareType(nested);
        }
    }
}
