using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Engine;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace RoTCampPilot
{
    internal static class Safety
    {
        internal static string NameKey(string name) =>
            (name ?? "").ToLowerInvariant().Replace("campaign", "").Replace("_", "").Replace("-", "").Replace(" ", "");

        internal static bool CampName(string key) =>
            key.Contains("partycamp") || key.Contains("encampment") || key.Contains("armycamp") ||
            key.Contains("campmission") || key.Contains("campscene") || key.Contains("campvisit") ||
            key.Contains("makecamp") || key.EndsWith("camp", StringComparison.Ordinal) ||
            key.StartsWith("camp", StringComparison.Ordinal);

        internal static bool Forbidden(string key)
        {
            if (key == "battle") return true;
            foreach (string part in new[] { "siege", "duel", "tournament", "arena", "training", "practice",
                "prison", "dungeon", "sneak", "raidvillage", "hideout", "ambush", "assault", "walkondeck",
                "naval", "sallyout", "battlefield", "pirate", "battlemission", "townvisit", "castlevisit" })
                if (key.Contains(part)) return true;
            return false;
        }
        internal static bool AllowedMode(MissionMode mode) =>
            mode == MissionMode.StartUp || mode == MissionMode.Conversation || mode == MissionMode.Battle;

        internal static bool HasHero(Agent a, Hero hero) =>
            a != null && a.Character is CharacterObject ch &&
            (ch == hero.CharacterObject || ch.HeroObject == hero ||
             (ch.IsHero && ch.HeroObject?.StringId == Service.Target));

        // Always start on a walkable surface and stay on the same level. On some
        // scenes the overloaded height/normal result is unusable, even on flat
        // ground. Check successive navigation positions and physical heights.
        private static bool Finite(float z) => !float.IsNaN(z) && !float.IsInfinity(z);
        internal static bool Good(Vec3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z) && v.IsValid;
        internal static float Planar2(Vec3 a, Vec3 b) =>
            (a.x-b.x)*(a.x-b.x) + (a.y-b.y)*(a.y-b.y);
        private static readonly float[] Turns = { 0f, .43f, -.43f, .82f, -.82f, 1.16f, -1.16f, 1.46f, -1.46f };

        internal static string Project(Scene scene, Vec3 seed, int island, out Vec3 pos, out int faceIsland)
        {
            pos = seed;
            faceIsland = -1;
            var world = new WorldPosition(scene, seed);
            if (world.GetNavMesh() == UIntPtr.Zero) return "hors navigation";
            var nav = world.GetNavMeshVec3();
            if (!Good(nav) || Planar2(nav, seed) > .09f || Math.Abs(nav.z - seed.z) > .85f)
                return $"projection éloignée z={seed.z:F2}/{nav.z:F2}";
            var face = PathFaceRecord.NullFaceRecord;
            scene.GetNavMeshFaceIndex(ref face, nav, true);
            if (!face.IsValid()) return "face de navigation désactivée";
            faceIsland = face.FaceIslandIndex;
            if (island >= 0 && faceIsland >= 0 && island != faceIsland) return "zone isolée";
            // Fetch height without requesting a surface normal. For large outdoor
            // maps also try the high probe used by RoT. Never accept another floor.
            float floor = scene.GetGroundHeightAtPosition(new Vec3(nav.x,nav.y,nav.z+.90f));
            if (!Finite(floor) || Math.Abs(floor-nav.z) > .48f)
            {
                float high = scene.GetGroundHeightAtPosition(new Vec3(nav.x,nav.y,10000f));
                if (!Finite(high) || Math.Abs(high-nav.z) > .48f)
                    return $"sol incohérent nav={nav.z:F2} local={floor:F2} haut={high:F2}";
                floor = high;
            }
            pos = new Vec3(nav.x, nav.y, floor);
            return null;
        }

        internal static bool Placement(Mission mission, Agent player, out Vec3 point, out Vec2 facing)
        {
            point = default;
            facing = default;
            var scene = mission.Scene;
            Vec3 from = player.Position;
            Vec2 forward = player.LookDirection.AsVec2;
            if (!Good(from) || !forward.IsValid || forward.x * forward.x + forward.y * forward.y < .01f)
            { Journal.Write("POSITION direction invalide"); return false; }
            if (scene.GetNavMeshFaceCount() <= 0)
            { Journal.Write("POSITION terrain sans navmesh"); return false; }
            string initial = Project(scene, from, -1, out var start, out int island);
            if (initial != null || Math.Abs(start.z - from.z) > .85f)
            { Journal.Write($"POSITION départ {initial ?? "hauteur"} joueur={from.z:F2} sol={start.z:F2}"); return false; }
            Journal.Write($"SOL joueur={from.z:F2} départ={start.z:F2} îlot={island}");
            forward = forward.Normalized();
            foreach (float angle in Turns)
            {
                float c = (float)Math.Cos(angle), s = (float)Math.Sin(angle);
                var dir = new Vec2(forward.x * c - forward.y * s, forward.x * s + forward.y * c);
                string rejected = null;
                var prev = start;
                for (int step=1;step<=6;++step)
                {
                    float d = .60f*step;
                    var seed = new Vec3(start.x+dir.x*d, start.y+dir.y*d, prev.z);
                    if (!mission.IsPositionInsideBoundaries(seed.AsVec2)) { rejected="limites"; break; }
                    rejected = Project(scene,seed,island,out var pos,out _);
                    if (rejected != null) break;
                    float travel2 = Planar2(pos,prev);
                    float rise = Math.Abs(pos.z-prev.z);
                    if (travel2 < .04f || travel2 > 1.1f || rise > .43f ||
                        rise*rise > .61f*travel2 || Math.Abs(pos.z-start.z)>1.30f)
                    { rejected=$"marche {step} dz={rise:F2} trajet2={travel2:F2}"; break; }
                    if (!mission.IsPositionInsideBoundaries(pos.AsVec2) ||
                        mission.IsPositionOnAnyBlockerNavMeshFace(pos))
                    { rejected="limites ou obstacle"; break; }
                    prev = pos;
                    if (step!=4 && step!=6) continue;
                    var candidate = new Vec3(pos.x,pos.y,pos.z+.025f);
                    if (Planar2(from,candidate)<4f) {rejected="trop près"; continue;}
                    foreach (var a in mission.Agents)
                        if (a!=null && a.IsActive() && a.Position.DistanceSquared(candidate)<1.70f)
                        { rejected="place occupée"; break; }
                    if (rejected!=null) continue;
                    Vec3 lift = new Vec3(0,0,1.12f);
                    if (scene.RayCastForClosestEntityOrTerrainFixedPhysics(from+lift,candidate+lift,out _,.16f))
                    { rejected="passage obstrué"; break; }
                    if (scene.RayCastForClosestEntityOrTerrainFixedPhysics(candidate+new Vec3(0,0,.32f),
                            candidate+new Vec3(0,0,1.95f),out _,.18f))
                    { rejected="obstacle vertical"; continue; }
                    point = candidate;
                    facing = new Vec2(from.x-point.x,from.y-point.y).Normalized();
                    Journal.Write($"POSITION_OK angle={angle:F2} d={d:F1} dz={point.z-from.z:F2}");
                    return true;
                }
                Journal.Write($"POSITION angle={angle:F2} refus={rejected ?? "aucun emplacement"}");
            }
            return false;
        }
    }

    internal sealed class CampVisit : MissionLogic
    {
        private readonly bool viaF10, mapF10;
        private bool mapTalkAtEntry, friendlyAtEntry, fieldAtEntry, f8Held, table;
        private float tableCheck;
        private bool waitForTable;
        private static MissionObject FindTable(Mission m)
        {
            // Game-owned objects, no calls into private AI Influence code.
            var objects = m.MissionObjects;
            if (objects == null) return null;
            foreach (var obj in objects)
            {
                if (obj == null) continue;
                Type type = obj.GetType();
                if (type.FullName == "AIInfluence.Behaviors.MapTalk.AIInfluenceCampTable" &&
                    type.Assembly.GetName().Name == "AIInfluence" && !obj.IsDisabled) return obj;
            }
            return null;
        }
        private bool scanned, known, forbidden, attempted, closed, notified, requested, notifiedHint;
        private float live;
        private Agent guest;
        private MissionObject campTable;
        private CampCompany company;
        private CampNavigation navigation;
        private AiObserver.Evidence observation;

        internal CampVisit(bool viaF10, bool mapF10)
        {
            this.viaF10 = viaF10;
            this.mapF10 = mapF10;
        }

        private static bool IsMapTalk(string name) =>
            string.Equals(name, "MapTalkMission", StringComparison.Ordinal);

        private static string Snapshot(Mission m) =>
            $"mission={MissionState.Current?.MissionName} scene={m.SceneName} mode={m.Mode} " +
            $"field={m.IsFieldBattle} friendly={m.IsFriendlyMission} siege={m.IsSiegeBattle} " +
            $"sally={m.IsSallyOutBattle} naval={m.IsNavalBattle} raid={m.IsNavalRaidBattle}";

        public override void OnMissionTick(float dt)
        {
            if (closed) return;
            try
            {
                TickVisit(dt);
            }
            catch (Exception ex)
            {
                Journal.Error("mission", ex);
                if (viaF10 || attempted || known)
                    Journal.Message("Camp suspendu. Quitte la scène normalement et consulte le journal.");
                Finish();
            }
        }

        private void TickVisit(float dt)
        {
            var m = Mission;
            if (m == null || m != Mission.Current || m.IsFinalized || m.IsMissionEnding || m.MissionIsEnding ||
                m.CurrentState != Mission.State.Continuing) return;
            if (!scanned)
            {
                string name = MissionState.Current?.MissionName ?? "";
                string scene = m.SceneName ?? "";
                var mk = Safety.NameKey(name);
                var sk = Safety.NameKey(scene);
                mapTalkAtEntry = IsMapTalk(name);
                fieldAtEntry = m.IsFieldBattle;
                friendlyAtEntry = m.IsFriendlyMission;
                known = Safety.CampName(mk) || Safety.CampName(sk);
                forbidden = Safety.Forbidden(mk) || Safety.Forbidden(sk);
                scanned = true;
                Journal.Write($"SCENE mission={name} scene={scene} mode={m.Mode} camp={known} f10={viaF10} " +
                    $"field={fieldAtEntry} siege={m.IsSiegeBattle} friendly={friendlyAtEntry} blocked={forbidden} mapF10={mapF10}");
            }

            // A table invitation may arrive long after the first conversation.
            navigation?.Observe(dt);
            if (observation != null && observation.Found && !notified)
            {
                notified = true;
                Journal.Message("AI Influence a reconnu Ver Gris dans le dialogue.");
            }
            if (!known && !viaF10 && !mapTalkAtEntry && !attempted) return;
            bool ctrl = Input.IsKeyDown(InputKey.LeftControl) || Input.IsKeyDown(InputKey.RightControl);
            // Catch a held combo even if the press edge fell between mission ticks.
            bool combo = ctrl && (Input.IsKeyDown(InputKey.F8) || Input.IsKeyPressed(InputKey.F8));
            bool manual = combo && !f8Held;
            f8Held = combo;
            bool ask = ctrl && Input.IsKeyPressed(InputKey.F7);
            if (attempted)
            {
                company?.Tick(dt,manual,StillCamp);
                if (ask && guest != null && !notified && !requested && !InformationManager.IsAnyInquiryActive())
                    Speak(m);
                return;
            }
            if (!m.IsLoadingFinished || m.Scene == null || m.MainAgent == null || !m.MainAgent.IsActive())
            {
                if (manual) Journal.Message("Attends la fin du chargement.");
                return;
            }
            live += Math.Max(0f, Math.Min(dt, .2f));
            if (live < 2f)
            {
                if (manual) Journal.Message("Attends encore deux secondes.");
                return;
            }

            bool needsConfirmation = mapTalkAtEntry || fieldAtEntry || m.IsFieldBattle ||
                IsMapTalk(MissionState.Current?.MissionName);
            bool proved = false;
            if (!table && mapTalkAtEntry && mapF10 && friendlyAtEntry && live < 9f && live >= tableCheck)
            {
                tableCheck = live + .6f;
                try { campTable = FindTable(m); proved = table = campTable != null; }
                catch (Exception e) { tableCheck = 10f; Journal.Error("table", e); }
                if (proved) Journal.Write("CAMP_TABLE objet AI Influence trouvé");
            }
            bool auto = proved || (viaF10 && known && !needsConfirmation && live < 12f && !notifiedHint);
            if (!notifiedHint)
            {
                notifiedHint = true;
                if ((viaF10 || mapTalkAtEntry) && (needsConfirmation || !known))
                {
                    string restriction = CheckMission(m, true);
                    Journal.Write("READY " + Snapshot(m) + " check=" + (restriction ?? "ok"));
                    waitForTable = viaF10 && restriction == null && !proved;
                }
            }
            if (waitForTable && !table && live >= 4f && !manual)
            {
                waitForTable = false;
                Journal.Write("CAMP_TABLE non détectée, secours manuel disponible");
                Journal.Message("Si tu es seul au camp F10, maintiens Ctrl et appuie sur F8.");
            }
            if (!manual && !auto) return;
            waitForTable = false;
            Journal.Write((manual ? "TRY confirmation Ctrl+F8 " : proved ? "TRY auto F10 + table " : "TRY auto F10 + camp ") + Snapshot(m));
            string why = CheckMission(m, manual || proved);
            if (why != null) { Block(why); return; }
            TrySpawn(m);
        }

        private string CheckMission(Mission m, bool confirmed)
        {
            if (MissionState.Current == null || MissionState.Current.CurrentMission != m ||
                !m.IsLoadingFinished || m.Scene == null || m.IsInPhotoMode) return "scène indisponible";
            string name = MissionState.Current.MissionName;
            if (GameNetwork.IsMultiplayer) return "multijoueur";
            if (m.IsSiegeBattle || m.IsSallyOutBattle) return "siège ou sortie de garnison";
            if (m.IsNavalBattle || m.IsNavalRaidBattle) return "combat naval";
            if (!Safety.AllowedMode(m.Mode)) return "mode de mission " + m.Mode;
            if (forbidden || Safety.Forbidden(Safety.NameKey(name)) ||
                Safety.Forbidden(Safety.NameKey(m.SceneName))) return "type de scène exclu";

            // AI Influence's F10 camp and a battle can use the same terrain with
            // IsFieldBattle=true. Never trust a terrain name or friendship alone.
            bool talkNow = IsMapTalk(name);
            if (fieldAtEntry || m.IsFieldBattle || mapTalkAtEntry || talkNow)
            {
                if (!mapTalkAtEntry || !talkNow) return "terrain de bataille hors camp F10";
                if (!mapF10) return "F10 non détecté sur la carte avant cette scène";
                if (!friendlyAtEntry || !m.IsFriendlyMission) return "rencontre non amicale";
                if (!confirmed) return "confirmation manuelle requise";
            }
            var p = m.MainAgent;
            if (p == null || !p.IsActive() || !p.IsHuman || p.Character != Hero.MainHero?.CharacterObject ||
                p.IsInWater()) return "joueur indisponible";
            Team team = p.Team ?? m.PlayerTeam;
            if (team == null || !team.IsValid || team.IsPlayerEnemy) return "équipe indisponible";
            return null;
        }
        private void Block(string reason)
        {
            Journal.Write("BLOCK " + reason);
            Journal.Message("Camp indisponible • " + reason + ".");
        }
        private bool StillCamp()
        {
            var m = Mission;
            if (closed || m == null || m != Mission.Current || guest == null || !guest.IsActive() ||
                !m.IsFriendlyMission || CheckMission(m,true) != null ||
                campTable == null || FindTable(m) != campTable) return false;
            foreach (var a in m.Agents)
                if (a != null && a.IsActive() && a.Team != null && a.Team.IsValid &&
                    a.Team.IsPlayerEnemy) return false;
            return true;
        }

        private void TrySpawn(Mission m)
        {
            string reason = Service.Check(out Hero hero, out MobileParty host);
            if (reason != null) { Block(reason); return; }
            Journal.Write("SERVICE_OK id=" + hero.StringId);
            // Only a positively identified F10 camp can receive a group. Keep
            // the old single-guest fallback for empty, manually confirmed scenes.
            bool fullCamp = mapTalkAtEntry && mapF10 && friendlyAtEntry && m.IsFriendlyMission &&
                campTable != null && FindTable(m) == campTable;
            Agent existing = null;
            foreach (Agent a in m.AllAgents)
            {
                if (a == null || a == m.MainAgent) continue;
                if (Safety.HasHero(a, hero))
                {
                    if (!fullCamp || !a.IsActive() || existing != null || a.Character != hero.CharacterObject)
                    { Block("Ver Gris est déjà dans la scène"); return; }
                    existing = a;
                }
                if (!a.IsActive()) continue;
                if (a.Team != null && a.Team.IsValid && a.Team.IsPlayerEnemy)
                { Block("présence ennemie"); return; }
                if (!a.IsHuman) continue;
                if (!fullCamp || a.Team == null || !a.Team.IsValid)
                { Block("camp ou équipe non confirmés"); return; }
            }
            reason = AiObserver.Ready();
            if (reason != null) { Block(reason); return; }
            Vec3 location = default;
            Vec2 direction = default;
            if (existing == null && (!CampRoster.Room(m) ||
                !Safety.Placement(m,m.MainAgent,out location,out direction)))
            {
                Block("aucune place sûre, voir RoTCampPilot.log");
                return;
            }

            attempted = true;
            observation = AiObserver.Start();
            CampGuest leader = null;
            if (existing == null)
            {
                Journal.Write("SPAWN_BEGIN id=" + hero.StringId + " party=" + host.StringId);
                leader = CampGuest.Spawn(m,hero.CharacterObject,null,0,location,direction);
                guest = leader.Agent;
                navigation = leader.Navigation;
                Journal.Message(navigation != null ? "Ver Gris est là." :
                    "Ver Gris est là. Déplacements indisponibles, voir RoTCampPilot.log.");
            }
            else
            {
                // A native guest belongs to AI Influence. Do not change their
                // controller, protection, components, destination or equipment.
                guest = existing;
                Journal.Write("CAMP_EXISTING commandant index=" + guest.Index);
            }
            if (!fullCamp) return;
            try { company = new CampCompany(m,host,campTable,leader); }
            catch (Exception ex) { Journal.Error("CAMP_plan",ex); }
        }

        private void Speak(Mission m)
        {
            string why = CheckMission(m, true) ?? Service.Check(out _, out _) ?? AiObserver.Ready();
            if (why != null) { Block(why); return; }
            bool here = false;
            foreach (Agent a in m.Agents)
                if (a == guest && a.IsActive() && a.Position.DistanceSquared(m.MainAgent.Position) <= 36f)
                    here = true;
            if (!here) { Block("Ver Gris doit être à moins de 6 m"); return; }
            requested = true;
            company?.YieldCommander();
            bool accepted = AiObserver.Approach();
            Journal.Write("APPROACH accepted=" + accepted);
            Journal.Message(accepted ? "Demande transmise à AI Influence." : "AI Influence a refusé la demande.");
        }

        private void Finish()
        {
            if (closed) return;
            closed = true;
            AiObserver.Stop(observation);
            if (scanned) Journal.Write($"FIN tentative={attempted} dialogue={observation?.Found == true}");
            if (attempted) SubModule.CheckReturn = true;
            company?.Stop("sortie");
            company = null;
            campTable = null;
            navigation = null;
            guest = null;
            observation = null;
        }
        protected override void OnEndMission() { Finish(); base.OnEndMission(); }
        public override void OnRemoveBehavior() { Finish(); base.OnRemoveBehavior(); }
    }
}
