using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace LineTacticsArt
{
    /// <summary>UnitController 의 상태를 읽어 방향별 애니메이션을 재생한다. 게임 상태는 바꾸지 않는다.</summary>
    public sealed class UnitSkin : MonoBehaviour
    {
        static readonly FieldInfo lastAttackField =
            typeof(UnitController).GetField("lastAttackTime", BindingFlags.Instance | BindingFlags.NonPublic);

        static Sprite ringSprite;
        static bool quitting;

        UnitController unit;
        SpriteRenderer original, body, ring;
        UnitSheet sheet;
        WorkerAbility worker;
        ShielderAbility shielder;
        SpearmanAbility spearman;
        MageAbility mage;
        ArcherAbility archer;
        CavalryAbility cavalry;
        SwordsmanAbility swordsman;

        Anim current = Anim.Idle;
        float started, holdUntil, lastAttack, movingUntil, lastScale;
        bool wasStealthed, wasFury, ready;
        Vector3 lastPosition;
        int direction;
        UnitType builtFor;

        static readonly List<UnitSkin> Defenders = new List<UnitSkin>();
        BaseController post;
        int slot;
        Canvas bars;
        float barHeight;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            quitting = false;
            Defenders.Clear();
            Application.quitting -= OnQuit;
            Application.quitting += OnQuit;
        }

        static void OnQuit() { quitting = true; }

        void Build()
        {
            unit = GetComponent<UnitController>();
            if (unit == null || !Table.Find(unit.unitType, out sheet)) return;
            builtFor = unit.unitType;

            if (original == null) original = GetComponent<SpriteRenderer>();
            worker = GetComponent<WorkerAbility>();
            shielder = GetComponent<ShielderAbility>();
            spearman = GetComponent<SpearmanAbility>();
            mage = GetComponent<MageAbility>();
            archer = GetComponent<ArcherAbility>();
            cavalry = GetComponent<CavalryAbility>();
            swordsman = GetComponent<SwordsmanAbility>();

            if (body == null)
            {
                body = NewRenderer("LTSkin");
                ring = NewRenderer("LTTeamRing");
                ring.sprite = Ring();
                // 체력바가 그림에 가려지지 않게 한다.
                bars = GetComponentInChildren<Canvas>(true);
                if (bars != null)
                {
                    bars.sortingOrder = 2;
                    barHeight = Mathf.Abs(bars.transform.position.y - transform.position.y);
                }
            }
            ready = true;
            ResetState();
        }

        /// <summary>머리 위 표시를 놓을 자리.</summary>
        public Vector3 Head => body != null && body.enabled
            ? body.transform.position + View.Up * (1.9f * body.transform.localScale.y * transform.lossyScale.y)
            : transform.position + View.Up * 1.2f;

        SpriteRenderer NewRenderer(string objectName)
        {
            var child = new GameObject(objectName);
            child.transform.SetParent(transform, false);
            return child.AddComponent<SpriteRenderer>();
        }

        void OnEnable() { if (ready) ResetState(); }

        void ResetState()
        {
            current = Anim.Idle;
            LeavePost();
            started = Time.time + Random.value;
            holdUntil = 0f;
            lastAttack = ReadLastAttack();
            lastPosition = transform.position;
            lastScale = transform.localScale.x;
            wasStealthed = wasFury = false;
        }

        float ReadLastAttack() => lastAttackField != null && unit != null ? (float)lastAttackField.GetValue(unit) : 0f;

        bool Upgraded(string key) => UpgradeManager.I != null && UpgradeManager.I.IsAbilityActive(key, gameObject.tag);

        void Play(Anim anim, float seconds)
        {
            current = anim;
            started = Time.time;
            holdUntil = Time.time + seconds;
        }

        float Length(Anim anim) => Library.Frames[(int)anim] / Library.Fps[(int)anim];

        /// <summary>업그레이드를 마치면 공격 대신 특수 동작을 쓰는 유닛들.</summary>
        Anim AttackAnim()
        {
            switch (unit.unitType)
            {
                case UnitType.Medusa: return Upgraded("VIPER_VENOM") ? Anim.Special : Anim.Attack;
                case UnitType.Trumpeter: return Upgraded("SLAUGHTER_HORN") ? Anim.Special : Anim.Attack;
                case UnitType.Skirmisher: return Upgraded("SKIRMISHER_FRENZY") ? Anim.Special : Anim.Attack;
                case UnitType.Harpooner: return Upgraded("ENHANCED_HARPOON") ? Anim.Special : Anim.Attack;
                case UnitType.Ballista: return Upgraded("ELECTRIC_ARROW") ? Anim.Special : Anim.Attack;
                case UnitType.Bomber: return Upgraded("KAMIKAZE") ? Anim.Special : Anim.Attack;
                case UnitType.Succubus: return Upgraded("Harvest") || Upgraded("HARVEST") ? Anim.Special : Anim.Attack;
                default: return Anim.Attack;
            }
        }

        void Choose()
        {
            float now = Time.time;
            Vector3 position = transform.position;
            if ((position - lastPosition).sqrMagnitude > 0.0001f * Time.deltaTime) movingUntil = now + 0.15f;
            lastPosition = position;
            bool moving = now < movingUntil;

            // 죽었지만 능력이 연출 중이라 아직 남아 있는 경우 (자폭병, 열기구)
            if (unit.isDead)
            {
                Anim dying = unit.unitType == UnitType.Bomber ? AttackAnim()
                           : unit.unitType == UnitType.Balloon ? Anim.Special : Anim.Death;
                if (current != dying) Play(dying, 99f);
                return;
            }

            float attackTime = ReadLastAttack();
            if (attackTime > lastAttack)
            {
                lastAttack = attackTime;
                if (unit.unitType != UnitType.Bomber)
                    Play(AttackAnim(), Mathf.Clamp(unit.attackCooldown, 0.25f, 0.9f));
            }

            // 한 번만 보여 주는 특수 동작
            if (unit.isStealthed && !wasStealthed) Play(Anim.Special, Length(Anim.Special));
            wasStealthed = unit.isStealthed;

            bool fury = swordsman != null && swordsman.isFuryActive;
            if (fury && !wasFury) Play(Anim.Special, Length(Anim.Special));
            wasFury = fury;

            float scale = transform.localScale.x;
            if (unit.unitType == UnitType.Giant && scale > lastScale + 0.01f && scale < 1.45f && lastScale < 1.45f)
                Play(Anim.Special, Length(Anim.Special));
            lastScale = scale;

            // 시전 중에는 계속 특수 동작
            bool casting = (spearman != null && spearman.isCasting) || (mage != null && mage.isCastingLava)
                || (archer != null && archer.isCastingFire) || (shielder != null && (shielder.isSwitching || shielder.isStanceOn && !moving))
                || (cavalry != null && cavalry.isRetreating);
            if (casting)
            {
                if (current != Anim.Special) Play(Anim.Special, 0.1f);
                holdUntil = Mathf.Max(holdUntil, now + 0.05f);
            }

            if (now < holdUntil) return;

            Anim next = moving ? Anim.Walk : Anim.Idle;
            if (!moving && IsBusyWorking()) next = Anim.Attack;
            if (next != current) { current = next; started = now; }
        }

        bool IsBusyWorking()
        {
            if (worker != null)
            {
                string state = worker.currentState.ToString();
                return state == "Mining" || state.Contains("Build") || state.Contains("Construct") || state.Contains("Repair");
            }
            // 기수병과 치유병은 공격 시각이 없으므로, 근처에 대상이 있으면 지원 동작을 반복한다.
            if (unit.unitType != UnitType.FlagBearer && unit.unitType != UnitType.Healer) return false;
            var units = UnitController.activeUnits;
            for (int i = 0; i < units.Count; i++)
            {
                UnitController other = units[i];
                if (other == null || other == unit || !other.CompareTag(gameObject.tag)) continue;
                if ((other.transform.position - transform.position).sqrMagnitude > 9f) continue;
                if (unit.unitType == UnitType.FlagBearer || other.currentHP < other.maxHP) return true;
            }
            return false;
        }

        void LateUpdate()
        {
            if (!ready || builtFor != unit.unitType) Build();
            if (!ready) return;

            if (!unit.isPetrified)
            {
                Choose();
                // 화면에서 바라보는 방향: 0 = 아래(S), 반시계 방향으로 45도씩
                Vector3 forward = transform.up;
                float degrees = Mathf.Atan2(forward.y, forward.x) * Mathf.Rad2Deg;
                direction = Mathf.RoundToInt(Mathf.Repeat(degrees - View.Roll + 90f, 360f) / 45f) % Library.Directions;
            }

            int n = Library.Frames[(int)current];
            int frame = Mathf.FloorToInt(Mathf.Max(0f, Time.time - started) * Library.Fps[(int)current]);
            if (current == Anim.Idle || current == Anim.Walk) frame %= n;
            else if (current == Anim.Attack && (worker != null || unit.unitType == UnitType.FlagBearer || unit.unitType == UnitType.Healer)) frame %= n;
            else if (shielder != null && current == Anim.Special) frame = Mathf.Min(frame, 7);
            else frame = Mathf.Min(frame, n - 1);
            if (unit.isPetrified) frame = 0;

            Sprite sprite = Library.Unit(sheet, current, direction, frame);
            if (original != null) original.enabled = sprite == null;   // 시트가 없으면 원래 모습 유지
            body.enabled = ring.enabled = sprite != null;
            if (sprite == null) return;
            body.sprite = sprite;

            Place();

            Color tint = Color.white;
            if (unit.isPetrified) tint = new Color(0.55f, 0.55f, 0.6f);
            else if (unit.isSleeping) tint = new Color(0.65f, 0.65f, 1f);
            else if (unit.isPoisoned) tint = new Color(0.75f, 1f, 0.7f);
            if (swordsman != null && swordsman.isFuryActive) tint = new Color(1f, 0.72f, 0.66f);
            if (unit.isStealthed) tint.a = 0.4f;
            body.color = tint;
        }

        /// <summary>부모가 회전해도 그림은 똑바로 서 있게 하고, 크기를 맞춘다.</summary>
        void Place()
        {
            float current_ = transform.localScale.x;
            // 거인병은 업그레이드 시 코드가 크기를 1, 1.25, 1.5 로 덮어쓴다.
            float growth = unit.unitType == UnitType.Giant
                ? (Mathf.Approximately(current_, 1.5f) && !Upgraded("GIANT_GROWTH_2") ? 1f : current_)
                : current_ / sheet.prefabScale;
            float world = Art.WorldPerModelUnit * sheet.worldScale * growth;

            Vector3 parent = transform.lossyScale;
            Vector3 local = new Vector3(world / Mathf.Max(0.001f, parent.x), world / Mathf.Max(0.001f, parent.y), 1f);
            Vector3 feet = transform.position - View.Up * (0.4f * world);

            // 같은 정렬 순서 안에서는 깊이(z)로 앞뒤를 정한다. 화면 아래쪽일수록 앞, 공중 유닛은 더 앞.
            float depth = View.Depth(feet) - (unit.isFlyingUnit ? 0.3f : 0f);
            feet.z = transform.position.z + depth;

            bool onBuilding = IsDefender && ManPost(ref feet);
            if (onBuilding)
            {
                // 건물 그림에 맞춘 크기. 성채 유닛은 건물보다 작아 보이게 한다.
                world = post.GetComponent<PropSkin>().ModelScale * DefenderSize;
                local = new Vector3(world / Mathf.Max(0.001f, parent.x), world / Mathf.Max(0.001f, parent.y), 1f);
            }

            Transform b = body.transform;
            b.SetPositionAndRotation(feet, View.Rotation);
            b.localScale = local;
            body.sortingOrder = 1;

            Transform r = ring.transform;
            r.SetPositionAndRotation(new Vector3(feet.x, feet.y, transform.position.z + 0.5f), View.Rotation);
            r.localScale = new Vector3(local.x, local.y * 0.6f, 1f);
            ring.sortingOrder = 1;
            ring.color = CompareTag("Player") ? new Color(0.15f, 0.55f, 1f, 0.9f) : new Color(1f, 0.2f, 0.15f, 0.9f);
            if (onBuilding) ring.enabled = false; // 건물의 고리가 이미 팀을 알려 준다.
            if (onBuilding && bars != null)
                {
                Vector3 bar = feet + View.Up * (0.4f * world + barHeight);
                bar.z = bars.transform.position.z;
                bars.transform.position = bar;
            }
        }

        // ───────── 성채 유닛: 건물 위에 세우기 ─────────
        const float DefenderSize = 0.62f;

        bool IsDefender => unit.IsStaticUnit || unit.unitType.ToString() == "Sentinel";

        bool ManPost(ref Vector3 feet)
        {
            if (post == null || !post.isActiveAndEnabled)
            {
                LeavePost();
                float best = 16f; // 4 유닛 안의 가장 가까운 아군 건물
                foreach (var b in BaseController.activeBases)
                {
                    if (b == null || !b.CompareTag(gameObject.tag)) continue;
                    float d = ((Vector2)(b.transform.position - transform.position)).sqrMagnitude;
                    if (d < best) { best = d; post = b; }
                }
                if (post == null) return false;
                slot = 0;
                while (Defenders.Exists(o => o != this && o.post == post && o.slot == slot)) slot++;
                Defenders.Add(this);
            }

            var prop = post.GetComponent<PropSkin>();
            if (prop == null || prop.ModelScale <= 0f) return false;
            Vector3 spot = Spot(prop.Sheet.name, slot);
            // 38도 카메라로 구운 그림이므로 모형 좌표를 같은 각도로 화면에 옮긴다.
            float up = spot.y * Mathf.Sin(Library.Elevation * Mathf.Deg2Rad) + spot.z * Mathf.Cos(Library.Elevation * Mathf.Deg2Rad);
            feet = prop.Ground + (View.Right * spot.x + View.Up * up) * prop.ModelScale;
            feet.z = prop.Ground.z - 0.02f + up * 0.001f; // 건물보다 앞, 아래쪽일수록 더 앞
            return true;
        }

        /// <summary>건물 그림에서 slot 번째 성채 유닛이 설 자리(모형 좌표).</summary>
        static Vector3 Spot(string building, int slot)
        {
            Vector3[] spots;
            if (building == "Castle_Humanic") spots = CastleSpots;
            else if (building == "Castle_Demonic") spots = FortressSpots;
            else if (building == "Castle_Angelic") spots = SanctumSpots;
            else spots = HutSpots;
            if (slot < spots.Length) return spots[slot];
            int extra = slot - spots.Length; // 자리가 차면 앞마당에 줄지어 선다.
            return new Vector3(((extra % 5) - 2) * 1.1f, -3.2f - 0.7f * (extra / 5), 0f);
        }

        static readonly Vector3[] CastleSpots =
        {
            new Vector3(0f, -1.85f, 1.75f), new Vector3(-1.3f, -1.75f, 1.25f), new Vector3(1.3f, -1.75f, 1.25f),
            new Vector3(-1.95f, -0.4f, 1.25f), new Vector3(1.95f, -0.4f, 1.25f), new Vector3(0f, 0.55f, 2.7f)
        };
        static readonly Vector3[] FortressSpots =
        {
            new Vector3(-1.3f, -2.1f, 0.3f), new Vector3(1.3f, -2.1f, 0.3f), new Vector3(-2.4f, -1.1f, 0.4f),
            new Vector3(2.4f, -1.1f, 0.4f), new Vector3(0f, -2.9f, 0.1f), new Vector3(0f, -1.0f, 2.0f)
        };
        static readonly Vector3[] SanctumSpots =
        {
            new Vector3(0f, -1.6f, 1.0f), new Vector3(-1.3f, -1.3f, 0.8f), new Vector3(1.3f, -1.3f, 0.8f),
            new Vector3(-2.4f, -0.5f, 0.8f), new Vector3(2.4f, -0.5f, 0.8f)
        };
        static readonly Vector3[] HutSpots =
        {
            new Vector3(-1.6f, -1.3f, 0f), new Vector3(1.6f, -1.3f, 0f), new Vector3(0f, -2.1f, 0f),
            new Vector3(-2.2f, 0.1f, 0f), new Vector3(2.2f, 0.1f, 0f)
        };

        void LeavePost()
        {
            Defenders.Remove(this);
            post = null;
        }

        void OnDisable()
        {
            LeavePost();
            // 풀로 돌아가며 꺼질 때, 죽은 유닛이면 제자리에 사망 동작을 남긴다.
            if (!ready || quitting || unit == null || !unit.isDead || !gameObject.scene.isLoaded) return;
            if (unit.unitType == UnitType.Bomber || body == null || View.Fogged(transform.position)) return;

            var corpse = new GameObject("LTCorpse");
            corpse.transform.SetPositionAndRotation(body.transform.position, body.transform.rotation);
            corpse.transform.localScale = body.transform.lossyScale;
            var renderer = corpse.AddComponent<SpriteRenderer>();
            renderer.sprite = body.sprite;
            renderer.sortingOrder = body.sortingOrder - 1;
            corpse.AddComponent<Corpse>().Init(sheet, direction);
        }

        internal static Sprite Ring()
        {
            if (ringSprite != null) return ringSprite;
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, d > 0.74f && d < 0.96f ? 1f : 0f));
                }
            tex.Apply();
            // 지름 1.1 모형 유닛. 타원 모양은 세로 배율로 만든다.
            ringSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size / 1.1f);
            return ringSprite;
        }
    }

    /// <summary>사망 동작을 한 번 재생하고 서서히 사라진다.</summary>
    public sealed class Corpse : MonoBehaviour
    {
        UnitSheet sheet;
        int direction;
        float born;
        SpriteRenderer body;

        public void Init(UnitSheet s, int d)
        {
            sheet = s; direction = d; born = Time.time;
            body = GetComponent<SpriteRenderer>();
        }

        void Update()
        {
            float age = Time.time - born;
            Sprite sprite = Library.Unit(sheet, Anim.Death, direction, Mathf.FloorToInt(age * Library.Fps[(int)Anim.Death]));
            if (sprite != null) body.sprite = sprite;
            if (age > 2f) body.color = new Color(1f, 1f, 1f, 1f - (age - 2f));
            if (age > 3f) Destroy(gameObject);
        }
    }
}
