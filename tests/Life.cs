using System;
using System.Linq;
using System.Collections.Generic;
using TaleWorlds.MountAndBlade;
using TaleWorlds.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.InputSystem;
using Api = AIInfluence.Modding.AIInfluenceApi;

partial class Run
{
    static void LifeTests()
    {
        int calls=Api.Scene.Calls;
        Company(); Tick(120);
        Check(Moves()==1,"départ spontané d’un visiteur vers un autre groupe");
        var first=Regulars().Single(a=>Nav(a).Orders==1);
        Check(Nav(first).LastFlags.HasFlag(Agent.AIScriptedFrameFlags.DoNotRun) &&
              Nav(first).LastFlags.HasFlag(Agent.AIScriptedFrameFlags.NoAttack) &&
              first.Position.DistanceSquared(Nav(first).Goal)>1f,"marche sans attaque, pas de téléportation");
        var home=first.Position;
        Nav(first).Arrive();
        Tick(25);
        Check(Moves()==1 && home.DistanceSquared(first.Position)>1f,"temps de pause à l’arrivée simulée");
        Tick(168);
        Check(Nav(first).Orders==2 && Nav(first).Goal.DistanceSquared(home)<.01f,
              "trajet de retour vers la place libre du soldat");
        Check(Nav(m.Agents[1]).Orders==1,"départ du commandant pour une première ronde");
        Company();Tick(120);
        first=Regulars().Single(a=>Nav(a).Orders==1);
        Nav(first).Arrive();
        Nav(first).Active=new SocialBehaviorGroup();
        Tick(280);
        Check(Nav(first).Orders==1,"pas de rappel pendant une interaction prise en charge par AI Influence");
        Company();Tick(61);
        var all=Regulars();
        all[0].Sitting=true;
        all[1].IsUsingGameObject=true;
        all[2].IsPaused=true;
        all[3].Flags=Agent.AIScriptedFrameFlags.InConversation;
        Nav(all[4]).Active=new SocialBehaviorGroup();
        all[5].Active=false;
        all[6].Formation=new object();
        all[7].Alarmed=true;
        Tick(330); Choose("Gather");
        Check(Moves()==0,"agent occupé, hors scène, assis, en formation ou en alerte préservé");
        Company();Tick(60);
        Key(InputKey.F8);
        Check(MBInformationManager.Active!=null && MBInformationManager.Active.Options.Count==4 &&
              MBInformationManager.Active.Options.Single(o=>o.Identifier.ToString()=="Talk").Title.Contains("quota IA") &&
              MBInformationManager.Active.Options.Last().Title.Contains("quota IA"),
              "menu dans le camp et coût indiqué avant la sélection");
        MBInformationManager.Choose(null);Tick(4);
        Check(Moves()==0 && Api.Scene.Discussions==0,"fermer le menu ne lance rien");
        Api.Events.Send("lord_1_47");Tick(2);
        Choose("Gather");
        var came=Regulars().Where(a=>Nav(a).Orders>0).ToArray();
        Check(came.Length==2 && Moves()==2 && Api.Scene.Calls==calls && Api.Scene.Discussions==0,
              "faire signe à deux soldats après une réplique de Ver Gris, sans appel IA");
        Check(came.All(a=>Nav(a).Goal.DistanceSquared(m.MainAgent.Position)<6f) &&
            Nav(came[0]).Goal.DistanceSquared(Nav(came[1]).Goal)>4f,"deux destinations distinctes auprès du joueur");
        foreach(var a in came) Nav(a).Arrive();
        Tick(25);
        Choose("Dismiss");
        Check(came.All(a=>Nav(a).Orders==2),"retour des soldats invités");
        Company(); Tick(60);
        m.MainAgent.Position = new TaleWorlds.Library.Vec3(14f,0f,0f);
        Choose("Gather");
        Check(Moves()==2 && Regulars().Where(a=>Nav(a).Orders>0)
              .All(a=>Nav(a).Goal.DistanceSquared(m.MainAgent.Position)>3.5f*3.5f),
              "appel depuis la table, deux places au-delà des sièges");
        Company(2);Tick(60);
        Nav(Regulars()[0]).TargetPosition=new TaleWorlds.Engine.WorldPosition(m.Scene,
            new TaleWorlds.Library.Vec3(4,4,0));
        Regulars()[1].Flags=Agent.AIScriptedFrameFlags.NoAttack;
        Choose("Gather");
        Check(Nav(Regulars()[0]).Orders==0 && Nav(Regulars()[1]).Orders==1,
              "une destination existante est prioritaire, le drapeau sans attaque reste compatible");
        Company();Tick(60);Key(InputKey.F8);
        var delayed=MBInformationManager.Active;
        delayed.Yes(new List<InquiryElement> { delayed.Options.First() }); Tick(3);
        Check(Moves()==0,"attente de la fermeture réelle de la fenêtre");
        MBInformationManager.Active=null;Tick(2);
        Check(Moves()==2,"sélection conservée pendant la fermeture");
        Company(3);Tick(55);
        var closest=Regulars().OrderBy(a=>a.Position.DistanceSquared(m.MainAgent.Position)).First();
        Nav(closest).FailOrder=true;
        Choose("Gather");
        Check(Nav(closest).Orders==1 && Regulars().Count(a=>a.Flags!=Agent.AIScriptedFrameFlags.None)==2,
              "une erreur moteur de déplacement n’empêche pas les autres de venir");
        Company(1);Tick(55);Choose("Gather");
        Check(Moves()==1,"un seul soldat disponible, aucun double");
        Company();Tick(60);
        m.MainAgent.Position=new TaleWorlds.Library.Vec3(-80,0,0);
        Choose("Gather");
        Check(Moves()==0,"aucun soldat envoyé hors du camp");
        Company();Tick(60);
        Key(InputKey.F8);MBInformationManager.Choose("Talk");
        s.IsEnlisted=false;Tick(10);
        Check(Api.Scene.Discussions==0,"service revérifié après le clic");
        Company();Tick(60);Key(InputKey.F8);
        var old=MBInformationManager.Active;
        MBInformationManager.Active=null; End();
        old.Yes(new List<InquiryElement>{old.Options.Single(o=>o.Identifier.ToString()=="Talk")});Tick(10);
        Check(Api.Scene.Discussions==0,"ancien menu sans effet après sortie");
        Company();Tick(60);
        m.Scene.Wall=true;Choose("Gather");
        Check(Moves()==0,"aucun ordre à travers un obstacle");
        Company();Tick(60);
        var crew=Regulars();
        Check(Api.Scene.Discussions==0 && Api.Scene.Calls==calls,"aucune sollicitation IA implicite");
        Choose("Talk");
        Check(Api.Scene.Discussions==1 &&
            crew.Any(a=>"scene_agent_"+a.Index==Api.Scene.First) &&
            crew.Any(a=>"scene_agent_"+a.Index==Api.Scene.Second) && Api.Scene.First!=Api.Scene.Second,
            "une invitation explicite à deux soldats avec leurs identifiants de scène");
        Tick(180);Key(InputKey.F8);
        Check(Api.Scene.Discussions==1 && !MBInformationManager.Active.Options.Any(o=>o.Identifier.ToString()=="Talk") &&
              !crew.Where(a=>"scene_agent_"+a.Index==Api.Scene.First || "scene_agent_"+a.Index==Api.Scene.Second)
                    .Any(a=>Nav(a).Orders!=0),"invitation unique, les deux interlocuteurs restent disponibles pour AI Influence");
        MBInformationManager.Choose(null);
        Company(1);Tick(60);Choose("Talk");
        Check(Api.Scene.Discussions==1,"un soldat seul ne peut pas discuter avec lui-même");
        Company();Tick(60);Api.IsReady=false;Choose("Talk"); Api.IsReady=true;
        Check(Api.Scene.Discussions==1,"absence de l’API sans requête");
        Company();Tick(60);Api.Scene.Accepted=false;Choose("Talk");Tick(80);
        Check(Api.Scene.Discussions==2,"refus de l’API sans répétition");
        Api.Scene.Accepted=true;
        Company();Tick(60);Api.Scene.Throw=true;Choose("Talk");Tick(80);
        Check(Api.Scene.Discussions==3 && Api.Scene.Calls==calls && m.Spawns==9,
              "échec de l’API après transmission sans doublon ni perte du groupe");
        Api.Scene.Throw=false;
        Company();Tick(2600);
        Check(m.Agents.Skip(1).All(a=>Nav(a).Orders<=2) && Regulars().Any(a=>Nav(a).Orders==2) &&
              Api.Scene.Discussions==3,"trajets bloqués, au plus une seconde tentative par personne en 260 s sans appel IA");
        End();
    }
}
