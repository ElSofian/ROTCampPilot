using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using SandBox.Objects.AnimationPoints;
using SandBox.Objects.Usables;
using TaleWorlds.MountAndBlade;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Engine;
using TaleWorlds.CampaignSystem;
using TaleWorlds.InputSystem;
using RoTCampPilot;
using Api=AIInfluence.Modding.AIInfluenceApi;

partial class Run
{
    static Chair LogSeat(float x,float y, bool table=false,int size=6)
    {
        var seat=new Chair { ChairType=Chair.SittableType.Log,
            GameEntity=new WeakGameEntity {IsValid=true, GlobalPosition=new Vec3(x,y,.2f)} };
        for(int i=0;i<size;i++)
            seat.StandingPoints.Add(new ChairUsePoint{NearTable=table,GameEntity=new WeakGameEntity {
                IsValid=true,GlobalPosition=new Vec3(x,y+.7f*(i-size/2),.2f)}});
        m.MissionObjects.Add(seat);
        return seat;
    }

    static int LinesHeard()=>InformationManager.Messages.Count(x=>x.Contains("« "));
    static int Traces(string key) => File.ReadLines(Path.Combine(Path.GetTempPath(),"RoTCampPilot.log"))
        .Count(x=>x.Contains(key));

    static void NearSoldiers()
    {
        Company(2,0,6);Tick(55);
        var a=Regulars().First().Position;
        m.MainAgent.Position=new Vec3(a.x-2f,a.y-1f,a.z);
    }

    static void EveningLifeTests()
    {
        int calls=Api.Scene.Discussions;
        Company();
        var left=LogSeat(6,-4);
        var right=LogSeat(6,4);
        Tick(61);
        Check(Regulars().Length==8 && Regulars().All(x=>x.Idle) && m.Agents[1].Idle,
            "repos activé pour les huit soldats et le commandant créé par le pilote");
        Check(Regulars().All(x=>x.Position.DistanceSquared(left.GameEntity.GlobalPosition)>4f &&
            x.Position.DistanceSquared(right.GameEntity.GlobalPosition)>4f),"aucune apparition sur le bois");
        Check(Regulars().Sum(x=>Nav(x).SeatOrders)==1,"premier banc réservé dès l’installation");
        Tick(38);
        Check(Regulars().Count(x=>Nav(x).SeatOrders==1)==2 &&
            left.StandingPoints.Count(y=>y.MovingAgent!=null)==1 &&
            right.StandingPoints.Count(y=>y.MovingAgent!=null)==1,"un trajet à la fois par banc");
        var first=Regulars().First(x=>Nav(x).SeatOrders>0);
        first.Position=left.GameEntity.GlobalPosition;
        Tick(20);
        Check(!first.Sitting && Traces("BENCH_SAT")==0,"arriver près du banc ne prouve rien");
        Nav(first).Sit();
        Tick(10);
        Check(Traces("BENCH_SAT")==1,"assise vérifiée par le point d’usage et le moteur");
        int old=Nav(first).Orders;
        Tick(200);
        Check(first.Sitting && Nav(first).Orders==old && Nav(first).SeatOrders==1,
            "aucune diversion du soldat déjà assis");
        Check(Regulars().Any(x=>Nav(x).Cancels>0 && Nav(x).SeatOrders==1 && !x.Sitting),
            "abandon d’un banc inaccessible après le délai");
        Company();
        var reserved=LogSeat(13.7f,.5f);
        var officers=LogSeat(6,-4,true);
        var full=LogSeat(-4,1);
        var busy=LogSeat(4,3);
        var broken=LogSeat(-3,-6);
        broken.IsDisabledForAI=true;
        foreach(var point in full.StandingPoints) point.UserAgent=m.MainAgent;
        foreach(var point in busy.StandingPoints) point.MovingAgent=m.MainAgent;
        Tick(320);
        Check(Regulars().All(x=>Nav(x).SeatOrders==0) && full.StandingPoints.All(p=>p.UserAgent==m.MainAgent)
            && busy.StandingPoints.All(p=>p.MovingAgent==m.MainAgent) && reserved.StandingPoints.Concat(officers.StandingPoints)
            .All(p=>p.MovingAgent==null),"table, sièges réservés, occupés et désactivés préservés");
        Company(4);LogSeat(4,3);Tick(60);
        var app=Regulars().Single(x=>Nav(x).SeatOrders>0);
        var other=new object();
        Nav(app).TargetUsableMachine=other;
        Tick(280);
        Check(Nav(app).TargetUsableMachine==other && Nav(app).Cancels==0,"nouveau siège choisi par le jeu conservé");
        Company(6);LogSeat(6,4).Fail=true;Tick(180);
        Check(Moves()>0 && Regulars().Sum(x=>Nav(x).SeatOrders)==1 && Traces("ERROR BENCH_go")>0,
            "panne sur un banc isolée, échanges et déplacements toujours actifs");
        Company(); Tick(120);
        var walker=Regulars().Single(x=>Nav(x).Orders==1);
        walker.Position=Nav(walker).Goal; // reached, but simulated flags have not been released
        Tick(8);
        Check(Nav(walker).Cancels==1 && walker.Flags==Agent.AIScriptedFrameFlags.None,
            "arrivée avec drapeau de marche résiduel, seul l’ordre local est libéré");
        Tick(182);
        Check(Nav(walker).Orders>=2 && Regulars().Count(x=>Nav(x).Orders>0)>=2,
            "retour après visite et autre départ en parallèle");
        Company();Tick(120);
        walker=Regulars().Single(x=>Nav(x).Orders==1);
        walker.Position=Nav(walker).Goal;
        Nav(walker).TargetPosition=new WorldPosition(m.Scene,new Vec3(38,1,1));
        Tick(240);
        Check(Nav(walker).Cancels==0 && Nav(walker).Orders==1 && Nav(walker).TargetPosition.AsVec2.x==38,
              "une destination modifiée par un autre système reste prioritaire");
        Company(2,0,6);Tick(56);
        var cast=Regulars();
        Check(cast.Length==2 && cast[0].Look==cast[1] && cast[1].Look==cast[0] &&
            cast.Sum(x=>x.Poses)>0,"regards réciproques et changement de posture");
        var performer=cast.First(x=>x.Poses>0);
        performer.Action=ActionIndexCache.Foreign;
        performer.Look=m.MainAgent;
        Tick(30);
        Check(performer.Look==m.MainAgent && performer.Action==ActionIndexCache.Foreign,
            "animation et regard remplacés par un autre mod conservés");
        Company(2,0,6);
        m.DuringSpawn=x=>x.LookDirection=new Vec3(-x.LookDirection.x,-x.LookDirection.y,0);
        Tick(135);
        Check(Regulars().All(x=>x.Poses==0 && x.Look==null),"pas de discussion dos à dos");
        Company(2,0,6);m.DuringSpawn=x=>x.ActionSet.Missing=true;Tick(60);
        Check(Regulars().All(x=>x.Poses==0) && Regulars().All(x=>x.Look!=null),
            "animation indisponible, repli sur le regard");
        Campaign.Current.ConversationManager.IsConversationInProgress=true;Tick(15);
        Check(Regulars().All(x=>x.Look==null),"priorité à la conversation du joueur");
        Campaign.Current.ConversationManager.IsConversationInProgress=false;
        Company(2,0,6);Tick(56);
        Api.Events.Send("scene_agent_4",false,false,"SceneCircle"); Tick(12);
        Check(Regulars().All(x=>x.Look==null && x.Action==ActionIndexCache.act_none),
            "réplique de scène reçue, les gestes du pilote s’effacent");
        NearSoldiers(); InformationManager.Messages.Clear();
        for (int n=0;n<260 && LinesHeard()==0;n++) Tick(1);
        Check(LinesHeard()==1,"première réplique à portée du joueur");
        m.MainAgent.Position=new Vec3(-12,0,0);Tick(55);
        Check(LinesHeard()==1,"le joueur a quitté le groupe avant la réponse");
        NearSoldiers(); InformationManager.Messages.Clear();Tick(240);
        int spoken=LinesHeard();
        Check(spoken>=2 && spoken<=3 && Api.Scene.Discussions==calls,"deux ou trois lignes à portée, sans IA");
        Choose("Local");Tick(800);
        Check(LinesHeard()==spoken,"bribes masquées pour la session");
        Choose("Local");End();
        Company(2,0,6);Tick(55);InformationManager.Messages.Clear();
        m.MainAgent.Position=new Vec3(-12,0,0);Tick(400);
        Check(LinesHeard()==0,"aucune bribe depuis l’autre bout du camp");
        NearSoldiers();InformationManager.Messages.Clear();
        m.Scene.Wall=true;Tick(280);
        Check(LinesHeard()==0,"aucun échange local à travers un obstacle");
        NearSoldiers();
        Check(Api.Scene.Discussions==calls,"aucune discussion IA par défaut");
        Choose("Automatic");Tick(420);Key(InputKey.F8);
        Check(Api.Scene.Discussions==calls+1 && !MBInformationManager.Active.Options.Any(
            x=>x.Identifier.ToString()=="Talk"),"une seule invitation IA automatique partagée avec le menu");
        MBInformationManager.Choose(null);
        Company(2,0,6);Tick(55);Choose("Talk");Tick(300);
        Check(Api.Scene.Discussions==calls+2,"demande manuelle antérieure, pas de double génération");
        NearSoldiers();Api.Scene.Accepted=false;Tick(880);Api.Scene.Accepted=true;
        Check(Api.Scene.Discussions==calls+3,"refus de la discussion spontanée, aucune nouvelle tentative");
        NearSoldiers();m.Scene.Wall=true;Tick(250);
        Check(Api.Scene.Discussions==calls+3,"pas de discussion IA spontanée hors de vue");
        Choose("Automatic");
        CampLife.ResetAmbience();
        Company(8,0,10,37);LogSeat(6,-4);LogSeat(6,4);Tick(55);
        var invitedVisitor=Regulars().First(x=>Nav(x).SeatOrders>0);
        Nav(invitedVisitor).Active=new SocialBehaviorGroup();
        Tick(280);
        Check(Nav(invitedVisitor).Cancels==0,"aucune annulation du trajet repris par le groupe social");
        LongEvening();
        RoundsTests();
        End();
    }

    static void LongEvening()
    {
        // About eleven minutes of mission time. Walkers are reported at their
        // goals after three seconds. The terrain and game AI are not simulated.
        Company(8,0,10,37);
        var left=LogSeat(5,-4);
        var right=LogSeat(5,4);
        int start=Traces("WALK_BEGIN kind=Visit"), back=Traces("WALK_BEGIN kind=Home");
        int calls=Api.Scene.Discussions;
        InformationManager.Messages.Clear();
        var due=new Dictionary<Agent,int>();
        for(int tick=0;tick<6720;tick++)
        {
            Tick(1);
            foreach(var a in m.Agents.Skip(1))
            {
                if (Nav(a).TargetUsableMachine==null && !Nav(a).TargetPosition.IsValid) continue;
                if (!due.ContainsKey(a)) due.Add(a,tick+30);
                if (tick<due[a]) continue;
                if (Nav(a).TargetUsableMachine!=null) Nav(a).Sit();
                else a.Position=Nav(a).Goal;
                due.Remove(a);
            }
        }
        int visits=Traces("WALK_BEGIN kind=Visit")-start;
        int returns=Traces("WALK_BEGIN kind=Home")-back;
        int seated=Regulars().Count(x=>x.Sitting);
        Console.WriteLine($"SIM 672s seats={seated} visits={visits} returns={returns} lines={LinesHeard()}");
        Check(visits>=10 && visits<=34 && returns>=visits-2,"les visites et les retours se poursuivent sans incessants allers-retours");
        Check(seated==4 && left.StandingPoints.Count(x=>x.HasUser)==2 &&
            right.StandingPoints.Count(x=>x.HasUser)==2,"deux personnes par banc, des places encore libres");
        Check(Regulars().All(x=>Nav(x).SeatOrders<=1) && Nav(m.Agents[1]).Orders>=5 &&
            Nav(m.Agents[1]).SeatOrders==0 && m.Agents[1].Idle,"rondes du commandant sans empiéter sur les bancs");
        Check(Api.Scene.Discussions==calls && LinesHeard()>6 && LinesHeard()<90 && Regulars().Sum(x=>x.Poses)>10,
            "gestes et échanges sur la durée, zéro génération");
        var people=Regulars();
        End();
        Check(people.All(x=>x.Look==null && x.Action==ActionIndexCache.act_none),
            "regards et animations du pilote libérés à la fermeture");
    }
}
