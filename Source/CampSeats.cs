using System;
using System.Collections.Generic;
using SandBox;
using SandBox.Objects.AnimationPoints;
using SandBox.Objects.Usables;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace RoTCampPilot
{
    // Use the object the mission created. Never warp a soldier into an animation,
    // take over a seat, or treat an arrival beside a log as sitting.
    internal sealed class CampSeats
    {
        private sealed class Place
        {
            internal UsableMachine Machine;
            internal Vec3 Position;
            internal int Attempts;
            internal bool Blocked;
            internal bool IneligibleLogged;
        }
        private sealed class Claim
        {
            internal Place Place;
            internal CampGuest Guest;
            internal AgentNavigator Nav;
            internal float Deadline;
            internal bool Seated;
        }

        private readonly Mission mission;
        private readonly CampLayout layout;
        private readonly List<Place> places = new List<Place>();
        private readonly List<Claim> claims = new List<Claim>();
        private readonly HashSet<CampGuest> tried = new HashSet<CampGuest>();
        private float next;
        private int turn;
        private bool scannedAgain;
        internal CampSeats(Mission mission, CampLayout layout)
        {
            this.mission = mission;
            this.layout = layout;
            Discover();
        }
        private void Discover()
        {
            int machines = 0, points = 0;
            foreach (var obj in mission.MissionObjects)
            {
                if (!(obj is UsableMachine machine) || machine.IsDisabled ||
                    machine.GetType().Name == "AIInfluenceCampTable") continue;
                try
                {
                    if (machine.StandingPoints == null || !machine.GameEntity.IsValid) continue;
                    bool log = machine is Chair chair && chair.ChairType == Chair.SittableType.Log;
                    int count = 0;
                    bool table = false;
                    foreach (var spot in machine.StandingPoints)
                    {
                        if (spot is ChairUsePoint seat)
                        {
                            if (seat.NearTable) table = true;
                            count++;
                        }
                    }
                    if (!log && count == 0) continue;
                    machines++;
                    points += count;
                    Vec3 pos = machine.GameEntity.GlobalPosition;
                    if (table || !layout.BenchArea(pos) || (!log && count < 2)) continue;
                    layout.MarkBench(pos);
                    if (places.Count < 8 && !places.Exists(p=>p.Machine==machine))
                        places.Add(new Place { Machine=machine,Position=pos });
                }
                catch (Exception ex) { Journal.Error("BENCH_scan",ex); }
            }
            Journal.Write($"BENCH_SCAN seats={points} machines={machines} benches={places.Count}");
        }
        internal bool Holds(CampGuest who) => claims.Exists(c=>c.Guest == who);
        internal bool Seated(CampGuest who) => claims.Exists(c=>c.Guest == who && c.Seated);

        private static bool Available(UsableMachine seat) => !seat.IsDisabled && !seat.IsDestroyed &&
            !seat.IsDeactivated && !seat.IsDisabledForAI && seat.GameEntity.IsValid;

        private static bool AtSeat(Claim c)
        {
            var a = c.Guest.Agent;
            foreach (var point in c.Place.Machine.StandingPoints)
                if (point != null && (point.UserAgent == a || a.CurrentlyUsedGameObject == point))
                    return a.IsSitting() ||
                        (c.Place.Machine is Chair chair && chair.IsAgentFullySitting(a));
            return false;
        }

        private bool CanUse(Place place, CampGuest guest)
        {
            var a = guest.Agent;
            if (Safety.Planar2(place.Position,a.Position) > 16f*16f ||
                Math.Abs(place.Position.z-a.Position.z)>4f ||
                !mission.IsPositionInsideBoundaries(place.Position.AsVec2)) return false;
            var point = place.Machine.GetVacantStandingPointForAI(a);
            if (point == null || point.IsDisabled || point.IsDeactivated ||
                point.HasUser || point.MovingAgent != null || point.IsDisabledForAgent(a)) return false;
            if (point is ChairUsePoint use && use.NearTable) return false;
            return point.GameEntity.IsValid && layout.BenchArea(point.GameEntity.GlobalPosition);
        }

        // One soldier on approach per bench. Let the navigator reserve a real
        // standing point, including its height, orientation and entry animation.
        private bool Send(Place place, List<CampGuest> guests, Func<CampGuest,bool> available,
            Action<CampGuest> release, float now)
        {
            if (place.Blocked || place.Attempts >= 4) return false;
            if (!Available(place.Machine))
            {
                if (!place.IneligibleLogged) Journal.Write("BENCH_SKIP objet désactivé ou indisponible pour l’IA");
                place.IneligibleLogged=true;
                return false;
            }
            int seated = 0;
            foreach (var c in claims)
                if (c.Place == place) { if (!c.Seated) return false; seated++; }
            if (seated>=2) return false;
            CampGuest best = null;
            float distance = float.MaxValue;
            foreach (var g in guests)
            {
                if (g.Character.IsHero || tried.Contains(g) || !available(g)) continue;
                float d = Safety.Planar2(place.Position,g.Agent.Position);
                if (d>=distance || Safety.Planar2(g.Agent.Position,mission.MainAgent.Position)<4f ||
                    !CanUse(place,g)) continue;
                best=g;
                distance=d;
            }
            if (best==null || best.Navigation.Readiness(out var nav)!=null)
            {
                if (!place.IneligibleLogged) Journal.Write("BENCH_SKIP aucune paire soldat et place libre admissible");
                place.IneligibleLogged=true;
                return false;
            }
            release(best);
            tried.Add(best);
            place.Attempts++;
            var claim = new Claim {Place=place, Guest=best, Nav=nav, Deadline=now+20f};
            claims.Add(claim);
            nav.SetTarget(place.Machine,false,Agent.AIScriptedFrameFlags.DoNotRun |
                Agent.AIScriptedFrameFlags.NoAttack);
            Journal.Write($"BENCH_GO index={best.Agent.Index} machine={place.Machine.GetType().Name}");
            return true;
        }

        private static bool Follow(Claim c,float now)
        {
            var a = c.Guest.Agent;
            if (!a.IsActive() || !Available(c.Place.Machine)) return false;
            if (AtSeat(c))
            {
                if (!c.Seated) Journal.Write("BENCH_SAT index="+a.Index);
                c.Seated=true;
                return true;
            }
            if (c.Seated || (c.Nav.TargetUsableMachine != null &&
                c.Nav.TargetUsableMachine != c.Place.Machine)) return false;
            if (now<c.Deadline) return true;
            // Do not cancel a player/AI interaction, or an animation in progress.
            if (a.GetComponent<CampaignAgentComponent>()?.AgentNavigator == c.Nav &&
                c.Nav.TargetUsableMachine == c.Place.Machine && c.Nav.GetActiveBehavior()==null &&
                (c.Nav.GetActiveBehaviorGroup()==null ||
                    c.Nav.GetActiveBehaviorGroup() is SandBox.Missions.AgentBehaviors.DailyBehaviorGroup) &&
                !a.IsUsingGameObject && !a.IsSitting() && !a.IsAlarmed() && !a.IsPaused &&
                a.GetLookAgent()==null && a.Controller==AgentControllerType.AI &&
                a.Formation==null && (a.GetScriptedFlags() & Agent.AIScriptedFrameFlags.InConversation)==0)
                c.Nav.ClearTarget();
            return false;
        }

        internal void Step(float now, List<CampGuest> guests, Func<CampGuest,bool> available,
            Action<CampGuest> release, bool allow)
        {
            for (int i=claims.Count-1;i>=0;i--)
            {
                var c=claims[i];
                try { if (Follow(c,now)) continue; }
                catch(Exception e) { c.Place.Blocked=true; Journal.Error("BENCH_follow",e); }
                claims.RemoveAt(i);
                Journal.Write($"BENCH_END index={c.Guest.Agent.Index} sat={c.Seated}");
            }
            if (!allow || now<next) return;
            next=now+3.1f;
            if (places.Count==0 && !scannedAgain && now>5f)
            {
                scannedAgain=true;
                Discover();
            }
            int soldiers=0;
            foreach (var g in guests) if (!g.Character.IsHero) soldiers++;
            if (claims.Count>=Math.Min(4,soldiers/2) || places.Count==0) return;
            for (int i=0;i<places.Count;i++)
            {
                var place=places[turn++%places.Count];
                try { if (Send(place,guests,available,release,now)) return; }
                catch (Exception ex) { place.Blocked=true; Journal.Error("BENCH_go",ex); }
            }
        }
    }
}
