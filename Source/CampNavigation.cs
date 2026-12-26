using System;
using SandBox;
using SandBox.Missions.AgentBehaviors;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace RoTCampPilot
{
    // The F10 camp is a field mission. A late spawn may have a hero and an AI
    // controller but lack the SandBox navigator used by social interactions.
    internal sealed class CampNavigation
    {
        private readonly Agent guest;
        private readonly Vec3 start;
        private float untilCheck;
        private bool social, moved, done;

        private CampNavigation(Agent agent)
        {
            guest = agent;
            start = guest.Position;
        }

        private static string Status(bool added) => added ? "added" : "existing";

        // Called only for this visit's validated guest. Leave any existing
        // behavior, destination, activation and subsequent orders to the game.
        internal static CampNavigation Prepare(Agent agent)
        {
            string step = "agent";
            try
            {
                if (agent == null || !agent.IsActive() || !agent.IsHuman ||
                    agent.Controller != AgentControllerType.AI)
                {
                    Journal.Write("NAV_SKIP agent indisponible ou sans contrôle IA");
                    return null;
                }

                step = "component";
                var component = agent.GetComponent<CampaignAgentComponent>();
                bool addComponent = component == null;
                if (addComponent)
                {
                    var created = new CampaignAgentComponent(agent);
                    if (agent.GetComponent<CampaignAgentComponent>() == null)
                        agent.AddComponent(created);
                    component = agent.GetComponent<CampaignAgentComponent>();
                    if (component == null) throw new InvalidOperationException("Composant non attaché");
                }

                step = "navigator";
                var nav = component.AgentNavigator;
                bool addNavigator = nav == null;
                if (addNavigator) nav = component.CreateAgentNavigator();
                if (nav == null || nav != component.AgentNavigator || nav.OwnerAgent != agent)
                    throw new InvalidOperationException("Navigation non attachée à cet agent");

                step = "daily";
                bool addDaily = nav.GetBehaviorGroup<DailyBehaviorGroup>() == null;
                if (addDaily) nav.AddBehaviorGroup<DailyBehaviorGroup>();
                if (nav.GetBehaviorGroup<DailyBehaviorGroup>() == null)
                    throw new InvalidOperationException("Groupe de comportements absent");
                Journal.Write($"NAV_READY component={Status(addComponent)} navigator={Status(addNavigator)} daily={Status(addDaily)}");
                return new CampNavigation(agent);
            }
            catch (Exception ex)
            {
                // Preserve the single, protected guest and the dialogue path.
                Journal.Error("NAV_" + step, ex);
                return null;
            }
        }

        // Read-only, at most twice a second. Neither of these independent
        // signals means that the agent has necessarily reached a chair.
        internal void Observe(float dt)
        {
            if (done || (untilCheck -= dt) > 0f) return;
            untilCheck = .5f;
            try
            {
                if (!guest.IsActive()) { done = true; return; }
                var nav = guest.GetComponent<CampaignAgentComponent>()?.AgentNavigator;
                if (nav == null || nav.OwnerAgent != guest)
                {
                    Journal.Write("NAV_LOST navigateur indisponible après apparition");
                    done = true;
                    return;
                }
                if (!social && nav.GetActiveBehaviorGroup()?.GetType().Name == "SocialBehaviorGroup")
                {
                    social = true;
                    Journal.Write("NAV_SOCIAL groupe social actif");
                }
                if (!moved)
                {
                    Vec3 pos = guest.Position;
                    float x = pos.x - start.x, y = pos.y - start.y;
                    if (x*x + y*y >= 1f)
                    {
                        moved = true;
                        Journal.Write("NAV_MOVED déplacement horizontal d’au moins un mètre");
                    }
                }
                done = moved && social;
            }
            catch (Exception ex)
            {
                done = true;
                Journal.Error("NAV_observe", ex);
            }
        }
    }
}
