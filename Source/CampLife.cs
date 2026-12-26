using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace RoTCampPilot
{
    // Separate visits, usable seats, and short exchanges. No campaign order for a scene
    // walk, and never steer a visitor back after someone else has taken over.
    internal sealed partial class CampLife
    {
        private enum Choice { None, Gather, Dismiss, Talk, Automatic, Local }
        private enum Trip { Visit, Gather, Home, Inspect, Errand, Round }
        private sealed class Walk
        {
            internal CampGuest Who;
            internal Trip Kind;
            internal Vec3 Goal;
            internal float Deadline;
        }

        private readonly Mission mission;
        private readonly CampLayout layout;
        private readonly List<CampGuest> guests;
        private readonly List<Walk> walks = new List<Walk>();
        private readonly HashSet<CampGuest> invited = new HashSet<CampGuest>();
        private readonly HashSet<CampGuest> speakers = new HashSet<CampGuest>();
        private readonly int day;
        private bool closed, conversationUsed;
        private Choice pending;
        private int menuId, cursor, departures;
        private readonly Dictionary<CampGuest,float> restUntil=new Dictionary<CampGuest,float>();
        private float clock, nextVisit=7f, quietUntil, nextAuto=12f;
        private sealed class Visit
        {
            internal CampGuest Guest, Host;
            internal Vec3 Goal;
            internal float LeaveAt=float.PositiveInfinity;
            internal float Duration, Settled;
            internal int Delays;
        }
        private readonly List<Visit> visits=new List<Visit>();
        private readonly Dictionary<CampGuest,float> stalled=new Dictionary<CampGuest,float>();
        private readonly CampSeats benches;
        private readonly CampSocial social;
        private int lineCount;
        private static bool automatic;
        internal static void ResetAmbience() { automatic=false; CampSocial.Local=true; }
        internal void Pause()
        {
            YieldCommander();
            DropStops();
            social.Pause();
            quietUntil=clock+6f;
        }
        private bool OnVisit(CampGuest g) => visits.Exists(v=>v.Guest==g || v.Host==g);

        private static readonly string[] Topics = {
            "While resting in camp, compare ways of keeping your feet dry on a long march.",
            "You and another soldier have a little time to spare. See if they know a good dice game.",
            "Talk with a fellow soldier about the meal you would choose on your first night back home.",
            "While checking your gear, trade a practical tip with another soldier about sore shoulders.",
            "You have been wondering how another soldier manages to sleep surrounded by so much snoring.",
            "Pass a quiet moment with a fellow soldier guessing what each of you would do with a month off."
        };

        internal CampLife(Mission mission, CampLayout layout, List<CampGuest> guests, int day, CampGuest leader)
        {
            this.mission = mission;
            this.layout = layout;
            this.guests = guests;
            this.day = day;
            cursor = day;
            commander=leader;
            grounds=new CampGrounds(mission,layout,day);
            social = new CampSocial(mission,day,grounds);
            benches = new CampSeats(mission,layout);
            lineCount = AiObserver.SceneLines;
        }
        internal bool HasRequest => pending != Choice.None;
        internal void DropRequest() => pending = Choice.None;
        internal void Close()
        {
            closed = true;
            pending = Choice.None;
            menuId++;
            if (mission==Mission.Current && !mission.IsFinalized)
            {
                DropStops();
                social.Pause();
                foreach (var w in walks) w.Who.Navigation.FinishWalk(w.Goal);
            }
            walks.Clear();
            invited.Clear();
            speakers.Clear();
            visits.Clear();
        }

        private bool Present(CampGuest person)
        {
            Agent a = person.Agent;
            if ((person!=commander && (person.Character.IsHero || person.Character.HeroObject != null)) ||
                a == null || !a.IsActive() || a.Character != person.Character ||
                a.Team == null || !a.Team.IsValid || a.Team.IsPlayerEnemy) return false;
            foreach (var active in mission.Agents)
                if (active == a) return true;
            return false;
        }

        private string Busy(CampGuest person)
        {
            if (benches.Holds(person)) return "bench";
            if (speakers.Contains(person)) return "dialogue";
            if (person.Navigation == null) return "navigator";
            if (!Present(person) || !layout.Inside(person.Agent.Position)) return "outside";
            foreach (var walk in walks) if (walk.Who == person) return "walking";
            return person.Navigation.Readiness(out _);
        }

        private bool Free(CampGuest person) => Busy(person) == null;

        private bool FreeForRoutine(CampGuest g) =>
            !invited.Contains(g) && !OnVisit(g) && !OnDuty(g) && !social.Speaking(g) &&
            (!stalled.TryGetValue(g,out float until) || until<=clock) && Free(g) &&
            (social.Includes(g) || g.Agent.GetLookAgent()==null);

        private bool AvailableForPair(CampGuest g)
        {
            if ((g.Character.IsHero && g!=commander) || invited.Contains(g) || speakers.Contains(g) || OnDuty(g) ||
                !Present(g) || !layout.Inside(g.Agent.Position)) return false;
            var a=g.Agent;
            if (a.IsPaused || a.IsAlarmed() || a.IsRetreating() || a.Formation!=null ||
                a.Controller!=AgentControllerType.AI || (a.GetScriptedFlags() & Agent.AIScriptedFrameFlags.InConversation)!=0)
                return false;
            var v=a.MovementVelocity;
            if (v.x*v.x+v.y*v.y>.05f) return false;
            return benches.Seated(g) ? a.IsSitting() : Free(g);
        }

        private void Report()
        {
            var states = new List<string>();
            if (commander!=null) states.Add("leader="+(Busy(commander)??"free"));
            foreach (var g in guests)
                if (!g.Character.IsHero) states.Add(g.Agent.Index + "=" + (Busy(g) ?? "free"));
            Journal.Write("CAMP_STATUS " + string.Join(" ", states));
        }

        private bool Start(CampGuest who, Trip kind, Vec3 point, Vec2 face)
        {
            foreach (var w in walks)
                if (Safety.Planar2(w.Goal,point) < 1.7f*1.7f) return false;
            if (!Free(who)) return false;
            social.Release(who);
            if (!who.Navigation.Walk(mission,point,face)) return false;
            walks.Add(new Walk { Who=who, Kind=kind, Goal=point, Deadline=clock+22f });
            Journal.Write($"WALK_BEGIN kind={kind} index={who.Agent.Index}");
            return true;
        }

        private void Observe()
        {
            for (int i = walks.Count-1; i >= 0; --i)
            {
                Walk w = walks[i];
                bool present = Present(w.Who);
                bool arrived = present && w.Who.Agent.Position.DistanceSquared(w.Goal) < .36f;
                bool taken=present && w.Who.Navigation.Superseded(w.Goal);
                if (!taken && !arrived && present && clock < w.Deadline) continue;
                walks.RemoveAt(i);
                if (present && !taken) w.Who.Navigation.FinishWalk(w.Goal);
                else w.Who.Navigation.ForgetWalk();
                Journal.Write($"WALK_END kind={w.Kind} index={w.Who.Agent.Index} reached={arrived} takeover={taken} state={Busy(w.Who)??"free"}");
                if (!arrived || taken)
                {
                    if (w.Kind == Trip.Gather) invited.Remove(w.Who);
                    visits.RemoveAll(v=>v.Guest==w.Who);
                    StopDuty(w.Who);
                    // A blocked crossing should not retire someone for the night.
                    stalled[w.Who]=clock+(taken ? 16f : stalled.ContainsKey(w.Who) ? 240f : 100f);
                    continue;
                }
                if (w.Kind==Trip.Visit || w.Kind==Trip.Inspect)
                {
                    var v=visits.Find(x=>x.Guest==w.Who);
                    if (v!=null)
                    {
                        v.LeaveAt=clock+v.Duration;
                        v.Settled=clock+2.5f;
                        social.Arrived(w.Who,v.Host,clock);
                    }
                }
                else if (w.Kind==Trip.Home)
                {
                    restUntil[w.Who]=clock+25f+(w.Who.Agent.Index*7+departures)%18;
                    social.Arrived(w.Who,null,clock);
                }
                else if (w.Kind==Trip.Errand || w.Kind==Trip.Round) ArriveDuty(w.Who);
            }
        }

        private bool Home(CampGuest who)
        {
            if (!Free(who) || !layout.Return(who.Agent,who.Home,out var goal)) return false;
            float nearest=3.3f*3.3f;
            var face=who.Facing;
            foreach (var other in guests)
            {
                if (other==who || other.Character.IsHero || !Present(other)) continue;
                float d=Safety.Planar2(other.Agent.Position,goal);
                if (d>=nearest || d<.04f) continue;
                nearest=d;
                face=CampLayout.Toward(goal,other.Agent.Position);
            }
            return Start(who,Trip.Home,goal,face);
        }

        private void ReturnVisits(Vec3 player)
        {
            for(int i=visits.Count-1;i>=0;i--)
            {
                var visit=visits[i];
                if (visit.Guest==commander)
                {
                    if (clock>=visit.LeaveAt || !Present(visit.Host) ||
                        (visit.LeaveAt!=float.PositiveInfinity && clock>visit.Settled &&
                            (!AvailableForPair(commander) || !AvailableForPair(visit.Host))))
                    {
                        social.Release(commander);
                        visits.RemoveAt(i);
                    }
                    continue;
                }
                if (clock<visit.LeaveAt) continue;
                var g=visit.Guest;
                string reason=Busy(g);
                if (reason==null && Safety.Planar2(g.Agent.Position,visit.Goal)>2.25f) reason="moved";
                if (reason==null && Safety.Planar2(g.Agent.Position,player)<6.25f) reason="player";
                if (reason==null && social.Speaking(g)) reason="listening";
                if (reason==null && !Home(g)) reason="path";
                if (reason!=null)
                {
                    // A change of task belongs to the game. A blocked path or
                    // a listener nearby can clear after a few more seconds.
                    bool retry=(reason=="path" || reason=="player" || reason=="listening") && visit.Delays++<3;
                    Journal.Write($"VISIT_WAIT index={g.Agent.Index} reason={reason} retry={retry}");
                    if (retry) { visit.LeaveAt=clock+5f; continue; }
                }
                visits.RemoveAt(i);
            }
        }

        private void Rest()
        {
            Vec3 player=mission.MainAgent.Position;
            ReturnVisits(player);
            Rounds(player);
            if (invited.Count!=0 || !layout.Inside(player)) return;
            if (clock<nextVisit || visits.Count>=2 || walks.Count>=2) return;
            if (nextVisit==7f) Report();
            nextVisit=clock+6f;
            // Do not make someone cross the whole camp just to stand alone.
            // If one destination is blocked, try other hosts in the same pass.
            int probes=0;
            for (int i=0;i<guests.Count;i++)
            {
                var a=guests[cursor++ % guests.Count];
                if (!FreeForRoutine(a) || !AvailableForPair(a) || Safety.Planar2(a.Agent.Position,player)<9f ||
                    (restUntil.TryGetValue(a,out float until) && until>clock)) continue;
                for (int j=0;j<guests.Count;j++)
                {
                    var b=guests[(cursor+departures+j)%guests.Count];
                    if (a==b || !FreeForRoutine(b) || !AvailableForPair(b)) continue;
                    Vec3 near=b.Agent.Position;
                    float dist=Safety.Planar2(a.Agent.Position,near);
                    if (dist<16f || dist>144f || Safety.Planar2(near,player)<9f) continue;
                    if (++probes>4) return;
                    if (!layout.Join(a.Agent,near,CampLayout.Toward(near,a.Agent.Position),
                        (cursor & 1)==0 ? 1 : -1,null,out var p) ||
                        Safety.Planar2(p,player)<6.25f || Safety.Planar2(p,a.Agent.Position)<4f ||
                        !Start(a,Trip.Visit,p,CampLayout.Toward(p,near))) continue;
                    departures++;
                    social.Release(b);
                    int variation=day + a.Agent.Index*7 + b.Agent.Index*3 + departures*13;
                    float duration=departures==1 ? 16f : 20f+variation%25;
                    visits.Add(new Visit { Guest=a, Host=b, Goal=p, Duration=duration });
                    nextVisit=clock+(departures==1 ? 11f : 18f+variation%17);
                    return;
                }
            }
        }

        private List<CampGuest> Near()
        {
            var people = guests.FindAll(g=>!OnDuty(g) && Free(g));
            var p = mission.MainAgent.Position;
            people.Sort((a,b) => Safety.Planar2(a.Agent.Position,p).CompareTo(Safety.Planar2(b.Agent.Position,p)));
            return people;
        }

        private void Gather()
        {
            if (invited.Count != 0) return;
            Vec3 player = mission.MainAgent.Position;
            Vec2 dir = mission.MainAgent.LookDirection.AsVec2;
            Vec3? reserved = null;
            var free = Near();
            foreach (var g in free)
            {
                if (invited.Count == 2) break;
                if (OnVisit(g) || Safety.Planar2(player,g.Agent.Position)<9f) continue;
                if (!layout.Join(g.Agent,player,dir,invited.Count == 0 ? 1 : -1,reserved,out var goal) ||
                    !Start(g,Trip.Gather,goal,CampLayout.Toward(goal,player))) continue;
                invited.Add(g);
                reserved = goal;
            }
            Journal.Write($"CAMP_SIGN free={free.Count} invited={invited.Count}");
            Journal.Message(invited.Count == 0 ? "Aucun camarade disponible avec un passage libre ici." :
                invited.Count == 1 ? "Tu fais signe à un camarade." : "Tu fais signe à deux camarades.");
        }

        private void Dismiss()
        {
            foreach (var w in walks)
                if (w.Kind == Trip.Gather) { Journal.Message("Laisse-les d’abord te rejoindre."); return; }
            int sent = 0;
            foreach (var g in invited)
                if (Home(g)) sent++;
            invited.Clear();
            Journal.Message(sent == 0 ? "Tu laisses tes camarades à leurs occupations." :
                "Tu leur fais signe de retourner au groupe.");
        }

        private void Talk(bool ambient=false)
        {
            if (conversationUsed) return;
            var near = Near();
            for (int i = 0; i < near.Count; ++i)
            for (int j = i+1; j < near.Count; ++j)
            {
                var a = near[i];
                var b = near[j];
                if (a.Agent.Index < 0 || b.Agent.Index < 0 || a.Agent.Index == b.Agent.Index ||
                    a.Agent.Position.DistanceSquared(b.Agent.Position)>5f*5f ||
                    a.Agent.Position.DistanceSquared(mission.MainAgent.Position)>15f*15f) continue;
                if (ambient && (OnVisit(a) || OnVisit(b) || invited.Count!=0 ||
                    a.Agent.Position.DistanceSquared(b.Agent.Position)>12f ||
                    !social.Nearby(a.Agent,b.Agent) ||
                    !AvailableForPair(a) || !AvailableForPair(b))) continue;
                string reason=AiObserver.Ready();
                if (reason!=null) { if (!ambient) Journal.Message(reason); return; }
                social.Pause();
                visits.RemoveAll(v=>v.Guest==a || v.Guest==b || v.Host==a || v.Host==b);
                // Reserve the participants before entering the external API.
                // No retry after an exception or an ambiguous result.
                conversationUsed = true;
                speakers.Add(a);
                speakers.Add(b);
                try
                {
                    bool ok = AiObserver.StartTalk(a.Agent.Index,b.Agent.Index,Topics[day%Topics.Length]);
                    if (!ok) speakers.Clear();
                    else quietUntil=clock+15f;
                    Journal.Write($"CAMP_TALK auto={ambient} a={a.Agent.Index} b={b.Agent.Index} accepted={ok}");
                    if (!ambient) Journal.Message(ok ? "Conversation proposée à deux soldats proches." :
                        "AI Influence a refusé la conversation. Tu peux toujours leur parler.");
                }
                catch (Exception ex)
                {
                    Journal.Error("CAMP_TALK",ex);
                    if (!ambient) Journal.Message("Conversation indisponible. Le camp reste accessible.");
                }
                return;
            }
            if (!ambient) Journal.Message("Il faut deux soldats disponibles proches l’un de l’autre.");
        }

        private void Menu()
        {
            Report();
            var options = new List<InquiryElement>();
            if (invited.Count == 0)
                options.Add(new InquiryElement(Choice.Gather,"Faire signe à deux soldats",null,true,
                    "Invite jusqu’à deux camarades à te rejoindre à pied. Aucun dialogue lancé."));
            else
                options.Add(new InquiryElement(Choice.Dismiss,"Les laisser retourner au groupe",null,true,
                    "Les camarades disponibles repartent vers leur place."));
            if (!conversationUsed)
                options.Add(new InquiryElement(Choice.Talk,"Discussion entre deux soldats (quota IA)",null,true,
                    "Une invitation par visite. AI Influence peut générer plusieurs répliques."));
            options.Add(new InquiryElement(Choice.Local,CampSocial.Local ?
                "Masquer les bribes de conversation" : "Afficher les bribes de conversation",null,true,
                "Courts échanges écrits à proximité, sans quota, sans mémoire. Réglage pour la session."));
            options.Add(new InquiryElement(Choice.Automatic,automatic ?
                "Couper les discussions IA spontanées" : "Discussions spontanées à chaque halte (quota IA)",null,true,
                "Une invitation IA par visite, partagée avec l’action manuelle. Plusieurs répliques possibles. Jusqu’à la fin de la session."));
            int id = ++menuId;
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                "La halte","Pour réunir les héros, utilise la table du camp.",
                options,true,1,1,"Choisir","Fermer",
                selected => {
                    if (closed || id != menuId || selected == null || selected.Count != 1 ||
                        selected[0] == null || !(selected[0].Identifier is Choice action) ||
                        !options.Exists(item => (Choice)item.Identifier == action) ||
                        Mission.Current != mission) return;
                    ++menuId;
                    pending = action;
                }, _ => { if (id == menuId) ++menuId; }), true);
        }

        internal void Step(bool menu, float now)
        {
            if (closed) return;
            clock = now;
            if (lineCount!=AiObserver.SceneLines)
            {
                lineCount=AiObserver.SceneLines;
                Pause();
            }
            grounds.Scan();
            Observe();
            Choice action = pending;
            pending = Choice.None;
            if (action == Choice.Gather) Gather();
            else if (action == Choice.Dismiss) Dismiss();
            else if (action == Choice.Talk) Talk();
            else if (action == Choice.Automatic)
            {
                automatic=!automatic;
                social.Pause();
                Journal.Message(automatic ? "Discussions IA spontanées activées pour cette session." :
                    "Discussions IA spontanées coupées.");
            }
            else if (action == Choice.Local)
            {
                CampSocial.Local=!CampSocial.Local;
                social.Pause();
                Journal.Message(CampSocial.Local ? "Bribes de conversation activées." : "Bribes de conversation masquées.");
            }
            else if (menu) Menu();
            else
            {
                bool calm=clock>=quietUntil && layout.Inside(mission.MainAgent.Position);
                benches.Step(clock,guests,FreeForRoutine,social.Release,calm && invited.Count==0);
                if (!calm) { social.Pause(); return; }
                if (automatic && !conversationUsed && guests.Count>=2 && clock>=nextAuto && invited.Count==0)
                {
                    nextAuto=clock+6f;
                    Talk(true);
                }
                if (clock<quietUntil) return;
                Rest();
                social.Step(guests,AvailableForPair,OnVisit,clock);
            }
        }
    }
}
