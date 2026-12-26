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
            public static int Calls;
            public static bool ApproachPlayer(string id, string hero, string reason) {
                if(id!="RoTCampPilot" || hero!="lord_1_47" || string.IsNullOrEmpty(reason)) throw new ArgumentException();
                ++Calls;
                return true;
            }
        }
    }
}
