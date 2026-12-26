using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SandBox;
using SandBox.Missions.AgentBehaviors;
using TaleWorlds.Core;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using RoTCampPilot;
using Api = AIInfluence.Modding.AIInfluenceApi;

// Lightweight test doubles for the public navigation contract. They do not
// simulate pathfinding, AI Influence's decision process or arrival at a seat.
namespace SandBox.Missions.AgentBehaviors
{
    public class AgentBehaviorGroup { }
    public class DailyBehaviorGroup : AgentBehaviorGroup { }
}

namespace SandBox
{
    public class CampaignAgentComponent : AgentComponent
    {
        private readonly Agent owner;
        public CampaignAgentComponent(Agent agent) { owner = agent; }
        public AgentNavigator AgentNavigator { get; set; }
        public bool RefuseNavigation;
        public int Creations;
        public AgentNavigator CreateAgentNavigator()
        {
            Creations++;
            if (RefuseNavigation) throw new InvalidOperationException("test du mode dégradé");
            return AgentNavigator = new AgentNavigator(owner);
        }
    }

    public partial class AgentNavigator
    {
        public readonly Agent OwnerAgent;
        public AgentNavigator(Agent owner) { OwnerAgent = owner; }
        public readonly Dictionary<Type, AgentBehaviorGroup> Groups = new Dictionary<Type, AgentBehaviorGroup>();
        public AgentBehaviorGroup Active;
        public object TargetUsableMachine, TargetEntity;
        public TaleWorlds.Engine.WorldPosition TargetPosition;
        public bool IsTargetReached()=>TargetPosition.IsValid && TargetPosition.Point.DistanceSquared(OwnerAgent.Position)<.25f;
        public object Behavior;
        public object GetActiveBehavior()=>Behavior;
        public bool FailOrder;
        public int Orders;
        public Vec3 Goal;
        public Agent.AIScriptedFrameFlags LastFlags;
        public void SetTargetFrame(TaleWorlds.Engine.WorldPosition p,float rotation,float distance,
            float angle,Agent.AIScriptedFrameFlags flags,bool hold)
        {
            if (hold || p.GetNavMesh() == UIntPtr.Zero || float.IsNaN(rotation))
                throw new InvalidOperationException("invalid movement");
            Orders++;
            if (FailOrder) throw new InvalidOperationException("test de refus du mouvement");
            TargetPosition=p;
            Goal=p.Point;
            LastFlags=flags;
            OwnerAgent.Flags=flags;
        }
        public void Arrive()
        {
            OwnerAgent.Position=Goal;
            OwnerAgent.Flags=Agent.AIScriptedFrameFlags.None;
        }
        public T GetBehaviorGroup<T>() where T : AgentBehaviorGroup =>
            Groups.TryGetValue(typeof(T), out var group) ? (T)group : null;
        public T AddBehaviorGroup<T>() where T : AgentBehaviorGroup, new()
        {
            var group = new T();
            Groups.Add(typeof(T), group);
            return group;
        }
        public AgentBehaviorGroup GetActiveBehaviorGroup() => Active;
    }
}

partial class Run
{
    sealed class SocialBehaviorGroup : AgentBehaviorGroup { }

    static void NavigationTests()
    {
        Agent Visit(Action<Agent> duringSpawn = null)
        {
            Talk();
            m.DuringSpawn = duringSpawn;
            m.MissionObjects.Add(Table());
            Tick(35);
            return m.Agents.Last();
        }
        int Count(string entry) => File.ReadLines(Path.Combine(Path.GetTempPath(), "RoTCampPilot.log"))
            .Count(line => line.Contains(entry, StringComparison.Ordinal));
        int calls = Api.Scene.Calls;
        int fresh = Count("NAV_READY component=added navigator=added daily=added");
        Agent guest = Visit();
        var comp = guest.GetComponent<CampaignAgentComponent>();
        Check(guest.Controller == AgentControllerType.AI && comp != null &&
              guest.Components.Count == 1, "camp F10, composant de campagne ajouté au visiteur");
        Check(m.MainAgent.Components.Count == 0, "aucun composant ajouté au joueur");
        var nav = comp.AgentNavigator;
        var daily = nav.GetBehaviorGroup<DailyBehaviorGroup>();
        Check(nav.OwnerAgent == guest && daily != null && nav.Groups.Count == 1 && nav.Active == null,
              "navigateur du bon agent, aucune activation forcée");
        Check(Count("NAV_READY component=added navigator=added daily=added") == fresh + 1,
              "diagnostic des trois ajouts");
        Check(CampNavigation.Prepare(guest) != null && comp.Creations == 1 &&
              guest.Components.Count == 1 && nav.GetBehaviorGroup<DailyBehaviorGroup>() == daily,
              "initialisation idempotente");

        var before = guest.Position;
        int social = Count("NAV_SOCIAL "), moved = Count("NAV_MOVED ");
        Api.Events.Send("lord_1_47");
        Tick(160);
        Check(guest.Position.DistanceSquared(before) == 0 && Count("NAV_MOVED ") == moved,
              "aucun déplacement inventé pendant le dialogue");
        // A simulated takeover after a dialogue is distinct from observed movement.
        nav.Active = new SocialBehaviorGroup();
        guest.Position.z += 2;
        Tick(20);
        Check(Count("NAV_SOCIAL ") == social + 1 && Count("NAV_MOVED ") == moved,
              "groupe social détecté après dialogue, hauteur ignorée");
        guest.Position.x += 1.2f;
        Tick(50);
        Check(Count("NAV_MOVED ") == moved + 1 && Count("NAV_SOCIAL ") == social + 1,
              "déplacement simulé journalisé une seule fois");
        Check(m.Spawns == 1 && Api.Scene.Calls == calls, "aucune requête IA ni second visiteur");

        CampaignAgentComponent existing = null;
        guest = Visit(agent => agent.AddComponent(existing = new CampaignAgentComponent(agent)));
        Check(guest.GetComponent<CampaignAgentComponent>() == existing && guest.Components.Count == 1 &&
              existing.Creations == 1 && existing.AgentNavigator.GetBehaviorGroup<DailyBehaviorGroup>() != null,
              "composant présent sans navigateur");
        guest = Visit(agent => {
            agent.AddComponent(existing = new CampaignAgentComponent(agent));
            nav = existing.CreateAgentNavigator();
            nav.Active = new SocialBehaviorGroup();
        });
        Check(existing.AgentNavigator == nav && nav.Active is SocialBehaviorGroup &&
              nav.GetBehaviorGroup<DailyBehaviorGroup>() != null && existing.Creations == 1,
              "navigateur déjà actif conservé");
        guest = Visit(agent => {
            agent.AddComponent(existing = new CampaignAgentComponent(agent));
            nav = existing.CreateAgentNavigator();
            daily = nav.AddBehaviorGroup<DailyBehaviorGroup>();
            nav.Active = daily;
        });
        Check(nav.Active == daily && nav.GetBehaviorGroup<DailyBehaviorGroup>() == daily &&
              nav.Groups.Count == 1 && guest.Components.Count == 1 && existing.Creations == 1,
              "comportements existants conservés");

        guest = Visit(agent => agent.AddComponent(existing = new CampaignAgentComponent(agent) {
            RefuseNavigation = true
        }));
        Key(InputKey.F8); Tick(20);
        Check(m.Spawns == 1 && existing.Creations == 1 && guest.Character == s.EnlistedHero.CharacterObject &&
              guest.CurrentMortalityState == Agent.MortalityState.Invulnerable,
              "échec de navigation, visiteur unique protégé et identité conservée");
        InformationManager.Messages.Clear();
        Api.Events.Send("lord_1_47"); Tick();
        Check(InformationManager.Messages.Any(x => x.Contains("reconnu")) && Api.Scene.Calls == calls,
              "observation du dialogue toujours disponible après échec");
        var other = new Agent();
        guest = Visit(agent => agent.AddComponent(existing = new CampaignAgentComponent(agent) {
            AgentNavigator = new AgentNavigator(other)
        }));
        Check(existing.AgentNavigator.Groups.Count == 0 && existing.Creations == 0,
              "navigateur d’un autre agent laissé intact");
        Check(CampNavigation.Prepare(other) == null && other.Components.Count == 0,
              "agent hors contrôle IA ignoré");
        guest = Visit();
        guest.Active = false;
        Tick(10);
        guest.Position.x += 3;
        Tick(20);
        Check(Count("NAV_MOVED ") == moved + 1, "fin du suivi après désactivation");
        End();
    }
}
