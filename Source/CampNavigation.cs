using System;
using SandBox;
using SandBox.Missions.AgentBehaviors;
using TaleWorlds.Core;
using TaleWorlds.Engine;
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
                Journal.Write($"NAV_READY component={Status(addComponent)} navigator={Status(addNavigator)} daily={Status(addDaily)} index={agent.Index}");
                return new CampNavigation(agent);
            }
            catch (Exception ex)
            {
                // Preserve the single, protected guest and the dialogue path.
                Journal.Error("NAV_" + step, ex);
                return null;
            }
        }

        // Never displace an existing social interaction or an order. Only
        // agents created by the pilot may receive a local destination.
        private string Reason(out AgentNavigator ready)
        {
            ready = null;
            if (!guest.IsActive() || guest.Controller != AgentControllerType.AI) return "inactive";
            if (guest.IsUsingGameObject || guest.IsPaused || guest.IsInWater() || guest.IsSitting()) return "occupied";
            if (guest.IsAlarmed() || guest.IsRetreating() || guest.Formation != null) return "formation";
            if (!guest.CanBeAssignedForScriptedMovement()) return "engine";
            const Agent.AIScriptedFrameFlags passive =
                Agent.AIScriptedFrameFlags.DoNotRun | Agent.AIScriptedFrameFlags.NoAttack;
            var flags = guest.GetScriptedFlags();
            if ((flags & ~passive) != Agent.AIScriptedFrameFlags.None) return "script_" + flags;
            var nav = guest.GetComponent<CampaignAgentComponent>()?.AgentNavigator;
            if (nav == null || nav.OwnerAgent != guest) return "navigator";
            if (nav.TargetUsableMachine != null || nav.TargetEntity != null) return "object";
            var target = nav.TargetPosition;
            if (target.IsValid && (Math.Abs(target.AsVec2.x) > .01f || Math.Abs(target.AsVec2.y) > .01f) &&
                !nav.IsTargetReached()) return "destination";
            var group = nav.GetActiveBehaviorGroup();
            if (group != null && (!(group is DailyBehaviorGroup) || nav.GetActiveBehavior() != null))
                return group.GetType().Name;
            ready = nav;
            return null;
        }

        private bool failed;
        internal string Readiness(out AgentNavigator nav)
        {
            nav = null;
            if (failed) return "error";
            try { return Reason(out nav); }
            catch (Exception ex)
            {
                failed = true;
                Journal.Error("NAV_state index=" + guest.Index, ex);
                return "error";
            }
        }

        internal bool Available => Readiness(out _) == null;
        private AgentNavigator issuedBy;
        private const Agent.AIScriptedFrameFlags WalkFlags = Agent.AIScriptedFrameFlags.GoToPosition |
            Agent.AIScriptedFrameFlags.DoNotRun | Agent.AIScriptedFrameFlags.NoAttack |
            Agent.AIScriptedFrameFlags.ConsiderRotation;

        // A table invitation can take over during a walk and even on the
        // frame of arrival. Forget our route without cancelling the new one.
        internal bool Superseded(Vec3 goal)
        {
            var nav=issuedBy;
            if (nav==null || !guest.IsActive() || guest.Controller!=AgentControllerType.AI ||
                guest.IsUsingGameObject || guest.IsPaused || guest.IsSitting() ||
                guest.IsAlarmed() || guest.IsRetreating() || guest.Formation!=null ||
                guest.GetComponent<CampaignAgentComponent>()?.AgentNavigator!=nav ||
                nav.TargetUsableMachine!=null || nav.TargetEntity!=null ||
                nav.GetActiveBehavior()!=null ||
                (nav.GetActiveBehaviorGroup()!=null && !(nav.GetActiveBehaviorGroup() is DailyBehaviorGroup)) ||
                (guest.GetScriptedFlags() & ~WalkFlags)!=0) return true;
            var target=nav.TargetPosition;
            if (!target.IsValid) return false;
            var p=target.AsVec2;
            if (!p.IsValid || (Math.Abs(p.x)<.01f && Math.Abs(p.y)<.01f)) return false;
            float x=p.x-goal.x,y=p.y-goal.y;
            return x*x+y*y>.04f;
        }

        internal void ForgetWalk() => issuedBy=null;

        // A position reached in the scene does not guarantee that the
        // navigator released its target. Never clear a replacement order.
        internal void FinishWalk(Vec3 goal)
        {
            var nav=issuedBy;
            if (nav==null) return;
            try
            {
                if (Superseded(goal)) return;
                var target=nav.TargetPosition;
                if (!target.IsValid) return;
                var p=target.AsVec2;
                float x=p.x-goal.x,y=p.y-goal.y;
                if (!p.IsValid || x*x+y*y>.04f) return;
                nav.ClearTarget();
            }
            catch(Exception e) { Journal.Error("NAV_finish",e); }
            finally { issuedBy=null; }
        }

        internal bool Walk(Mission mission, Vec3 point, Vec2 face)
        {
            if (Readiness(out var nav) != null || !face.IsValid) return false;
            var target = new WorldPosition(mission.Scene, point);
            if (target.GetNavMesh() == UIntPtr.Zero) return false;
            try
            {
                nav.SetTargetFrame(target, face.RotationInRadians, .45f, .65f, WalkFlags, false);
                issuedBy=nav;
                return true;
            }
            catch (Exception ex)
            {
                failed = true;
                Journal.Error("NAV_walk index=" + guest.Index, ex);
                return false;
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
                    Journal.Write("NAV_SOCIAL groupe social actif index=" + guest.Index);
                }
                if (!moved)
                {
                    Vec3 pos = guest.Position;
                    float x = pos.x - start.x, y = pos.y - start.y;
                    if (x*x + y*y >= 1f)
                    {
                        moved = true;
                        Journal.Write("NAV_MOVED déplacement horizontal d’au moins un mètre index=" + guest.Index);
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
