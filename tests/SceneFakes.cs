using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.MountAndBlade;
using TaleWorlds.Library;

namespace SandBox
{
    public partial class AgentNavigator
    {
        public int SeatOrders, Cancels;
        public void SetTarget(UsableMachine seat,bool initial,Agent.AIScriptedFrameFlags flags)
        {
            if (initial || seat==null) throw new Exception("Invalid seat");
            SeatOrders++;
            TargetUsableMachine=seat;
            if (seat.Fail) throw new Exception("seat failure");
            seat.GetVacantStandingPointForAI(OwnerAgent).MovingAgent=OwnerAgent;
        }
        public void ClearTarget()
        {
            Cancels++;
            TargetPosition=default;
            OwnerAgent.Flags=Agent.AIScriptedFrameFlags.None;
            if (TargetUsableMachine is UsableMachine bench)
                foreach(var p in bench.StandingPoints)
                    if(p.MovingAgent==OwnerAgent) p.MovingAgent=null;
            TargetUsableMachine=null;
        }
        public void Sit()
        {
            var point=((UsableMachine)TargetUsableMachine).StandingPoints.First(p=>p.MovingAgent==OwnerAgent);
            OwnerAgent.Position=point.GameEntity.GlobalPosition;
            OwnerAgent.IsUsingGameObject=true;
            OwnerAgent.Sitting=true;
            OwnerAgent.CurrentlyUsedGameObject=point;
            point.UserAgent=OwnerAgent;
            point.MovingAgent=null;
            TargetUsableMachine=null;
        }
    }
}
namespace SandBox.Objects.AnimationPoints
{
    public class ChairUsePoint : StandingPoint { public bool NearTable; }
}
namespace SandBox.Objects.Usables
{
    public class Chair : UsableMachine
    {
        public enum SittableType { Chair, Log, Ground, Sofa }
        public SittableType ChairType;
        public bool IsAgentFullySitting(Agent a) => a.IsSitting();
    }
}
namespace TaleWorlds.MountAndBlade
{
    public class UsableMissionObject : MissionObject
    {
        public bool IsDeactivated,DisabledForAgent;
        public Agent MovingAgent, UserAgent;
        public bool HasUser => UserAgent!=null;
        public bool IsDisabledForAgent(Agent a)=>DisabledForAgent;
    }
    public class StandingPoint:UsableMissionObject {}
    public class UsableMachine : MissionObject
    {
        public bool IsDeactivated,IsDisabledForAI,IsDestroyed,Fail;
        public readonly List<StandingPoint> StandingPoints=new List<StandingPoint>();
        public StandingPoint GetVacantStandingPointForAI(Agent a) =>
            StandingPoints.FirstOrDefault(x=>!x.HasUser && x.MovingAgent==null);
    }
    public enum ActionIndexCache
    {
        act_none, act_greeting_front_1, act_greeting_front_3, act_conversation_hip_loop,
        act_conversation_closed_loop, act_conversation_warrior_loop, act_conversation_normal_loop, Foreign
    }
    public struct MBActionSet
    {
        public bool IsValid, Missing;
        public static int GetAnimationIndexOfAction(MBActionSet set,ActionIndexCache act)=>set.Missing ? -1 : (int)act;
    }
    public partial class Agent
    {
        public string Name=>"Soldat "+Index;
        public bool IsMount,IsLookDirectionLocked,IgnoreTurns;
        public Agent RiderAgent;
        public int Turns;
        public Vec2? Facing;
        public Vec2 GetMovementDirection()=>Facing ?? LookDirection.AsVec2;
        public void SetMovementDirection(in Vec2 dir)
        {
            if (IsSitting() || IsUsingGameObject || IsLookDirectionLocked || IsMount || IsAlarmed() ||
                Formation!=null || Controller!=TaleWorlds.Core.AgentControllerType.AI)
                throw new Exception("actor is not free to turn");
            Turns++;
            if (IgnoreTurns) return;
            Facing=dir;
            LookDirection=new Vec3(dir.x,dir.y,0);
        }
        public UsableMissionObject CurrentlyUsedGameObject;
        public Vec2 MovementVelocity;
        public bool Idle;
        public Agent Look;
        public void SetLookAgent(Agent a)=>Look=a;
        public Agent GetLookAgent()=>Look;
        public void ResetLookAgent()=>Look=null;
        public void SetAgentIdleAnimationStatus(bool idle)=>Idle=idle;
        public MBActionSet ActionSet=new MBActionSet { IsValid=true };
        public ActionIndexCache Action;
        public int Poses, Greetings;
        public ActionIndexCache GetCurrentAction(int channel)=>Action;
        public bool SetActionChannel(int channel, ActionIndexCache action)
        {
            if (channel!=1) throw new Exception("unsupported channel");
            if (action!=ActionIndexCache.act_none)
            {
                if (Sitting || IsUsingGameObject || Action!=ActionIndexCache.act_none)
                    throw new Exception("animation in conflict");
                Poses++;
                if (action==ActionIndexCache.act_greeting_front_1 ||
                    action==ActionIndexCache.act_greeting_front_3) Greetings++;
            }
            Action=action;
            return true;
        }
    }
}
