using System;
using UnityEngine;

// 소리, 깃발, 흔들림 같은 반응을 게임 규칙에서 떼어 놓는다. 듣는 쪽은 Game/Feedback.cs.
public static class Signals
{
    public enum Kind { Command, Alert, Refuse, BaseDown, Hit, Done, Shot, Capture, Build, Swing, Heal, Upgrade, Retreat, Queue, Cancel, Construct, Research, Pause, Resume, Siege, Hold, Preview, Recover, Joined, Swoosh, Guessed, Ping, Smash, Wave }

    // Shot, Swing을 알릴 때 때린 유닛의 종류. 소리를 고르는 데 쓴다.
    public static UnitType Source;

    // BaseDown을 알릴 때 부서진 것이 내 것인지.
    public static bool Mine;

    public static event Action<Kind, Vector3, Vector3?> Raised;

    // from이 있으면 거기서 목적지까지 화살표를 그린다.
    public static void Raise(Kind kind, Vector3 position, Vector3? from = null) => Raised?.Invoke(kind, position, from);
}
