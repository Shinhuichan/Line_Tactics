using System.Collections.Generic;
using UnityEngine;

// 멀티 핑 4종. 누가 보는지와 횟수 제한은 방장이 정하고, 이 화면에 뜬 핑과 고르는 중인 상태를 여기서 쥔다.
// 그리기는 PingUI.
public static class Pings
{
    public enum Kind { Help, Go, Where, Hi }
    public static readonly string[] Words = { "도와줘!", "간다.", "어디갔지?", "안냥♡" };
    public static readonly string[] Art = { "Ping_Help", "Ping_Go", "Ping_Where", "Ping_Hi" };

    public const float SHOW = 3f, WINDOW = 5f;
    public const int PER_WINDOW = 3;

    public class Ping
    {
        public Kind kind;
        public int seat;   // 찍은 자리(0~3)
        public Vector2 at; // 이 화면의 월드 좌표
        public float until;
    }

    public static readonly List<Ping> Live = new List<Ping>();
    private static readonly List<float>[] sent = { new List<float>(), new List<float>(), new List<float>(), new List<float>() };

    public static bool Armed;            // "핑" 단추를 눌러, 다음에 누른 곳에 찍는다
    public static Vector2? Choosing;     // 네 가지 중 고르는 중인 월드 자리

    public static bool Muted
    {
        get => PlayerPrefs.GetInt("lt.ping.mute", 0) == 1;
        set => PlayerPrefs.SetInt("lt.ping.mute", value ? 1 : 0);
    }

    // 지금 이 화면에서 핑을 찍을 수 있는가. 관전자와 다시 보기는 받기만 한다.
    public static bool Usable => Versus.Active && !Versus.Onlooker && !Replay.Playing &&
                                 GameManager.I != null && GameManager.I.isGameStarted && !GameManager.I.IsGameOver;

    public static void Reset()
    {
        Live.Clear();
        foreach (var times in sent) times.Clear();
        Cancel();
    }

    public static void Cancel()
    {
        Armed = false;
        Choosing = null;
    }

    public static void Open(Vector2 at)
    {
        Armed = false;
        Choosing = at;
    }

    public static void Choose(Kind kind)
    {
        if (Choosing.HasValue && Usable) Versus.SendPing((int)kind, Choosing.Value);
        Cancel();
    }

    // 2대2의 도와줘!·간다.·어디갔지?는 우리 편만 본다. 안냥♡과 1대1의 핑은 모두 본다.
    public static bool Shown(int kind, int from, int to) => !LaneMap.Team || kind == (int)Kind.Hi || from % 2 == to % 2;

    // 방장: 그 자리가 지금 찍어도 되는가(5초에 3번).
    public static bool Allow(int seat, float now)
    {
        var times = sent[seat];
        times.RemoveAll(t => now - t >= WINDOW || t > now);
        if (times.Count >= PER_WINDOW) return false;
        times.Add(now);
        return true;
    }

    public static void Add(int kind, int seat, Vector2 at)
    {
        if (kind < 0 || kind >= Words.Length || seat < 0 || seat >= Seats.COUNT) return;
        if (Muted && !Versus.Onlooker && seat % 2 != Versus.OwnSeat % 2) return; // 상대 핑 끄기
        Live.RemoveAll(p => p.seat == seat && p.kind == (Kind)kind);
        Live.Add(new Ping { kind = (Kind)kind, seat = seat, at = at, until = Time.unscaledTime + SHOW });
        Signals.Raise(Signals.Kind.Ping, new Vector3(at.x, at.y, 0f));
    }

    public static void Tick() => Live.RemoveAll(p => Time.unscaledTime >= p.until);
}
