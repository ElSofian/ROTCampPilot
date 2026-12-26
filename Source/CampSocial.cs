using System;
using System.Collections.Generic;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace RoTCampPilot
{
    // One exchange can be audible while other pairs quietly react to one
    // another. Never send these words to the dialogue or memory systems.
    internal sealed class CampSocial
    {
        private sealed class Pair
        {
            internal CampGuest First, Second;
            internal bool LookA, LookB, Replied, Ready, Returning;
            internal ActionIndexCache ActA, ActB;
            internal bool PoseA, PoseB;
            internal float Reply, Until;
            internal string[] Clip;
            internal int Line;
        }
        private sealed class Meeting
        {
            internal CampGuest Guest, Host;
            internal float Until;
        }
        private readonly Mission mission;
        private readonly CampGrounds grounds;
        private readonly CampVoices voices;
        private readonly List<Pair> pairs=new List<Pair>();
        private readonly List<Meeting> waiting=new List<Meeting>();
        private readonly HashSet<CampGuest> arrived=new HashSet<CampGuest>();
        private readonly HashSet<CampGuest> greeted=new HashSet<CampGuest>();
        private readonly Dictionary<CampGuest,float> restUntil=new Dictionary<CampGuest,float>();
        private readonly Dictionary<CampGuest,CampGuest> previous=new Dictionary<CampGuest,CampGuest>();
        private readonly Dictionary<CampGuest,Station> work=new Dictionary<CampGuest,Station>();
        private readonly Dictionary<CampGuest,float> seenAt=new Dictionary<CampGuest,float>();
        private readonly List<CampGuest> pool=new List<CampGuest>();
        private readonly int day;
        private int turn, snippets;
        private float next, audibleAt=4.5f, lastLine=-30f, officerDue;
        private bool disabled;
        private static int visit;
        internal static bool Local=true;
        internal CampSocial(Mission mission,int day,CampGrounds grounds)
        {
            this.mission=mission;
            this.day=day;
            this.grounds=grounds;
            turn=day%8;
            voices=new CampVoices(unchecked(day*347+visit++*17));
        }
        internal bool Includes(CampGuest who) => pairs.Exists(p=>p.First==who || p.Second==who);
        internal bool Speaking(CampGuest who) =>
            pairs.Exists(p=>p.Clip!=null && (p.First==who || p.Second==who));

        internal void OfficerComing(float now) => officerDue=now+11f;

        // A short-lived observation, tied to this exact actor in this scene.
        // No inference from their troop template or a route that never arrived.
        internal void ObservedStop(CampGuest who,Station station,float now)
        {
            work[who]=station;
            seenAt[who]=now;
        }

        internal void Arrived(CampGuest g,CampGuest host,float now)
        {
            arrived.Add(g);
            if (host==null) return;
            waiting.Add(new Meeting {Guest=g,Host=host,Until=now+8f});
        }

        internal bool HasReport(CampGuest who,float now) =>
            seenAt.TryGetValue(who,out float time) && now-time<100f;

        internal static bool Still(Agent a)
        {
            var v=a.MovementVelocity;
            return v.x*v.x+v.y*v.y<.05f;
        }
        // SetLookAgent alone can turn just the head. Check the horizontal
        // body direction before starting a gesture, and again for each reply.
        // Never rotate a mounted, seated, occupied or otherwise controlled actor.
        internal static bool Face(Agent a,Vec3 target)
        {
            if (Safety.Planar2(a.Position,target)<.04f) return false;
            Vec2 dir=CampLayout.Toward(a.Position,target);
            var body=a.GetMovementDirection();
            if (!body.IsValid || body.x*body.x+body.y*body.y<.01f) body=a.LookDirection.AsVec2;
            if (!body.IsValid || body.x*body.x+body.y*body.y<.01f) return false;
            body=body.Normalized();
            float dot=body.x*dir.x+body.y*dir.y;
            if (a.IsSitting()) return dot>=-.22f;
            if (dot>=.93f) return true;
            if (a.IsLookDirectionLocked || a.IsUsingGameObject || !Still(a)) return false;
            float angle=(float)Math.Atan2(body.x*dir.y-body.y*dir.x,dot);
            a.SetMovementDirection(CampLayout.Rotate(body,Math.Max(-.95f,Math.Min(.95f,angle))));
            return false; // allow one more engine tick to confirm the new heading
        }
        internal static bool TryPose(Agent a,ActionIndexCache act) =>
            !a.IsUsingGameObject && !a.IsSitting() && a.GetCurrentAction(1)==ActionIndexCache.act_none &&
            a.ActionSet.IsValid && act!=ActionIndexCache.act_none &&
            MBActionSet.GetAnimationIndexOfAction(a.ActionSet,act)>=0 && a.SetActionChannel(1,act);

        private bool Pose(CampGuest g,out ActionIndexCache action)
        {
            var a=g.Agent;
            if (g.Character.IsHero) action=ActionIndexCache.act_conversation_warrior_loop;
            else if (arrived.Remove(g) && greeted.Add(g))
                action=(a.Index%2==0) ? ActionIndexCache.act_greeting_front_1 : ActionIndexCache.act_greeting_front_3;
            else switch ((turn+a.Index+day)%4)
            {
                case 0: action=ActionIndexCache.act_conversation_hip_loop; break;
                case 1: action=ActionIndexCache.act_conversation_closed_loop; break;
                case 2: action=ActionIndexCache.act_conversation_warrior_loop; break;
                default: action=ActionIndexCache.act_conversation_normal_loop; break;
            }
            return TryPose(a,action);
        }

        internal static void Restore(Agent a,Agent b,bool look,bool pose,ActionIndexCache action)
        {
            try
            {
                if (!a.IsActive()) return;
                if (pose && a.GetCurrentAction(1)==action)
                    a.SetActionChannel(1,ActionIndexCache.act_none);
                if (look && a.GetLookAgent()==b) a.ResetLookAgent();
            }
            catch(Exception e) { Journal.Error("PAIR_release",e); }
        }
        private void End(int i)
        {
            var p=pairs[i];
            pairs.RemoveAt(i);
            Restore(p.First.Agent,p.Second.Agent,p.LookA,p.PoseA,p.ActA);
            Restore(p.Second.Agent,p.First.Agent,p.LookB,p.PoseB,p.ActB);
        }
        internal void Release(CampGuest who)
        {
            arrived.Remove(who);
            waiting.RemoveAll(m=>m.Host==who || m.Guest==who);
            for (int i=pairs.Count-1;i>=0;i--)
                if(pairs[i].First==who || pairs[i].Second==who) End(i);
        }
        internal void Pause()
        {
            waiting.Clear();
            arrived.Clear();
            for(int i=pairs.Count-1;i>=0;i--) End(i);
        }

        private bool Clear(Agent a,Agent b)
        {
            Vec3 lift=new Vec3(0,0,1.3f);
            return !mission.Scene.RayCastForClosestEntityOrTerrainFixedPhysics(
                a.Position+lift,b.Position+lift,out _,.06f);
        }
        internal bool Nearby(Agent a,Agent b)
        {
            var player=mission.MainAgent;
            return player.Position.DistanceSquared(a.Position)<64f && player.Position.DistanceSquared(b.Position)<64f &&
                Clear(player,a) && Clear(player,b);
        }
        private static bool InFront(Agent a,Agent b)
        {
            var direction=a.LookDirection;
            float x=b.Position.x-a.Position.x, y=b.Position.y-a.Position.y;
            float dot=x*direction.x+y*direction.y;
            return dot>=0 || dot*dot<.04f*(x*x+y*y);
        }
        private static void Say(Agent a,string sentence)
        {
            string name=string.IsNullOrWhiteSpace(a.Name) ? "Un soldat" : a.Name;
            InformationManager.DisplayMessage(new InformationMessage(name+"  « "+sentence+" »"));
        }

        private void Join(CampGuest first,CampGuest second,float now,bool returning)
        {
            var p=new Pair{First=first,Second=second,Until=now+5f,Returning=returning};
            pairs.Add(p);
            restUntil[first]=now+15f+(turn+first.Agent.Index)%8;
            restUntil[second]=now+14f+(turn+second.Agent.Index*3)%10;
            previous[first]=second;
            previous[second]=first;
            next=now+2.6f+turn%3*.45f;
            Play(p,now);
        }

        // A visitor must first turn towards the actual person they walked to.
        // A returning soldier can face a different way than at initial spawn.
        private void Start(List<CampGuest> guests,Func<CampGuest,bool> ready,
            Func<CampGuest,bool> visiting,float now)
        {
            for (int i=waiting.Count-1;i>=0;i--)
            {
                var m=waiting[i];
                if (now>m.Until || !visiting(m.Guest)) { waiting.RemoveAt(i); continue; }
                var a=m.Guest.Agent;
                var b=m.Host.Agent;
                if (Includes(m.Guest) || Includes(m.Host) || !ready(m.Guest) || !ready(m.Host) ||
                    a.GetLookAgent()!=null || b.GetLookAgent()!=null ||
                    a.Position.DistanceSquared(b.Position)>13f || !Clear(a,b)) continue;
                waiting.RemoveAt(i);
                Join(m.Guest,m.Host,now,false);
                return;
            }
            if (pairs.Count>=3 || guests.Count<2 || now<next) return;
            next=now+1.6f;
            pool.Clear();
            foreach (var who in guests)
                if (!visiting(who) && !Includes(who) && ready(who) && who.Agent.GetLookAgent()==null &&
                    (arrived.Contains(who) || !restUntil.TryGetValue(who,out float until) || now>=until))
                    pool.Add(who);
            CampGuest first=null,second=null;
            float best=float.MaxValue;
            bool say=Local && now>=audibleAt;
            for (int i=0;i<pool.Count;i++)
            {
                var a=pool[(i+turn)%pool.Count];
                foreach(var b in pool)
                {
                    if (b==a) continue;
                    float dist=a.Agent.Position.DistanceSquared(b.Agent.Position);
                    if (dist<.36f || dist>3.4f*3.4f) continue;
                    bool facing=InFront(a.Agent,b.Agent) && InFront(b.Agent,a.Agent);
                    if (!facing && !arrived.Contains(a) && (now<17f || a.Agent.IsSitting() || b.Agent.IsSitting())) continue;
                    float score=dist-(arrived.Contains(a)?14f:0f);
                    if (previous.TryGetValue(a,out var last) && last==b) score+=5f;
                    if (say && Nearby(a.Agent,b.Agent)) score-=20f;
                    if (score>=best || !Clear(a.Agent,b.Agent)) continue;
                    first=a; second=b; best=score;
                }
            }
            turn++;
            if (first!=null) Join(first,second,now,arrived.Contains(first) &&
                previous.TryGetValue(first,out var old) && old==second);
        }

        private void Play(Pair p,float now)
        {
            Agent a=p.First.Agent,b=p.Second.Agent;
            // Do not short circuit here. Both bodies should begin turning together.
            bool aligned=Face(a,b.Position) & Face(b,a.Position);
            if (!aligned) return;
            if (!p.Ready)
            {
                a.SetLookAgent(b); p.LookA=true;
                b.SetLookAgent(a); p.LookB=true;
                p.PoseA=Pose(p.First,out p.ActA);
                p.Ready=true;
                p.Reply=now+3.3f;
                p.Until=now+7.5f+turn%3;
                Journal.Write($"PAIR a={a.Index} b={b.Index} facing=True gesture={p.PoseA}");
            }
            bool officer=p.First.Character.IsHero;
            bool room=officer ? now-lastLine>=6f : now>=audibleAt && now>=officerDue;
            if (p.Clip==null && Local && room && !pairs.Exists(other=>other.Clip!=null) && Nearby(a,b))
            {
                if (officer && HasReport(p.Second,now))
                {
                    var site=work[p.Second];
                    p.Clip=voices.Report(site);
                    if (p.Clip!=null)
                        Journal.Write($"ROUND_REPORT index={b.Index} place={site}");
                    seenAt.Remove(p.Second);
                }
                if (p.Clip==null) p.Clip=voices.Pick(officer,p.Returning,grounds.Around(a.Position));
                if (p.Clip!=null)
                {
                    if (p.Replied)
                    {
                        Restore(b,a,false,p.PoseB,p.ActB);
                        p.PoseB=false;
                        p.PoseA=Pose(p.First,out p.ActA);
                        p.Replied=false;
                    }
                    Say(a,p.Clip[0]);
                    lastLine=now;
                    snippets++;
                    p.Line=1;
                    p.Reply=now+3.5f;
                    p.Until=now+p.Clip.Length*3.6f;
                    audibleAt=now+21f+(snippets*11+day)%15;
                    Journal.Write($"HEARD n={snippets} a={a.Index} b={b.Index} officer={p.First.Character.IsHero}");
                }
            }
            if (now<p.Reply || (p.Replied && (p.Clip==null || p.Line>=p.Clip.Length))) return;
            if (p.Clip!=null && (!Local || !Nearby(a,b))) { p.Until=now; return; }
            if (!p.Replied)
            {
                Restore(a,b,false,p.PoseA,p.ActA);
                p.PoseA=false;
                p.PoseB=Pose(p.Second,out p.ActB);
            }
            else
            {
                Restore(b,a,false,p.PoseB,p.ActB);
                p.PoseB=false;
                p.PoseA=Pose(p.First,out p.ActA);
            }
            p.Replied=true;
            if (p.Clip!=null)
            {
                Say(p.Line%2==0?a:b,p.Clip[p.Line++]);
                lastLine=now;
                p.Reply=now+3.5f;
            }
        }

        internal void Step(List<CampGuest> guests,Func<CampGuest,bool> ready,Func<CampGuest,bool> visiting,float now)
        {
            if (disabled) return;
            try
            {
                for (int i=pairs.Count-1;i>=0;--i)
                {
                    var p=pairs[i];
                    var a=p.First.Agent;
                    var b=p.Second.Agent;
                    if (now>=p.Until || !ready(p.First) || !ready(p.Second) ||
                        a.GetLookAgent()!=(p.LookA?b:null) || b.GetLookAgent()!=(p.LookB?a:null) ||
                        a.Position.DistanceSquared(b.Position)>13f || !Clear(a,b))
                    {
                        if (!p.Ready && now>=p.Until)
                            Journal.Write($"PAIR_SKIP a={a.Index} b={b.Index} reason=orientation");
                        End(i);
                        continue;
                    }
                    Play(p,now);
                }
                Start(guests,ready,visiting,now);
            }
            catch(Exception e)
            {
                disabled=true;
                Pause();
                Journal.Error("PAIR_stop",e);
            }
        }
    }
}
