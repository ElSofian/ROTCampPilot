// Local fixture only, NOT a redistribution of the API.
using System;
namespace AIInfluence.Modding
{
    public static class AIInfluenceApi
    {
        public static int RuntimeVersion { get; set; } = 9;
        public static bool IsReady { get; set; } = true;
        public sealed class Line
        {
            public string SpeakerId { get; set; }
            public bool SpeakerIsHero { get; set; }
            public bool PlayerPresent { get; set; }
            public string Place { get; set; }
        }
        public static class Events
        {
            public static event Action<Line> NpcSpoke;
            public static int Subscribers => NpcSpoke?.GetInvocationList().Length ?? 0;
            public static void Send(string who, bool hero = true, bool player = true, string place = "SceneCircle")
            { NpcSpoke?.Invoke(new Line { SpeakerId=who,SpeakerIsHero=hero, PlayerPresent=player,Place=place}); }
        }
        public static class Scene
        {
            public static int Calls, Discussions;
            public static string First, Second, Topic;
            public static bool Accepted = true, Throw;
            public static bool StartNpcTalk(string id, string first, string second, string purpose)
            {
                if (id!="RoTCampPilot" || first==second || !first.StartsWith("scene_agent_") ||
                    !second.StartsWith("scene_agent_") || string.IsNullOrEmpty(purpose)) throw new ArgumentException();
                Discussions++; First=first; Second=second; Topic=purpose;
                if (Throw) throw new InvalidOperationException("test du contrat");
                return Accepted;
            }
            public static bool ApproachPlayer(string id, string hero, string reason) {
                if(id!="RoTCampPilot" || hero!="lord_1_47" || string.IsNullOrEmpty(reason)) throw new ArgumentException();
                ++Calls;
                return true;
            }
        }
    }
}
