using UnityEngine;

// 척후병의 생존 본능은 UnitController.Flee.cs에 있다. 프리팹이 이 부품을 참조하므로 남겨 둔다.
public class SkirmisherAbility : UnitAbility
{
    public override void Initialize(UnitController unit)
    {
        base.Initialize(unit);
        unit.EndRecovery();
    }
}
