using System;
using System.IO;
using System.Linq;
using SandBox;
using TaleWorlds.MountAndBlade;
using TaleWorlds.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.Engine;
using RoTCampPilot;
using Api = AIInfluence.Modding.AIInfluenceApi;

partial class Run
{
    static CharacterObject Ranker(string id = "test_unit") =>
        new CharacterObject { StringId=id, Age=25, IsSoldier=true };
    static Hero JoinHost(string id)
    {
        var h=new Hero(id){PartyBelongedTo=s.EnlistedParty};
        s.EnlistedParty.MemberRoster.Add(h.CharacterObject);
        return h;
    }
    static CharacterObject Company(int count=8, int wounded=0, float tableDistance=14f, int day=0)
    {
        Talk();
        CampaignTime.Now.ToDays=day;
        var marker=Table();
        marker.GameEntity=new WeakGameEntity {
            IsValid=tableDistance>=0, GlobalPosition=new Vec3(tableDistance,0,.8f)
        };
        m.MissionObjects.Add(marker);
        var regular = Ranker();
        if(count>0) s.EnlistedParty.MemberRoster.Add(regular,count,wounded);
        return regular;
    }
    static Agent[] Regulars() => m.Agents.Where(a=>a.Character is CharacterObject ch &&
        !ch.IsHero && a.Origin is CampOrigin).ToArray();
    static AgentNavigator Nav(Agent a) => a.GetComponent<CampaignAgentComponent>()?.AgentNavigator;
    static int Moves() => Regulars().Sum(a=>Nav(a)?.Orders??0);
    static void Choose(string option)
    {
        Key(InputKey.F8);
        MBInformationManager.Choose(option);
        Tick(2);
    }
    static bool Positioned()
    {
        foreach (var a in m.Agents)
        foreach (var b in m.Agents)
            if (a!=b && a.Position.DistanceSquared(b.Position)<1.55f*1.55f) return false;
        return true;
    }

    static void CompanyTests()
    {
        int calls=Api.Scene.Calls;
        var regular=Company(400,55);
        var party=s.EnlistedParty;
        var hero1=JoinHost("first");
        var hero2=JoinHost("second");
        JoinHost("third");
        var injured=Ranker("injured");
        party.MemberRoster.Add(injured,8,8);
        var mix=Ranker("other");
        party.MemberRoster.Add(mix,4,3);
        var original=party.MemberRoster.Rows.ToArray();
        Tick(68);
        Check(m.Spawns==11 && Regulars().Length==8,"huit soldats, deux autres héros et le commandant au maximum");
        Check(Regulars().Count(a=>a.Character==regular)==7 && Regulars().Count(a=>a.Character==mix)==1,
              "variété et plafond des hommes valides, effectifs blessés déduits");
        Check(m.Agents.Count(a=>a.Character==hero1.CharacterObject || a.Character==hero2.CharacterObject)==2,
              "héros réels du bon groupe");
        Check(m.Agents.Skip(1).All(a=>a.Origin is CampOrigin && a.Team==m.PlayerTeam &&
            a.CurrentMortalityState==Agent.MortalityState.Invulnerable && Nav(a)?.OwnerAgent==a),
            "même équipe, protection et navigateur de chaque invité");
        Check(Regulars().Select(a=>a.Origin.Seed).Distinct().Count()==8 &&
            Regulars().Select(a=>a.Equipment).Distinct().Count()==8,"rangs et variantes d’équipement distincts");
        Check(Positioned() && Regulars().All(a=>a.Position.DistanceSquared(new Vec3(14,0,0))>10f),
              "répartition autour de la table, sans superposition");
        Check(Regulars().All(a=>Regulars().Any(b=>b!=a && a.Position.DistanceSquared(b.Position)<6f)),
              "soldats par deux sur terrain dégagé");
        Check(Moves()==0 && Api.Scene.Calls==calls && Api.Scene.Discussions==0,
              "premières secondes sans ordre de marche ni génération");
        End();
        Check(s.IsEnlisted && original.SequenceEqual(party.MemberRoster.Rows) && !MobileParty.MainParty.IsActive,
              "retour au service sans variation des effectifs, des blessés ou de l’enrôlement");

        Company(3,2);
        JoinHost("wounded").IsWounded=true;
        JoinHost("underage").IsChild=true;
        JoinHost("held").IsPrisoner=true;
        JoinHost("dead").IsAlive=false;
        JoinHost("away").PartyBelongedTo=new MobileParty();
        JoinHost("stationed").CurrentSettlement=new object();
        JoinHost("inactive").IsActive=false;
        s.EnlistedParty.MemberRoster.Add(Hero.MainHero.CharacterObject);
        s.EnlistedParty.MemberRoster.Add(new CharacterObject{Age=32,Occupation=Occupation.Villager},8);
        s.EnlistedParty.MemberRoster.Add(new CharacterObject{Age=12,Occupation=Occupation.Guard},8);
        s.EnlistedParty.MemberRoster.Add(new CharacterObject{Age=20,Occupation=Occupation.Soldier},2);
        Tick(65);
        Check(m.Spawns==4 && Regulars().Length==3, "enfants, héros indisponibles, joueur et civils exclus");
        Company(0);
        var only=JoinHost("only");
        Tick(45);
        Check(m.Spawns==2 && m.Agents.Last().Character==only.CharacterObject,"troupe avec un autre héros sans fantassins inventés");
        regular=Company(4);
        var native=new Agent{Team=m.PlayerTeam,Character=s.EnlistedHero.CharacterObject,Position=new Vec3(0,5,0)};
        m.Agents.Add(native);
        var nativeHero=JoinHost("already_here");
        m.Agents.Add(new Agent{Team=m.PlayerTeam,Character=nativeHero.CharacterObject,Position=new Vec3(-2,3,0)});
        m.Agents.Add(new Agent{Team=m.PlayerTeam,Character=regular,Position=new Vec3(-2,-3,0)});
        Tick(60);
        Check(m.Spawns==3 && Regulars().Length==3 &&
              m.Agents.Count(a=>a.Character==s.EnlistedHero.CharacterObject)==1 &&
              m.Agents.Count(a=>a.Character==nativeHero.CharacterObject)==1,
              "camp peuplé, décompte des soldats et des héros déjà présents");
        Check(native.Components.Count==0 && native.CurrentMortalityState==Agent.MortalityState.Mortal,
              "contrôle et état d’un agent déjà présent laissés au jeu");
        Company();
        m.Agents.Add(new Agent{Team=m.PlayerTeam,Character=new CharacterObject(),Position=new Vec3(0,6,0)});
        Tick(60);
        Check(m.Spawns==9,"un autre allié du camp n’empêche plus l’arrivée du groupe");
        Company();
        m.Agents.Add(new Agent{Team=new Team{IsPlayerEnemy=true}});
        Tick(60);
        Check(m.Spawns==0,"table réelle, présence ennemie, aucun ajout");
        Company();
        m.MissionObjects.Clear();
        Tick(50); Key(InputKey.F8); Tick(70);
        Check(m.Spawns==1,"secours manuel sans table limité au commandant");

        regular=Company(8);
        Tick(23);
        int start=m.Spawns;
        s.EnlistedParty.MemberRoster.Rows.RemoveAt(1);
        Tick(60);
        Check(start>0 && start<9 && start==m.Spawns,"arrivées étalées, vérification de la troupe entre deux apparitions");
        Company();
        Tick(24); start=m.Spawns; m.IsFriendlyMission=false;
        Tick(50);m.IsFriendlyMission=true;Tick(180);
        Check(start==m.Spawns && Moves()==0,"arrêt définitif du groupe en scène devenue hostile");
        Company();
        Tick(24); start=m.Spawns;m.MissionObjects.Clear();Tick(100);
        Check(start==m.Spawns,"table supprimée, plus d’arrivée");
        Company();
        Tick(24);start=m.Spawns;s.IsEnlisted=false;Tick(60);
        Check(start==m.Spawns,"fin du service pendant l’installation");
        Company();
        Tick(23);m.ThrowAfter=true;Tick(80);start=m.Spawns;m.ThrowAfter=false;Key(InputKey.F8);Tick(100);
        Check(m.Spawns==start && start<9,"aucune seconde tentative après création partielle par le moteur");

        int layouts=0;
        foreach(float d in new[]{-1f, 4f, 9f, 14f, 18f, 22f})
        for(int i=0;i<8;i++)
        {
            Company(60,0,d,i);
            var p=m.MainAgent;
            p.LookDirection=new Vec3((float)Math.Cos(i*.79),(float)Math.Sin(i*.79),0f);
            m.Scene.Elevation=v=>v.y*.07f;
            Tick(135);
            if(!Positioned() || Regulars().Length<6 || m.Spawns>9)
                throw new Exception($"layout d={d} i={i} spawns={m.Spawns}");
            layouts++;
        }
        Check(layouts==48,"48 implantations simulées, table proche, lointaine ou sans coordonnées, sol en pente");
        Company();
        m.Scene.Obstruction=p=>p.x*p.x+p.y*p.y>18f;
        Tick(220);
        Check(m.Spawns==1 && m.Scene.Probes<850,"zones bloquées, nombre borné d’essais, Ver Gris reste présent");
        Company(8);
        m.DuringSpawn=a=>{ if(m.Spawns==2) a.AddComponent(new CampaignAgentComponent(a){RefuseNavigation=true}); };
        Tick(65);
        Check(m.Spawns==9 && Nav(Regulars()[0])==null && Nav(Regulars()[1])!=null,
              "erreur de navigation d’un soldat isolée du reste du camp");
        End();
        LifeTests();
        EveningLifeTests();
        CampaignTime.Now.ToDays=0;
        MBInformationManager.Active=null;
        InformationManager.Messages.Clear();
    }
}
