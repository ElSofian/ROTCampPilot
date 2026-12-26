using System;
using System.Collections.Generic;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace RoTCampPilot
{
    // One exchange can be audible while two other pairs quietly react to
    // one another. Only the two lines a nearby player could hear reach the HUD.
    internal sealed class CampSocial
    {
        private sealed class Pair
        {
            internal CampGuest First, Second;
            internal bool LookA, LookB, Replied;
            internal ActionIndexCache ActA, ActB;
            internal bool PoseA, PoseB;
            internal float Reply, Until;
            internal string Answer;
        }
        private readonly Mission mission;
        private readonly List<Pair> pairs = new List<Pair>();
        private readonly HashSet<CampGuest> arrived = new HashSet<CampGuest>();
        private readonly HashSet<CampGuest> greeted = new HashSet<CampGuest>();
        private readonly Dictionary<CampGuest,float> restUntil=new Dictionary<CampGuest,float>();
        private readonly List<CampGuest> pool=new List<CampGuest>();
        private readonly int day;
        private int turn, snippets;
        private float next, audibleAt=8f;
        private bool disabled, logged;
        private static int visit;
        private readonly int offset;
        internal static bool Local = true;

        // Local atmosphere only. No campaign facts, names, fabricated promises
        // or player speech. Nothing goes into AI Influence or its memory.
        private static readonly string[,] Lines = {
            { "Si tu retrouves ma cuillère, je la veux bien.", "Ouvre ta main." },
            { "Tu prends quel côté pour dormir ?", "Celui où personne ne me marche dessus." },
            { "Ça fait trois jours que j’ai un caillou dans cette botte.", "Et tu comptes l’emmener jusqu’où ?" },
            { "C’est qui qui ronfle comme ça ?", "Lui. Et encore, là il dort sur le côté." },
            { "J’aurais dû garder un bout de pain.", "Tiens. Laisse-moi la croûte." },
            { "On joue les deux dernières ?", "T’as déjà dit ça tout à l’heure." },
            { "T’as de quoi recoudre ça ?", "Donne. À tous les coups tu vas te coudre la manche au pantalon." },
            { "J’ai encore de la poussière entre les dents.", "Moi j’ai plus les dents. Ça aide." },
            { "Ça manque d’ail.", "Goûte un peu avant d’en remettre." },
            { "Un peu plus et j’allais m’endormir debout.", "C’est ce que je me disais. T’as raté le meilleur de l’histoire." },
            { "Tu la tiens d’où, cette chanson ?", "Du dernier qui m’a demandé d’arrêter de la chanter." },
            { "Et là, il me dit qu’il sait nager.", "Avec tout ce fer sur le dos ?" },
            { "Ta lanière traîne.", "Oui, ben si je me baisse, je me relève plus." },
            { "Tu sens la fumée.", "J’ai changé de place trois fois. Elle me suit." },
            { "Tu vas finir ça ?", "Je pose le bol deux secondes et tu rôdes déjà." },
            { "J’ai plus un sou.", "Ah. Donc c’est à moi de payer, c’est ça ?" },
            { "Fais voir ta paume.", "Ça va mieux. J’ai enroulé du cuir autour du manche." },
            { "T’avais pas dit qu’on allait se coucher tôt ?", "C’est toi qui m’as demandé de raconter la suite." },
            { "Tu peux garder ma place un instant ?", "Laisse ton sac là, je bouge pas." },
            { "T’as vu où j’ai posé ma ceinture ?", "Sur ton épaule. L’autre." },
            { "J’ai pas entendu la fin.", "Il est rentré chez lui. J’ai pas dit que c’était une bonne histoire." },
            { "Il en reste un fond.", "Verse. Doucement, y a du sable au fond." },
            { "Là, en tirant dessus, ça tient.", "Bouge pas. Je vais refaire le nœud." }
        };

        internal CampSocial(Mission mission,int day)
        {
            this.mission=mission;
            this.day=day;
            turn=day%8;
            offset=(day%Lines.GetLength(0)*7+visit++*3)%Lines.GetLength(0);
        }

        internal void Arrived(CampGuest who) => arrived.Add(who);
        internal bool Includes(CampGuest who) => pairs.Exists(p=>p.First==who || p.Second==who);
        internal bool Speaking(CampGuest who) =>
            pairs.Exists(p=>p.Answer!=null && (p.First==who || p.Second==who));

        private static bool Look(Agent a, Agent b)
        {
            if (a.GetLookAgent()!=null) return false;
            a.SetLookAgent(b);
            return true;
        }

        // Brief, reversible changes of stance on the upper-body channel.
        // Leave the native seat animation, locomotion and any other clip alone.
        private bool Pose(CampGuest g, out ActionIndexCache action)
        {
            action=ActionIndexCache.act_none;
            var a=g.Agent;
            if (a.IsUsingGameObject || a.IsSitting() || a.GetCurrentAction(1)!=ActionIndexCache.act_none ||
                !a.ActionSet.IsValid) return false;
            if (arrived.Remove(g) && greeted.Add(g))
                action=(a.Index%2==0) ? ActionIndexCache.act_greeting_front_1 : ActionIndexCache.act_greeting_front_3;
            else switch ((turn+a.Index+day)%4)
            {
                case 0: action=ActionIndexCache.act_conversation_hip_loop; break;
                case 1: action=ActionIndexCache.act_conversation_closed_loop; break;
                case 2: action=ActionIndexCache.act_conversation_warrior_loop; break;
                default: action=ActionIndexCache.act_conversation_normal_loop; break;
            }
            if (action==ActionIndexCache.act_none || MBActionSet.GetAnimationIndexOfAction(a.ActionSet,action)<0)
                return false;
            return a.SetActionChannel(1,action);
        }

        private static void Restore(Agent a,Agent b,bool look,bool pose,ActionIndexCache action)
        {
            try
            {
                if (!a.IsActive()) return;
                if (pose && a.GetCurrentAction(1)==action)
                    a.SetActionChannel(1,ActionIndexCache.act_none);
                if (look && a.GetLookAgent()==b) a.ResetLookAgent();
            }
            catch(Exception e) { Journal.Error("PAIR_release",e); }
        }
        private void End(int i)
        {
            var p=pairs[i];
            pairs.RemoveAt(i);
            Restore(p.First.Agent,p.Second.Agent,p.LookA,p.PoseA,p.ActA);
            Restore(p.Second.Agent,p.First.Agent,p.LookB,p.PoseB,p.ActB);
        }
        internal void Release(CampGuest who)
        {
            for(int i=pairs.Count-1;i>=0;i--)
                if(pairs[i].First==who || pairs[i].Second==who) End(i);
        }
        internal void Pause()
        {
            for(int i=pairs.Count-1;i>=0;i--) End(i);
        }

        private bool Clear(Agent a,Agent b)
        {
            Vec3 lift=new Vec3(0,0,1.3f);
            return !mission.Scene.RayCastForClosestEntityOrTerrainFixedPhysics(
                a.Position+lift,b.Position+lift,out _,.06f);
        }
        internal bool Nearby(Agent a,Agent b)
        {
            var player=mission.MainAgent;
            return player.Position.DistanceSquared(a.Position)<64f && player.Position.DistanceSquared(b.Position)<64f &&
                Clear(player,a) && Clear(player,b);
        }
        private static bool InFront(Agent a,Agent b)
        {
            var direction=a.LookDirection;
            float x=b.Position.x-a.Position.x, y=b.Position.y-a.Position.y;
            float dot=x*direction.x+y*direction.y;
            return dot>=0 || dot*dot<.09f*(x*x+y*y);
        }
        private static void Say(Agent a,string sentence)
        {
            string name=string.IsNullOrWhiteSpace(a.Name) ? "Un soldat" : a.Name;
            InformationManager.DisplayMessage(new InformationMessage(name+"  « "+sentence+" »"));
        }

        private void Start(List<CampGuest> guests,Func<CampGuest,bool> ready,float now,bool local)
        {
            if (pairs.Count>=3 || guests.Count<2 || now<next) return;
            next=now+1.6f;
            pool.Clear();
            foreach (var who in guests)
                if (!Includes(who) && ready(who) && who.Agent.GetLookAgent()==null &&
                    (arrived.Contains(who) || !restUntil.TryGetValue(who,out float until) || now>=until))
                    pool.Add(who);
            CampGuest first=null,second=null;
            float best=float.MaxValue;
            bool say=local && Local && now>=audibleAt && snippets<3;
            for (int i=0;i<pool.Count;i++)
            {
                var a=pool[(i+turn)%pool.Count];
                foreach(var b in pool)
                {
                    if (b==a) continue;
                    float dist=a.Agent.Position.DistanceSquared(b.Agent.Position);
                    if (dist<.36f || dist>3.4f*3.4f ||
                        !InFront(a.Agent,b.Agent) || !InFront(b.Agent,a.Agent)) continue;
                    float score=dist-(arrived.Contains(a) ? 12f : 0f);
                    if (say && Nearby(a.Agent,b.Agent)) score-=20f;
                    if (score>=best || !Clear(a.Agent,b.Agent)) continue;
                    first=a; second=b; best=score;
                }
            }
            turn++;
            if (first==null) return;
            var p=new Pair{First=first,Second=second,Reply=now+3.3f,Until=now+6.6f+turn%3};
            pairs.Add(p);
            var x=first.Agent;
            var y=second.Agent;
            restUntil[first]=p.Until+4f+(turn+x.Index)%9;
            restUntil[second]=p.Until+6f+(turn+y.Index*3)%10;
            p.LookA=Look(x,y);
            p.LookB=Look(y,x);
            p.PoseA=Pose(first,out p.ActA);
            bool audible=say && Nearby(x,y);
            if (!logged || audible)
            {
                Journal.Write($"PAIR a={x.Index} b={y.Index} gesture={p.PoseA}");
                logged=true;
            }
            if (audible)
            {
                int row=(offset+snippets*5)%Lines.GetLength(0);
                Say(x,Lines[row,0]);
                p.Answer=Lines[row,1];
                snippets++;
                audibleAt=now+44f+(turn%13);
            }
            next=now+2.6f+turn%3*.45f;
        }

        internal void Step(List<CampGuest> guests,Func<CampGuest,bool> ready,float now,bool local)
        {
            if (disabled) return;
            try
            {
                for (int i=pairs.Count-1;i>=0;--i)
                {
                    var p=pairs[i];
                    var a=p.First.Agent;
                    var b=p.Second.Agent;
                    if (now>=p.Until || !ready(p.First) || !ready(p.Second) ||
                        (p.LookA && a.GetLookAgent()!=b) || (p.LookB && b.GetLookAgent()!=a) ||
                        a.Position.DistanceSquared(b.Position)>13f)
                    {
                        End(i);
                        continue;
                    }
                    if (p.Replied || now<p.Reply) continue;
                    p.Replied=true;
                    if (p.PoseA && a.GetCurrentAction(1)==p.ActA)
                        p.PoseA=!a.SetActionChannel(1,ActionIndexCache.act_none);
                    p.PoseB=Pose(p.Second,out p.ActB);
                    if (p.Answer!=null && local && Local && Nearby(a,b)) Say(b,p.Answer);
                }
                Start(guests,ready,now,local);
            }
            catch(Exception e)
            {
                disabled=true;
                Pause();
                Journal.Error("PAIR_stop",e);
            }
        }
    }
}
