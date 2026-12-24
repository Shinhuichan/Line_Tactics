using UnityEngine;

// 손가락 움직임을 누르기, 길게 누르기, 끌기, 두 손가락 확대로 가린다.
// Unity의 입력에 기대지 않아 모의 시험에서 그대로 돌릴 수 있다.
public sealed class TouchGesture
{
    public const float LONG = 0.45f; // 이만큼 가만히 누르고 있으면 길게 누르기(마우스 오른쪽 단추)

    public bool Tapped { get; private set; }      // 이번 프레임에 짧게 눌렀다 뗐다
    public bool LongNow { get; private set; }     // 이번 프레임에 길게 누르기가 되었다
    public bool Long { get; private set; }        // 지금(또는 방금 뗀) 누르기가 길게 누르기였다
    public bool Down { get; private set; }        // 손가락이 닿아 있다
    public bool OnUI { get; private set; }        // 창이나 단추 위에서 시작했다
    public Vector2 At { get; private set; }       // 마지막 손가락 자리(두 손가락이면 가운데)
    public Vector2 Pan { get; private set; }      // 전장을 끄는 거리(이번 프레임)
    public float Pinch { get; private set; } = 1f; // 두 손가락 사이가 벌어진 비율(이번 프레임)

    private Vector2 start;
    private float since, spread;
    private bool moved, multi;

    public void Step(int fingers, Vector2 first, Vector2 second, float now, bool overUI, float slop)
    {
        Tapped = LongNow = false;
        Pan = Vector2.zero;
        Pinch = 1f;

        if (fingers <= 0)
        {
            if (Down) Tapped = !moved && !multi && !Long && !OnUI;
            Down = false;
            return;
        }

        if (!Down)
        {
            Down = true;
            moved = multi = Long = false;
            OnUI = overUI;
            start = At = first;
            since = now;
        }

        if (fingers >= 2)
        {
            Vector2 middle = (first + second) * 0.5f;
            float apart = Vector2.Distance(first, second);
            if (!multi || spread < 0f) { multi = true; spread = apart; At = middle; return; }
            if (!OnUI)
            {
                Pan = middle - At;
                if (spread > 1f && apart > 1f) Pinch = apart / spread;
            }
            spread = apart;
            At = middle;
            return;
        }

        // 두 손가락 뒤에 하나를 떼면 남은 손가락은 끌기만 한다. 자리가 튀지 않게 한 프레임을 건너뛴다.
        if (multi && spread >= 0f) { spread = -1f; At = first; moved = true; return; }

        if (!moved && Vector2.Distance(first, start) > slop)
        {
            moved = true;
            if (!OnUI) Pan = first - start;
        }
        else if (moved && !OnUI) Pan = first - At;
        At = first;

        if (!moved && !multi && !Long && now - since >= LONG) { Long = true; LongNow = true; }
    }
}
