using System;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using TaleWorlds.MountAndBlade;
using TaleWorlds.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using RoTCampPilot;
using Api=AIInfluence.Modding.AIInfluenceApi;
partial class Run {
 static Type marker;
 static MissionObject Table(bool enabled=true){
   if(marker==null) {
      // Only a test double with the same name as the camp object.
      var ab=AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("AIInfluence"),AssemblyBuilderAccess.Run);
      marker=ab.DefineDynamicModule("Mock").DefineType("AIInfluence.Behaviors.MapTalk.AIInfluenceCampTable",
        TypeAttributes.Public,typeof(MissionObject)).CreateType();
   }
   var m=(MissionObject)Activator.CreateInstance(marker);
   m.IsDisabled=!enabled;return m;
 }
 static void TerrainTests(){
    void Replay011(){
        Talk(true,()=>{
           m.SceneName="battle_terrain_biome_148";
           m.MainAgent.Position=new Vec3(1000f,900f,237f);
           m.Scene.Elevation=p=>237f;
        });
    }
    Replay011();
    Check(m.MainAgent.Position.z>200 && m.IsFriendlyMission && m.IsFieldBattle,
          "terrain amical en altitude marqué champ de bataille");
    Tick(100);
    for(int i=0;i<5;i++){Key(InputKey.F8);Tick(4);}
    Check(m.Spawns==1&&m.Scene.Normals==0,"mêmes drapeaux et cinq appuis sur sol plat simulé, normale nulle, un seul agent");
    Replay011();m.MissionObjects.Add(Table());Tick(100);
    Check(m.Spawns==1 && m.Agents.Last().Character==s.EnlistedHero.CharacterObject,"table de camp au chargement, bon héros sans raccourci");
    Key(InputKey.F8);Tick(3);Check(m.Spawns==1,"confirmation manuelle sans doublon");
    Replay011();Tick(25);Check(m.Spawns==0,"aucune table, rien d’automatique");
    m.MissionObjects.Add(Table());Tick(30);Check(m.Spawns==1,"table tardive");
    Replay011();m.MissionObjects.Add(Table(false));Tick(45);Check(m.Spawns==0,"table désactivée");
    Replay011();m.MissionObjects.Add(Table());m.IsFriendlyMission=false;Tick(35);Check(m.Spawns==0,"table en scène hostile");
    Talk(false);m.MissionObjects.Add(Table());Tick(60);Check(m.Spawns==0,"table sans F10");
    Start("Battle",true,()=>{m.IsFieldBattle=true;m.IsFriendlyMission=true;});m.MissionObjects.Add(Table());
    Tick(30);Key(InputKey.F8);Check(m.Spawns==0,"table ou terrain de combat ne suffisent jamais");
    Talk();m.MissionObjects.Add(Table());m.Agents.Add(new Agent{Character=s.EnlistedHero.CharacterObject});
    Tick(30);Check(m.Spawns==0,"camp avec commandant sans équipe confirmée");
    Talk();m.MissionObjects.Add(Table());m.Agents.Add(new Agent{Character=new CharacterObject()});
    Tick(30);Check(m.Spawns==0,"camp avec autre humain sans équipe confirmée");
    Talk();m.Scene.BadLocal=true;Tick(35);Key(InputKey.F8);
    Check(m.Spawns==1&&m.Scene.High>=5,"sol vérifié depuis le haut si mesure locale non finie");
    Talk();m.Scene.Elevation=p=>.20f*p.y;Tick(35);Key(InputKey.F8);Check(m.Spawns==1,"pente régulière modérée");
    StopTest("projection absente",()=>m.Scene.NoFace=true);
    StopTest("projection décalée",()=>m.Scene.Shift=.5f);
    StopTest("marche verticale",()=>m.Scene.Elevation=p=>p.x*p.x+p.y*p.y<.03f?0:.75f);
    StopTest("mesure infinie",()=>m.Scene.Surface=p=>float.PositiveInfinity);
    StopTest("mesure NaN",()=>m.Scene.Elevation=p=>float.NaN);
    StopTest("étage différent",()=>m.Scene.Surface=p=>3f);
    StopTest("zones disjointes tout autour",()=>m.Scene.Gap=true);
    StopTest("forte pente",()=>m.Scene.Elevation=p=>(float)Math.Sqrt(p.x*p.x+p.y*p.y));
    Talk();m.Scene.Elevation=p=>Math.Abs(p.x)<.12 && p.y>.4?1f:0f;Tick(35);Key(InputKey.F8);
    Check(m.Spawns==1 && Math.Abs(m.Agents.Last().Position.x)>.1f,"un seul côté bloqué, placement latéral");
    End();
 }
 static void MenuWorkflow(){
    End();
    s=Session.Current=new Session();
    Api.IsReady=true;Api.RuntimeVersion=9;GameNetwork.IsMultiplayer=false;
    Api.Scene.Calls=0;
    var old=Campaign.Current;
    var c=Campaign.Current=new Campaign{IsNight=true};
    var mgr=c.GameMenuManager;
    var ctx=c.CurrentMenuContext=new MenuContext{GameMenu=mgr.menu};
    var args=new MenuCallbackArgs{MenuContext=ctx};
    var starter=new CampaignGameStarter();
    var ev=CampaignEvents.OnAfterSessionLaunchedEvent=new Ev();
    var player=new SubModule();
    player.StartGame(starter);
    ev.fire(starter);player.Run();
    var option=mgr.menu.MenuOptions.Single();
    int exits=GameMenu.ExitCount;
    Check(mgr.Visible && mgr.Enabled && c.TimeControlMode==CampaignTimeControlMode.StoppableFastForward && exits==0,"chargement en pleine nuit, option sans blocage");
    c.TimeControlModeLock=true;option.Choose(args);player.Run();
    Check(GameMenu.ExitCount==exits && !option.Cond(args),"temps verrouillé");
    c.TimeControlModeLock=false;
    option.Choose(args);c.SaveHandler.IsSaving=true;player.Run();
    Check(GameMenu.ExitCount==exits,"sauvegarde en cours");
    c.SaveHandler.IsSaving=false;
    option.Choose(args);c.ConversationManager.IsConversationInProgress=true;player.Run();c.ConversationManager.IsConversationInProgress=false;
    Check(GameMenu.ExitCount==exits,"conversation active");
    option.Choose(args);s.EnlistedParty.MapEvent=new object();player.Run();s.EnlistedParty.MapEvent=null;
    Check(GameMenu.ExitCount==exits,"combat entre le clic et la fermeture du menu");
    option.Choose(args);player.Run();
    Check(GameMenu.ExitCount==exits+1 && c.TimeControlMode==CampaignTimeControlMode.Stop && !mgr.menu.IsWaitActive &&
       c.CurrentMenuContext==null && s.IsEnlisted && !MobileParty.MainParty.IsActive,"clic effectif, carte en pause, service conservé");
    Check(Api.Scene.Calls==0 && Mission.Current==null,"aucun F10 ni dialogue synthétique");
    var hero=s.EnlistedHero;
    Input.Keys.Add(InputKey.F10);player.Run();Input.Keys.Clear();
    m=Mission.Current=new Mission{IsFieldBattle=true,IsFriendlyMission=true,Mode=MissionMode.StartUp,SceneName="battle_terrain_biome_148"};
    m.Agents.Add(m.MainAgent);m.MissionObjects.Add(Table());
    MissionState.Current=new MissionState{MissionName="MapTalkMission",CurrentMission=m};
    GameStateManager.Current.ActiveState=MissionState.Current;
    player.OnMissionBehaviorInitialize(m);
    Tick(50);
    Check(m.Spawns==1 && m.Agents.Last().Character==hero.CharacterObject && Api.Scene.Calls==0,
        "soir sans combat, clic puis F10 et arrivée simulée en MapTalk avec table, un seul Ver Gris");
    End();player.Run();player.OnGameEnd(new Game());
    Check(!MobileParty.MainParty.IsActive && s.IsEnlisted && s.EnlistedHero==hero && s.EnlistedParty.MemberRoster.Count==1,
        "aucun transfert et même commandant au retour de la scène simulée");
    Campaign.Current=old;
    CampaignEvents.OnAfterSessionLaunchedEvent=new Ev();
    InformationManager.Messages.Clear();
    Api.Scene.Calls=0;
 }
}
