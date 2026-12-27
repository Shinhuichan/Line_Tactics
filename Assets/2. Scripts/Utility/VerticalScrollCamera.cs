using UnityEngine;
using UnityEngine.EventSystems;

public class VerticalScrollCamera : MonoBehaviour
{
    [Header("🎮 이동 설정")]
    [Tooltip("WASD 키를 눌렀을 때의 이동 속도입니다.")]
    public float keyboardSpeed = 20f;

    [Tooltip("마우스를 화면 가장자리에 댔을 때의 이동 속도입니다.")]
    public float edgeScrollSpeed = 20f;

    [Tooltip("화면 가장자리 감지 두께(픽셀)입니다. 마우스가 이 영역 안에 들어가면 이동합니다.")]
    public float edgeThickness = 20f;

    [Tooltip("이동의 부드러움 정도입니다. 작을수록 빠릿하고, 클수록 부드럽게 미끄러집니다. (추천: 0.1 ~ 0.3)")]
    public float smoothTime = 0.2f;

    [Header("🚧 맵 제한 설정 (Gizmos 확인 가능)")]
    [Tooltip("카메라가 갈 수 있는 가장 아래쪽 Y좌표입니다.")]
    public float minY = -50f;

    [Tooltip("카메라가 갈 수 있는 가장 위쪽 Y좌표입니다.")]
    public float maxY = 50f;

    [Header("옵션")]
    [Tooltip("마우스 가장자리 이동 기능을 켤지 여부입니다.")]
    public bool useEdgeScrolling = true;
    
    [Tooltip("게임 시작 시 마우스 커서를 게임 화면 안에 가둘지 여부입니다. (창 모드에서 유용)")]
    public bool confineCursor = true;

    // 내부 변수
    private Vector3 _targetPosition;
    private Vector3 _currentVelocity; // SmoothDamp용 참조 변수

    private const float SIDE_ROOM = 0.35f; // 화면 절반 폭에 대한 비율
    private const float MIN_SIZE = 12f, SPARE = 4f; // 가장 크게 볼 때의 화면 높이 절반, 조작 창 뒤를 볼 수 있는 여유
    private Camera _view;
    private float _baseSize, _baseX;
    private Vector3 _lastMouse;

    // 가로 화면(카메라를 90도 돌린 상태)인가
    private bool Turned => Mathf.Abs(transform.eulerAngles.z) > 1f;

    public void JumpTo(float y)
    {
        _targetPosition.y = y;
        ClampTarget();
    }

    // 가로 화면: 확대해 보는 중에는 갈래(x)까지 맞춰 비춘다.
    public void JumpTo(float x, float y)
    {
        // 전체 보기에서는 위아래가 다 보이므로 좌우로만 옮긴다.
        if (Turned && _view != null && _view.orthographicSize < _baseSize - 0.1f) _targetPosition.x = x;
        JumpTo(y);
    }

    private static float _keptZoom = 1f; // 확대 배율. 판을 시작할 때는 본진을 비추며 START_ZOOM으로 맞춘다.
    private const float START_ZOOM = 0.55f; // 가장 넓게 볼 때의 화면 높이에 대한 비율

    // 판을 시작할 때: 내 본진을 확대해서 바로 비춘다.
    public void StartAt(Vector3 home)
    {
        if (_view == null) _view = GetComponent<Camera>();
        if (_view == null || !Turned || _baseSize <= 0f) { JumpTo(home.y); return; }
        float size = Mathf.Clamp(_baseSize * START_ZOOM, Mathf.Min(MIN_SIZE, _baseSize), _baseSize);
        _view.orthographicSize = size;
        _keptZoom = size / _baseSize;
        // 아래 조작 창만큼 카메라를 화면 아래로 내려 둔 것도 배율에 맞춰 줄인다.
        _targetPosition.x = home.x + _baseX * _keptZoom;
        _targetPosition.y = home.y;
        ClampTarget();
        transform.position = _targetPosition;
        _currentVelocity = Vector3.zero;
    }

    // 가장 넓게 볼 때 1, 확대할수록 0에 가까워진다.
    public static float ZoomedOut => Mathf.Clamp01((_keptZoom - 0.4f) / 0.6f);

    void Start()
    {
        // 시작 시 현재 카메라 위치를 목표 지점으로 설정 (튀는 현상 방지)
        _targetPosition = transform.position;
        _view = GetComponent<Camera>();
        if (_view != null) _baseSize = _view.orthographicSize;
        _baseX = transform.position.x;
        if (_view != null && Turned) _view.orthographicSize = Mathf.Max(MIN_SIZE, _baseSize * _keptZoom);

        if (confineCursor && GameSettings.ConfineCursor)
        {
            Cursor.lockState = CursorLockMode.Confined; // 마우스가 게임 창 밖으로 나가지 않음
        }
    }

    void Update()
    {
        if (GameSettings.MenuOpen) return;
        Zoom();
        HandleInput();
        MoveCamera();
    }

    private static bool OverUI => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject() || HudBlock.Over(Input.mousePosition);

    // 마우스 휠로 확대·축소한다. 마우스가 가리키는 곳이 제자리에 남는다. Home 키는 전체 보기.
    void Zoom()
    {
        if (!Turned || _view == null || !_view.orthographic) return;
        if (Input.GetKeyDown(KeyCode.Home))
        {
            _view.orthographicSize = _baseSize;
            _keptZoom = 1f;
            _targetPosition.x = _baseX;
            ClampTarget();
            return;
        }
        float factor;
        Vector3 focus;
        if (TouchInput.Active) // 두 손가락을 벌리면 확대한다. 두 손가락 가운데가 제자리에 남는다.
        {
            factor = 1f / TouchInput.Pinch;
            focus = TouchInput.Center;
        }
        else
        {
            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) < 0.01f || OverUI) return;
            factor = 1f - wheel * 0.12f;
            focus = Input.mousePosition;
        }
        float before = _view.orthographicSize;
        float after = Mathf.Clamp(before * factor, Mathf.Min(MIN_SIZE, _baseSize), _baseSize);
        if (Mathf.Approximately(before, after)) return;
        Vector3 pointed = _view.ScreenToWorldPoint(focus);
        Vector3 shift = (pointed - transform.position) * (1f - after / before);
        shift.z = 0f;
        _view.orthographicSize = after;
        _keptZoom = after / _baseSize;
        _targetPosition = transform.position + shift;
        ClampTarget();
        transform.position = _targetPosition;
        _currentVelocity = Vector3.zero;
    }

    void HandleInput()
    {
        // x는 화면 오른쪽, y는 화면 위쪽. 키보드(WASD, 화살표)와 화면 가장자리.
        Vector2 push = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")) * keyboardSpeed;
        if (useEdgeScrolling && GameSettings.EdgeScroll && !TouchInput.Active) // 손가락은 마지막 자리가 남아 있어 가장자리로 밀지 않는다
        {
            Vector3 mouse = Input.mousePosition;
            if (mouse.x >= Screen.width - edgeThickness) push.x += edgeScrollSpeed;
            else if (mouse.x <= edgeThickness) push.x -= edgeScrollSpeed;
            // 위아래 가장자리에는 버튼이 있으므로 창 위에서는 밀지 않는다.
            if (!OverUI)
            {
                if (mouse.y >= Screen.height - edgeThickness) push.y += edgeScrollSpeed;
                else if (mouse.y <= edgeThickness) push.y -= edgeScrollSpeed;
            }
        }
        float zoom = _view != null && _baseSize > 0f ? _view.orthographicSize / _baseSize : 1f;
        if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) push *= 2f;
        push *= GameSettings.CameraSpeed * zoom * Time.unscaledDeltaTime; // 배속과 일시정지에 영향받지 않는다

        if (!Turned) { _targetPosition += Vector3.up * push.y; }
        else
        {
            _targetPosition += transform.rotation * (Vector3)push;
            // 가운데 버튼을 누른 채 끌면 지도를 잡아 옮긴다.
            if (Input.GetMouseButtonDown(2)) _lastMouse = Input.mousePosition;
            if (Input.GetMouseButton(2) && _view != null)
            {
                _targetPosition -= transform.rotation * (Input.mousePosition - _lastMouse) * (2f * _view.orthographicSize / Screen.height);
                _lastMouse = Input.mousePosition;
            }
        }
        // 손가락 하나로 끌면 지도를 잡아 옮긴다.
        if (_view != null && TouchInput.Pan != Vector2.zero)
        {
            Vector3 drag = transform.rotation * (Vector3)TouchInput.Pan * (2f * _view.orthographicSize / Screen.height);
            _targetPosition -= drag;
            ClampTarget();
            transform.position = _targetPosition; // 손가락에 바로 붙는다
            _currentVelocity = Vector3.zero;
        }
        ClampTarget();
    }

    // 맵 밖으로 나가지 않게 가둔다. 확대할수록 움직일 수 있는 범위가 넓어진다.
    private void ClampTarget()
    {
        _targetPosition.z = transform.position.z; // 깊이 고정
        if (!Turned || _view == null)
        {
            _targetPosition.y = Mathf.Clamp(_targetPosition.y, minY, maxY);
            _targetPosition.x = transform.position.x;
            return;
        }
        float size = _view.orthographicSize, free = Mathf.Max(0f, _baseSize - size) + SPARE;
        _targetPosition.x = Mathf.Clamp(_targetPosition.x, _baseX - free, _baseX + free);
        // 양옆의 조작 창에 가린 맵과 글자를 볼 수 있게, 맵 끝보다 더 옆으로도 옮긴다.
        float room = Mathf.Max(0f, HorizontalView.HALF_LENGTH - size * _view.aspect) + size * _view.aspect * SIDE_ROOM;
        _targetPosition.y = Mathf.Clamp(_targetPosition.y, -room, room);
    }

    void MoveCamera()
    {
        // 🌟 [핵심] 목표 지점까지 부드럽게 감속하며 이동 (SmoothDamp)
        // Lerp보다 훨씬 자연스러운 관성 효과를 줍니다.
        transform.position = Vector3.SmoothDamp(transform.position, _targetPosition, ref _currentVelocity, smoothTime,
                                                Mathf.Infinity, Time.unscaledDeltaTime);
    }

    // 🎨 에디터에서 이동 가능 범위를 눈으로 보여주는 기능
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        
        // 현재 X, Z축을 기준으로 위아래 선을 그립니다.
        Vector3 top = new Vector3(transform.position.x, maxY, 0);
        Vector3 bottom = new Vector3(transform.position.x, minY, 0);
        
        // 상한선 표시
        Gizmos.DrawLine(top + Vector3.left * 5, top + Vector3.right * 5);
        Gizmos.DrawSphere(top, 0.5f);
        
        // 하한선 표시
        Gizmos.DrawLine(bottom + Vector3.left * 5, bottom + Vector3.right * 5);
        Gizmos.DrawSphere(bottom, 0.5f);
        
        // 두 선을 잇는 세로선
        Gizmos.DrawLine(top, bottom);
    }
}