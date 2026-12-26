using System;
using System.Linq;
using TaleWorlds.MountAndBlade;
using TaleWorlds.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;
using RoTCampPilot;
using Api=AIInfluence.Modding.AIInfluenceApi;
partial class Run {
 static void NightTests(){
    End();
    s=Session.Current=new Session();
    Api.IsReady=true;Api.RuntimeVersion=9;GameNetwork.IsMultiplayer=false;
    int calls=0;
    Func<string> launch=()=>{calls++;return null;};
    var orig=Campaign.Current;
    var c=Campaign.Current=new Campaign();
    var mgr=c.GameMenuManager;
    var ctx=c.CurrentMenuContext=new MenuContext{GameMenu=mgr.menu};
    var args=new MenuCallbackArgs{MenuContext=ctx};
    var starter=new CampaignGameStarter();
    var evening=new NightCamp(()=>launch());
    starter.AddBehavior(evening);
    var ev=CampaignEvents.OnAfterSessionLaunchedEvent;
    ev.fire(starter);ev.fire(starter);
    var option=mgr.menu.MenuOptions.Single();
    Check(!option.Leaves && option.IdString==NightCamp.Option && option.Text.Contains("Entrer au camp"),"une option, sans quitter le menu d’attente");
    int now=Environment.TickCount;
    var ai=Api.Scene.Calls;
    InformationManager.Messages.Clear();
    void Step(int ms=550){now=unchecked(now+ms);evening.Update(now);}
    void Click(){option.Choose(args);now=Environment.TickCount;}
    for(int day=1;day<=3;day++){
        for(int h=8;h<32;h++){
            CampaignTime.Now.GetHourOfDay=h%24;
            // Deliberately different sunset times. The game supplies IsNight.
            c.IsNight=h>=17+day && h<30;
            Step(31);
            if(mgr.Visible!=c.IsNight||mgr.Enabled!=c.IsNight)throw new Exception("jour "+day+" h="+h);
        }
        Check(calls==0 && Api.Scene.Calls==ai && InformationManager.Messages.Count==0,"jour "+day+" sans bataille, option chaque nuit et aucune interruption");
    }
    Check(mgr.Refreshes<=7,"pas de rafraîchissement en boucle");
    Click();Step();Check(calls==0,"clic de jour refusé");
    c.IsNight=true;Step();Click();Click();Step(7);
    Check(calls==1 && !MobileParty.MainParty.IsActive && s.IsEnlisted,"double clic traité une seule fois sans activer la troupe");
    Check(evening.TakeArrival(now+8700) && !evening.TakeArrival(now+9000),"scène après 8,7 secondes, autorisation non réutilisable");
    void Blocked(string msg,Action set,Action reset){
       int n=calls;Step();Click();set();Step(10);
       Check(calls==n&&!option.Cond(args)&&!evening.TakeArrival(now),msg);
       reset();Step();
    }
    var host=s.EnlistedParty;
    var own=MobileParty.MainParty;
    Blocked("aube entre clic et exécution",()=>c.IsNight=false,()=>c.IsNight=true);
    Blocked("bataille du commandant",()=>host.MapEvent=new object(),()=>host.MapEvent=null);
    Blocked("bataille du joueur",()=>own.MapEvent=new object(),()=>own.MapEvent=null);
    Blocked("rencontre",()=>PlayerEncounter.Current=new PlayerEncounter(),()=>PlayerEncounter.Current=null);
    Blocked("siège",()=>host.BesiegerCamp=new object(),()=>host.BesiegerCamp=null);
    Blocked("mer",()=>host.IsCurrentlyAtSea=true,()=>host.IsCurrentlyAtSea=false);
    Blocked("radeau",()=>own.IsInRaftState=true,()=>own.IsInRaftState=false);
    Blocked("ville",()=>host.CurrentSettlement=new object(),()=>host.CurrentSettlement=null);
    Blocked("fin de service",()=>s.IsEnlisted=false,()=>s.IsEnlisted=true);
    Blocked("blessure du joueur",()=>Hero.MainHero.IsWounded=true,()=>Hero.MainHero.IsWounded=false);
    Blocked("prisonnier",()=>Hero.MainHero.IsPrisoner=true,()=>Hero.MainHero.IsPrisoner=false);
    Blocked("chef blessé",()=>s.EnlistedHero.IsWounded=true,()=>s.EnlistedHero.IsWounded=false);
    Blocked("changement de menu",()=>ctx.GameMenu.StringId="enlistment_wait_at_settlement",()=>ctx.GameMenu.StringId=NightCamp.Wait);
    Blocked("écran différent",()=>GameStateManager.Current.ActiveState=null,()=>GameStateManager.Current.ActiveState=new MapState());
    Blocked("changement de sauvegarde",()=>Campaign.Current=new Campaign(),()=>Campaign.Current=c);
    Blocked("autre commandant",()=>s.EnlistedHero.StringId="autre",()=>s.EnlistedHero.StringId=Service.Target);
    Blocked("mission en cours",()=>Mission.Current=new Mission(),()=>Mission.Current=null);
    int before=calls;
    Click();Step(3100);Check(calls==before,"clic expiré");
    Api.IsReady=false;Click();Step(7);Api.IsReady=true;
    Check(calls==before,"API indisponible");
    Click();Step(7);Step(19000);Check(calls==before+1 && !evening.TakeArrival(now),"lancement sans scène, pas de répétition automatique");
    Click();Step(5);c.IsNight=false;Check(!evening.TakeArrival(now),"autorisation invalidée au lever du jour");c.IsNight=true;
    launch=()=>"refus simulé";
    Click();Step(5);Check(!evening.TakeArrival(now),"ouverture refusée");
    Check(!own.IsActive && s.IsEnlisted && own.MemberRoster.Count==1 && host.MemberRoster.Count==1 && Api.Scene.Calls==ai,"service et effectifs inchangés, pas de demande de dialogue");
    Campaign.Current=orig;
    CampaignEvents.OnAfterSessionLaunchedEvent=new Ev();
    InformationManager.Messages.Clear();
 }
}
