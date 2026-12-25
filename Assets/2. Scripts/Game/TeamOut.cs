using System.Collections.Generic;
using UnityEngine;

// 2대2 탈락: 한 자리(본진 또는 팀원)의 왕성과 거점이 모두 무너지면 그 자리는 탈락한다. 유닛은 전장에서 빠지고
// 남은 동료가 그 갈래를 넘겨받으며, 무너진 왕성 자리에는 동료의 편만 거점을 지을 수 있다. 두 자리가 모두 탈락하면 패배.
public class TeamOut : MonoBehaviour
{
    private static readonly bool[] main = new bool[2], mate = new bool[2];
    private static int Side(string tag) => tag == "Enemy" ? 1 : 0;

    public static bool Main(string tag) => LaneMap.Team && main[Side(tag)];
    public static bool Mate(string tag) => LaneMap.Team && mate[Side(tag)];
    // 직접 플레이하던 사람이 탈락해 구경만 한다.
    public static bool Watching => Main("Player") && !Arena.Enabled && !Versus.Active && !PlayerBot.AutoPlaying && !Lab.Active;

    // 사람 팀원의 일을 처리하는 동안에는 두 자리를 바꿔 본다(Seats).
    public static void Swap(string tag)
    {
        int side = Side(tag);
        (main[side], mate[side]) = (mate[side], main[side]);
    }

    // 온라인: 받는 사람 눈의 탈락 상태를 네 비트로 보낸다(내 편 본진, 팀원, 상대 본진, 팀원).
    public static int Bits(string mine)
    {
        string other = mine == "Enemy" ? "Player" : "Enemy";
        return (Main(mine) ? 1 : 0) | (Mate(mine) ? 2 : 0) | (Main(other) ? 4 : 0) | (Mate(other) ? 8 : 0);
    }

    // 상대 PC와 관전 화면: 새로 탈락한 자리의 왕성 터를 열고 알린다. 유닛은 받은 목록에서 저절로 빠진다.
    public static void Mirror(int bits)
    {
        if (!LaneMap.Team) return;
        for (int i = 0; i < 4; i++)
        {
            var flags = i % 2 == 0 ? main : mate;
            bool gone = (bits & 1 << i) != 0;
            if (flags[i / 2] == gone) continue;
            flags[i / 2] = gone;
            if (!gone) continue;
            string tag = i < 2 ? "Player" : "Enemy";
            bool mateSeat = i % 2 == 1;
            if (ConstructionManager.I != null) ConstructionManager.I.OpenHome(tag, mateSeat ? LaneMap.MateLane(tag) : LaneMap.MainLane(tag));
            Say(tag, mateSeat);
        }
    }

    private static void Say(string tag, bool mateSeat)
    {
        if (UIManager.I == null) return;
        int team = tag == "Enemy" ? 1 : 0;
        string out_ = Sides.Subject(Sides.Name(team, mateSeat)) + " 탈락했습니다";
        if (team == 1 || Versus.Onlooker) UIManager.I.ShowToast(out_);
        else if (mateSeat) UIManager.I.ShowToast(out_ + ". 그 왕성 자리에 거점을 지을 수 있습니다");
        else UIManager.I.ShowToast($"{out_}. {Sides.Name(0, true)}의 경기를 관전합니다");
    }

    private static readonly List<(string tag, bool mate)> leaving = new List<(string, bool)>();

    public static void Begin()
    {
        main[0] = main[1] = mate[0] = mate[1] = false;
        leaving.Clear();
        new GameObject("[TeamOut]").AddComponent<TeamOut>();
    }

    // 유닛을 빼는 일은 싸움 처리 도중을 피해 다음 프레임에 한다.
    private void Update()
    {
        if (leaving.Count == 0) return;
        foreach (var gone in leaving) Leave(gone.tag, gone.mate);
        leaving.Clear();
    }

    // 짓는 중인 것도 남아 있는 건물로 친다.
    private static bool Holds(string tag, bool mateSeat) => BaseController.activeBases.Exists(b =>
        b != null && !b.IsDestroyed && b.CompareTag(tag) && TeamMate.Owns(b, tag) == mateSeat);

    // 건물이 무너진 그 자리에서 판정한다. 미루면 그사이 BOT이 왕성을 다시 지어 버린다.
    public static void Fallen(string tag)
    {
        var game = GameManager.I;
        if (!LaneMap.Team || game == null || !game.isGameStarted || game.IsGameOver || Versus.Puppet) return;
        int side = Side(tag);
        // 둘 다 살아 있을 때 판정하고, 한쪽이 먼저 빠지면 남은 건물은 모두 동료의 것이 된다.
        bool mainGone = !main[side] && !Holds(tag, false);
        bool mateGone = !mate[side] && !Holds(tag, true);
        if (!mainGone && !mateGone) return;
        if ((main[side] || mainGone) && (mate[side] || mateGone))
        {
            main[side] = mate[side] = true;
            GameManager.I.OnGameEnd(tag == "Enemy");
            return;
        }
        if (mainGone) main[side] = true; else mate[side] = true;
        leaving.Add((tag, mateGone));
    }

    private static void Leave(string tag, bool mateSeat)
    {
        foreach (var b in BaseController.activeBases)
            if (b != null)
                for (int i = b.garrisonedUnits.Count - 1; i >= 0; i--)
                {
                    var u = b.garrisonedUnits[i];
                    if (u == null || u.mate != mateSeat || !u.CompareTag(tag)) continue;
                    b.garrisonedUnits.RemoveAt(i);
                    u.Retire();
                }
        foreach (var u in UnitController.activeUnits.ToArray())
            if (u != null && !u.isDead && u.mate == mateSeat && u.CompareTag(tag)) u.Retire();
        if (!mateSeat && SpawnManager.I != null) SpawnManager.I.DropOrders(tag);
        if (ConstructionManager.I != null) ConstructionManager.I.OpenHome(tag, mateSeat ? LaneMap.MateLane(tag) : LaneMap.MainLane(tag));

        Say(tag, mateSeat);
    }
}
