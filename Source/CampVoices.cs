using System;
using System.Collections.Generic;

namespace RoTCampPilot
{
    // One small deck per situation. Draw without replacement. A request
    // for a conversation never implies an AI call or a campaign fact.
    internal sealed class CampVoices
    {
        private static readonly string[][] Rest = {
            new[]{ "Si tu retrouves ma cuillère, je la veux bien.", "Ouvre ta main." },
            new[]{ "Tu prends quel côté pour dormir ?", "Celui où personne ne me marche dessus." },
            new[]{ "Ça fait trois jours que j’ai un caillou dans cette botte.", "Et tu comptes l’emmener jusqu’où ?" },
            new[]{ "C’est qui qui ronfle comme ça ?", "Lui. Et encore, là il dort sur le côté." },
            new[]{ "J’aurais dû garder un bout de pain.", "Tiens. Laisse-moi la croûte." },
            new[]{ "On joue les deux dernières ?", "T’as déjà dit ça tout à l’heure." },
            new[]{ "T’as de quoi recoudre ça ?", "Donne. À tous les coups tu vas te coudre la manche au pantalon." },
            new[]{ "J’ai encore de la poussière entre les dents.", "Moi j’ai plus les dents. Ça aide." },
            new[]{ "Ça manque d’ail.", "Goûte un peu avant d’en remettre." },
            new[]{ "Un peu plus et j’allais m’endormir debout.", "C’est ce que je me disais. T’as raté le meilleur de l’histoire." },
            new[]{ "Tu la tiens d’où, cette chanson ?", "Du dernier qui m’a demandé d’arrêter de la chanter." },
            new[]{ "Et là, il me dit qu’il sait nager.", "Avec tout ce fer sur le dos ?" },
            new[]{ "Ta lanière traîne.", "Oui, ben si je me baisse, je me relève plus." },
            new[]{ "Tu sens la fumée.", "J’ai changé de place trois fois. Elle me suit." },
            new[]{ "Tu vas finir ça ?", "Je pose le bol deux secondes et tu rôdes déjà." },
            new[]{ "J’ai plus un sou.", "Ah. Donc c’est à moi de payer, c’est ça ?" },
            new[]{ "Fais voir ta paume.", "Ça va mieux. J’ai enroulé du cuir autour du manche." },
            new[]{ "T’avais pas dit qu’on allait se coucher tôt ?", "C’est toi qui m’as demandé de raconter la suite." },
            new[]{ "Tu peux garder ma place un instant ?", "Laisse ton sac là, je bouge pas." },
            new[]{ "T’as vu où j’ai posé ma ceinture ?", "Sur ton épaule. L’autre." },
            new[]{ "J’ai pas entendu la fin.", "Il est rentré chez lui. J’ai pas dit que c’était une bonne histoire." },
            new[]{ "Il en reste un fond.", "Verse. Doucement, y a du sable au fond." },
            new[]{ "Là, en tirant dessus, ça tient.", "Bouge pas. Je vais refaire le nœud." },
            new[]{ "T’es réveillé ?", "Maintenant, oui." },
            new[]{ "J’ai pensé à un truc pour tes bottes.", "Vas-y.", "On échange. Les miennes me serrent." },
            new[]{ "T’as fini avec le fil ?", "Presque. Tiens le bout, là." },
            new[]{ "Tu m’en dois deux.", "Depuis quand ?", "Depuis que tu sais plus compter." },
            new[]{ "J’ai fait le tour. Je le trouve nulle part.", "Il est sous ton sac. J’ai eu peur qu’on marche dessus." },
            new[]{ "Raconte la suite.", "Attends, t’étais là quand le vieux a sorti le filet ?", "Non. Reprends là." },
            new[]{ "Je reconnais l’air. Chez nous, on le chante aux noces.", "C’est plus joli à deux voix." },
            new[]{ "J’ai cru que tu m’appelais.", "Non, je comptais mes pièces. Reste, ça ira vite." },
            new[]{ "Ça se voit encore ?", "Si on sait où regarder.", "Bon. Alors arrête de regarder." },
            new[]{ "Tu sais ce qui me manque ?", "Le pain de ta mère.", "Ouais. Ça aussi." },
            new[]{ "Une devinette. Qu’est-ce qui a des dents et ne mange jamais ?", "Un peigne.", "Tu la connaissais." },
            new[]{ "Deux sur le côté. Trois au milieu.", "Montre-moi encore une fois. Doucement." },
            new[]{ "Je tiens le cuir pendant que tu tires ?", "Oui. Merci." },
            new[]{ "Tu joues ?", "J’ai rien à miser.", "Tant mieux. Moi non plus." },
            new[]{ "T’as vu le ciel, ce soir ?", "J’arrive jamais à retrouver les trois étoiles dont tu parles." },
            new[]{ "La grande, là-bas, c’est celle qui montre le nord ?", "Non. Celle juste en dessous." },
            new[]{ "Passe-moi l’aiguille.", "J’ai pas fini.", "Ah. Je croyais que tu t’étais endormi." }
        };
        private static readonly string[][] Officer = {
            new[]{ "Ne vous dérangez pas.", "Je pensais que vous vouliez ma place.", "Non. Un peu de silence." },
            new[]{ "Vous avez mangé ?", "J’attendais que les autres aient fini.", "Il y en a pour vous aussi." },
            new[]{ "Votre sangle tient ?", "J’ai doublé le cuir. Regardez.", "Bien." },
            new[]{ "Vous avez besoin de quelque chose ?", "D’un peu de sommeil.", "Alors je vous laisse." },
            new[]{ "Personne ne doit rester seul à la relève.", "Entendu." },
            new[]{ "Il y a un mot que je n’ai pas compris.", "Dans l’histoire ?", "Dans la partie où tout le monde a ri." },
            new[]{ "Vous disiez quelque chose.", "Une plaisanterie, commandant.", "Je sais. J’attendais la fin." },
            new[]{ "Gardez un peu d’eau pour la nuit.", "J’en ai encore la moitié." },
            new[]{ "La couture, ici. Elle commence à lâcher.", "Merci. Je l’avais pas vue." },
            new[]{ "Vous avez froid ?", "Un peu.", "Moi aussi." }
        };
        private static readonly string[][] Warm = {
            new[]{ "Décale-toi un peu, laisse-moi une place.", "Viens de ce côté. T’auras moins de fumée." },
            new[]{ "J’arrive enfin à sentir mes doigts.", "Garde tes gants. Ça reviendra." },
            new[]{ "Ça sèche ?", "D’un côté seulement." },
            new[]{ "T’approche pas tant, c’est du cuir.", "Je sais. C’est la couture que j’essaie de voir." },
            new[]{ "Laisse les braises comme ça.", "Je voulais juste les rapprocher." }
        };
        private static readonly string[][] Meal = {
            new[]{ "Remue au fond.", "Pourquoi ?", "C’est là qu’est la viande." },
            new[]{ "Il te reste du pain ?", "Tends ton bol. Je le trempe dedans." },
            new[]{ "Un peu de sel ?", "Attends, j’en ai déjà mis." },
            new[]{ "C’est chaud ?", "Souffle. Deux fois." }
        };
        private static readonly string[][] Mounts = {
            new[]{ "Doucement. Laisse-lui sentir ta main.", "Il cherche surtout à voir si j’ai à manger." },
            new[]{ "Tiens la boucle, là.", "Comme ça ?", "Oui. Laisse un peu de jeu." },
            new[]{ "Tu parles toujours aux bêtes ?", "Elles aiment bien." }
        };
        private static readonly string[][] Tent = {
            new[]{ "Moins fort. Y en a qui dorment.", "Pardon." },
            new[]{ "Je garde un coin pour toi ?", "Oui, loin de l’entrée si tu peux." },
            new[]{ "T’as laissé ton paquet là ?", "Je sais. C’est pour caler la toile." }
        };
        private static readonly string[][] Cart = {
            new[]{ "Tu tiens ça ?", "Vas-y, j’ai le bout." },
            new[]{ "Les cordes, elles sont où ?", "En dessous, avec les couvertures." }
        };
        private static readonly string[][] Returned = {
            new[]{ "Alors, t’as trouvé ce que tu cherchais ?", "J’ai surtout oublié ce que j’étais venu te dire." },
            new[]{ "Où on en était ?", "Tu m’expliquais comment t’avais gagné sans tricher." },
            new[]{ "Bon. Je t’écoute.", "Tu me coupes encore une fois et tu connaîtras jamais la fin." },
            new[]{ "Tu m’as gardé ma place.", "J’aurais dû la vendre." }
        };
        private readonly HashSet<string> heard=new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<Station> reports=new HashSet<Station>();
        internal string[] Report(Station site)
        {
            if (!reports.Add(site)) return null;
            switch(site)
            {
                case Station.Horses: return new[]{ "Les bêtes sont calmes ?", "Oui, commandant. Tant qu’on ne sort pas le pain." };
                case Station.Fire: return new[]{ "Vous vous êtes réchauffé ?", "Les mains, oui." };
                case Station.Tent: return new[]{ "On entend les hommes d’ici, sous la toile ?", "Distinctement.", "Je leur dirai de baisser la voix." };
                case Station.Meal: return new[]{ "J’arrive trop tard pour la soupe ?", "Pour la soupe, non. Pour les morceaux, oui." };
                case Station.Cart: return new[]{ "Vous avez vu les cordes près des bagages ?", "Je n’ai pas regardé, commandant." };
                default: return new[]{ "Vous voyez bien d’où vous étiez ?", "Mieux quand je tourne le dos au feu." };
            }
        }
        private readonly Random random;
        internal CampVoices(int seed) { random=new Random(seed); }
        private string[] Draw(string[][] deck)
        {
            int start=random.Next(deck.Length);
            for (int i=0;i<deck.Length;i++)
            {
                var clip=deck[(start+i)%deck.Length];
                if (heard.Add(clip[0])) return clip;
            }
            return null;
        }
        internal string[] Pick(bool officer, bool returning, Station site)
        {
            if (officer) return Draw(Officer);
            string[][] local=null;
            switch (site)
            {
                case Station.Fire: local=Warm; break;
                case Station.Meal: local=Meal; break;
                case Station.Horses: local=Mounts; break;
                case Station.Cart: local=Cart; break;
                case Station.Tent: local=Tent; break;
            }
            if (local!=null) return Draw(local) ?? Draw(Rest);
            if (returning) return Draw(Returned) ?? Draw(Rest);
            return Draw(Rest);
        }
    }
}
