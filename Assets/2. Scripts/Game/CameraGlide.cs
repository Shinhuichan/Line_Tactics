using UnityEngine;

// 관전 카메라의 움직임. 목표가 갑자기 바뀌어도 속도가 끊기지 않게 천천히 출발하고 천천히 선다.
// 멀리 갈 때는 가는 동안 화면을 넓혔다가 닿으면서 다시 좁혀, 지도 위를 날아가듯 보이게 한다.
public class CameraGlide
{
    private const float AIM = 0.22f;      // 목표가 튀는 것을 무디게 하는 시간
    private const float TRAVEL = 0.75f;   // 남은 거리의 이만큼까지 화면을 넓힌다
    private const float DEAD = 0.12f;     // 화면 크기의 이만큼 안에서 흔들리는 목표는 따라가지 않는다
    private const float LOOSE = 0.15f;    // 크기가 이 비율 안에서 바뀌면 그대로 둔다
    private const float WIDEST = 38f;
    private const float JUMP = 8f;        // 목표가 한 번에 이만큼 옮겨 가면 장면이 바뀐 것
    private const float ZOOM_JUMP = 0.45f; // 크기가 한 번에 이만큼(로그) 바뀌어도 장면이 바뀐 것

    public Vector2 At { get; private set; }
    public float Size { get; private set; } = 20f;

    private Vector2 aim, held, speed;
    private float heldSize = 20f, zoomSpeed;

    // 장면이 바뀔 때의 비행: 정해진 시간 동안 천천히 떠나 천천히 닿는다.
    private Vector2 lastGoal, from, carry;
    private float lastGoalSize = 20f, fromSize, rise, flown, duration;
    public bool Flying { get; private set; }

    // 손으로 움직인 화면에서 이어 받을 때
    public void Sync(Vector2 at, float size)
    {
        At = aim = held = lastGoal = at;
        Size = heldSize = lastGoalSize = Mathf.Max(1f, size);
        Flying = false;
        speed = Vector2.zero;
        zoomSpeed = 0f;
    }

    // calm: 자동 카메라와 따라보기. 작은 흔들림은 무시한다. time: 대략 목표에 닿는 데 걸리는 시간
    public void Step(Vector2 goal, float goalSize, float dt, float time, bool calm)
    {
        if (dt <= 0f) return;
        dt = Mathf.Min(dt, 0.05f); // 화면이 잠깐 멈췄다 돌아와도 튀지 않게
        goalSize = Mathf.Max(1f, goalSize);
        bool jumped = (goal - lastGoal).magnitude > JUMP || Mathf.Abs(Mathf.Log(goalSize / lastGoalSize)) > ZOOM_JUMP;
        lastGoal = goal;
        lastGoalSize = goalSize;
        if (jumped) Launch(goal, goalSize, time);

        if (calm)
        {
            float room = goalSize * DEAD;
            Vector2 off = goal - held;
            float far = off.magnitude;
            if (far > room) held = goal - off * (room / far);
            if (Mathf.Abs(goalSize - heldSize) > heldSize * LOOSE) heldSize = goalSize;
        }
        else { held = goal; heldSize = goalSize; }

        if (Flying) { Fly(dt); return; }

        aim = Vector2.Lerp(aim, held, 1f - Mathf.Exp(-dt / AIM));

        // 임계 감쇠 용수철: 지나치지 않고 가장 빨리 닿는다.
        float rate = 2f / Mathf.Max(0.05f, time);
        float x = rate * dt, fade = 1f / (1f + x + 0.48f * x * x + 0.235f * x * x * x);
        Vector2 gap = At - aim;
        Vector2 push = (speed + gap * rate) * dt;
        speed = (speed - push * rate) * fade;
        At = aim + (gap + push) * fade;

        // 크기는 비율로 바꿔 확대와 축소가 같은 빠르기로 보이게 한다.
        float want = Mathf.Max(heldSize, Mathf.Min(WIDEST, (held - At).magnitude * TRAVEL));
        float now = Mathf.Log(Size), to = Mathf.Log(Mathf.Max(1f, want));
        float zoomRate = rate * (to > now ? 1.8f : 0.8f); // 넓힐 때는 빨리, 좁힐 때는 천천히
        float z = zoomRate * dt, zfade = 1f / (1f + z + 0.48f * z * z + 0.235f * z * z * z);
        float zgap = now - to;
        float zpush = (zoomSpeed + zgap * zoomRate) * dt;
        zoomSpeed = (zoomSpeed - zpush * zoomRate) * zfade;
        Size = Mathf.Exp(to + (zgap + zpush) * zfade);
    }

    // 지금 움직이던 빠르기를 이어 받아 출발하므로 비행 중에 목표가 또 바뀌어도 끊기지 않는다.
    private void Launch(Vector2 goal, float goalSize, float time)
    {
        float far = (goal - At).magnitude;
        float zoomed = Mathf.Abs(Mathf.Log(goalSize / Size));
        carry = speed;
        from = At;
        fromSize = Size;
        held = goal;
        heldSize = goalSize;
        duration = Mathf.Clamp(time * 1.4f + far / 60f + zoomed * 0.25f, 0.55f, 2.8f);
        // 먼 곳으로 갈 때는 가운데에서 화면을 넓혀 어디로 가는지 보이게 한다.
        rise = Mathf.Max(0f, Mathf.Min(WIDEST, far * 0.55f) - Mathf.Max(fromSize, goalSize));
        flown = 0f;
        Flying = true;
    }

    private void Fly(float dt)
    {
        Vector2 before = At;
        flown += dt / duration;
        float t = Mathf.Clamp01(flown), rest = 1f - t;
        float w = t * t * t * (t * (t * 6f - 15f) + 10f); // 처음과 끝의 빠르기와 가속이 0
        At = Vector2.Lerp(from, held, w) + carry * (duration * t * rest * rest * rest);
        float arc = Mathf.Sin(t * Mathf.PI);
        Size = Mathf.Exp(Mathf.Lerp(Mathf.Log(fromSize), Mathf.Log(heldSize), w)) + arc * arc * rise;
        speed = (At - before) * (1f / dt);
        if (t < 1f) return;
        Flying = false;
        aim = At = held;
        Size = heldSize;
        speed = Vector2.zero;
        zoomSpeed = 0f;
    }
}
