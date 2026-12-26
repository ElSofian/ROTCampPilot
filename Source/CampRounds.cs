using System;
using System.Collections.Generic;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace RoTCampPilot
{
    internal sealed partial class CampLife
    {
        private sealed class Stop
        {
            internal CampGuest Who;
            internal CampGrounds.Place Where;
            internal Vec3 Goal;
            internal float Arrived=float.PositiveInfinity, Until;
            internal bool Posed, Looking, PoseTried, Observed;
            internal ActionIndexCache Pose;
        }
        // The officer is separate from guests. Only the exact actor the pilot
        // spawned can take a round, never a pre-existing hero or a bench user.
        private readonly CampGuest commander;
        private readonly CampGrounds grounds;
        private readonly List<Stop> stops=new List<Stop>();
        private readonly Dictionary<CampGuest,CampGrounds.Place> lastPlace=new Dictionary<CampGuest,CampGrounds.Place>();
        private readonly Dictionary<CampGuest,float> lastTurn=new Dictionary<CampGuest,float>();
        private CampGuest lastHost;
        private int tours,jobs;
        private float nextRound=14f, nextJob=19f, reportAt;
        private bool routesOff;
        private bool OnDuty(CampGuest who) => stops.Exists(x=>x.Who==who);

        internal void YieldCommander()
        {
            if (commander==null) return;
            nextRound=Math.Max(nextRound,clock+13f);
            for (int i=walks.Count-1;i>=0;i--)
            {
                var w=walks[i];
                if (w.Who!=commander) continue;
                commander.Navigation.FinishWalk(w.Goal);
                walks.RemoveAt(i);
                Journal.Write("ROUND_YIELD index="+commander.Agent.Index);
            }
            StopDuty(commander);
            social.Release(commander);
            visits.RemoveAll(v=>v.Guest==commander);
        }

        private void StopDuty(CampGuest who)
        {
            for (int i=stops.Count-1;i>=0;i--)
            {
                var s=stops[i];
                if (s.Who!=who) continue;
                stops.RemoveAt(i);
                CampSocial.Restore(who.Agent,s.Where.Animal,s.Looking,s.Posed,s.Pose);
                s.Where.Next=clock+5f;
            }
        }
        private void DropStops()
        {
            while (stops.Count>0) StopDuty(stops[stops.Count-1].Who);
        }

        private bool SetOut(CampGuest g)
        {
            lastPlace.TryGetValue(g,out var prev);
            if (!grounds.Find(g.Agent,clock,prev,out var where,out var point,out var face) ||
                !Start(g,g==commander ? Trip.Round : Trip.Errand,point,face)) return false;
            lastPlace[g]=where;
            lastTurn[g]=clock;
            where.Next=float.PositiveInfinity;
            stops.Add(new Stop {Who=g,Where=where,Goal=point});
            Journal.Write($"DUTY_GO index={g.Agent.Index} place={where.Kind}");
            return true;
        }

        private void ArriveDuty(CampGuest g)
        {
            var stop=stops.Find(s=>s.Who==g);
            if (stop==null) return;
            stop.Arrived=clock;
            stop.Until=clock+10f+(day+g.Agent.Index*7+jobs*3)%14;
            restUntil[g]=stop.Until+6f;
            if (g==commander) nextRound=stop.Until+4f;
            Journal.Write($"DUTY_HERE index={g.Agent.Index} place={stop.Where.Kind}");
        }

        private void Tend(Stop s)
        {
            var g=s.Who;
            var a=g.Agent;
            if (s.Arrived>clock)
            {
                if (s.Where.Valid()) return;
                // The horse has gone. Do not follow it across the map.
                var w=walks.Find(x=>x.Who==g);
                if (w!=null) { g.Navigation.FinishWalk(w.Goal); walks.Remove(w); }
                StopDuty(g);
                return;
            }
            if (clock>=s.Until || !Free(g) || !s.Where.Valid() ||
                Safety.Planar2(a.Position,s.Goal)>1.4f || a.IsLookDirectionLocked ||
                (s.Looking ? a.GetLookAgent()!=s.Where.Animal : a.GetLookAgent()!=null))
            {
                StopDuty(g);
                return;
            }
            if (!CampSocial.Still(a)) return;
            if (clock-s.Arrived<4f) CampSocial.Face(a,s.Where.Center);
            if (!s.Observed && g!=commander && clock-s.Arrived>=5f)
            {
                s.Observed=true;
                social.ObservedStop(g,s.Where.Kind,clock);
            }
            if (s.Where.Animal!=null && !s.Looking)
            {
                a.SetLookAgent(s.Where.Animal);
                s.Looking=true;
            }
            if (clock-s.Arrived<.75f || s.PoseTried) return;
            s.PoseTried=true;
            // Do not change equipment, mount the animal, force root motion or
            // invent a prop. Only play a compatible upper-body rest stance.
            switch(s.Where.Kind)
            {
                case Station.Fire: s.Pose=ActionIndexCache.act_conversation_closed_loop; break;
                case Station.Meal: s.Pose=ActionIndexCache.act_conversation_hip_loop; break;
                case Station.Watch: s.Pose=ActionIndexCache.act_conversation_warrior_loop; break;
                default: s.Pose=ActionIndexCache.act_conversation_normal_loop; break;
            }
            s.Posed=CampSocial.TryPose(a,s.Pose);
        }

        private bool Inspection()
        {
            var origin=commander.Agent.Position;
            int attempts=0;
            // Every other inspection, first try a man who has just returned.
            for (int pass=tours%4==2 ? -1 : 0;pass<3;pass++)
            for (int j=0;j<guests.Count;j++)
            {
                var g=guests[(j+day+tours)%guests.Count];
                if (g.Character.IsHero || (g==lastHost && pass!=2) || !AvailableForPair(g)) continue;
                if (pass<0 && !social.HasReport(g,clock)) continue;
                bool seated=benches.Seated(g);
                if (seated ? (OnVisit(g) || social.Speaking(g) ||
                    (!social.Includes(g) && g.Agent.GetLookAgent()!=null)) : !FreeForRoutine(g)) continue;
                var pos=g.Agent.Position;
                float d=Safety.Planar2(origin,pos);
                if (d<10f || d>18f*18f || Safety.Planar2(pos,mission.MainAgent.Position)<4f ||
                    (pass==0 && Safety.Planar2(pos,layout.Entry)>7f*7f)) continue;
                if (++attempts>3) return false;
                var axis=seated ? g.Agent.LookDirection.AsVec2 : CampLayout.Toward(pos,origin);
                if (!layout.Join(commander.Agent,pos,axis,tours%2==0?1:-1,
                    null,out var goal) || Safety.Planar2(goal,origin)<3f || (seated &&
                    (goal.x-pos.x)*axis.x+(goal.y-pos.y)*axis.y<-.18f) ||
                    !Start(commander,Trip.Inspect,goal,CampLayout.Toward(goal,pos))) continue;
                social.Release(g);
                lastHost=g;
                visits.Add(new Visit {Guest=commander,Host=g,Goal=goal,Duration=17f});
                social.OfficerComing(clock);
                Journal.Write($"ROUND_STOP leader={commander.Agent.Index} soldier={g.Agent.Index}");
                return true;
            }
            return false;
        }

        private bool Lonely(CampGuest g)
        {
            foreach (var other in guests)
                if (g!=other && Present(other) && Safety.Planar2(other.Agent.Position,g.Agent.Position)<3.6f*3.6f)
                    return false;
            return true;
        }

        private void Rounds(Vec3 player)
        {
            if (routesOff) return;
            try
            {
                for (int i=stops.Count-1;i>=0;i--) Tend(stops[i]);
                if (!layout.Inside(player) || invited.Count!=0 || walks.Count>=2) return;
                if (commander!=null && clock>=nextRound)
                {
                    nextRound=clock+5f;
                    if (FreeForRoutine(commander) && AvailableForPair(commander) &&
                        Safety.Planar2(commander.Agent.Position,player)>3.6f)
                    {
                        if ((tours%2==0 && Inspection()) || SetOut(commander))
                        {
                            tours++;
                            nextRound=clock+30f+(tours*7+day)%10;
                            return;
                        }
                    }
                    if (clock>=reportAt)
                    {
                        Journal.Write("ROUND_WAIT state="+(Busy(commander)??"nearby"));
                        reportAt=clock+55f;
                    }
                }
                if (clock<nextJob) return;
                nextJob=clock+5f;
                CampGuest best=null;
                float score=float.MinValue;
                int working=0;
                foreach(var s in stops) if(s.Who!=commander) working++;
                // Keep people available for a direct approach. An isolated
                // soldier can get a turn even when there is nobody to visit.
                if (working>=2) return;
                foreach (var g in guests)
                {
                    if (g.Character.IsHero || !FreeForRoutine(g) || !AvailableForPair(g) ||
                        Safety.Planar2(g.Agent.Position,player)<4f ||
                        (restUntil.TryGetValue(g,out var until) && until>clock)) continue;
                    bool alone=Lonely(g);
                    if (lastTurn.TryGetValue(g,out var recent) && clock-recent<(alone?31f:55f)) continue;
                    float priority=clock-recent+(alone ? 48f : 0f)-(social.Includes(g)?12f:0f);
                    if (priority<=score) continue;
                    best=g;
                    score=priority;
                }
                if (best!=null && SetOut(best))
                {
                    jobs++;
                    nextJob=clock+12f+(jobs*5+day)%9;
                }
            }
            catch(Exception e)
            {
                routesOff=true;
                DropStops();
                Journal.Error("DUTY_stop",e);
            }
        }
    }
}
