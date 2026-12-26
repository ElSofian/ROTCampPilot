using System;
using System.Collections.Generic;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace RoTCampPilot
{
    internal enum Station { Watch, Fire, Meal, Tent, Horses, Cart }

    // Only landmarks observed in this mission. No fixed map coordinates or
    // prefab spawns. A mobile or mounted animal is not a destination.
    internal sealed class CampGrounds
    {
        internal sealed class Place
        {
            internal Station Kind;
            internal Vec3 Center;
            internal WeakGameEntity Prop;
            internal Agent Animal;
            internal float Next;
            internal bool Valid()
            {
                if (Kind==Station.Watch) return true;
                if (Kind!=Station.Horses)
                    return Prop.IsValid && Prop.IsVisibleIncludeParents() &&
                        Center.DistanceSquared(Prop.GlobalPosition)<1f;
                return Animal!=null && Animal.IsActive() && Animal.IsMount && Animal.RiderAgent==null &&
                    Center.DistanceSquared(Animal.Position)<1.4f && CampSocial.Still(Animal);
            }
        }

        private readonly Mission mission;
        private readonly CampLayout layout;
        private readonly List<Place> places=new List<Place>();
        private List<WeakGameEntity> scan;
        private int index, turn, bearing;
        private bool scanned;
        internal CampGrounds(Mission mission,CampLayout layout,int day)
        {
            this.mission=mission;
            this.layout=layout;
            turn=day%17;
            bearing=day%29;
        }
        private bool InCamp(Vec3 p) => Safety.Good(p) && Math.Abs(p.z-layout.Entry.z)<5f &&
            Safety.Planar2(layout.Entry,p)<25f*25f && mission.IsPositionInsideBoundaries(p.AsVec2);

        internal static Station Identify(string name)
        {
            if (string.IsNullOrEmpty(name)) return Station.Watch;
            string n="_"+name.ToLowerInvariant().Replace('-', '_').Replace(' ','_')+"_";
            if (n.Contains("smoke") || n.Contains("particle") || n.Contains("sound") ||
                n.Contains("spawn") || n.Contains("destroyed") || n.Contains("burnt") ||
                n.Contains("_light_") || n.Contains("_off_") || n.Contains("invisible")) return Station.Watch;
            if (n.Contains("cauldron") || n.Contains("cooking") || n.Contains("cookpot") ||
                n.Contains("stew_pot") || n.Contains("kettle")) return Station.Meal;
            if (n.Contains("brazier") || n.Contains("campfire") || n.Contains("camp_fire") ||
                n.Contains("bonfire") || n.Contains("fireplace") || n.Contains("fire_pit") ||
                n.Contains("firepit") || n.Contains("fire_basket") || n.Contains("fire_cage") ||
                n.Contains("fire_stand") || n.Contains("fire_bowl") || n.Contains("fire_barrel") ||
                n.Contains("fire_bra") || n.Contains("fire_burner")) return Station.Fire;
            if ((n.Contains("_tent_") || n.Contains("pavilion")) && !n.Contains("pole") &&
                !n.Contains("rope") && !n.Contains("cloth") && !n.Contains("peg")) return Station.Tent;
            if ((n.Contains("_cart_") || n.Contains("_wagon_") || n.Contains("handcart")) &&
                !n.Contains("wheel")) return Station.Cart;
            return Station.Watch;
        }
        private void Register(Place candidate)
        {
            foreach (var p in places)
                if (p.Kind==candidate.Kind && Safety.Planar2(p.Center,candidate.Center)<2.25f) return;
            if (places.Count>=28) return;
            layout.MarkOutpost(candidate.Center);
            places.Add(candidate);
        }
        // Snapshot once. Read weak handles in batches and do not request names
        // or allocate strings for the bulk of a large outdoor scene.
        internal void Scan()
        {
            if (scanned) return;
            try
            {
                if (scan==null)
                {
                    foreach (var a in mission.Agents)
                        if (a!=null && a.IsActive() && a.IsMount && a.RiderAgent==null && CampSocial.Still(a) && InCamp(a.Position))
                            Register(new Place {Kind=Station.Horses,Animal=a,Center=a.Position});
                    scan=new List<WeakGameEntity>();
                    mission.Scene.GetEntitiesAsWeak(ref scan);
                    index=scan?.Count ?? 0;
                }
                int left=1400;
                while (index>0 && left-->0)
                {
                    var e=scan[--index];
                    if (!e.IsValid) continue;
                    var p=e.GlobalPosition;
                    if (!InCamp(p) || !e.IsVisibleIncludeParents()) continue;
                    var kind=Identify(e.GetPrefabName());
                    if (kind==Station.Watch) kind=Identify(e.Name);
                    if (kind!=Station.Watch) Register(new Place {Prop=e,Center=p,Kind=kind});
                }
                if (index>0) return;
            }
            catch(Exception e) { Journal.Error("GROUND_scan",e); }
            scanned=true;
            scan=null;
            int Count(Station s) => places.FindAll(p=>p.Kind==s).Count;
            Journal.Write($"GROUND_SCAN fires={Count(Station.Fire)} tents={Count(Station.Tent)} mounts={Count(Station.Horses)} meals={Count(Station.Meal)} carts={Count(Station.Cart)}");
        }

        internal Station Around(Vec3 p)
        {
            float best=3.6f*3.6f;
            Station near=Station.Watch;
            foreach (var place in places)
            {
                float d=Safety.Planar2(p,place.Center);
                if (d>=best || !place.Valid()) continue;
                best=d;
                near=place.Kind;
            }
            return near;
        }

        private bool Approach(Agent a,Place p,int i,out Vec3 goal)
        {
            goal=default;
            var center=p.Center;
            if (!p.Valid() || Safety.Planar2(a.Position,center)<3.2f*3.2f) return false;
            Vec2 dir=CampLayout.Toward(center,a.Position);
            float radius=1.85f;
            switch(p.Kind)
            {
                case Station.Tent:
                    // Only try the interior through a clear approach at both leg
                    // and shoulder height. Otherwise stop outside the canvas.
                    radius=i==0 ? .9f : 3.65f;
                    break;
                case Station.Horses:
                    // Approach from a flank, never directly from behind.
                    var axis=p.Animal.LookDirection.AsVec2;
                    if (axis.IsValid && axis.x*axis.x+axis.y*axis.y>.05f)
                        dir=CampLayout.Rotate(axis.Normalized(),(i%2==0?1:-1)*1.24f);
                    radius=1.95f;
                    break;
                case Station.Meal: radius=2.1f; break;
                case Station.Cart: radius=2.65f; break;
                case Station.Fire: radius=1.72f; break;
            }
            if (p.Kind!=Station.Horses && i>0)
                dir=CampLayout.Rotate(dir,i==1 ? .67f : -.84f);
            var seed=CampLayout.Offset(center,dir,radius);
            if (Safety.Planar2(seed,a.Position)<6.25f || Safety.Planar2(seed,mission.MainAgent.Position)<6.25f ||
                !layout.TryPoint(a.Position,seed,a,out goal)) return false;
            if (p.Kind==Station.Tent && i==0)
            {
                foreach (float height in new[]{.48f,1.66f})
                {
                    var lift=new Vec3(0,0,height);
                    if (mission.Scene.RayCastForClosestEntityOrTerrainFixedPhysics(
                        a.Position+lift,goal+lift,out _,.22f)) return false;
                }
            }
            return true;
        }

        // Round-robin across individual objects, including the outer braziers.
        internal bool Find(Agent a,float now,Place last,out Place place,out Vec3 goal,out Vec2 facing)
        {
            place=null;
            goal=default;
            facing=default;
            int tested=0;
            for (int i=0;i<places.Count && tested<4;i++)
            {
                var p=places[turn++%places.Count];
                if (p==last || now<p.Next) continue;
                tested++;
                for (int j=0;j<3;j++)
                {
                    if (!Approach(a,p,j,out goal)) continue;
                    facing=CampLayout.Toward(goal,p.Center);
                    place=p;
                    return true;
                }
            }
            // No useable object here. Take a short watch on the perimeter.
            for (int i=0;i<4;i++)
            {
                var dir=CampLayout.Rotate(new Vec2(1,0),2.39996f*bearing++);
                var edge=CampLayout.Offset(layout.Entry,dir,8.5f+bearing%4);
                if (Safety.Planar2(a.Position,edge)<16f || Safety.Planar2(edge,mission.MainAgent.Position)<9f ||
                    !layout.TryPoint(a.Position,edge,a,out goal)) continue;
                facing=dir;
                place=new Place {Kind=Station.Watch,Center=CampLayout.Offset(goal,dir,4f)};
                return true;
            }
            return false;
        }
    }
}
