using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace RoTCampPilot
{
    // One instance per campaign. Only an explicit click may pause the map.
    internal sealed class NightCamp : CampaignBehaviorBase
    {
        internal const string Wait = "enlistment_wait";
        internal const string Option = "rotcp_visit_night_camp";
        private readonly Func<string> launch;
        private Campaign owner;
        private MenuContext lastContext, selected;
        private MobileParty selectedHost, openingHost;
        private bool installed, unavailable, visible, refreshFailed;
        private int clicked, started, checkedAt;
        private bool lastNight;
        private const uint ExpiryMs = 18000;
        internal NightCamp(Func<string> launch) { this.launch = launch; }
        private static uint Since(int now, int then) => unchecked((uint)(now-then));

        public override void RegisterEvents()
        {
            CampaignEvents.OnAfterSessionLaunchedEvent.AddNonSerializedListener(this, Install);
        }
        public override void SyncData(IDataStore dataStore) { }

        private void Install(CampaignGameStarter starter)
        {
            if (installed || unavailable || launch == null || starter == null || GameNetwork.IsMultiplayer) return;
            try
            {
                owner = Campaign.Current;
                if (owner == null || !Service.Bind()) return;
                var menu = owner.GameMenuManager?.GetGameMenu(Wait);
                if (menu == null) { Journal.Write("SOIR menu RoT absent"); return; }
                foreach (var item in menu.MenuOptions)
                    if (item.IdString == Option) { Journal.Write("SOIR option déjà enregistrée"); return; }
                starter.AddGameMenuOption(Wait, Option, "{=!}Entrer au camp (puis F10)", Condition, Select,
                    isLeave: false, index: 1);
                installed = true;
                Journal.Write("SOIR option enregistrée dans " + Wait);
            }
            catch (Exception e) { unavailable = true; Journal.Error("SOIR installation", e); }
        }

        // F10 remains a real user action. Release just the enlistment wait UI
        // through Bannerlord's own path, equivalent to returning to a paused
        // campaign map. Do not impersonate a keypress, remove any encounter,
        // change service or try to invoke obfuscated AI Influence functions.
        internal static string ReturnToMap()
        {
            var c = Campaign.Current;
            var ctx = c?.CurrentMenuContext;
            if (ctx?.GameMenu?.StringId != Wait || !ctx.GameMenu.IsWaitMenu || ctx.Handler == null ||
                c.TimeControlModeLock || c.SaveHandler?.IsSaving == true || !c.IsNight ||
                PlayerEncounter.Current != null || Mission.Current != null ||
                !(GameStateManager.Current?.ActiveState is MapState map) || map.MenuContext != ctx ||
                map.IsSimulationActive || map.MapConversationActive || c.ConversationManager?.IsConversationInProgress == true)
                return "Carte occupée.";
            string why = Service.Check(out _, out _);
            if (why != null) return why;
            if (ctx.GameMenu.IsWaitActive) ctx.GameMenu.EndWait();
            GameMenu.ExitToLast();
            Journal.Write("SOIR retour carte " + State());
            if (c.CurrentMenuContext != null || c.TimeControlMode != CampaignTimeControlMode.Stop)
                return "La carte n’est pas libre.";
            Journal.Message("Carte en pause. Appuie sur F10 pour le camp, ou reprends le temps pour continuer.");
            return null;
        }

        private bool InMenu(MenuContext ctx) => owner != null && owner == Campaign.Current &&
            ctx != null && ctx == owner.CurrentMenuContext && ctx.GameMenu?.StringId == Wait;
        private bool Safe(MenuContext ctx, out MobileParty host)
        {
            host = null;
            if (!installed || unavailable || !InMenu(ctx) || !owner.IsNight || GameNetwork.IsMultiplayer ||
                !(GameStateManager.Current?.ActiveState is MapState) || Mission.Current != null ||
                PlayerEncounter.Current != null || Service.Check(out _, out host) != null) return false;
            var map = (MapState)GameStateManager.Current.ActiveState;
            return !Hero.MainHero.IsWounded && !owner.TimeControlModeLock && !map.IsSimulationActive &&
                !map.MapConversationActive && owner.ConversationManager?.IsConversationInProgress != true;
        }
        private bool Condition(MenuCallbackArgs args)
        {
            try
            {
                if (args == null || !Safe(args.MenuContext, out _)) return false;
                args.IsEnabled = selected == null && openingHost == null;
                return true;
            }
            catch (Exception e) { unavailable = true; Journal.Error("SOIR condition", e); return false; }
        }

        private void Select(MenuCallbackArgs args)
        {
            try
            {
                if (selected != null || openingHost != null || args == null ||
                    !Safe(args.MenuContext, out var host)) return;
                // Wait for the menu consequence callback to finish before invoking the camp.
                clicked = Environment.TickCount;
                selectedHost = host;
                selected = args.MenuContext;
                Journal.Write("SOIR choix " + State());
            }
            catch (Exception e) { Cancel(); Journal.Error("SOIR choix", e); }
        }

        internal static string State()
        {
            try
            {
                var c = Campaign.Current;
                return $"hour={CampaignTime.Now.GetHourOfDay} night={c?.IsNight} " +
                    $"menu={c?.CurrentMenuContext?.GameMenu?.StringId ?? "-"} " +
                    $"active={MobileParty.MainParty?.IsActive} encounter={PlayerEncounter.Current != null} " +
                    $"time={c?.TimeControlMode} locked={c?.TimeControlModeLock}";
            }
            catch (Exception) { return "état indisponible"; }
        }

        internal void Cancel()
        {
            selected = null; selectedHost = null; openingHost = null; lastContext = null;
        }
        internal void Update(int now)
        {
            if (!installed || unavailable) return;
            try
            {
                if (owner != Campaign.Current || Mission.Current != null ||
                    !(GameStateManager.Current?.ActiveState is MapState) || GameNetwork.IsMultiplayer)
                { Cancel(); return; }
                var ctx = owner.CurrentMenuContext;
                if (openingHost != null)
                {
                    if (ctx == null && Since(now,started) < ExpiryMs) return;
                    Journal.Write("SOIR fin du suivi carte " + State());
                    Cancel();
                }
                if (selected != null)
                {
                    var requested = selected;
                    var host = selectedHost;
                    Cancel();
                    if (Since(now, clicked) >= 3000 || requested != ctx ||
                        !Safe(ctx, out var current) || host != current)
                    { Journal.Write("SOIR choix caduc " + State()); return; }
                    string refusal = AiObserver.Ready();
                    if (refusal == null)
                    {
                        // Arm before calling. The mission may be created synchronously.
                        started = now; openingHost = current;
                        refusal = launch();
                    }
                    if (refusal != null)
                    {
                        Journal.Write("SOIR refus " + State());
                        Cancel();
                        Journal.Message("Camp indisponible. " + refusal);
                    }
                    return;
                }
                // RoT may keep the same wait menu open for several days.
                // Never end waiting or re-enter the menu merely to update its options.
                if (refreshFailed || !InMenu(ctx) || ctx.Handler == null)
                { lastContext = null; return; }
                bool night = owner.IsNight;
                if (ctx == lastContext && lastNight == night &&
                    (!night || Since(now, checkedAt) < 500)) return;
                checkedAt = now;
                bool next = night && Safe(ctx, out _);
                bool repaint = ctx != lastContext || visible != next;
                lastNight = night; lastContext = ctx; visible = next;
                if (!repaint) return;
                if (night)
                {
                    string reason = next ? "ok" : Service.Check(out _, out _) ??
                        (Hero.MainHero.IsWounded ? "joueur blessé" : "carte occupée");
                    Journal.Write("SOIR visible=" + next + " " + State() + " cause=" + reason);
                }
                try { owner.GameMenuManager.RefreshMenuOptions(ctx); }
                catch (Exception e) { refreshFailed = true; Journal.Error("SOIR affichage", e); }
            }
            catch (Exception e) { Cancel(); unavailable = true; Journal.Error("SOIR", e); }
        }

        internal bool TakeArrival(int now)
        {
            var host = openingHost;
            Cancel();
            return host != null && owner == Campaign.Current && owner.IsNight && Since(now, started) < ExpiryMs &&
                Service.Check(out _, out var current) == null && current == host && host.BesiegerCamp == null;
        }
    }
}
