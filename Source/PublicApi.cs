using System;
using System.Reflection;
using System.Threading;

namespace RoTCampPilot
{
    // Public, documented API only. No reference to the implementation assembly.
    // Bind to the instance of the public contract already loaded by the game.
    internal static class AiObserver
    {
        private const BindingFlags PublicStatic = BindingFlags.Public | BindingFlags.Static;
        private static Type api;
        private static EventInfo spoke;
        private static Delegate handler;
        private static volatile Evidence current;

        internal sealed class Evidence
        {
            private int response, lines;
            internal int Lines => Volatile.Read(ref lines);
            internal bool Found => Volatile.Read(ref response) == 1;
            internal void Record(string id, bool hero, bool player, string place)
            {
                Interlocked.Increment(ref lines);
                bool exact = id == Service.Target && hero && player && place == "SceneCircle";
                if (exact) Interlocked.Exchange(ref response, 1);
                Journal.Write("NPC_SPOKE id=" + id + " hero=" + hero + " place=" + place +
                    " player=" + player + (exact ? " IDENTITE_OK" : ""));
            }
        }

        private static object Read(Type type, object obj, string name, BindingFlags flags)
        {
            var property = type.GetProperty(name, flags);
            if (property != null && property.GetGetMethod(false) != null) return property.GetValue(obj, null);
            var field = type.GetField(name, flags);
            if (field != null) return field.GetValue(obj);
            throw new MissingMemberException(type.Name, name);
        }
        private static object LineField<T>(T line, string name) =>
            Read(typeof(T), line, name, BindingFlags.Public | BindingFlags.Instance);

        private static void OnSpoken<T>(T line)
        {
            Evidence visit = current;
            if (visit == null || (object)line == null) return;
            try
            {
                // No dialogue content, prompts, location or names in the log.
                visit.Record((string)LineField(line, "SpeakerId"), (bool)LineField(line, "SpeakerIsHero"),
                    (bool)LineField(line, "PlayerPresent"), LineField(line, "Place")?.ToString());
            }
            catch (Exception e) { Journal.Error("Events.NpcSpoke", e); }
        }

        private static void Subscribe()
        {
            if (handler != null) return;
            Type events = api.GetNestedType("Events", BindingFlags.Public);
            EventInfo ev = events?.GetEvent("NpcSpoke", PublicStatic);
            var invoke = ev?.EventHandlerType.GetMethod("Invoke");
            if (invoke == null || invoke.ReturnType != typeof(void) || invoke.GetParameters().Length != 1)
                throw new MissingMemberException("Events.NpcSpoke");
            var arg = invoke.GetParameters()[0].ParameterType;
            var method = typeof(AiObserver).GetMethod(nameof(OnSpoken), BindingFlags.NonPublic |
                BindingFlags.Static).MakeGenericMethod(arg);
            Delegate callback = Delegate.CreateDelegate(ev.EventHandlerType, method);
            ev.AddEventHandler(null, callback);
            spoke = ev;
            handler = callback;
            Journal.Write("LISTEN Events.NpcSpoke");
        }

        internal static string Ready()
        {
            try
            {
                if (api == null)
                {
                    Assembly contract = null;
                    foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        if (a.IsDynamic || a.GetName().Name != "AIInfluence.Modding") continue;
                        if (contract != null) return "deux copies de l’API";
                        contract = a;
                    }
                    if (contract == null) return "API publique non chargée";
                    api = contract.GetType("AIInfluence.Modding.AIInfluenceApi", true);
                }
                int version = (int)Read(api, null, "RuntimeVersion", PublicStatic);
                if (version != 9) return "API " + version + " au lieu de 9";
                if (!(bool)Read(api, null, "IsReady", PublicStatic)) return "AI Influence pas encore prêt";
                Subscribe();
                Journal.Write("API_OK version=" + version);
                return null;
            }
            catch (Exception e) { Journal.Error("API publique", e); return "API non reconnue"; }
        }

        internal static int SceneLines => current?.Lines ?? 0;
        internal static Evidence Start() => current = new Evidence();
        internal static void Clear() => current = null;
        internal static void Stop(Evidence ev) { if (ev == current) current = null; }
        internal static void Unsubscribe()
        {
            try { if (handler != null) spoke.RemoveEventHandler(null, handler); }
            catch (Exception e) { Journal.Error("unsubscribe", e); }
            spoke = null;
            handler = null;
            api = null;
        }

        // Scene-only identities are valid for this mission, never across visits.
        // A single accepted invitation can lead to multiple AI-generated lines.
        internal static bool StartTalk(int first, int second, string purpose)
        {
            if (first < 0 || second < 0 || first == second || string.IsNullOrEmpty(purpose)) return false;
            var scene = api.GetNestedType("Scene", BindingFlags.Public);
            var method = scene?.GetMethod("StartNpcTalk", PublicStatic, null,
                new[] { typeof(string), typeof(string), typeof(string), typeof(string) }, null);
            if (method == null || method.ReturnType != typeof(bool))
                throw new MissingMethodException("Scene.StartNpcTalk");
            return (bool)method.Invoke(null, new object[] { "RoTCampPilot",
                "scene_agent_" + first.ToString(System.Globalization.CultureInfo.InvariantCulture),
                "scene_agent_" + second.ToString(System.Globalization.CultureInfo.InvariantCulture), purpose });
        }

        // Only on a separate, explicit key press. May generate one normal AI reply.
        internal static bool Approach()
        {
            var scene = api.GetNestedType("Scene", BindingFlags.Public);
            var method = scene?.GetMethod("ApproachPlayer", PublicStatic, null,
                new[] { typeof(string), typeof(string), typeof(string) }, null);
            if (method == null || method.ReturnType != typeof(bool))
                throw new MissingMethodException("Scene.ApproachPlayer");
            return (bool)method.Invoke(null, new object[] { "RoTCampPilot", Service.Target,
                "You have noticed one of your soldiers nearby in camp." });
        }
    }
}
