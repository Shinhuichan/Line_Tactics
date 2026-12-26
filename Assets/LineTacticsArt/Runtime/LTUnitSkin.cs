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
        Rigidbody2D drive;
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
        bool builtArcher, builtLord;
        float skillWait;
        string builtSkin;
        Material plain;

        // 2대2의 팀원 병력은 원래 모습이다.
        string WantSkin => LaneMap.Team && unit.mate ? "" : Skins.Worn(gameObject.tag, unit.unitRace);

        bool BoneArcher => unit.unitType == UnitType.Skeleton && unit.isRangedUnit;

        static readonly List<UnitSkin> Defenders = new List<UnitSkin>();
        BaseController post;
        int slot;
        Canvas bars;
        float barHeight;

        // 실행 중 동작: 등장, 피격, 돌진/반동, 걸음 먼지
        float pace = 1f, rate = 1f, born, hurtAt, attackAt, fidgetAt, stepAt, lastHP;
        bool swung = true, striking, building_;
        float heavy = 1f;
        float hammerAt, healMark, shieldMark, shieldAt, mendAt, ailAt, ghostAt;
        Vector3 wasAt;
        SpriteRenderer cargo;
        int load;
        float speed, walkFrame;
        const float StridePerSecond = 36f; // 실제 1초에 넘기는 걷기 칸의 한도. 앞뒤 4칸이 닮아서, 빨리 넘기면 발이 멈춘 듯 보인다
        bool walking;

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
            builtLord = unit.monarch; // 군주 표시는 생긴 다음에 붙으므로 그때 다시 만든다.
            if (builtLord) { sheet = Table.Lord(unit.unitRace); skillWait = Protect.I != null ? Protect.I.SkillWait : 0f; }
            builtFor = unit.unitType;
            builtArcher = BoneArcher;
            if (builtArcher) sheet = Table.SkeletonArcher;
            builtSkin = WantSkin;
            if (builtSkin.Length > 0)
            {
                UnitSheet dressed = Skins.Dress(sheet, builtSkin);
                if (Library.Has(dressed, Anim.Idle)) sheet = dressed;
            }

            // 정보창에 바탕이 된 병사 대신 군주 초상이 뜨게 한다. 군주의 데이터는 판마다 새로 만든 복사본이다.
            if (builtLord && unit.LinkedData != null && unit.LinkedData.unitName == Protect.MonarchName(unit.unitRace))
            {
                Sprite face = Skins.MonarchPortrait(unit.unitRace, builtSkin);
                if (face != null) unit.LinkedData.icon = face;
            }

            if (original == null) original = GetComponent<SpriteRenderer>();
            worker = GetComponent<WorkerAbility>();
            drive = GetComponent<Rigidbody2D>();
            shielder = GetComponent<ShielderAbility>();
            spearman = GetComponent<SpearmanAbility>();
            mage = GetComponent<MageAbility>();
            archer = GetComponent<ArcherAbility>();
            cavalry = GetComponent<CavalryAbility>();
            swordsman = GetComponent<SwordsmanAbility>();

            if (body == null)
            {
                body = NewRenderer("LTSkin");
                plain = body.sharedMaterial;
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
            // 게임 중에 새로 나온 유닛은 발밑에 종족 빛이 퍼진다.
            if (Time.timeSinceLevelLoad > 3f && !unit.IsStaticUnit)
                LTMotion.Shockwave(transform.position - View.Up * 0.3f, 0.3f, 1.8f, 0.35f,
                    unit.unitRace == UnitRace.Angelic ? new Color(1f, 0.9f, 0.45f, 0.9f)
                    : unit.unitRace == UnitRace.Demonic ? new Color(0.7f, 0.35f, 0.95f, 0.9f)
                    : new Color(0.85f, 0.95f, 1f, 0.9f));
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
            born = Time.time;
            hurtAt = attackAt = -10f;
            pace = Random.Range(0.85f, 1.15f); // 무리가 똑같이 움직이지 않게
            rate = 1f;
            swung = true;
            striking = building_ = false;
            lastHP = unit != null ? unit.currentHP : 0f;
            fidgetAt = Time.time + Random.Range(2f, 7f);
            healMark = lastHP;
            shieldMark = unit != null ? unit.currentShield : 0f;
            wasAt = transform.position;
            load = 0;
            speed = 0f;
            walking = false;
            walkFrame = Random.Range(0f, 8f); // 무리의 발이 맞지 않게
            if (cargo != null) cargo.enabled = false;
        }

        float ReadLastAttack() => lastAttackField != null && unit != null ? (float)lastAttackField.GetValue(unit) : 0f;

        bool Upgraded(string key) => UpgradeManager.I != null && UpgradeManager.I.IsAbilityActive(key, gameObject.tag);

        void Play(Anim anim, float seconds)
        {
            current = anim;
            started = Time.time;
            rate = 1f;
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
            // 밀려서 조금씩 흔들리는 것은 걷는 것으로 보지 않는다. 빠르기를 고르게 해서 판단한다.
            float dt = Time.deltaTime;
            if (dt > 0f)
            {
                float step = ((Vector2)(position - lastPosition)).magnitude;
                // 배속에서는 한 화면 사이에 멀리 가므로, 순간 이동으로 볼 거리도 그만큼 늘린다.
                if (step < Mathf.Max(1.4f, 14f * dt)) speed = Mathf.Lerp(speed, step / dt, 1f - Mathf.Exp(-12f * Mathf.Min(dt, Time.unscaledDeltaTime * 1.5f))); // 배속에서 한두 장 멈춘 것에 흔들리지 않게
                // 일꾼(0.75)처럼 느리거나 둔화된 유닛은 밀림 기준에 걸리므로, 스스로 가는 중이면 낮은 기준을 쓴다.
                // 해골병·분신처럼 자리를 직접 옮겨 따라다니는 소환체도 같다. 느린 주인을 따라가면 기준 아래의 빠르기로 간다.
                bool driving = unit.IsSummon || drive != null && drive.linearVelocity.sqrMagnitude > 0.01f;
                if (speed > (driving ? 0.08f : walking ? 0.25f : 0.5f)) movingUntil = now + Mathf.Max(0.12f, Time.timeScale * 0.15f); // 배속에서도 실제 0.15초는 걷기를 유지
                // 실제 빠르기에 발을 맞춰 미끄러져 보이지 않게 한다.
                // 배속에서 한 번에 너무 많이 넘기면 다리가 느리거나 거꾸로 도는 것처럼 보여 끌리는 느낌이 난다.
                walkFrame += Mathf.Min(Mathf.Min(1f, Time.unscaledDeltaTime * StridePerSecond), dt * Library.Fps[(int)Anim.Walk] * Mathf.Clamp(speed / 2.5f, 0.6f, 2.6f));
            }
            lastPosition = position;
            bool moving = walking = now < movingUntil;
            // 걷다가 잠깐 멈출 때마다 두리번거리지 않게, 충분히 서 있은 뒤에만 한다.
            if (moving) fidgetAt = Mathf.Max(fidgetAt, now + 2.5f);

            // 죽었지만 능력이 연출 중이라 아직 남아 있는 경우 (자폭병, 열기구)
            if (unit.isDead)
            {
                Anim dying = unit.unitType == UnitType.Bomber ? AttackAnim()
                           : unit.unitType == UnitType.Balloon ? Anim.Special : DeathAnim();
                if (current != dying) Play(dying, 99f);
                return;
            }

            float attackTime = ReadLastAttack();
            if (attackTime > lastAttack)
            {
                lastAttack = attackTime;
                if (unit.unitType != UnitType.Bomber)
                {
                    Anim swing = AttackAnim();
                    if (swing == Anim.Attack && Random.value < 0.4f && Library.Has(sheet, Anim.Attack2)) swing = Anim.Attack2;
                    float seconds = Mathf.Clamp(unit.attackCooldown, 0.25f, 0.9f);
                    Play(swing, seconds);
                    // 공격이 빠르면 동작도 빠르게 해서 끝까지 보이게 한다.
                    rate = Mathf.Max(1f, Length(swing) / seconds);
                    // 피해는 이미 들어갔다. 준비 동작을 건너뛰어 내지르는 때를 맞춘다.
                    started = now - seconds * 0.35f;
                    attackAt = now - 0.4f * 0.55f / rate;
                    swung = false;
                    striking = true;
                }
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

            if (builtLord && Protect.I != null)
            {
                // 기술을 쓰면 다시 기다리는 시간이 새로 찬다.
                if (Protect.I.SkillWait > skillWait + 1f) Play(Anim.Special, Length(Anim.Special));
                skillWait = Protect.I.SkillWait;
            }

            // 시전 중에는 계속 특수 동작
            bool casting = (spearman != null && spearman.isCasting) || (mage != null && mage.isCastingLava)
                || (archer != null && archer.isCastingFire) || (shielder != null && (shielder.isSwitching || shielder.isStanceOn && !moving))
                || (cavalry != null && cavalry.isRetreating && !moving);
            if (casting)
            {
                if (current != Anim.Special) Play(Anim.Special, 0.1f);
                holdUntil = Mathf.Max(holdUntil, now + 0.05f);
            }

            // 때린 뒤 걷기 시작했으면 동작을 마저 기다리지 않는다. 기다리면 선 자세로 미끄러져 보인다.
            bool swinging = current == Anim.Attack || current == Anim.Attack2 || current == Anim.Special && now - attackAt < 1f;
            if (now < holdUntil && !(moving && !casting && swinging && now - attackAt > 0.3f / rate)) return;

            Anim next = moving ? Anim.Walk : Anim.Idle;
            building_ = false;
            if (!moving && IsBusyWorking())
            {
                // 짓거나 고칠 때는 곡괭이 대신 망치질을 하고 불꽃을 튀긴다.
                string state = worker != null ? worker.currentState.ToString() : "";
                bool site = state.Contains("Build") || state.Contains("Construct") || state.Contains("Repair");
                building_ = site && worker.Hammering; // 현장에 닿아 일할 때만
                next = building_ ? Anim.Special : site ? Anim.Idle : Anim.Attack;
                if (building_ && now >= hammerAt)
                {
                    hammerAt = now + Length(Anim.Special) * 0.5f;
                    LTMotion.Chips(position + transform.up * 0.6f, 0.3f, 4, new Color(1f, 0.85f, 0.35f));
                }
            }

            // 군주는 겁을 먹고, 달아나고, 심심해한다.
            if (builtLord && Protect.I != null)
            {
                Protect p = Protect.I;
                if (p.Fleeing) next = moving ? Anim.Flee : Anim.Scared;
                else if (!moving && p.Courage < 45f) next = Anim.Scared;
                else if (!moving && (p.Sighing || p.Wandering)) next = Anim.Idle2;
                if (next != Anim.Walk && next != Anim.Idle && !Library.Has(sheet, next)) next = moving ? Anim.Walk : Anim.Idle;
            }

            // 가만히 서 있으면 가끔 두리번거린다.
            if (next == Anim.Idle)
            {
                if (current == Anim.Idle2 && now - started < Length(Anim.Idle2)) return;
                if (now >= fidgetAt)
                {
                    fidgetAt = now + Random.Range(5f, 12f);
                    if (!unit.isSleeping && Library.Has(sheet, Anim.Idle2)) { current = Anim.Idle2; started = now; rate = 1f; return; }
                }
            }
            if (next != current)
            {
                current = next; started = now;
                rate = next == Anim.Idle ? pace : 1f;
            }
        }

        Anim DeathAnim() => (unit.GetEntityId().GetHashCode() & 1) == 0 && Library.Has(sheet, Anim.Death2) ? Anim.Death2 : Anim.Death;

        /// <summary>체력이 눈에 띄게 줄면 움찔하고 조각이 튄다. 독처럼 조금씩 닳는 것은 넘긴다.</summary>
        void Feel()
        {
            float hp = unit.currentHP;
            if (lastHP - hp > unit.maxHP * 0.03f && Time.time - hurtAt > 0.3f && !unit.isDead)
            {
                hurtAt = Time.time;
                heavy = lastHP - hp > unit.maxHP * 0.18f ? 1.8f : 1f;
                if (heavy > 1f && body != null && body.enabled)
                    LTMotion.Impact(body.transform.position + View.Up * 0.45f, 1.3f, new Color(1f, 0.45f, 0.25f));
                if (body != null && body.enabled)
                    LTMotion.Chips(body.transform.position + View.Up * 0.45f, 0.35f, 3, new Color(1f, 0.93f, 0.75f));
            }
            lastHP = hp;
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
            if (!ready || builtFor != unit.unitType || builtArcher != BoneArcher || builtLord != unit.monarch || builtSkin != WantSkin) Build();
            if (!ready) return;

            // 이긴 쪽은 제자리에서 뛰며 기뻐한다. 이때는 게임 시간이 멈춰 있다.
            bool cheering = LTMotion.Over && !unit.isDead && !unit.isPetrified
                && CompareTag("Player") == GameManager.I.PlayerWon;
            if (cheering) current = Library.Has(sheet, Anim.Idle2) ? Anim.Idle2 : Anim.Idle;

            if (!unit.isPetrified && !LTMotion.Over)
            {
                Choose();
                // 화면에서 바라보는 방향: 0 = 아래(S), 반시계 방향으로 45도씩
                Vector3 forward = transform.up;
                float degrees = Mathf.Atan2(forward.y, forward.x) * Mathf.Rad2Deg;
                Feel();
                // 두 방향의 경계에서 그림이 깜빡이지 않게, 충분히 돌았을 때만 바꾼다.
                float heading = Mathf.Repeat(degrees - View.Roll + 90f, 360f);
                if (Mathf.Abs(Mathf.DeltaAngle(heading, direction * 45f)) > 29f)
                    direction = Mathf.RoundToInt(heading / 45f) % Library.Directions;
            }

            int n = Library.Frames[(int)current];
            int frame = Mathf.FloorToInt(Mathf.Max(0f, Time.time - started) * Library.Fps[(int)current] * rate);
            if (current == Anim.Walk) frame = (int)walkFrame % n;
            else if (current == Anim.Scared || current == Anim.Flee || (builtLord && current == Anim.Idle2)) frame %= n;
            else if (current == Anim.Idle || (building_ && current == Anim.Special)) frame %= n;
            else if (current == Anim.Attack && (worker != null || unit.unitType == UnitType.FlagBearer || unit.unitType == UnitType.Healer)) frame %= n;
            else if (shielder != null && current == Anim.Special) frame = Mathf.Min(frame, 7);
            else frame = Mathf.Min(frame, n - 1);
            if (cheering) frame = Mathf.FloorToInt((Time.unscaledTime + pace * 7f) * 10f) % n;
            if (unit.isPetrified) frame = 0;

            Sprite sprite = Library.Unit(sheet, current, direction, frame);
            if (original != null) original.enabled = sprite == null;   // 시트가 없으면 원래 모습 유지
            body.enabled = ring.enabled = sprite != null;
            if (sprite == null) return;
            body.sprite = sprite;
            Material team = TeamLook.For(unit.unitRace, sheet.name.IndexOf('/') >= 0, gameObject.CompareTag("Enemy"));
            body.sharedMaterial = team != null ? TeamLook.With(team, sprite) : plain; // 색약 설정이 판 도중에 바뀌어도 따라간다

            Place();
            if (cheering && LTMotion.Enabled)
                body.transform.position += View.Up * (Mathf.Abs(Mathf.Sin((Time.unscaledTime + pace * 7f) * 7f)) * 0.22f);

            Color tint = Color.white;
            if (unit.isPetrified) tint = new Color(0.55f, 0.55f, 0.6f);
            else if (unit.isSleeping) tint = new Color(0.65f, 0.65f, 1f);
            else if (unit.isPoisoned) tint = new Color(0.75f, 1f, 0.7f);
            if (swordsman != null && swordsman.isFuryActive) tint = new Color(1f, 0.72f, 0.66f);
            if (Time.time - hurtAt < 0.12f) tint *= new Color(1f, 0.55f, 0.5f);
            if (unit.isStealthed) tint.a = 0.4f;
            body.color = tint;
            if (LTMotion.Enabled && !LTMotion.Over) Signs();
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

            Shade(feet, world, onBuilding);

            Vector3 ground = feet, stretch = local;
            if (LTMotion.Enabled && !unit.isPetrified) Juice(world, onBuilding, ref ground, ref stretch);

            // 걸을 때 몸이 좌우로 살짝 기운다. 무거운 유닛일수록 천천히.
            float sway = LTMotion.Enabled && current == Anim.Walk && !unit.isFlyingUnit
                ? Mathf.Sin((Time.time + pace * 10f) * (unit.maxHP >= 300f ? 7f : 11f)) * 2.5f : 0f;

            Transform b = body.transform;
            b.SetPositionAndRotation(ground, View.Rotation * Quaternion.Euler(0f, 0f, sway));
            b.localScale = stretch;
            body.sortingOrder = 1;

            Transform r = ring.transform;
            r.SetPositionAndRotation(new Vector3(feet.x, feet.y, transform.position.z + 0.5f), View.Rotation);
            r.localScale = new Vector3(local.x, local.y * 0.6f, 1f);
            ring.sortingOrder = 1;
            bool friend = CompareTag("Player");
            // 2대2에서 아군 팀원의 병력은 내 것(파랑)과 달리 청록색 고리를 두른다.
            ring.color = friend ? (LaneMap.Team && unit.mate ? MateColor : new Color(0.15f, 0.55f, 1f, 0.9f)) : TeamColors.Enemy(new Color(1f, 0.2f, 0.15f, 0.9f));
            ring.sprite = !friend && TeamColors.ColorBlind ? DashedRing() : Ring(); // 색약 표시: 적은 점선 고리
            if (onBuilding) ring.enabled = false; // 건물의 고리가 이미 팀을 알려 준다.
            if (onBuilding && bars != null)
                {
                Vector3 bar = feet + View.Up * (0.4f * world + barHeight);
                bar.z = bars.transform.position.z;
                bars.transform.position = bar;
            }
        }

        internal static readonly Color MateColor = new Color(0.2f, 1f, 0.7f, 0.9f);

        SpriteRenderer shadow;

        /// <summary>비행 유닛은 땅에 그림자를 드리워 떠 있는 높이가 보이게 한다.</summary>
        void Shade(Vector3 feet, float world, bool onBuilding)
        {
            bool show = unit.isFlyingUnit && !onBuilding && LTMotion.Enabled;
            if (shadow == null)
            {
                if (!show) return;
                shadow = NewRenderer("LTShadow");
                shadow.sprite = LTMotion.Dot();
                shadow.sortingOrder = 1;
            }
            shadow.enabled = show && body.enabled;
            if (!shadow.enabled) return;
            shadow.color = new Color(0f, 0f, 0f, unit.isStealthed ? 0.1f : 0.28f);
            // 위아래로 떠다니는 박자에 맞춰, 높이 뜨면 그림자가 작아진다.
            float breathe = 1f - 0.08f * Mathf.Sin((Time.time + pace * 20f) * 3f);
            Vector3 parent = transform.lossyScale;
            Transform t = shadow.transform;
            t.SetPositionAndRotation(new Vector3(feet.x, feet.y, transform.position.z + 0.6f), View.Rotation);
            t.localScale = new Vector3(world * 0.85f * breathe / Mathf.Max(0.001f, parent.x), world * 0.36f * breathe / Mathf.Max(0.001f, parent.y), 1f);
        }

        /// <summary>몸에 드러나는 일들: 순간 이동, 질주, 회복, 보호막, 상태 이상, 짐.</summary>
        void Signs()
        {
            float now = Time.time, size = body.transform.lossyScale.y * 1.2f;
            Vector3 position = transform.position, feet = body.transform.position;
            bool seen = !View.Fogged(position) && !unit.isStealthed; // 숨은 적은 효과로도 드러내지 않는다.

            // 순간 이동: 떠난 자리에 흐린 몸과 빛이 남는다.
            Vector3 jump = position - wasAt;
            wasAt = position;
            if (seen && now - born > 0.6f && jump.sqrMagnitude > 1.4f * 1.4f && (unit.unitRace == UnitRace.Angelic || unit.unitType == UnitType.Assassin))
            {
                Color color = unit.unitRace == UnitRace.Angelic ? new Color(1f, 0.9f, 0.5f) : new Color(0.7f, 0.45f, 1f);
                for (int i = 0; i < 3; i++) LTMotion.Ghost(body, feet - jump * (1f - i / 3f), new Color(color.r, color.g, color.b, 0.3f + 0.15f * i), 0.35f);
                LTMotion.Sparkle(feet + View.Up * size * 0.6f, size * 0.5f, 6, color);
            }

            bool rushing = (cavalry != null && cavalry.isRetreating) || (swordsman != null && swordsman.isFuryActive);
            if (seen && rushing && current == Anim.Walk && now >= ghostAt)
            {
                ghostAt = now + 0.09f;
                LTMotion.Ghost(body, feet, swordsman != null && swordsman.isFuryActive ? new Color(1f, 0.3f, 0.2f, 0.4f) : new Color(0.6f, 0.8f, 1f, 0.4f), 0.25f);
            }

            // 회복: 한 번에 조금씩 차는 것은 모았다가 보여 준다.
            float hp = unit.currentHP;
            if (hp < healMark) healMark = hp;
            else if (hp - healMark >= 5f && now >= mendAt)
            {
                mendAt = now + 0.6f;
                healMark = hp;
                if (seen) LTMotion.Sparkle(feet + View.Up * size * 0.7f, size * 0.45f, 4, new Color(0.45f, 1f, 0.45f));
            }

            float shield = unit.currentShield;
            if (seen && shield < shieldMark - 1f && now >= shieldAt)
            {
                shieldAt = now + 0.35f;
                LTMotion.Shockwave(feet + View.Up * size * 0.6f, size * 0.9f, size * 1.7f, 0.25f, new Color(0.45f, 0.85f, 1f, 0.95f));
                // 보호막이 다 깨지면 조각이 흩어진다.
                if (shield <= 0f) LTMotion.Chips(feet + View.Up * size * 0.7f, 0.4f, 8, new Color(0.55f, 0.9f, 1f));
            }
            shieldMark = shield;

            if (seen && now >= ailAt)
            {
                ailAt = now + 0.12f;
                if (unit.IsBurning) LTMotion.Ailment(feet, size, new Color(1f, Random.Range(0.4f, 0.75f), 0.1f), false);
                if (unit.IsPoisoned) LTMotion.Ailment(feet, size, new Color(0.5f, 0.95f, 0.3f, 0.85f), false);
                if (unit.isStunned) LTMotion.Ailment(feet, size, new Color(1f, 0.9f, 0.25f), true);
                if (unit.isMechanical && hp < unit.maxHP * 0.35f && Random.value < 0.5f) LTMotion.Smoke(feet + View.Up * size * 0.8f, size * 0.35f, false);
            }

            Cargo(seen, feet, size);
        }

        /// <summary>일꾼이 캔 것을 머리 위에 지고 가고, 내려놓으면 반짝인다.</summary>
        void Cargo(bool seen, Vector3 feet, float size)
        {
            if (worker == null) return;
            Color color = worker.targetResourceType == ResourceType.Iron ? new Color(0.75f, 0.88f, 1f) : new Color(0.3f, 0.24f, 0.4f);
            int now = worker.currentLoad;
            if (load > 0 && now == 0 && seen && CompareTag("Player")) LTMotion.Sparkle(feet + View.Up * size, size * 0.4f, 5, Color.Lerp(color, new Color(1f, 0.9f, 0.4f), 0.6f));
            load = now;
            if (cargo == null) { if (now <= 0) return; cargo = NewRenderer("LTCargo"); cargo.sprite = LTMotion.Chunk(); }
            cargo.enabled = seen && now > 0 && body.enabled;
            if (!cargo.enabled) return;
            cargo.color = color;
            Vector3 parent = transform.lossyScale;
            float world = size * 0.3f;
            cargo.transform.SetPositionAndRotation(feet + View.Up * (size * 1.45f) + Vector3.back * 0.05f, View.Rotation);
            cargo.transform.localScale = new Vector3(world / Mathf.Max(0.001f, parent.x), world / Mathf.Max(0.001f, parent.y), 1f);
            cargo.sortingOrder = 1;
        }

        /// <summary>그림만 살짝 움직이고 늘인다. 발밑 고리와 체력바, 실제 위치는 그대로다.</summary>
        void Juice(float world, bool onBuilding, ref Vector3 at, ref Vector3 scale)
        {
            float now = Time.time, squashX = 1f, squashY = 1f;

            // 등장: 작게 시작해 통 튀며 커진다.
            float age = (now - born) / 0.28f;
            if (age < 1f)
            {
                float k = 1f + 2.2f * Mathf.Pow(age - 1f, 3f) + 1.2f * Mathf.Pow(age - 1f, 2f);
                squashX = squashY = Mathf.Max(0.2f, k);
            }

            // 공격: 근접은 앞으로 덤볐다가 돌아오고, 원거리는 뒤로 밀린다.
            float swing = (now - attackAt) * rate / 0.55f;
            if (onBuilding && striking && swing >= 0.45f)
            {
                striking = false;
                LTMotion.Strike(unit, at + View.Up * (0.7f * world));
            }
            if (swing >= 0f && swing < 1f && !onBuilding)
            {
                Vector3 forward = transform.up; forward.z = 0f;
                float push = unit.isRangedUnit
                    ? -0.13f * Mathf.Sin(Mathf.PI * Mathf.Clamp01((swing - 0.5f) / 0.4f))
                    : swing < 0.4f ? -0.08f * Mathf.Sin(Mathf.PI * swing / 0.4f) : 0.24f * Mathf.Sin(Mathf.PI * (swing - 0.4f) / 0.6f);
                at += forward.normalized * (push * world);
                if (striking && swing > 0.45f)
                {
                    striking = false;
                    LTMotion.Strike(unit, at + View.Up * (0.75f * world) + forward.normalized * (0.35f * world));
                    // 묵직한 유닛은 맞히는 순간 동작이 잠깐 멈춰 무게가 실린다.
                    if (!unit.isRangedUnit && unit.maxHP >= 300f) { started += 0.07f; holdUntil += 0.07f; }
                }
                if (!swung && swing > 0.55f)
                {
                    swung = true;
                    if (!unit.isRangedUnit && !unit.isFlyingUnit && unit.maxHP >= 300f) LTMotion.Dust(at, 0.45f * world, 3);
                }
            }

            // 피격: 납작해지며 좌우로 떨린다.
            float hurt = (now - hurtAt) / 0.18f;
            if (hurt >= 0f && hurt < 1f)
            {
                squashX *= 1f + 0.18f * heavy * (1f - hurt);
                squashY *= 1f - 0.15f * heavy * (1f - hurt);
                at += View.Right * (Mathf.Sin(hurt * 25f) * 0.1f * heavy * world * (1f - hurt));
                at += View.Up * (Mathf.Sin(Mathf.PI * hurt) * 0.12f * (heavy - 1f) * world); // 큰 타격에는 튀어 오른다
            }

            // 비행 유닛은 위아래로 떠다니고, 지상 유닛은 걸을 때 먼지를 낸다.
            if (unit.isFlyingUnit) at += View.Up * (Mathf.Sin((now + pace * 20f) * 3f) * 0.07f * world);
            else if (current == Anim.Walk && now >= stepAt && !LTMotion.Busy)
            {
                stepAt = now + 0.45f / Mathf.Clamp(speed / 2.5f, 0.6f, 1.6f);
                LTMotion.Dust(at, 0.28f * world * (unit.maxHP >= 300f ? 1.5f : 1f), 1);
            }

            scale.x *= squashX;
            scale.y *= squashY;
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
            if (!ready || quitting || unit == null || !gameObject.scene.isLoaded) return;
            if (body == null || View.Fogged(transform.position)) return;
            if (!unit.isDead)
            {
                // 죽지 않고 꺼지면 거점 안으로 들어가는 것이다. 먼지와 옅은 잔상을 남긴다.
                LTMotion.Dust(transform.position, 0.8f, 3);
                LTMotion.Ghost(body, body.transform.position, new Color(1f, 1f, 1f, 0.45f), 0.3f);
                return;
            }
            // 풀로 돌아가며 꺼질 때, 죽은 유닛이면 제자리에 사망 동작을 남긴다.
            if (unit.unitType == UnitType.Bomber || unit.unitType == UnitType.Balloon)
            {
                // 자폭병과 열기구는 크게 터진다.
                Vector3 at = transform.position;
                LTMotion.Flash(at, 3f, new Color(1f, 0.85f, 0.4f));
                LTMotion.Shockwave(at, 0.8f, 5f, 0.45f, new Color(1f, 0.6f, 0.2f));
                LTMotion.Chips(at, 0.6f, 14, new Color(1f, 0.55f, 0.15f));
                LTMotion.Scorch(at, 2.6f);
                for (int i = 0; i < 4; i++) LTMotion.Smoke(at + View.Right * ((i - 1.5f) * 0.5f), 0.9f, i % 2 == 0);
            }
            if (unit.unitType == UnitType.Bomber) return;
            LTMotion.Impact(body.transform.position + View.Up * 0.45f, unit.maxHP >= 300f ? 1.8f : 1.15f, new Color(1f, 0.95f, 0.8f));
            LTMotion.Chips(body.transform.position + View.Up * 0.4f, 0.45f, 7, new Color(1f, 0.93f, 0.75f));
            LTMotion.Soul(transform.position, unit.unitRace, 1f);

            var corpse = new GameObject("LTCorpse");
            corpse.transform.SetPositionAndRotation(body.transform.position, body.transform.rotation);
            corpse.transform.localScale = body.transform.lossyScale;
            var renderer = corpse.AddComponent<SpriteRenderer>();
            renderer.sprite = body.sprite;
            renderer.sharedMaterial = body.sharedMaterial;
            renderer.sortingOrder = body.sortingOrder - 1;
            corpse.AddComponent<Corpse>().Init(sheet, direction, DeathAnim(), unit.isFlyingUnit);
        }

        private static Sprite dashed;

        internal static Sprite DashedRing()
        {
            if (dashed != null) return dashed;
            var full = Ring();
            int w = (int)full.rect.width, h = (int)full.rect.height;
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float turn = Mathf.Atan2(y - (h - 1) * 0.5f, x - (w - 1) * 0.5f) / (Mathf.PI * 2f) + 0.5f;
                    Color c = full.texture.GetPixel(x, y);
                    if ((int)(turn * 16f) % 2 == 1) c.a = 0f;
                    texture.SetPixel(x, y, c);
                }
            texture.Apply();
            return dashed = Sprite.Create(texture, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), full.pixelsPerUnit);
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
        Anim anim;
        Vector3 start, size;
        bool landed, flying;

        public void Init(UnitSheet s, int d, Anim death, bool airborne)
        {
            sheet = s; direction = d; born = Time.time; anim = death; flying = airborne;
            body = GetComponent<SpriteRenderer>();
            start = transform.position; size = transform.localScale;
        }

        void Update()
        {
            float age = Time.time - born;
            Sprite sprite = Library.Unit(sheet, anim, direction, Mathf.FloorToInt(age * Library.Fps[(int)anim]));
            if (sprite != null) { body.sprite = sprite; body.sharedMaterial = TeamLook.With(body.sharedMaterial, sprite); }

            // 비행 유닛은 떨어지고, 쓰러지는 순간 먼지가 일고, 마지막에는 땅으로 가라앉는다.
            float scale = size.y;
            Vector3 at = start;
            if (flying) at -= View.Up * (scale * 0.9f * Mathf.Clamp01(age * age * 3f));
            if (!landed && age > 0.55f)
            {
                landed = true;
                LTMotion.Dust(at, 0.6f * scale, 6);
            }
            if (age > 2f) at -= View.Up * (scale * 0.25f * (age - 2f));
            transform.position = at;
            if (age > 2f) body.color = new Color(1f, 1f, 1f, 1f - (age - 2f));
            if (age > 3f) Destroy(gameObject);
        }
    }
}
