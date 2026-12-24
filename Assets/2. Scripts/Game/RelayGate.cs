using System;

// 인터넷 방(중계 서버)을 여는 문. Unity Relay를 쓰는 부분(Relay/UnityRelay.cs)이 시작할 때 채운다.
public static class RelayGate
{
    // 중계 서버에 다녀오는 일 하나. 다녀오면 Done이 되고, 실패하면 Link 없이 까닭(Words)만 있다.
    public sealed class Request
    {
        public bool Done, Cancelled;
        public string Words = "", Code = "";
        public IRelayLink Link;
    }

    public static Func<int, Request> Host;     // 받을 수 있는 연결 수
    public static Func<string, Request> Join;  // 방 코드
}
