using UnityEngine;

// 명령이 유닛 AI보다 먼저다. 이동 명령을 받은 병력은 싸우던 적을 두고 목적지로 간다.
// 후퇴, 감시탑, 갈래 바꾸기는 도착할 때까지, 전진은 명령 직후 잠깐 따르고 그 뒤에는 만난 적과 싸운다.
public static class CommandPriority
{
    public const float BREAK_AWAY = 3f;  // 전진 명령 직후 교전을 끊는 시간(초)
    public const float ARRIVE = 6f;      // 목적지에서 이 거리 안이면 도착으로 본다

    public static bool Obey(bool untilArrival, float since, float far, float arrive = ARRIVE) => far > arrive && (untilArrival || since < BREAK_AWAY);
}

public partial class UnitController
{
    public bool HitsAir => !UnitKinds.CannotAttack(unitType) && (unitType == UnitType.SkyBlade || unitType == UnitType.Ark || isRangedUnit && unitType != UnitType.Luminar);

    public bool Obeying
    {
        get
        {
            if (CompareTag("Player") && PlayerBot.AutoPlaying || !Soldier) return false;
            var slot = SquadOrder();
            if (slot != null)
            {
                if (slot.order == ArmySquads.Order.Hold) return false; // 버티기는 거점으로 들어가는 것이 먼저다
                bool stay = slot.order != ArmySquads.Order.Advance || slot.viaHome;
                return CommandPriority.Obey(stay, Time.time - slot.issued, Vector2.Distance(transform.position, slot.point), ArriveRange(slot.point));
            }
            var command = Commander;
            if (Rallying()) // 집결지를 새로 정하면 싸우던 것을 두고 먼저 향한다.
                return CommandPriority.Obey(false, Time.time - MyRally.IssuedAt,
                    Vector2.Distance(transform.position, MyRally.AtTower ? Watchtower.At(0) : MyRally.Target.transform.position));
            if (command == null || command.currentState != TacticalState.Defend) return false;
            if (command.watching && CrossOpen)
                return CommandPriority.Obey(true, 0f, Vector2.Distance(transform.position, Watchtower.At(0)));
            if (command.currentRallyPoint == null) return false;
            return CommandPriority.Obey(command.retreating, Time.time - command.issuedAt,
                                        Vector2.Distance(transform.position, command.currentRallyPoint.position), ArriveRange(command.currentRallyPoint.position));
        }
    }
}
