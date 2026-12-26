// All objects below are isolated test doubles. Their behavior is intentionally simplified.
using System;
using System.Collections.Generic;
using TaleWorlds.MountAndBlade;
using TaleWorlds.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.InputSystem;
namespace TaleWorlds.Library {
 public struct Vec2 { public float x,y;public Vec2(float x,float y){this.x=x;this.y=y;}
 public float RotationInRadians => (float)Math.Atan2(y,x); public bool IsValid=>!float.IsNaN(x+y); public Vec2 Normalized(){var k=(float)Math.Sqrt(x*x+y*y);return new Vec2(x/k,y/k);} }
 public struct Vec3 {
  public float x,y,z;
  public Vec3(float x,float y,float z){this.x=x;this.y=y;this.z=z;}
  public bool IsValid=>!float.IsNaN(x+y+z);
  public Vec2 AsVec2=>new Vec2(x,y);
  public static Vec3 operator +(Vec3 a,Vec3 b)=>new Vec3(a.x+b.x,a.y+b.y,a.z+b.z);
  public float DistanceSquared(Vec3 b)=>(x-b.x)*(x-b.x)+(y-b.y)*(y-b.y)+(z-b.z)*(z-b.z);
 }
 public struct PathFaceRecord{public int FaceIndex,FaceIslandIndex;
  public static PathFaceRecord NullFaceRecord=>new PathFaceRecord{FaceIndex=-1,FaceIslandIndex=-1};
  public bool IsValid()=>FaceIndex>=0;
 }
 public class InformationMessage{public string Value;public InformationMessage(string value){Value=value;}}
 public static class InformationManager{
  public static bool IsAnyInquiryActive()=>MBInformationManager.Active != null;
  public static List<string> Messages=new List<string>();
  public static void DisplayMessage(InformationMessage msg){Messages.Add(msg.Value);}
 }
}
namespace TaleWorlds.Engine {
 public struct WeakGameEntity {
    public Vec3 GlobalPosition;
    public bool IsValid;
    public bool Hidden;
    public string Name, Prefab;
    public string GetPrefabName()=>Prefab;
    public bool IsVisibleIncludeParents()=>!Hidden;
 }
 public struct WorldPosition {
  public Vec3 Point => seed;
  public bool IsValid=>scene!=null;
  public Vec2 AsVec2=>seed.AsVec2;
  private readonly Scene scene;private readonly Vec3 seed;
  public WorldPosition(Scene s,Vec3 v){scene=s;seed=v;}
  public UIntPtr GetNavMesh()=>scene.NoFace?UIntPtr.Zero:new UIntPtr(1);
  public Vec3 GetNavMeshVec3()=>new Vec3(seed.x+scene.Shift,seed.y,scene.Elevation(seed));
 }
 public class Scene {
  public int Scans;
  public bool FailScan;
  public readonly List<WeakGameEntity> Props=new List<WeakGameEntity>();
  public void GetEntitiesAsWeak(ref List<WeakGameEntity> list){
   Scans++;
   if(FailScan)throw new InvalidOperationException("prop discovery failed");
   list.AddRange(Props);
  }
  public float Shift;
  public bool NoFace,BadLocal;
  public Func<Vec3,float> Elevation=v=>0f;
  public Func<Vec3,float> Surface;
  public int High,Normals;
  public float GetGroundHeightAtPosition(Vec3 p){
   if(p.z>9000)High++;
   if(BadLocal && p.z<9000)return float.NaN;
   return (Surface??Elevation)(p);
  }
  public bool Nav=true, Wall=false, Gap=false,Boundary=true;
  public Func<Vec3,bool> Obstruction;
  public int Probes;
  public int GetNavMeshFaceCount()=>Nav?5:0;
  public void GetNavMeshFaceIndex(ref PathFaceRecord rec,Vec3 point, bool check){Probes++;rec.FaceIndex=1;rec.FaceIslandIndex=Gap && point.x*point.x+point.y*point.y>.01f?2:1;}
  public float GetGroundHeightAtPosition(Vec3 p,out Vec3 n){Normals++;n=default;return GetGroundHeightAtPosition(p);}
  public bool RayCastForClosestEntityOrTerrainFixedPhysics(Vec3 a,Vec3 b,out float dist,float radius){dist=0;return Wall;}
 }
}
namespace TaleWorlds.Core {
 public class Game {}
 public class GameStateManager {public static GameStateManager Current=new GameStateManager();public object ActiveState;}
 public class BasicCharacterObject {public bool IsSoldier;public string StringId;public float Age;public bool IsPlayerCharacter;}
 public class Banner {}
 public class WeaponComponentData {}
 public enum TroopTraitsMask { Empty }
 public enum MissionMode {StartUp,Conversation,Battle,Duel,Stealth,Barter,Deployment,Tournament,Replay,CutScene,Benchmark}
 public enum AgentControllerType { AI, Player }
 public interface IBattleCombatant {}
 public interface IAgentOriginBase {
  BasicCharacterObject Troop{get;} Banner Banner{get;} int Seed{get;} int UniqueSeed{get;} uint FactionColor{get;}uint FactionColor2{get;}
  bool HasHeavyArmor{get;} TroopTraitsMask GetTraitsMask();void SetKilled();void SetWounded();void SetRouted(bool value);void OnAgentRemoved(float health);
 }
}
namespace TaleWorlds.CampaignSystem.AgentOrigins{
 public class SimpleAgentOrigin:IAgentOriginBase {
  public SimpleAgentOrigin(BasicCharacterObject x,int rank){Troop=x;Seed=rank+1;}
  public BasicCharacterObject Troop{get;}
  public Banner Banner=>null; public int Seed{get;}public int UniqueSeed=>2;public uint FactionColor=>10;public uint FactionColor2=>11;
  public bool HasHeavyArmor=>true;public TroopTraitsMask GetTraitsMask()=>TroopTraitsMask.Empty;
  public void SetKilled(){throw new Exception("Delegated SetKilled");} public void SetWounded(){throw new Exception("Delegated SetWounded");}
  public void SetRouted(bool b){throw new Exception("Delegated SetRouted");} public void OnAgentRemoved(float hp){throw new Exception("Delegated OnAgentRemoved");}
 }
}
namespace TaleWorlds.CampaignSystem {
 public enum CampaignTimeControlMode { Stop,StoppableFastForward }
 public class SaveHandler {public bool IsSaving;}
 public class ConversationManager {public bool IsConversationInProgress;}
 public class Campaign { public static Campaign Current=new Campaign();
  public CampaignTimeControlMode TimeControlMode=CampaignTimeControlMode.StoppableFastForward;
  public bool TimeControlModeLock;
  public SaveHandler SaveHandler=new SaveHandler();
  public ConversationManager ConversationManager=new ConversationManager(); public bool IsNight; public GameMenus.GameMenuManager GameMenuManager=new GameMenus.GameMenuManager(); public GameState.MenuContext CurrentMenuContext; }
 public enum Occupation { Other, Soldier, Mercenary, Guard, Bandit, Villager }
 public class CharacterObject:BasicCharacterObject {public Occupation Occupation; public Hero HeroObject; public bool IsHero=>HeroObject!=null;}
 public class Hero {
  public static Hero MainHero;
  public Hero(string id) {StringId=id;CharacterObject=new CharacterObject{HeroObject=this};}
  public string StringId;
  public CharacterObject CharacterObject; public bool IsChild;public object CurrentSettlement;
  public MobileParty PartyBelongedTo;
  public bool IsAlive=true,IsActive=true,IsWounded,IsPrisoner;
 }
}
namespace TaleWorlds.CampaignSystem.GameState {public class MapState{public bool IsSimulationActive,MapConversationActive;public MenuContext MenuContext=>Campaign.Current.CurrentMenuContext;}}
namespace TaleWorlds.CampaignSystem.Party {
 public class MobileParty {
  public static MobileParty MainParty;
  public string StringId="party";
  public Hero LeaderHero;
  public TroopRoster MemberRoster = new TroopRoster();
  public bool IsActive=true,IsCurrentlyAtSea;
  public object CurrentSettlement,MapEvent,BesiegerCamp; public bool IsDisbanding,IsInRaftState;
 }
}
namespace TaleWorlds.InputSystem {
 public enum InputKey {F10,F8,F7,LeftControl,RightControl}
 public static class Input { public static HashSet<InputKey> Keys=new HashSet<InputKey>();
 public static bool IsKeyDown(InputKey k)=>Keys.Contains(k);public static bool PressEdge=true;public static bool IsKeyPressed(InputKey k)=>PressEdge && Keys.Contains(k);}
}
namespace TaleWorlds.MountAndBlade {
 public class MBSubModuleBase{
  protected virtual void OnGameStart(Game game, IGameStarter starter){} public void StartGame(IGameStarter starter)=>OnGameStart(new Game(),starter);protected virtual void OnSubModuleLoad(){} protected virtual void OnApplicationTick(float dt){} public virtual void OnMissionBehaviorInitialize(Mission m){}
  protected virtual void OnSubModuleUnloaded(){}public virtual void OnGameEnd(Game game){}
  public void Load()=>OnSubModuleLoad(); public void Run()=>OnApplicationTick(.1f);public void Unload()=>OnSubModuleUnloaded();
 }
 public class MissionLogic {
  public Mission Mission;public virtual void OnMissionTick(float dt){}protected virtual void OnEndMission(){}public virtual void OnRemoveBehavior(){}
  public void Close(){OnEndMission();OnRemoveBehavior();}
 }
 public static class GameNetwork{public static bool IsMultiplayer;}
 public class MissionState{ public static MissionState Current; public string MissionName; public Mission CurrentMission;}
 public class Team {public bool IsValid=true,IsPlayerEnemy;}
 public class AgentComponent {}
 public partial class Agent {
  [Flags] public enum AIScriptedFrameFlags { None=0,GoToPosition=1,NoAttack=2,ConsiderRotation=4,DoNotRun=16,InConversation=256 }
  public AIScriptedFrameFlags Flags;
  public AIScriptedFrameFlags GetScriptedFlags()=>Flags;
  public bool IsUsingGameObject,IsPaused,Sitting,Retreating,Alarmed;
  public bool CanBeAssignedForScriptedMovement()=>Active && !Sitting && !IsPaused && Controller==AgentControllerType.AI;
  public bool IsSitting()=>Sitting;
  public bool IsAlarmed()=>Alarmed;
  public bool IsRetreating()=>Retreating;
  public object Formation;
  public int Equipment;
  public AgentControllerType Controller = AgentControllerType.Player;
  public List<AgentComponent> Components = new List<AgentComponent>();
  public T GetComponent<T>() where T:AgentComponent {
    foreach(var c in Components) if(c is T match) return match;
    return null;
  }
  public void AddComponent(AgentComponent component) => Components.Add(component);
  public BasicCharacterObject Character;public bool IsHuman=true,Active=true;
  public Vec3 Position,LookDirection=new Vec3(1,0,0);
  public Team Team;public IAgentOriginBase Origin;public int Index;
  public enum WatchState{Patrolling}
  public enum MortalityState{Mortal,Invulnerable}
  public MortalityState CurrentMortalityState;
  public bool IsActive()=>Active;
  public bool IsInWater()=>false;

  public void SetWatchState(WatchState w){}
  public void SetMortalityState(MortalityState m){CurrentMortalityState=m;}
 }
 public class AgentBuildData {
  public Agent A=new Agent();public bool noHorse,noWeapons;
  public AgentBuildData(BasicCharacterObject c){A.Character=c;}
  public AgentBuildData EquipmentSeed(int seed) { A.Equipment=seed;return this; }
  public AgentBuildData Team(Team t){A.Team=t;return this;}public AgentBuildData Controller(AgentControllerType c){A.Controller=c;return this;}
  public AgentBuildData TroopOrigin(IAgentOriginBase origin){A.Origin=origin;return this;}
  public AgentBuildData ClothingColor1(uint x)=>this;public AgentBuildData ClothingColor2(uint x)=>this;
  public AgentBuildData NoHorses(bool b){noHorse=b;return this;}public AgentBuildData NoWeapons(bool b){noWeapons=b;return this;}
  public AgentBuildData CivilianEquipment(bool b)=>this; public AgentBuildData SpawnsIntoOwnFormation(bool b)=>this;
  public AgentBuildData InitialPosition(Vec3 p){A.Position=p;return this;}public AgentBuildData InitialDirection(Vec2 p){ A.LookDirection=new Vec3(p.x,p.y,0);return this; }
 }
 public class MissionObject {public bool IsDisabled;public WeakGameEntity GameEntity;}
 public class Mission {
  public List<MissionObject> MissionObjects=new List<MissionObject>();
  public enum State{Continuing}
  public static Mission Current;public State CurrentState=State.Continuing;
  public MissionMode Mode=MissionMode.Battle;
  public bool IsFinalized,IsMissionEnding,MissionIsEnding,IsFieldBattle,IsSiegeBattle,IsSallyOutBattle,IsNavalBattle,IsNavalRaidBattle,IsInPhotoMode;
  public bool IsLoadingFinished=true,IsFriendlyMission=true;
  public string SceneName="field";
  public Agent MainAgent=new Agent{Team=new Team(), Character=Hero.MainHero.CharacterObject};
  public Team PlayerTeam=>MainAgent.Team;
  public Scene Scene=new Scene();
  public List<Agent> Agents=new List<Agent>();public List<Agent> AllAgents=>Agents;
  public MissionLogic Logic;
  public int Spawns;
  public Action<Agent> DuringSpawn;
  public bool ThrowAfter;
  public T GetMissionBehavior<T>() where T:class=>Logic as T;
  public void AddMissionBehavior(MissionLogic b){b.Mission=this;Logic=b;}
  public bool IsPositionInsideBoundaries(Vec2 v)=>Scene.Boundary; public bool IsPositionOnAnyBlockerNavMeshFace(Vec3 v)=>Scene.Obstruction?.Invoke(v)??false;
  public Agent SpawnAgent(AgentBuildData b){if(!b.noHorse|| !b.noWeapons) throw new Exception("bad equipment");Spawns++;b.A.Index=Agents.Count;Agents.Add(b.A);
   if(ThrowAfter) throw new Exception("simulated failure after spawn");DuringSpawn?.Invoke(b.A);return b.A;}
 }
}

namespace TaleWorlds.Core { public interface IGameStarter {} }
namespace TaleWorlds.CampaignSystem {
 public interface IDataStore {}
 public abstract class CampaignBehaviorBase{
  public abstract void SyncData(IDataStore dataStore);
  public abstract void RegisterEvents();
 }
 public class CampaignTime {
  public static CampaignTime Now=new CampaignTime();
  public int GetHourOfDay;
  public double ToDays;
 }
 public class Ev {
  public Action<CampaignGameStarter> fire;
  public void AddNonSerializedListener(object owner, Action<CampaignGameStarter> a){fire+=a;}
 }
 public static class CampaignEvents{ public static Ev OnAfterSessionLaunchedEvent=new Ev(); }
 public class CampaignGameStarter: IGameStarter {
  public CampaignBehaviorBase behavior;
  public void AddBehavior(CampaignBehaviorBase b){behavior=b;b.RegisterEvents();}
  public void AddGameMenuOption(string menuId,string id,string text,Func<GameMenus.MenuCallbackArgs,bool> cond,
     Action<GameMenus.MenuCallbackArgs> choose,bool isLeave=false,int index=-1){
      var menu=Campaign.Current.GameMenuManager.GetGameMenu(menuId);
      menu.MenuOptions.Add(new GameMenus.GameMenuOption {IdString=id,Text=text,Cond=cond,Choose=choose,Leaves=isLeave});
  }
 }
}
namespace TaleWorlds.CampaignSystem.GameState {
 public class MenuContext {public GameMenus.GameMenu GameMenu; public object Handler=new object();}
}
namespace TaleWorlds.CampaignSystem.Encounters { public class PlayerEncounter {public static PlayerEncounter Current;} }
namespace TaleWorlds.CampaignSystem.GameMenus {
 public class MenuCallbackArgs{ public bool IsEnabled; public GameState.MenuContext MenuContext; }
 public class GameMenuOption {
  public string IdString,Text;
  public bool Leaves; public Func<MenuCallbackArgs,bool> Cond;
  public Action<MenuCallbackArgs> Choose;
 }
 public class GameMenu{
  public static int ExitCount;
  public bool IsWaitMenu=true,IsWaitActive=true;
  public static void ExitToLast(){Campaign.Current.TimeControlMode=CampaignTimeControlMode.Stop; Campaign.Current.CurrentMenuContext=null;ExitCount++;}
  public void EndWait(){IsWaitActive=false;Campaign.Current.TimeControlMode=CampaignTimeControlMode.Stop;}
  public string StringId;
  public List<GameMenuOption> MenuOptions=new List<GameMenuOption>();
 }
 public class GameMenuManager{
  public int Refreshes; public GameMenu menu=new GameMenu{StringId="enlistment_wait"};
  public bool Visible,Enabled;
  public GameMenu GetGameMenu(string id)=>menu?.StringId==id?menu:null;
  public void RefreshMenuOptions(GameState.MenuContext ctx){
   if(ctx!=Campaign.Current.CurrentMenuContext||ctx.GameMenu!=menu||ctx.Handler==null)throw new Exception("bad context");
   Refreshes++;
   var a=new MenuCallbackArgs{MenuContext=ctx};
   Visible=menu.MenuOptions[0].Cond(a);
   Enabled=Visible && a.IsEnabled;
  }
 }
}
