using UnityEngine;

// Shared data contract from the team handbook. Integration must use a single copy of these types.
public enum SoundKind { Noise, Gunshot, Alert }
public enum Team { Player, Security }

public struct SoundEvent
{
    public Vector3 Position;
    public float Loudness;
    public float Time;
    public SoundKind Kind;
    public Team Source;
}

public struct Percept
{
    public Vector3 SelfPosition;
    public float SelfHealth01;
    public int SelfAmmo;
    public bool SelfExposed;
    public bool WasJustShot;
    public bool CanSeePlayer;
    public Vector3 PlayerPosition;
    public Vector3 PlayerForward;
    public Vector3 LastKnownPlayerPos;
    public float TimeSinceSeen;
    public float PlayerHealth01;
    public bool PlayerDowned;
    public SoundEvent? LatestSound;
    public int VisibleEnemies;
    public Vector3 NearestEnemyPos;
    public float TimeNow;
}

public enum ActionType { Idle, MoveTo, Attack, TakeCover, Investigate, Revive, Suppress, Retreat }

public struct AgentAction
{
    public ActionType Type;
    public Vector3 Target;
    public Vector3[] Path;
    public bool Broadcast;
    public string Reason;
}

public interface IAgentBrain
{
    AgentAction Decide(in Percept p);
}
