using System;
using System.IO;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

[assembly: AssemblyVersion("0.3.3.0")]
[assembly: AssemblyFileVersion("0.3.3.0")]

namespace RoTCampPilot
{
    internal static class Journal
    {
        private static readonly object Sync = new object();
        internal static void Write(string msg)
        {
            try
            {
                lock (Sync)
                    File.AppendAllText(Path.Combine(Path.GetTempPath(), "RoTCampPilot.log"),
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + msg + Environment.NewLine);
            }
            catch (Exception) { }
        }
        internal static void Message(string msg)
        {
            Write("UI " + msg);
            try { InformationManager.DisplayMessage(new InformationMessage("[Camp] " + msg)); }
            catch (Exception) { }
        }
        internal static void Error(string step, Exception e)
        {
            var err = e.GetBaseException();
            Write("ERROR " + step + " " + err.GetType().Name + " " + err.Message);
        }
    }

    // Only the two previously identified game builds. Read current service again
    // on every attempt. Never keep a hero or campaign behavior across saves.
    internal static class Service
    {
        internal const string Target = "lord_1_47";
        internal const string RotBuild = "e298813d-c1ac-430a-8033-1d31e8054dc8";
        internal const string CampaignBuild = "aa6e6095-4606-4c71-a5a8-2f29566591af";
        private static FieldInfo current, active, leader;
        private static PropertyInfo party;
        internal static bool Matches(Guid rot, Guid game) =>
            rot == new Guid(RotBuild) && game == new Guid(CampaignBuild);

        internal static bool Bind()
        {
            if (current != null) return true;
            Assembly rot = null;
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (a.IsDynamic || a.GetName().Name != "ROT") continue;
                if (rot != null) throw new InvalidOperationException("Deux assemblies ROT");
                rot = a;
            }
            if (rot == null) return false;
            Guid r = rot.ManifestModule.ModuleVersionId;
            Guid g = typeof(Hero).Module.ModuleVersionId;
            if (!Matches(r, g))
                throw new NotSupportedException("Version différente. ROT=" + r + " CampaignSystem=" + g);
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var type = rot.GetType("ROT.CampaignBehaviors.ROTEnlistmentBehavior", true);
            var field = rot.GetType("ROT.SubModule", true).GetField("EnlistmentBehavior", flags | BindingFlags.Static);
            active = type.GetField("IsEnlisted", flags | BindingFlags.Instance);
            leader = type.GetField("EnlistedHero", flags | BindingFlags.Instance);
            party = type.GetProperty("EnlistedParty", flags | BindingFlags.Instance);
            if (field?.FieldType != type || active?.FieldType != typeof(bool) ||
                leader?.FieldType != typeof(Hero) || party?.PropertyType != typeof(MobileParty) || !party.CanRead)
                throw new MissingMemberException("Structure d'enrôlement inconnue");
            current = field;
            Journal.Write("ROT_OK + CampaignSystem OK");
            return true;
        }

        internal static string Read(out Hero hero, out MobileParty host)
        {
            hero = null;
            host = null;
            if (Campaign.Current == null || !Bind()) return "pas de campagne RoT";
            var b = current.GetValue(null);
            if (b == null || !(bool)active.GetValue(b)) return "hors service";
            hero = leader.GetValue(b) as Hero;
            if (hero == null || hero.StringId != Target) return "autre commandant";
            host = party.GetValue(b, null) as MobileParty;
            if (host == null || host == MobileParty.MainParty || host.LeaderHero != hero ||
                hero.PartyBelongedTo != host) return "commandement incohérent";
            return null;
        }

        internal static string Check(out Hero hero, out MobileParty host)
        {
            string reason = Read(out hero, out host);
            if (reason != null) return reason;
            var own = MobileParty.MainParty;
            if (own == null || Hero.MainHero == null || Hero.MainHero.IsPrisoner ||
                !Hero.MainHero.IsAlive || hero == Hero.MainHero) return "joueur indisponible";
            if (!hero.IsAlive || !hero.IsActive || hero.IsWounded || hero.IsPrisoner ||
                hero.CharacterObject == null || hero.CharacterObject.HeroObject != hero ||
                !host.IsActive || !host.MemberRoster.Contains(hero.CharacterObject)) return "Ver Gris indisponible";
            if (host.CurrentSettlement != null || own.CurrentSettlement != null || host.IsCurrentlyAtSea ||
                own.IsCurrentlyAtSea) return "en ville ou en mer";
            if (host.MapEvent != null || own.MapEvent != null) return "affrontement sur la carte";
            if (host.BesiegerCamp != null || own.BesiegerCamp != null || host.IsDisbanding || own.IsDisbanding ||
                host.IsInRaftState || own.IsInRaftState) return "siège ou groupe indisponible";
            return null;
        }
    }

    public sealed class SubModule : MBSubModuleBase
    {
        private int? campKey;
        private NightCamp nights;
        protected override void OnGameStart(Game game, IGameStarter starter)
        {
            base.OnGameStart(game, starter);
            CampLife.ResetAmbience();
            nights = null;
            failed = false;
            if (!(starter is CampaignGameStarter campaign) || GameNetwork.IsMultiplayer) return;
            try
            {
                nights = new NightCamp(NightCamp.ReturnToMap);
                campaign.AddBehavior(nights);
            }
            catch (Exception e) { nights = null; Journal.Error("SOIR campagne", e); }
        }
        private bool failed;
        internal static bool CheckReturn;
        private static bool Down() => Input.IsKeyDown(InputKey.F10) || Input.IsKeyPressed(InputKey.F10);

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();
            Journal.Write("---- RoTCampPilot 0.3.3 | Bannerlord 1.5.7 | API 9 ----");
        }

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);
            if (failed) return;
            nights?.Update(Environment.TickCount);
            try
            {
                if (Campaign.Current == null || Mission.Current != null ||
                    !(GameStateManager.Current?.ActiveState is MapState)) return;
                if (Down())
                {
                    if (!campKey.HasValue || unchecked((uint)(Environment.TickCount - campKey.Value)) > 1500u)
                        Journal.Write("F10 carte " + NightCamp.State());
                    campKey = Environment.TickCount;
                }
                if (!CheckReturn) return;
                CheckReturn = false;
                string result = Service.Read(out _, out _);
                Journal.Write("RETOUR service=" + (result ?? "lord_1_47 OK"));
            }
            catch (Exception e) { Journal.Error("map", e); failed = true; }
        }

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            base.OnMissionBehaviorInitialize(mission);
            bool mapF10 = campKey.HasValue && unchecked((uint)(Environment.TickCount - campKey.Value)) < 12000u;
            campKey = null;
            if (failed || mission == null || Campaign.Current == null || GameNetwork.IsMultiplayer) return;
            try
            {
                // A key held during mission initialization is weaker evidence than
                // a key actually seen on the campaign map. Keep them distinct.
                bool recent = mapF10 || Down();
                if (nights != null && nights.TakeArrival(Environment.TickCount))
                    Journal.Write("SOIR scène suivante, F10 carte=" + mapF10);
                string reason = Service.Read(out _, out _);
                if (reason != null)
                {
                    if (recent) Journal.Write("IGNORED " + reason);
                    return;
                }
                if (mission.GetMissionBehavior<CampVisit>() == null)
                    mission.AddMissionBehavior(new CampVisit(recent, mapF10));
            }
            catch (Exception e) { Journal.Error("initialisation", e); failed = true; }
        }

        private void Reset()
        {
            campKey = null;
            CheckReturn = false;
            nights?.Cancel();
            nights = null;
            AiObserver.Clear();
            CampLife.ResetAmbience();
        }
        public override void OnGameEnd(Game game)
        {
            Reset();
            base.OnGameEnd(game);
        }
        protected override void OnSubModuleUnloaded()
        {
            Reset();
            AiObserver.Unsubscribe();
            base.OnSubModuleUnloaded();
        }
    }
}
