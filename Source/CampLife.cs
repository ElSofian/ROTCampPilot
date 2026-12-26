using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace RoTCampPilot
{
    // One small social visit at a time. Never use a campaign order for a scene
    // walk, and never steer a visitor back after someone else has taken over.
    internal sealed class CampLife
    {
        private enum Choice { None, Gather, Dismiss, Talk }
        private enum Trip { Visit, Gather, Home }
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
        private int menuId, cursor;
        private float clock, nextVisit = 7f, leaveAt;
        private CampGuest visiting;
        private Vec3 visitGoal;

        private static readonly string[] Topics = {
            "While resting in camp, compare ways of keeping your feet dry on a long march.",
            "You and another soldier have a little time to spare. See if they know a good dice game.",
            "Talk with a fellow soldier about the meal you would choose on your first night back home.",
            "While checking your gear, trade a practical tip with another soldier about sore shoulders.",
            "You have been wondering how another soldier manages to sleep surrounded by so much snoring.",
            "Pass a quiet moment with a fellow soldier guessing what each of you would do with a month off."
        };

        internal CampLife(Mission mission, CampLayout layout, List<CampGuest> guests, int day)
        {
            this.mission = mission;
            this.layout = layout;
            this.guests = guests;
            this.day = day;
            cursor = day;
        }
        internal bool HasRequest => pending != Choice.None;
        internal void DropRequest() => pending = Choice.None;
        internal void Close()
        {
            closed = true;
            pending = Choice.None;
            menuId++;
            walks.Clear();
            invited.Clear();
            speakers.Clear();
            visiting = null;
        }

        private bool Present(CampGuest person)
        {
            Agent a = person.Agent;
            if (person.Character.IsHero || person.Character.HeroObject != null ||
                a == null || !a.IsActive() || a.Character != person.Character ||
                a.Team == null || !a.Team.IsValid || a.Team.IsPlayerEnemy) return false;
            foreach (var active in mission.Agents)
                if (active == a) return true;
            return false;
        }

        private string Busy(CampGuest person)
        {
            if (speakers.Contains(person)) return "dialogue";
            if (person.Navigation == null) return "navigator";
            if (!Present(person) || !layout.Inside(person.Agent.Position)) return "outside";
            foreach (var walk in walks) if (walk.Who == person) return "walking";
            return person.Navigation.Readiness(out _);
        }

        private bool Free(CampGuest person) => Busy(person) == null;

        private void Report()
        {
            var states = new List<string>();
            foreach (var g in guests)
                if (!g.Character.IsHero) states.Add(g.Agent.Index + "=" + (Busy(g) ?? "free"));
            Journal.Write("CAMP_STATUS " + string.Join(" ", states));
        }

        private bool Start(CampGuest who, Trip kind, Vec3 point, Vec2 face)
        {
            foreach (var w in walks)
                if (Safety.Planar2(w.Goal,point) < 1.7f*1.7f) return false;
            if (!Free(who) || !who.Navigation.Walk(mission,point,face)) return false;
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
                bool arrived = present && w.Who.Agent.Position.DistanceSquared(w.Goal) < 1f;
                if (!arrived && present && clock < w.Deadline) continue;
                walks.RemoveAt(i);
                Journal.Write($"WALK_END kind={w.Kind} index={w.Who.Agent.Index} reached={arrived}");
                if (!arrived)
                {
                    if (w.Kind == Trip.Gather) invited.Remove(w.Who);
                    if (w.Who == visiting) visiting = null;
                    continue;
                }
                if (w.Kind == Trip.Visit) leaveAt = clock+16f+day%9;
            }
        }

        private bool Home(CampGuest who)
        {
            if (!Free(who) || !layout.Return(who.Agent,who.Home,out var goal)) return false;
            return Start(who,Trip.Home,goal,who.Facing);
        }

        private void Rest()
        {
            // Do not interrupt a gathering or repeatedly retarget a stalled agent.
            if (walks.Count != 0 || invited.Count != 0) return;
            Vec3 player = mission.MainAgent.Position;
            if (visiting != null)
            {
                if (clock < leaveAt) return;
                CampGuest who = visiting;
                visiting = null;
                nextVisit = clock+20f+day%11;
                if (Free(who) && Safety.Planar2(who.Agent.Position,visitGoal)<2.25f &&
                    Safety.Planar2(who.Agent.Position,player)>12.25f) Home(who);
                return;
            }
            if (clock < nextVisit || !layout.Inside(player)) return;
            if (nextVisit == 7f) Report();
            nextVisit = clock+18f+day%8;
            // Keep each pass small. A distant pair can receive a visitor while
            // the player is talking at a different spot in the same camp.
            for (int i = 0; i < guests.Count; ++i)
            {
                var a = guests[cursor++ % guests.Count];
                if (!Free(a) || Safety.Planar2(a.Agent.Position,a.Home)>2.25f ||
                    Safety.Planar2(a.Agent.Position,player)<12.25f) continue;
                foreach (var b in guests)
                {
                    if (a == b || !Free(b)) continue;
                    Vec3 near = b.Agent.Position;
                    float dist = Safety.Planar2(a.Agent.Position,near);
                    if (dist < 16f || dist > 144f || Safety.Planar2(near,player)<16f) continue;
                    if (layout.Join(a.Agent,near,CampLayout.Toward(near,a.Agent.Position),
                        (cursor & 1) == 0 ? 1 : -1,null,out var p) &&
                        Safety.Planar2(p,player)>9f && Start(a,Trip.Visit,p,CampLayout.Toward(p,near)))
                    {
                        visiting = a;
                        visitGoal = p;
                    }
                    return;
                }
            }
        }

        private List<CampGuest> Near()
        {
            var people = guests.FindAll(Free);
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
                if (g == visiting || Safety.Planar2(player,g.Agent.Position)<9f) continue;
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

        private void Talk()
        {
            if (conversationUsed) return;
            string reason = AiObserver.Ready();
            if (reason != null) { Journal.Message(reason); return; }
            var near = Near();
            for (int i = 0; i < near.Count; ++i)
            for (int j = i+1; j < near.Count; ++j)
            {
                var a = near[i];
                var b = near[j];
                if (a.Agent.Index < 0 || b.Agent.Index < 0 || a.Agent.Index == b.Agent.Index ||
                    a.Agent.Position.DistanceSquared(b.Agent.Position)>5f*5f ||
                    a.Agent.Position.DistanceSquared(mission.MainAgent.Position)>15f*15f) continue;
                // Reserve the participants before entering the external API.
                // No retry after an exception or an ambiguous result.
                conversationUsed = true;
                speakers.Add(a);
                speakers.Add(b);
                try
                {
                    bool ok = AiObserver.StartTalk(a.Agent.Index,b.Agent.Index,Topics[day%Topics.Length]);
                    if (!ok) speakers.Clear();
                    Journal.Write($"CAMP_TALK a={a.Agent.Index} b={b.Agent.Index} accepted={ok}");
                    Journal.Message(ok ? "Conversation proposée à deux soldats proches." :
                        "AI Influence a refusé la conversation. Tu peux toujours leur parler.");
                }
                catch (Exception ex)
                {
                    Journal.Error("CAMP_TALK",ex);
                    Journal.Message("Conversation indisponible. Le camp reste accessible.");
                }
                return;
            }
            Journal.Message("Il faut deux soldats disponibles proches l’un de l’autre.");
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
            Observe();
            Choice action = pending;
            pending = Choice.None;
            if (action == Choice.Gather) Gather();
            else if (action == Choice.Dismiss) Dismiss();
            else if (action == Choice.Talk) Talk();
            else if (menu) Menu();
            else Rest();
        }
    }
}
