using System;
using System.IO;
using System.Reflection;
using System.Linq;
using TaleWorlds.MountAndBlade;
using TaleWorlds.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using RoTCampPilot;
using Api=AIInfluence.Modding.AIInfluenceApi;
partial class Run
{
    static void Talk(bool f10=true,Action change=null,string name="MapTalkMission")
    {
        Start(name,f10,()=>{
            m.Mode=MissionMode.StartUp;
            m.IsFieldBattle=true;
            m.IsFriendlyMission=true;
            m.SceneName="battle_terrain_biome_088";
            change?.Invoke();
        });
    }
    static void StopTest(string why,Action atStart=null,Action whileVisiting=null,bool f10=true,string name="MapTalkMission")
    {
        Talk(f10,atStart,name);Input.Keys.Clear();Tick(100);
        whileVisiting?.Invoke();Key(InputKey.F8);Tick(4);
        Check(m.Spawns==0,"F10 + Ctrl+F8 bloqué : "+why);
    }
    static void CampRegression()
    {
        // A genuine mission in another biome need not have the same terrain ID.
        Talk(true,()=>m.SceneName="battle_terrain_biome_102");
        Tick(1);m.Mode=MissionMode.Battle;Tick(30);
        Check(m.Spawns==0,"MapTalk seul, confirmation toujours requise en mode Battle");
        Input.PressEdge=false;
        Input.Keys.Add(InputKey.RightControl);Input.Keys.Add(InputKey.F8);Tick(40);
        Check(m.Spawns==1,"Ctrl droit + F8 maintenu, même si IsKeyPressed a raté l'appui");
        Input.Keys.Clear();Input.PressEdge=true;Tick(2);
        Check(s.EnlistedParty.MemberRoster.Count==1 && MobileParty.MainParty.MemberRoster.Count==1 &&
              s.IsEnlisted && s.EnlistedParty.LeaderHero==s.EnlistedHero, "aucun transfert en mode MapTalk");
        Talk();Tick(1);m.Mode=MissionMode.Conversation;Tick(30);Key(InputKey.F8);
        Check(m.Spawns==1,"StartUp puis Conversation");
        Talk(true,()=>m.SceneName="PartyCamp");Tick(40);Check(m.Spawns==0,"MapTalk avec nom de camp toujours manuel");
        Talk(true,()=>m.IsFieldBattle=false);Tick(40);Key(InputKey.F8);
        Check(m.Spawns==1,"MapTalk amical sur terrain non marqué bataille");
        StopTest("MapTalk sans F10",f10:false);
        StopTest("F10 vu pendant l'initialisation uniquement",()=>Input.Keys.Add(InputKey.F10),f10:false);
        StopTest("F10 carte expiré",()=>typeof(SubModule).GetField("campKey",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(sub,unchecked(Environment.TickCount-12500)));
        StopTest("F10 réinitialisé à la fin de partie",()=>sub.OnGameEnd(new Game()));
        StopTest("MapTalk hostile",()=>m.IsFriendlyMission=false);
        StopTest("hostile au départ",()=>m.IsFriendlyMission=false,()=>m.IsFriendlyMission=true);
        StopTest("changement en hostile",whileVisiting:()=>m.IsFriendlyMission=false);
        StopTest("nom mission changé",whileVisiting:()=>MissionState.Current.MissionName="Battle");
        StopTest("scène changée en arène",whileVisiting:()=>m.SceneName="arena_training");
        StopTest("nom contenant MapTalkMission",name:"FakeMapTalkMission");
        StopTest("type Battle même sur terrain amical",name:"Battle");
        StopTest("terrain du camp, mission générique",name:"RandomVisit");
        StopTest("mission de siège",()=>m.IsSiegeBattle=true);
        StopTest("sortie de siège",()=>m.IsSallyOutBattle=true);
        StopTest("relève en mer",()=>m.IsNavalBattle=true);
        StopTest("raid naval",()=>m.IsNavalRaidBattle=true);
        StopTest("multijoueur",()=>GameNetwork.IsMultiplayer=true);
        StopTest("mode photo",()=>m.IsInPhotoMode=true);
        StopTest("déploiement",()=>m.Mode=MissionMode.Deployment);
        StopTest("duel",whileVisiting:()=>m.Mode=MissionMode.Duel);
        StopTest("tournoi",whileVisiting:()=>m.Mode=MissionMode.Tournament);
        StopTest("changement de commandant",whileVisiting:()=>s.EnlistedHero.StringId="somebody_else");
        StopTest("fin du service du joueur",whileVisiting:()=>s.IsEnlisted=false);
        StopTest("bataille pour le chef",whileVisiting:()=>s.EnlistedParty.MapEvent=new object());
        StopTest("bataille pour le joueur",whileVisiting:()=>MobileParty.MainParty.MapEvent=new object());
        StopTest("Ver Gris blessé",()=>s.EnlistedHero.IsWounded=true);
        StopTest("Ver Gris déjà là",()=>m.Agents.Add(new Agent{Character=s.EnlistedHero.CharacterObject}));
        StopTest("un autre humain",()=>m.Agents.Add(new Agent{Character=new CharacterObject()}));
        StopTest("ennemi actif",()=>m.Agents.Add(new Agent{IsHuman=false,Team=new Team{IsPlayerEnemy=true}}));
        StopTest("API indisponible",()=>Api.IsReady=false);
        StopTest("mur",()=>m.Scene.Wall=true);
        StopTest("terrain sans navmesh",()=>m.Scene.Nav=false);
        Talk();Tick(30);m.Scene.Wall=true;
        Input.Keys.Add(InputKey.LeftControl);Input.Keys.Add(InputKey.F8);Tick(8);m.Scene.Wall=false;Tick(8);
        Check(m.Spawns==0,"maintien de la touche sans nouvelles tentatives");
        Input.Keys.Clear();Tick(2);Key(InputKey.F8);
        Check(m.Spawns==1,"nouvel appui après déblocage de terrain");
        Tick(1);m.IsFriendlyMission=false;Key(InputKey.F7);
        Check(Api.Scene.Calls==0,"pas de demande d'approche si la rencontre devient hostile");
        End();
    }
}
