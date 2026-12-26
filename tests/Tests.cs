using System;
using System.IO;
using System.Reflection;
using System.Linq;
using System.Xml.Linq;
using System.Collections.Generic;
using TaleWorlds.MountAndBlade;
using TaleWorlds.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.InputSystem;
using RoTCampPilot;
using Api=AIInfluence.Modding.AIInfluenceApi;
class Session
{
    internal static Session Current;
    internal bool IsEnlisted = true;
    internal Hero EnlistedHero = new Hero("lord_1_47");
    internal MobileParty EnlistedParty => EnlistedHero?.PartyBelongedTo;
    internal Session(){
        Hero.MainHero=new Hero("main_hero");
        var host=new MobileParty{LeaderHero=EnlistedHero};
        EnlistedHero.PartyBelongedTo=host;
        host.MemberRoster.Add(EnlistedHero.CharacterObject);
        MobileParty.MainParty=new MobileParty{LeaderHero=Hero.MainHero,IsActive=false};
        Hero.MainHero.PartyBelongedTo=MobileParty.MainParty;
        MobileParty.MainParty.MemberRoster.Add(Hero.MainHero.CharacterObject);
    }
}
partial class Run
{
    static SubModule sub=new SubModule();
    static Session s;
    static Mission m;
    static int checks;
    static void Check(bool success,string msg)
    {
        if(!success)throw new Exception("FAIL "+msg);
        Console.WriteLine("OK "+msg);checks++;
    }
    static void BindFixtures(){
        // Test objects injected into a separate test build only, after validating version comparisons.
        var flags=BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
        foreach(var (a,b) in new[]{("active","IsEnlisted"),("leader","EnlistedHero"),("party","EnlistedParty"),("current","Current")})
            typeof(Service).GetField(a,flags).SetValue(null,typeof(Session).GetMember(b,flags)[0]);
    }
    static void End(){
        m?.Logic?.Close();Mission.Current=null;MissionState.Current=null;
        GameStateManager.Current.ActiveState=new TaleWorlds.CampaignSystem.GameState.MapState();
        sub.Run();
    }
    static void Start(string name="AIInfluence_Party_Camp",bool key=true,Action change=null){
        End();
        s=Session.Current=new Session();
        Api.IsReady=true;Api.RuntimeVersion=9;GameNetwork.IsMultiplayer=false;
        if(key){Input.Keys.Add(InputKey.F10);sub.Run();Input.Keys.Clear();}
        m=Mission.Current=new Mission();
        m.Agents.Add(m.MainAgent);
        MissionState.Current=new MissionState{MissionName=name, CurrentMission=m};
        GameStateManager.Current.ActiveState=MissionState.Current;
        change?.Invoke();
        sub.OnMissionBehaviorInitialize(m);
    }
    static void Tick(int n=25){for(int i=0;i<n;++i)m.Logic?.OnMissionTick(.1f);}
    static void Key(InputKey k){Input.Keys.Add(InputKey.LeftControl);Input.Keys.Add(k);Tick(1);Input.Keys.Clear();}
    static void Reject(string title,Action change,string name="PartyCamp",bool key=true)
    {
        Start(name,key,change);Tick();Key(InputKey.F8);Check(m.Spawns==0,title);
    }
    static void CheckManifest()
    {
        var module = XElement.Load(Path.Combine(AppContext.BaseDirectory, "SubModule.xml"));
        var ids = module.Element("DependedModules").Elements("DependedModule")
            .Select(node => (string)node.Attribute("Id")).ToArray();
        // Launcher IDs are case-sensitive. SandBox.dll declares the module ID "Sandbox".
        var expected = new HashSet<string>(StringComparer.Ordinal)
            { "Native", "Sandbox", "ROT-Core", "AIInfluence" };
        Check(ids.Length == expected.Count && expected.SetEquals(ids),
            "identifiants de dépendances du lanceur (casse exacte) : " + string.Join(", ", ids));
        var version = typeof(SubModule).Assembly.GetName().Version;
        Check((string)module.Element("Version").Attribute("value") == "v" + version.ToString(3),
            "version du manifeste et du code synchronisée");
    }
    static void Main(){
        CheckManifest();
        Check(Service.Matches(new Guid("e298813d-c1ac-430a-8033-1d31e8054dc8"),new Guid("aa6e6095-4606-4c71-a5a8-2f29566591af")),"builds vérifiés");
        Check(!Service.Matches(Guid.Empty,new Guid(Service.CampaignBuild)) && !Service.Matches(new Guid(Service.RotBuild),Guid.Empty),"builds différents");
        Check(!Safety.CampName(Safety.NameKey("CampaignMap")),"campaign ne suffit pas");
        // Keep simulated events out of the player's diagnostic log.
        var scratch = System.IO.Directory.CreateTempSubdirectory("RoTCampChecks-").FullName;
        foreach (var key in new[] { "TMPDIR", "TMP", "TEMP" })
            Environment.SetEnvironmentVariable(key, scratch);
        try { RunChecks(); }
        finally { System.IO.Directory.Delete(scratch, true); }
    }
    static void RunChecks(){
        BindFixtures();sub.Load();ScenarioReplay();
        CampRegression();NightTests();TerrainTests();MenuWorkflow();NavigationTests();CompanyTests();
        Reject("hors service",()=>s.IsEnlisted=false);
        Reject("autre commandant",()=>s.EnlistedHero.StringId="lord_1_14");
        Reject("autre dirigeant du groupe",()=>s.EnlistedParty.LeaderHero=Hero.MainHero);
        Reject("absent de la liste des troupes",()=>s.EnlistedParty.MemberRoster.Clear());
        Reject("prisonnier",()=>s.EnlistedHero.IsPrisoner=true);
        Reject("mort",()=>s.EnlistedHero.IsAlive=false);
        Reject("blessé",()=>s.EnlistedHero.IsWounded=true);
        Reject("joueur captif",()=>Hero.MainHero.IsPrisoner=true);
        Reject("héros en ville",()=>s.EnlistedParty.CurrentSettlement=new object());
        Reject("en mer",()=>s.EnlistedParty.IsCurrentlyAtSea=true);
        Reject("combat carte",()=>s.EnlistedParty.MapEvent=new object());
        Reject("bataille",()=>m.IsFieldBattle=true);
        Reject("siège",()=>m.IsSiegeBattle=true);
        Reject("déploiement",()=>m.Mode=MissionMode.Deployment);
        Reject("duel",()=>m.Mode=MissionMode.Duel);
        Reject("tournoi",()=>m.Mode=MissionMode.Tournament);
        Reject("arène",null,"arena_training");
        Reject("multijoueur",()=>GameNetwork.IsMultiplayer=true);
        Reject("aucun F10 ni nom de camp",null,"CampaignMap",false);
        Reject("mission refermée",()=>m.IsMissionEnding=true);
        Reject("mission écran de chargement",()=>m.IsLoadingFinished=false);
        Reject("pas le joueur",()=>m.MainAgent.Character=new CharacterObject());
        Reject("aucune équipe",()=>m.MainAgent.Team=null);
        Reject("autre personne",()=>m.Agents.Add(new Agent{Character=new CharacterObject()}));
        Reject("héros déjà présent",()=>m.Agents.Add(new Agent{Character=s.EnlistedHero.CharacterObject}));
        Reject("cul-de-sac",()=>m.Scene.Wall=true);
        Reject("sans navmesh",()=>m.Scene.Nav=false);
        Reject("zones disjointes",()=>m.Scene.Gap=true);
        Reject("hors limites",()=>m.Scene.Boundary=false);
        Reject("API pas prête",()=>Api.IsReady=false);
        Reject("API ancienne",()=>Api.RuntimeVersion=8);
        Start();s.IsEnlisted=false;Tick();Check(m.Spawns==0,"plus enrôlé au dernier contrôle");
        Start("UnknownTerrain");Tick();Check(m.Spawns==0,"F10 seul avec scène générique");
        Key(InputKey.F8);Check(m.Spawns==1,"confirmation manuelle dans une scène générique");
        Start("PartyCamp",false);Tick();Check(m.Spawns==0,"sans touche F10, aucun ajout spontané");
        Key(InputKey.F8);Check(m.Spawns==1,"commande manuelle si nom de camp");
        Start();Tick(10);Check(m.Spawns==0,"attente du chargement");
        Tick(25);Key(InputKey.F8);Tick(100);
        Check(m.Spawns==1,"1 seul agent après F10 puis Ctrl F8");
        var guest=m.Agents.Last();Check(guest.Character==s.EnlistedHero.CharacterObject && guest.Origin.Troop==guest.Character,"identité de campagne");
        Check(guest.Team==m.MainAgent.Team && guest.CurrentMortalityState==Agent.MortalityState.Invulnerable,"allié invulnérable");
        Check(guest.Position.DistanceSquared(m.MainAgent.Position)>4,"distance d'apparition");
        guest.Origin.SetKilled();guest.Origin.SetWounded();guest.Origin.OnAgentRemoved(0);guest.Origin.SetRouted(false);
        Check(MobileParty.MainParty.MemberRoster.Count==1 && s.EnlistedParty.MemberRoster.Count==1 &&
          s.EnlistedParty.MemberRoster[0]==guest.Character && s.IsEnlisted && !MobileParty.MainParty.IsActive,"aucun transfert ni perte");
        Check(Api.Scene.Calls==0,"aucune requête au lancement");
        Check(Api.Events.Subscribers==1,"pas d'abonnement en double");
        InformationManager.Messages.Clear();
        Api.Events.Send("lord_1_47",true,false);Api.Events.Send("scene_agent_4",false);Api.Events.Send("lord_1_47",true,true,"DialogueWindow");Api.Events.Send("lord_1_14");
        Tick();Check(InformationManager.Messages.Count==0,"ne valide pas un résident, un autre lord, une fenêtre ou un aparté");
        Api.Events.Send("lord_1_47");Tick();Key(InputKey.F7);Check(InformationManager.Messages.Count==1 && Api.Scene.Calls==0,"confirmation sur la bonne réplique");
        End();Check(!SubModule.CheckReturn,"retour sur la carte contrôlé");
        Api.Events.Send("lord_1_47");
        Start();Tick();Key(InputKey.F7);Key(InputKey.F7);Check(Api.Scene.Calls==1,"une seule demande optionnelle par visite");
        Start();m.ThrowAfter=true;Tick();Key(InputKey.F8);Check(m.Spawns==1,"pas de seconde tentative après exception du moteur");
        Start();m.Scene.Wall=true;Tick();m.Scene.Wall=false;Key(InputKey.F8);Check(m.Spawns==1,"nouvel essai après déplacement");
        End();sub.OnGameEnd(new Game());sub.Unload();
        Check(Api.Events.Subscribers==0,"désabonnement à la fermeture");
        Console.WriteLine("SUCCESS "+checks);
    }
}
