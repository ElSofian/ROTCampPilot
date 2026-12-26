using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using TaleWorlds.MountAndBlade;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Engine;
using RoTCampPilot;
using Api=AIInfluence.Modding.AIInfluenceApi;

partial class Run
{
    static bool Facing(Agent a,Agent b)
    {
        var dir=CampLayout.Toward(a.Position,b.Position);
        var body=a.GetMovementDirection();
        return body.x*dir.x+body.y*dir.y>=.929f;
    }
    static void FacingTests()
    {
        Company(2,0,6);Tick(55);
        var a=Regulars().First();
        var b=Regulars().Last();
        a.Facing=CampLayout.Toward(b.Position,a.Position);
        b.Facing=a.Facing;
        Tick(26);
        Check(a.Turns>=3 && Facing(a,b) && Facing(b,a),"orientation reprise si un corps tourne en plein échange");
        // Exercise the meeting logic in isolation. Head forward, body backwards.
        Company(0);Tick(34);
        var layout=new CampLayout(m,m.MissionObjects[0],13);
        var social=new CampSocial(m,13,new CampGrounds(m,layout,13));
        var visitor=CampGuest.Spawn(m,Ranker(),null,1,new Vec3(3,-1,0),new Vec2(0,1));
        var host=CampGuest.Spawn(m,Ranker(),null,2,new Vec3(3,1,0),new Vec2(0,-1));
        var both=new List<CampGuest>{visitor,host};
        a=visitor.Agent; b=host.Agent;
        a.Facing=new Vec2(0,-1);
        b.Facing=new Vec2(0,1);
        InformationManager.Messages.Clear();
        social.Arrived(visitor,host,10f);
        social.Step(both,g=>true,g=>true,10f);
        Check(a.Turns==1 && b.Turns==1 && LinesHeard()==0 && a.Look==null && b.Look==null,
            "le regard seul ne déclenche pas la première phrase");
        for (int i=1;i<=8;i++) social.Step(both,g=>true,g=>true,10f+i*.45f);
        Check(Facing(a,b) && Facing(b,a) && a.Look==b && b.Look==a && LinesHeard()==1,
            "après visite, les deux corps se tournent avant de se parler");
        social.Release(visitor);
        a.Position=new Vec3(9,-1,0);
        social.Step(both,g=>true,g=>false,22f);
        a.Position=new Vec3(3,-1,0);
        a.Facing=new Vec2(0,-1);
        b.Facing=new Vec2(-1,0);
        social.Arrived(visitor,null,56f);
        for (int i=0;i<8;i++) social.Step(both,g=>true,g=>false,56f+i*.45f);
        Check(Facing(a,b) && Facing(b,a) && a.Look==b && b.Look==a && LinesHeard()==2,
            "au retour, un soldat dos à son camarade retrouve le face-à-face");
        social.Pause();
        social.ObservedStop(host,Station.Horses,60f);
        Check(social.HasReport(host,72f) && !social.HasReport(visitor,72f) && !social.HasReport(host,161f),
            "activité liée au bon soldat, même pour deux hommes du même type, puis oubliée");
        a.IgnoreTurns=true;
        a.Facing=new Vec2(0,-1);
        social.Arrived(visitor,host,100f);
        for (int i=0;i<20;i++) social.Step(both,g=>true,g=>true,100f+i*.45f);
        Check(LinesHeard()==2 && a.Look==null && b.Look==null,
            "si le moteur refuse la rotation, aucune fausse discussion");
        social.Pause();
        int old=a.Turns;
        a.Sitting=true;
        CampSocial.Face(a,b.Position);
        a.Sitting=false;
        a.IsLookDirectionLocked=true;
        CampSocial.Face(a,b.Position);
        Check(a.Turns==old,"assis ou regard verrouillé, aucune rotation forcée");
    }

    static void TablePriority()
    {
        Company(); Tick(180);
        var leader=m.Agents[1];
        var nav=Nav(leader);
        Check(nav.Orders==1 && nav.TargetPosition.IsValid && !leader.Sitting,"ronde lancée sans interaction du joueur");
        var atTable=new WorldPosition(m.Scene,new Vec3(14,0,0));
        nav.Active=new SocialBehaviorGroup();
        nav.TargetPosition=atTable;
        leader.Look=m.MainAgent;
        Tick(1200);
        Check(nav.Orders==1 && nav.Cancels==0 && nav.TargetPosition.AsVec2.x==14 &&
            leader.Look==m.MainAgent,"table en cours de ronde, aucune reprise de la main pendant deux minutes");
        End();
        Check(nav.Cancels==0,"sortie du camp, destination externe préservée");
        Company(); Tick(180);
        leader=m.Agents[1];
        nav=Nav(leader);
        MBInformationManager.Active=new MultiSelectionInquiryData("table","",new List<InquiryElement>(),
            true,1,1,"","",x=>{},x=>{});
        Tick(12);
        Check(!nav.TargetPosition.IsValid && nav.Cancels==1,"ouverture de la table, seule la ronde du pilote est libérée");
        nav.Active=new SocialBehaviorGroup();
        nav.TargetPosition=atTable;
        MBInformationManager.Active=null;Tick(400);
        Check(nav.Orders==1 && nav.Cancels==1 && nav.TargetPosition.IsValid,"appel à la table prioritaire après validation");
        Company(); Tick(180);
        nav=Nav(m.Agents[1]);
        nav.TargetPosition=atTable; Tick(215);
        Check(nav.Orders==1 && nav.Cancels==0 && nav.TargetPosition.AsVec2.x==14,
            "changement de destination même sans groupe social, aucune annulation");
        Company(); Tick(180);
        nav=Nav(m.Agents[1]);
        Campaign.Current.ConversationManager.IsConversationInProgress=true;
        Tick(120);
        Check(nav.Cancels==1 && nav.Orders==1,"conversation du joueur interrompt la ronde");
        Campaign.Current.ConversationManager.IsConversationInProgress=false;
        Company(6);
        leader=new Agent{Team=m.PlayerTeam,Character=s.EnlistedHero.CharacterObject,Position=new Vec3(1,5,0)};
        m.Agents.Add(leader);Tick(600);
        Check(!leader.Idle && Nav(leader)==null && leader.Look==null && leader.Turns==0,
            "chef fourni par le jeu, aucune ronde imposée");
    }

    static Agent Mount(float x,float y)
    {
        var horse=new Agent{IsHuman=false,IsMount=true,Index=m.Agents.Count,Position=new Vec3(x,y,0)};
        m.Agents.Add(horse);
        return horse;
    }
    static void Prop(string prefab,float x,float y,bool hidden=false) => m.Scene.Props.Add(
        new WeakGameEntity{ IsValid=true, Prefab=prefab, GlobalPosition=new Vec3(x,y,0),Hidden=hidden });

    static void LandmarkTests()
    {
        Company(1);Tick(55);
        Prop("camp_brazier_a",16,1);
        Prop("tent_a",73,0);
        Prop("invisible_tent_a",0,6);
        Prop("camp_fire_off",0,7);
        Prop("campfire_d",0,8,true);
        Prop("cart_wheel",0,9);
        var mounted=Mount(0,12);mounted.RiderAgent=m.MainAgent;
        var moving=Mount(0,-7);moving.MovementVelocity=new Vec2(1,0);
        var layout=new CampLayout(m,m.MissionObjects.First(),3);
        var grounds=new CampGrounds(m,layout,3);
        grounds.Scan();grounds.Scan();
        Check(grounds.Around(new Vec3(16,1,0))==Station.Fire && grounds.Around(new Vec3(73,0,0))==Station.Watch &&
            grounds.Around(new Vec3(0,7,0))==Station.Watch && grounds.Around(moving.Position)==Station.Watch &&
            grounds.Around(mounted.Position)==Station.Watch,"seuls les objets proches, visibles et les montures disponibles sont retenus");
        m.Scene.Wall=true;
        Check(!grounds.Find(Regulars().Single(),10f,null,out _,out _,out _),"aucune ronde à travers une paroi");
        Company(4);m.Scene.FailScan=true;Tick(290);
        Check(m.Scene.Scans==1 && Moves()>0 && Nav(m.Agents[1]).Orders>0,"lecture du terrain refusée, marche et visites conservées");
        Company(1);Tick(65);
        var alone=Regulars().Single();
        Nav(m.Agents[1]).Active=new SocialBehaviorGroup();
        Tick(245);
        Check(Nav(alone).Orders==1,"un seul homme libre, il part aussi sans partenaire");
        var first=Nav(alone).Orders;
        Tick(680);
        Check(Nav(alone).Orders==first,"temps de repos après un chemin bloqué");
        Tick(900);
        Check(Nav(alone).Orders>first,"le soldat bloqué peut repartir au cours de la même halte");
    }

    // A compact synthetic F10 scene in the order observed in the game log.
    // Forward travel, last-step velocity and body rotation are separate.
    // No collision solver, real assets, game AI or hosted inference here.
    static void FifteenMinutes(bool follow)
    {
        Company(8,0,12,follow?31:37);
        Mount(8,-13);Mount(10,-13);
        LogSeat(5,-4);LogSeat(5,4);
        Prop("camp_tent_a",-7,7);
        Prop("brazier_a",2,12);
        Prop("camp_fire",7,0);
        Prop("cooking_pot_stand",-6,0);
        Prop("wagon_a",-11,-6);
        Prop("fire_basket",-3,-10);
        var log=Path.Combine(Path.GetTempPath(),"RoTCampPilot.log");
        int before=File.ReadLines(log).Count();
        int calls=Api.Scene.Discussions, approach=Api.Scene.Calls;
        var due=new Dictionary<Agent,int>();
        int early=0,late=0;
        InformationManager.Messages.Clear();
        Tick(64);
        var leader=m.Agents[3];
        var actors=m.Agents.Skip(3).ToArray();
        for (int tick=0;tick<9000;tick++)
        {
            if (follow && tick%10==0)
            {
                var off=CampLayout.Toward(leader.Position,new Vec3(-2,-3,0));
                m.MainAgent.Position=CampLayout.Offset(leader.Position,off,3.2f);
            }
            Tick(1);
            foreach (var a in actors)
            {
                var nav=Nav(a);
                a.MovementVelocity=default;
                if (nav.TargetUsableMachine!=null)
                {
                    if (!due.ContainsKey(a)) due.Add(a,tick+26);
                    if (tick>=due[a]) { nav.Sit();due.Remove(a); }
                    continue;
                }
                if (!nav.TargetPosition.IsValid) continue;
                float d=(float)Math.Sqrt(Safety.Planar2(nav.Goal,a.Position));
                if (d<.01f) continue;
                var dir=CampLayout.Toward(a.Position,nav.Goal);
                a.Position=CampLayout.Offset(a.Position,dir,Math.Min(.145f,d));
                a.Facing=dir;
                a.LookDirection=new Vec3(dir.x,dir.y,0);
                if (d>.58f) a.MovementVelocity=dir;
            }
            if (tick==2999) early=LinesHeard();
            if (tick==5999) late=LinesHeard();
        }
        var trace=File.ReadLines(log).Skip(before).ToArray();
        int Count(string part)=>trace.Count(t=>t.Contains(part));
        int rounds=Count("ROUND_STOP "), heard=Count("officer=True");
        int cares=Count("DUTY_HERE ");
        var duty=trace.Where(x=>x.Contains("DUTY_HERE ")).ToArray();
        var types=duty.Select(x=>x.Split("place=")[1]).Distinct().OrderBy(x=>x);
        Console.WriteLine($"SIM 900s follow={follow} inspections={rounds} heard={heard} stops={cares} lines={early}+{late-early}+{LinesHeard()-late} places={string.Join(",",types)}");
        Check(Count("ERROR ")==0 && Count("CAMP_FIN ")==0 && m.Scene.Scans==1,"quinze minutes sans arrêt ni nouvelle collecte du décor");
        Check(rounds>=3 && heard>=1 && heard<=rounds && leader.Turns>0,"le chef se déplace, se tourne, échange à portée de voix");
        Check(early>2 && late>early && LinesHeard()>late && LinesHeard()<115,"des paroles dans chaque tiers de soirée, sans flux continu");
        Check(Regulars().Count(x=>x.Sitting)==4 && Regulars().Where(x=>x.Sitting).All(x=>x.Turns==0),
            "quatre sièges, leur animation garde la priorité");
        Check(Regulars().Where(x=>!x.Sitting).All(x=>duty.Any(line=>line.Contains("index="+x.Index+" "))),
            "chaque soldat debout a une occupation hors des conversations");
        var seen=new HashSet<string>();
        bool valid=true;
        foreach (var line in trace)
        {
            if (line.Contains("DUTY_HERE ")) seen.Add(line.Split("DUTY_HERE ")[1]);
            if (line.Contains("ROUND_REPORT ") && !seen.Contains(line.Split("ROUND_REPORT ")[1])) valid=false;
        }
        Console.WriteLine("Reports " + Count("ROUND_REPORT ")+ " valid " + valid);
        Check(valid && Count("ROUND_REPORT ")>0,"seuls les hommes arrivés au poste correspondant en parlent au chef");
        Check(types.Contains("Horses") && types.Contains("Fire") && types.Contains("Tent") &&
            types.Contains("Meal"),"la relève utilise différents points d’intérêt");
        Check(m.Agents[1].RiderAgent==null && m.Agents[1].Look==null && m.Agents[2].RiderAgent==null &&
            m.Agents[2].Look==null && Api.Scene.Calls==approach && Api.Scene.Discussions==calls,
            "montures laissées en place et zéro demande de génération");
        End();
        Check(actors.All(x=>x.Action==ActionIndexCache.act_none && x.Look==null),"fin de halte sans geste ni regard résiduel");
    }
    static void RoundsTests()
    {
        int ai=Api.Scene.Discussions, calls=Api.Scene.Calls;
        FacingTests();
        TablePriority();
        LandmarkTests();
        FifteenMinutes(false);
        FifteenMinutes(true);
        Check(Api.Scene.Discussions==ai && Api.Scene.Calls==calls,"aucun appel IA sur l’ensemble des nouvelles situations");
        End();
    }
}
