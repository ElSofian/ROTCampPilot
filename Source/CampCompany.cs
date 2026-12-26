using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace RoTCampPilot
{
    internal sealed class CampGuest
    {
        internal readonly Agent Agent;
        internal readonly CharacterObject Character;
        internal readonly CampNavigation Navigation;
        internal readonly Vec3 Home;
        internal readonly Vec2 Facing;

        private CampGuest(Agent agent, CharacterObject troop, Vec3 point, Vec2 direction)
        {
            Agent = agent;
            Character = troop;
            Home = point;
            Facing = direction;
            Navigation = CampNavigation.Prepare(agent);
        }

        // A mission-only representation. Never add, remove, wound or promote a
        // troop on the campaign map. The original hero owns their conversations.
        internal static CampGuest Spawn(Mission mission, CharacterObject troop, CampOrigin colors,
            int rank, Vec3 location, Vec2 direction)
        {
            var origin = new CampOrigin(troop, rank, troop.IsHero ? null : colors);
            var build = new AgentBuildData(troop)
                .TroopOrigin(origin).Team(mission.MainAgent.Team ?? mission.PlayerTeam)
                .Controller(AgentControllerType.AI)
                .ClothingColor1(origin.FactionColor).ClothingColor2(origin.FactionColor2)
                .NoHorses(true).NoWeapons(true).CivilianEquipment(false).SpawnsIntoOwnFormation(false)
                .InitialPosition(location).InitialDirection(direction);
            if (!troop.IsHero) build.EquipmentSeed(rank);
            var a = mission.SpawnAgent(build);
            if (a == null) throw new InvalidOperationException("Création refusée par le jeu");
            a.SetMortalityState(Agent.MortalityState.Invulnerable);
            if (!a.IsActive() || !a.IsHuman || a.Character != troop || a.Origin != origin ||
                a.CurrentMortalityState != Agent.MortalityState.Invulnerable)
                throw new InvalidOperationException("Agent non conforme, quitte le camp sans sauvegarder");
            a.SetWatchState(Agent.WatchState.Patrolling);
            try { a.SetAgentIdleAnimationStatus(true); }
            catch (Exception ex) { Journal.Error("CAMP_idle",ex); }
            Journal.Write($"SPAWN_OK id={troop.HeroObject?.StringId ?? troop.StringId} index={a.Index} invulnerable=True");
            return new CampGuest(a, troop, location, direction);
        }
    }

    // Lives exactly as long as a positively identified F10 camp. Only agents
    // created here are ever given destinations. Existing guests keep their AI.
    internal sealed class CampCompany
    {
        private readonly Mission mission;
        private readonly MobileParty host;
        private readonly CampOrigin colors;
        private readonly int day;
        private readonly CampLayout layout;
        private readonly List<CharacterObject> roster;
        private readonly List<CampGuest> guests = new List<CampGuest>();
        private readonly CampLife life;
        private int index, attempt, soldiers, heroes, soldierPost;
        private bool posted, stopped;
        private float untilStep, clock;

        internal CampCompany(Mission mission, MobileParty host, MissionObject marker, CampGuest leader)
        {
            this.mission = mission;
            this.host = host;
            day = Math.Max(0, (int)CampaignTime.Now.ToDays);
            colors = new CampOrigin(host.LeaderHero.CharacterObject);
            roster = CampRoster.Select(mission, host, day);
            layout = new CampLayout(mission, marker, day);
            life = new CampLife(mission, layout, guests, day, leader);
            Journal.Write("CAMP_PLAN places=" + roster.Count);
        }

        private void Next()
        {
            var troop = roster[index];
            if (!CampRoster.Available(mission, host, troop))
            {
                Journal.Write("CAMP_SKIP effectif indisponible ou déjà présent");
                index++;
                attempt = 0;
                return;
            }
            // One bounded terrain probe per pass. Failure skips just this slot.
            int post = troop.IsHero ? CampRoster.SoldierLimit + heroes : soldierPost;
            if (!layout.Post(post,attempt++,out Vec3 point,out Vec2 facing))
            {
                if (attempt < 6) return;
                Journal.Write("CAMP_SKIP terrain slot=" + index);
                if (!troop.IsHero) soldierPost++;
                index++;
                attempt = 0;
                return;
            }
            // Consume the slot before calling the engine. A partially successful
            // spawn must never be retried, even when a mod throws inside it.
            int slot = index++;
            attempt = 0;
            int rank = troop.IsHero ? 0 : (day%500)*16 + slot + 1;
            var person = CampGuest.Spawn(mission,troop,colors,rank,point,facing);
            guests.Add(person);
            if (troop.IsHero) heroes++;
            else { soldiers++; soldierPost++; }
        }

        internal void Tick(float dt, bool menu, Func<bool> safe)
        {
            if (stopped) return;
            try
            {
                foreach (var g in guests) g.Navigation?.Observe(dt);
                clock += Math.Max(0f, Math.Min(dt, .5f));
                untilStep -= dt;
                if (untilStep > 0f && !menu && !life.HasRequest) return;
                untilStep = posted ? .45f : .18f;
                if (!safe() || Service.Check(out _, out var current) != null || current != host)
                {
                    Stop("contexte modifié");
                    return;
                }
                // The native menu may close one frame after its affirmative callback.
                if (InformationManager.IsAnyInquiryActive())
                {
                    // This can be the native officers' table. Release our order
                    // now, before AI Influence assigns a destination on confirm.
                    life.YieldCommander();
                    return;
                }
                if (Campaign.Current.ConversationManager?.IsConversationInProgress == true)
                {
                    life.Pause();
                    life.DropRequest();
                    return;
                }
                if (!posted)
                {
                    if (index < roster.Count) Next();
                    if (index < roster.Count)
                    {
                        if (menu) Journal.Message("Les camarades s’installent encore.");
                        return;
                    }
                    posted = true;
                    Journal.Write($"CAMP_READY soldiers={soldiers} heroes={heroes} planned={roster.Count}");
                    if (soldiers > 0)
                    {
                        string count = soldiers == 1 ? "Un soldat" : soldiers + " soldats";
                        string other = heroes == 0 ? "" : heroes == 1 ? " et un autre héros" : " et deux autres héros";
                        Journal.Message(count + other + " au camp. Ctrl + F8 pour les interactions.");
                    }
                    else if (heroes > 0)
                        Journal.Message(heroes == 1 ? "Un autre héros de la troupe est arrivé." :
                            "Deux autres héros de la troupe sont arrivés.");
                }
                if (soldiers==0 && menu) Journal.Message("Aucun soldat disponible. Pour réunir les héros, utilise la table.");
                life.Step(menu && soldiers>0,clock);
            }
            catch (Exception ex)
            {
                Journal.Error("CAMP_groupe", ex);
                Stop("groupe suspendu");
                Journal.Message("Installation du groupe interrompue. Consulte RoTCampPilot.log.");
            }
        }

        internal void YieldCommander() => life.YieldCommander();

        internal void Stop(string reason)
        {
            if (stopped) return;
            stopped = true;
            life.Close();
            Journal.Write($"CAMP_FIN soldiers={soldiers} heroes={heroes} reason={reason}");
            guests.Clear();
        }
    }
}
