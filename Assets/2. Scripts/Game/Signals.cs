using System;
using UnityEngine;

// 소리, 깃발, 흔들림 같은 반응을 게임 규칙에서 떼어 놓는다. 듣는 쪽은 Game/Feedback.cs.
public static class Signals
{
    public enum Kind { Command, Alert, Refuse, BaseDown, Hit, Done, Shot, Capture, Build }

    public static event Action<Kind, Vector3, Vector3?> Raised;

    // from이 있으면 거기서 목적지까지 화살표를 그린다.
    public static void Raise(Kind kind, Vector3 position, Vector3? from = null) => Raised?.Invoke(kind, position, from);
}
