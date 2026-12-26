using System;
using System.Collections.Generic;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace RoTCampPilot
{
    // Fixed to the campsite at entry. Walking away does not drag the camp along.
    internal sealed class CampLayout
    {
        private readonly Mission mission;
        private readonly Vec3 entry, table;
        private readonly Vec2 forward;
        private readonly bool hasTablePosition;
        private readonly float mirror;
        private readonly List<Vec3> benches = new List<Vec3>();
        private readonly List<Vec3> outposts = new List<Vec3>();
        private readonly int variation;
        private static readonly float[] Bearings = { -1.48f, 1.48f, -.72f, .72f, 0f };

        internal CampLayout(Mission mission, MissionObject marker, int day)
        {
            this.mission = mission;
            entry = mission.MainAgent.Position;
            variation = day % 7;
            mirror = day % 2 == 0 ? 1f : -1f;
            Vec2 axis = mission.MainAgent.LookDirection.AsVec2;
            try
            {
                var entity = marker.GameEntity;
                if (entity.IsValid)
                {
                    Vec3 anchor = entity.GlobalPosition;
                    float d2 = Safety.Planar2(entry, anchor);
                    if (Safety.Good(anchor) && d2 < 28f*28f && Math.Abs(entry.z-anchor.z) < 6f)
                    {
                        hasTablePosition = true;
                        table = anchor;
                        if (d2 > 4f) axis = Toward(entry, table);
                    }
                }
            }
            catch (Exception e) { Journal.Error("CAMP repère", e); }
            forward = axis.IsValid && axis.x*axis.x+axis.y*axis.y > .01f
                ? axis.Normalized() : new Vec2(1f, 0f);
            Journal.Write("CAMP_LAYOUT anchor=" + (hasTablePosition ? "table" : "entry"));
        }

        internal static Vec2 Rotate(Vec2 dir, float angle)
        {
            float c = (float)Math.Cos(angle), s = (float)Math.Sin(angle);
            return new Vec2(dir.x*c-dir.y*s, dir.x*s+dir.y*c);
        }
        internal static Vec2 Toward(Vec3 a, Vec3 b) => new Vec2(b.x-a.x,b.y-a.y).Normalized();
        internal static Vec3 Offset(Vec3 p, Vec2 dir, float along, float side = 0f) =>
            new Vec3(p.x+dir.x*along-dir.y*side, p.y+dir.y*along+dir.x*side, p.z);

        internal Vec3 Entry => entry;
        internal bool Inside(Vec3 p)
        {
            if (!Safety.Good(p)) return false;
            if (Safety.Planar2(entry,p)<=14*14 || (hasTablePosition && Safety.Planar2(table,p)<=11*11)
                || NearBench(p,4f)) return true;
            foreach (var target in outposts)
                if (Safety.Planar2(target,p)<4.5f*4.5f && Math.Abs(target.z-p.z)<4f) return true;
            return false;
        }
        internal void MarkOutpost(Vec3 p) => outposts.Add(p);

        internal bool BenchArea(Vec3 p) => Safety.Good(p) && Math.Abs(p.z-entry.z)<5f &&
            Safety.Planar2(entry,p)<22f*22f && (!hasTablePosition || Safety.Planar2(table,p)>3.6f*3.6f);

        internal void MarkBench(Vec3 center)
        {
            if (!NearBench(center,1.25f)) benches.Add(center);
        }

        private bool NearBench(Vec3 p,float radius)
        {
            foreach (var b in benches)
                if (Safety.Planar2(b,p) < radius*radius) return true;
            return false;
        }

        // Only accept a short continuous walk over one navigation island, with
        // physical clearance. The straight approach is deliberately conservative.
        internal bool TryPoint(Vec3 from, Vec3 seed, Agent walker, out Vec3 point)
        {
            point = default;
            if (!Safety.Good(from) || !Inside(seed) || NearBench(seed,2.1f)) return false;
            if (hasTablePosition && Safety.Planar2(seed,table) < 3.5f*3.5f) return false;
            var scene = mission.Scene;
            float d2 = Safety.Planar2(seed,from);
            if (d2 < 1f || d2 > 28f*28f || scene.GetNavMeshFaceCount() <= 0 ||
                !mission.IsPositionInsideBoundaries(seed.AsVec2)) return false;
            foreach (var a in mission.Agents)
                if (a != null && a != walker && a.IsActive() && Safety.Planar2(a.Position,seed)<1.70f*1.70f)
                    return false;
            if (Safety.Project(scene,from,-1,out Vec3 prev,out int island) != null ||
                Math.Abs(prev.z-from.z) > .85f) return false;
            int samples = (int)Math.Ceiling(Math.Sqrt(d2)/.60);
            Vec3 lift = new Vec3(0,0,1.08f);
            Vec3 segment = prev;
            for (int i = 1; i <= samples; ++i)
            {
                float t = (float)i / samples;
                Vec3 probe = new Vec3(from.x+(seed.x-from.x)*t, from.y+(seed.y-from.y)*t, prev.z);
                if (Safety.Project(scene, probe, island, out Vec3 hit, out _) != null ||
                    !mission.IsPositionInsideBoundaries(hit.AsVec2) ||
                    mission.IsPositionOnAnyBlockerNavMeshFace(hit)) return false;
                float dz = hit.z-prev.z, step2 = Safety.Planar2(hit,prev);
                if (step2 < .02f || step2 > 1.1f || Math.Abs(dz) > .43f || dz*dz > .61f*step2) return false;
                if (i%5 == 0 || i == samples)
                {
                    if (scene.RayCastForClosestEntityOrTerrainFixedPhysics(
                        segment+lift,hit+lift,out _,.19f)) return false;
                    segment = hit;
                }
                prev = hit;
            }
            if (NearBench(prev,2f) || (hasTablePosition && Safety.Planar2(prev,table)<3.3f*3.3f)) return false;
            if (scene.RayCastForClosestEntityOrTerrainFixedPhysics(
                prev+new Vec3(0,0,.24f), prev+new Vec3(0,0,1.95f),out _,.22f)) return false;
            foreach (var a in mission.Agents)
                if (a != null && a != walker && a.IsActive() && Safety.Planar2(a.Position,prev)<1.55f*1.55f)
                    return false;
            point = new Vec3(prev.x,prev.y,prev.z+.025f);
            return true;
        }

        internal bool Post(int slot, int attempt, out Vec3 point, out Vec2 facing)
        {
            // Stand *beside* the benches. Only a native seat request may aim
            // at a log. The other pairs leave the officers' approach free.
            int pair = slot/2;
            int pattern = (variation + pair*3) % 7;
            float side = (slot%2 == 0 ? 1f : -1f) * (.93f+.03f*pattern);
            Vec2 radial;
            Vec3 center;
            if (pair < benches.Count && pair < 2 && attempt<2)
            {
                var bench = benches[pair];
                var axis = Safety.Planar2(bench,entry)>.01f ? Toward(bench,entry) : forward;
                radial = Rotate(axis, (attempt==0 ? .65f : -.85f)*mirror);
                center = Offset(bench,radial,2.95f);
            }
            else if (hasTablePosition && attempt < 2)
            {
                radial = Rotate(forward, Bearings[pair]*mirror);
                center = Offset(table, radial, attempt == 0 ? -6.4f : -8.7f);
            }
            else
            {
                int alt = hasTablePosition ? attempt-2 : attempt;
                radial = Rotate(forward, ((pair-2)*.91f + alt*.49f)*mirror);
                center = Offset(entry,radial, (alt%2 == 0) ? 6.1f : 8.6f);
            }
            var seed = Offset(center,radial,side*(pattern-3)*.10f,side);
            facing = Toward(seed,center);
            return TryPoint(entry,seed,null,out point);
        }

        internal bool Join(Agent agent, Vec3 center, Vec2 axis, int side, Vec3? reserved, out Vec3 goal)
        {
            goal = default;
            if (!Inside(center) || !Inside(agent.Position) || !axis.IsValid ||
                axis.x*axis.x+axis.y*axis.y < .01f) return false;
            // Beside the table prefer the outside of its seating ring. A
            // radius measured only from the player could leave no legal point.
            bool atTable = hasTablePosition && Safety.Planar2(center,table)<3.5f*3.5f;
            Vec2 toward = atTable && Safety.Planar2(center,table)>.04f
                ? Toward(table,center) : axis.Normalized();
            for (int i = 0; i < 6; ++i)
            {
                Vec2 dir = Rotate(toward,side*(.56f + i*.86f));
                Vec3 seed = Offset(center,dir,2.25f);
                if (atTable && Safety.Planar2(seed,table)<3.5f*3.5f)
                {
                    seed = Offset(table,dir,3.8f);
                    if (Safety.Planar2(seed,center)>4.4f*4.4f) continue;
                }
                if (reserved.HasValue && Safety.Planar2(reserved.Value,seed) < 2.1f*2.1f) continue;
                if (TryPoint(agent.Position,seed,agent,out goal) &&
                    (!reserved.HasValue || Safety.Planar2(reserved.Value,goal) >= 1.8f*1.8f)) return true;
            }
            return false;
        }

        internal bool Return(Agent agent, Vec3 home, out Vec3 goal)
        {
            if (TryPoint(agent.Position,home,agent,out goal)) return true;
            // A companion may have taken the original place since departure.
            for (int i=0;i<9;i++)
                if (TryPoint(agent.Position,Offset(home,Rotate(forward,i*2.39996f),i<4?1.85f:3.1f),
                    agent,out goal)) return true;
            return false;
        }
    }
}
