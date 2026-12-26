using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 명령 소리와 깃발·화살표, 경보음, 타격음, 거점이 부서질 때의 흔들림. M으로 소리를 끄고 켠다.
// 소리 파일 없이 짧은 파형을 만들어 쓴다.
public class Feedback : MonoBehaviour
{
    private AudioSource audioSource;
    private AudioClip command, alert, refuse, crash, hit, done, working, built;
    private AudioClip shot, thud, boom, born, fanfare, click;
    private AudioClip clang, bash, zap, twang, cannon, chime, upgrade, retreat, groan, recovered, joined;
    private AudioClip fire, hiss, moan, holy, rip, ring, growl, fade, horn;
    private AudioClip slash, gong, stomp, gallop, thrust, spit, flap;
    private AudioSource drums, nature;
    private AudioClip smash, kill;
    private static Feedback instance;
    private float nextShake;
    // 싸움에서 자주 겹치는 소리: 간격을 두고, 높낮이를 흩뜨린다.
    private readonly HashSet<AudioClip> combat = new HashSet<AudioClip>();
    private readonly Dictionary<UnitType, UnitRace> races = new Dictionary<UnitType, UnitRace>();
    private bool opened;
    private AudioClip crumble, whoosh, guessed, queued, cancelled, construct, study, pause, resume, siege, brace, razed;
    // 싸움 소리는 조금씩 다른 것을 세 벌 만들어 번갈아 쓴다.
    private readonly Dictionary<AudioClip, AudioClip[]> variants = new Dictionary<AudioClip, AudioClip[]>();
    private AudioClip bornDeep, bornBright, bornHeavy, upgradeDeep, upgradeBright, pluck, knell;
    // 화면 안에서 싸움이 많을수록 커지는 바탕 소리
    private AudioSource din;
    private float heat;
    private Sprite flag, chevron;
    private SpriteRenderer rallyFlag;
    private float nextHit, shake;
    private static bool muted => GameSettings.Muted;

    private class Mark { public SpriteRenderer renderer; public float age, life; public bool bounce; public Vector3 at; }
    private readonly List<Mark> marks = new List<Mark>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        var go = new GameObject("[Feedback]", typeof(Feedback));
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    private void Awake()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        // 귀가 아프지 않게 모든 소리의 으뜸음은 900Hz 아래로 두고, 만들 때 높은 성분을 깎는다(Make).
        command = Tone("command", 0.12f, 440f, 660f, 0f);
        alert = Tone("alert", 0.35f, 440f, 330f, 0f);
        refuse = Tone("refuse", 0.18f, 200f, 150f, 0f);
        crash = Tone("crash", 0.7f, 120f, 45f, 0.8f);
        hit = Tone("hit", 0.06f, 300f, 90f, 0.6f);
        done = Tone("done", 0.28f, 392f, 784f, 0f);
        boom = Tone("boom", 0.45f, 110f, 35f, 0.85f);      // 자폭
        // 건설: 착공은 말뚝 박는 세 번, 공사 중에는 망치 두 번, 완공은 망치 뒤에 올라가는 화음
        working = Work("working", 0.55f, new[] { 0f, 560f, 1f, 0.24f, 470f, 0.8f }, new float[0]);
        built = Echo(Work("built", 1.3f, new[] { 0f, 540f, 0.9f, 0.16f, 620f, 1f },
                          new[] { 0.34f, 392f, 0.46f, 494f, 0.58f, 587f, 0.72f, 784f }), 0.09f, 0.3f);
        fanfare = Notes("fanfare", 0.13f, 392f, 494f, 587f, 784f); // 감시탑 점령
        click = Tone("click", 0.035f, 520f, 420f, 0f);    // 단추
        zap = Tone("zap", 0.14f, 420f, 840f, 0.1f);        // 마법
        twang = Tone("twang", 0.16f, 420f, 150f, 0.2f);     // 노포, 작살
        cannon = Tone("cannon", 0.2f, 190f, 55f, 0.6f);     // 포탑
        chime = Notes("chime", 0.07f, 660f, 880f);        // 치유
        recovered = Notes("recovered", 0.09f, 392f, 494f, 587f, 784f); // 버티기 회복
        joined = Notes("joined", 0.12f, 392f, 587f);                     // 방에 누가 들어옴
        retreat = Notes("retreat", 0.09f, 587f, 392f);      // 후퇴 명령
        groan = Tone("groan", 0.3f, 260f, 100f, 0.3f);      // 덩치 큰 아군이 쓰러짐
        queued = Tone("queued", 0.06f, 520f, 660f, 0f);     // 생산 예약
        cancelled = Tone("cancelled", 0.1f, 500f, 250f, 0f); // 예약 취소
        construct = Work("construct", 0.85f, new[] { 0f, 220f, 1f, 0.2f, 220f, 0.85f, 0.4f, 300f, 1f },
                         new[] { 0.52f, 330f, 0.62f, 440f }); // 착공
        study = Notes("study", 0.08f, 440f, 554f);          // 연구 시작
        pause = Notes("pause", 0.06f, 660f, 440f);
        resume = Notes("resume", 0.06f, 440f, 660f);
        siege = Notes("siege", 0.14f, 392f, 523f, 392f, 523f); // 내 거점이 공격받음
        brace = Tone("brace", 0.22f, 220f, 180f, 0.25f);    // 버티기 명령
        crumble = Tone("crumble", 0.5f, 160f, 40f, 0.9f);   // 길목 건물이 무너짐
        whoosh = Tone("whoosh", 0.4f, 250f, 600f, 0.95f);   // 관전 카메라가 멀리 날아감
        guessed = Notes("guessed", 0.11f, 330f, 392f, 523f); // 승자 예상 적중
        razed = Notes("razed", 0.12f, 392f, 494f, 587f);   // 적 거점을 부숨
        horn = Echo(Notes("horn", 0.2f, 196f, 294f, 392f), 0.16f, 0.4f); // 전투 시작

        // 휴머닉: 쇠와 나무. 짧고 마른 타격과 뿔나팔. (200~700Hz)
        clang = Voice(UnitRace.Humanic, "clang", 0.09f, 640f, 520f, 0.2f);       // 칼
        thrust = Voice(UnitRace.Humanic, "thrust", 0.09f, 300f, 620f, 0.45f);    // 창
        shot = Voice(UnitRace.Humanic, "shot", 0.09f, 520f, 190f, 0.25f);        // 활시위
        gong = Echo(Voice(UnitRace.Humanic, "gong", 0.16f, 300f, 285f, 0.1f), 0.045f, 0.3f); // 방패
        gallop = Notes("gallop", 0.045f, 190f, 150f, 230f);                      // 기마병
        fire = Tone("fire", 0.28f, 260f, 90f, 0.92f);                            // 마법병의 불길
        bash = Voice(UnitRace.Humanic, "bash", 0.13f, 240f, 90f, 0.5f);          // 덩치 큰 근접
        thud = Voice(UnitRace.Humanic, "thud", 0.16f, 200f, 70f, 0.35f);         // 쓰러짐
        born = Voice(UnitRace.Humanic, "born", 0.18f, 262f, 392f, 0f);           // 생산: 짧은 나팔
        upgrade = Phrase(UnitRace.Humanic, "upgrade", 0.1f, 294f, 392f, 587f);

        // 데모닉: 살과 으르렁. 낮게 떨고 거칠다. (60~350Hz)
        rip = Voice(UnitRace.Demonic, "rip", 0.11f, 330f, 80f, 0.6f);            // 손톱과 이빨
        spit = Voice(UnitRace.Demonic, "spit", 0.11f, 260f, 90f, 0.65f);         // 뱉기(기본 원거리)
        stomp = Echo(Voice(UnitRace.Demonic, "stomp", 0.24f, 95f, 34f, 0.4f), 0.08f, 0.35f); // 거인병
        flap = Echo(Tone("flap", 0.09f, 230f, 130f, 0.9f), 0.07f, 0.6f);         // 날것
        hiss = Tone("hiss", 0.2f, 700f, 450f, 0.97f);                            // 메두사, 몽마병
        moan = Voice(UnitRace.Demonic, "moan", 0.34f, 170f, 110f, 0.15f);        // 강령술사
        growl = Voice(UnitRace.Demonic, "growl", 0.3f, 130f, 55f, 0.35f);        // 쓰러짐
        bornDeep = Voice(UnitRace.Demonic, "born_demonic", 0.26f, 90f, 160f, 0.25f);
        upgradeDeep = Phrase(UnitRace.Demonic, "upgrade_demonic", 0.13f, 110f, 147f, 220f);

        // 엔젤릭: 종과 합창. 부드럽게 시작해 여운이 남는다. (300~900Hz)
        ring = Echo(Voice(UnitRace.Angelic, "ring", 0.16f, 660f, 650f, 0f), 0.06f, 0.3f); // 빛의 칼날
        pluck = Voice(UnitRace.Angelic, "pluck", 0.13f, 587f, 440f, 0f);         // 기본 원거리
        holy = Echo(Voice(UnitRace.Angelic, "holy", 0.16f, 523f, 784f, 0f), 0.07f, 0.35f); // 빛
        knell = Echo(Voice(UnitRace.Angelic, "knell", 0.22f, 330f, 320f, 0f), 0.08f, 0.35f); // 덩치 큰 타격
        fade = Echo(Phrase(UnitRace.Angelic, "fade", 0.1f, 659f, 523f, 392f), 0.08f, 0.3f); // 스러짐
        bornBright = Phrase(UnitRace.Angelic, "born_angelic", 0.09f, 392f, 523f, 659f);
        upgradeBright = Echo(Phrase(UnitRace.Angelic, "upgrade_angelic", 0.11f, 440f, 554f, 659f, 880f), 0.1f, 0.3f);

        // 크게 울리는 소리에는 메아리를 붙여 묵직하게 한다.
        crash = Echo(crash, 0.13f, 0.45f);
        boom = Echo(boom, 0.11f, 0.4f);
        fanfare = Echo(fanfare, 0.12f, 0.3f);
        slash = Echo(Tone("slash", 0.07f, 800f, 260f, 0.6f), 0.05f, 0.7f);   // 암살병: 두 번 긋는 소리
        smash = Echo(Punch(Tone("smash", 0.18f, 150f, 42f, 0.7f), 1f), 0.06f, 0.35f); // 크게 깎이는 타격
        kill = Punch(Tone("kill", 0.11f, 560f, 150f, 0.4f), 0.7f);                 // 적을 쓰러뜨림
        // 때리는 소리 앞머리에 낮은 울림과 짧은 파열음을 얹어 손맛을 더한다.
        clang = Punch(clang, 0.55f); slash = Punch(slash, 0.45f); thrust = Punch(thrust, 0.55f);
        rip = Punch(rip, 0.6f); bash = Punch(bash, 0.9f); gong = Punch(gong, 0.75f); stomp = Punch(stomp, 1f);
        hit = Punch(hit, 0.6f); cannon = Punch(cannon, 0.9f); boom = Punch(boom, 1f); crash = Punch(crash, 1f);
        foreach (var family in new[] { smash, kill, shot, clang, bash, zap, twang, cannon, hit, thud, fire, hiss, moan, holy, rip, ring, growl, fade,
                                       slash, gong, stomp, gallop, thrust, spit, flap, pluck, knell })
        {
            // 높이를 바꾼 것 셋과 먼 곳에서 울리는 것 하나. 위로는 조금만 올린다.
            variants[family] = new[] { family, Vary(family, 1.04f), Vary(family, 0.93f), Vary(family, 0.86f), Echo(Vary(family, 0.95f), 0.05f, 0.25f) };
            combat.Add(family);
        }
        bornHeavy = Notes("born_heavy", 0.11f, 196f, 262f);            // 덩치 큰 병력
        din = gameObject.AddComponent<AudioSource>();
        din.playOnAwake = false;
        din.loop = true;
        din.clip = Melee();
        din.volume = 0f;
        drums = Loop(Drums());
        nature = Loop(Nature());
        UnitController.OnSpawned += OnBorn;
        UnitController.OnDied += OnFallen;
        flag = Draw(32, (x, y) => (x >= 6 && x <= 8) || (x > 8 && y >= 18 && x - 8 <= 20 - Mathf.Abs(y - 24) * 3), new Vector2(0.22f, 0f));
        chevron = Draw(32, (x, y) => Mathf.Abs(y - (24 - Mathf.Abs(x - 16))) <= 3, new Vector2(0.5f, 0.5f));
        Signals.Raised += OnSignal;
        instance = this;
    }

    private void OnDestroy()
    {
        Signals.Raised -= OnSignal;
        UnitController.OnSpawned -= OnBorn;
        UnitController.OnDied -= OnFallen;
    }

    private void OnBorn(UnitController unit)
    {
        var game = GameManager.I;
        if (game == null || !game.isGameStarted || Time.timeSinceLevelLoad < 3f || Versus.Puppet && !Versus.Received) return;
        if (unit != null && unit.CompareTag("Player") && !unit.IsStaticUnit && !UnitKinds.IsDrone(unit.unitType))
            Play(Heavy(unit.unitType) ? bornHeavy : game.playerRace == UnitRace.Demonic ? bornDeep : game.playerRace == UnitRace.Angelic ? bornBright : born, 0.3f);
    }

    private void OnFallen(UnitController unit)
    {
        if (unit == null) return;
        bool shown = OnScreen(unit.transform.position); // 화면 흔들림은 보이는 것에만
        if (UnitKinds.IsWork(unit.unitType)) { PlayAt(crumble, 0.55f, unit.transform.position); if (shown) Jolt(0.15f); }
        else if (unit.unitType == UnitType.Bomber) { PlayAt(boom, 0.7f, unit.transform.position); if (shown) Jolt(0.3f); }
        else
        {
            // 쓰러지는 소리는 종족마다 다르다. 적의 것은 작게 낸다.
            bool mine = unit.CompareTag("Player");
            var race = RaceOf(unit.unitType);
            var clip = Heavy(unit.unitType) ? groan : race == UnitRace.Demonic ? growl : race == UnitRace.Angelic ? fade : thud;
            PlayAt(clip, mine ? 0.34f : 0.2f, unit.transform.position);
            if (!mine) PlayAt(kill, 0.22f, unit.transform.position);
            if (Heavy(unit.unitType) || unit.monarch) { PlayAt(smash, 0.4f, unit.transform.position); if (shown) Jolt(0.2f); }
        }
    }

    private UnitRace RaceOf(UnitType type)
    {
        if (races.Count == 0 && SpawnManager.I != null)
        {
            var lists = new[] { SpawnManager.I.humanicUnits, SpawnManager.I.demonicUnits, SpawnManager.I.angelicUnits };
            for (int i = 0; i < lists.Length; i++)
                if (lists[i] != null)
                    foreach (var data in lists[i])
                        if (data != null) races[data.type] = i == 1 ? UnitRace.Demonic : i == 2 ? UnitRace.Angelic : UnitRace.Humanic;
        }
        return races.TryGetValue(type, out var race) ? race : UnitRace.Humanic;
    }

    // 때리는 소리: 덩치가 크면 둔탁하게, 아니면 종족의 무기 소리
    private AudioClip SwingOf(UnitType type)
    {
        switch (type)
        {
            case UnitType.Assassin: case UnitType.SkyBlade: case UnitType.Phantom: return slash;
            case UnitType.Shielder: case UnitType.Bulwark: case UnitType.Guardian: return gong;
            case UnitType.Giant: case UnitType.Gluttony: return stomp;
            case UnitType.Cavalry: return gallop;
            case UnitType.Spearman: return thrust;
            case UnitType.Sentinel: return knell;
            case UnitType.Gargoyle: return flap;
        }
        if (Heavy(type)) return RaceOf(type) == UnitRace.Angelic ? knell : RaceOf(type) == UnitRace.Demonic ? stomp : bash;
        var race = RaceOf(type);
        return race == UnitRace.Demonic ? rip : race == UnitRace.Angelic ? ring : clang;
    }

    private static bool Heavy(UnitType type) =>
        type == UnitType.Giant || type == UnitType.Gluttony || type == UnitType.Shielder || type == UnitType.Guardian ||
        type == UnitType.Cavalry || type == UnitType.Bulwark || type == UnitType.Sentinel;

    private AudioClip ShotOf(UnitType type)
    {
        switch (type)
        {
            case UnitType.Turret: return cannon;
            case UnitType.Gargoyle: case UnitType.Balloon: return flap;
            case UnitType.Skirmisher: case UnitType.Gluttony: return spit;
            case UnitType.Ballista: case UnitType.Harpooner: return twang;
            case UnitType.Mage: return fire;
            case UnitType.Medusa: case UnitType.Succubus: return hiss;
            case UnitType.Necromancer: return moan;
            case UnitType.Radiant: case UnitType.Seraph: case UnitType.Luminar: case UnitType.Arbiter: return holy;
            default:
                var race = RaceOf(type);
                return race == UnitRace.Demonic ? spit : race == UnitRace.Angelic ? pluck : shot;
        }
    }

    // 음을 차례로 잇는 짧은 가락
    private static AudioClip Notes(string name, float each, params float[] pitches)
    {
        const int rate = 22050;
        int length = (int)(rate * each);
        var data = new float[length * pitches.Length];
        for (int n = 0; n < pitches.Length; n++)
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)length;
                {
                    float angle = i * pitches[n] / rate * 2f * Mathf.PI;
                    // 배음을 조금 섞고 음마다 끝을 둥글려 딱딱 끊기지 않게 한다.
                    data[n * length + i] = (Mathf.Sin(angle) + 0.25f * Mathf.Sin(angle * 2f)) * 0.8f *
                                           (1f - t * 0.7f) * Mathf.Min(1f, i / 80f) * Mathf.Min(1f, (length - i) / 120f);
                }
            }
        return Make(name, data, rate);
    }

    // knocks는 (시각, 높이, 세기) 망치질, notes는 (시각, 높이) 끝까지 울리는 음
    private static AudioClip Work(string name, float seconds, float[] knocks, float[] notes)
    {
        const int rate = 22050;
        var data = new float[(int)(rate * seconds)];
        var random = new System.Random(11);
        for (int k = 0; k < knocks.Length; k += 3)
        {
            int start = (int)(knocks[k] * rate);
            float pitch = knocks[k + 1], loud = knocks[k + 2];
            for (int i = 0; i < rate / 5 && start + i < data.Length; i++)
            {
                float t = i / (float)rate;
                float body = Mathf.Sin(t * pitch * 2f * Mathf.PI) * Mathf.Exp(-22f * t) +
                             0.45f * Mathf.Sin(t * pitch * 2.76f * 2f * Mathf.PI) * Mathf.Exp(-40f * t) +
                             0.7f * Mathf.Sin(t * pitch * 0.5f * 2f * Mathf.PI) * Mathf.Exp(-30f * t);
                float snap = (float)(random.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-220f * t);
                data[start + i] = Mathf.Clamp(data[start + i] + (body * 0.62f + snap * 0.6f) * loud * Mathf.Min(1f, i / 20f), -1f, 1f);
            }
        }
        for (int n = 0; n < notes.Length; n += 2)
        {
            int start = (int)(notes[n] * rate);
            for (int i = 0; start + i < data.Length; i++)
            {
                float t = i / (float)rate, angle = t * notes[n + 1] * 2f * Mathf.PI;
                float wave = (Mathf.Sin(angle) + 0.3f * Mathf.Sin(angle * 2f)) * 0.26f * Mathf.Exp(-3.5f * t);
                data[start + i] = Mathf.Clamp(data[start + i] + wave * Mathf.Min(1f, i / 120f) * Mathf.Min(1f, (data.Length - start - i) / 600f), -1f, 1f);
            }
        }
        return Make(name, data, rate);
    }

    // 만든 파형에서 높은 성분을 깎아(2.4kHz 저역 통과 두 번) 클립으로 만든다. 귀를 찌르는 소리를 막는다.
    private static AudioClip Make(string name, float[] data, int rate)
    {
        float keep = 1f - Mathf.Exp(-2f * Mathf.PI * 2400f / rate);
        for (int pass = 0; pass < 2; pass++)
        {
            float low = 0f;
            for (int i = 0; i < data.Length; i++) data[i] = low += (data[i] - low) * keep;
        }
        var clip = AudioClip.Create(name, data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // 종족의 목소리. 휴머닉은 배음이 어긋난 쇠·나무, 데모닉은 낮게 떠는 으르렁, 엔젤릭은 화음이 겹친 종.
    private static AudioClip Voice(UnitRace race, string name, float seconds, float from, float to, float noise)
    {
        const int rate = 22050;
        var data = new float[(int)(rate * seconds)];
        Sing(race, data, 0, data.Length, from, to, noise);
        return Make(name, data, rate);
    }

    private static AudioClip Phrase(UnitRace race, string name, float each, params float[] pitches)
    {
        const int rate = 22050;
        int length = (int)(rate * each);
        var data = new float[length * pitches.Length];
        for (int n = 0; n < pitches.Length; n++) Sing(race, data, n * length, length, pitches[n], pitches[n], 0f);
        return Make(name, data, rate);
    }

    private static void Sing(UnitRace race, float[] data, int start, int length, float from, float to, float noise)
    {
        const int rate = 22050;
        var random = new System.Random(7);
        float phase = 0f, soft = 0f;
        float attack = race == UnitRace.Angelic ? rate * 0.018f : 70f;
        for (int i = 0; i < length; i++)
        {
            float t = i / (float)length;
            phase += Mathf.Lerp(from, to, t) / rate;
            float p = phase * 2f * Mathf.PI, wave, fall = 1f - t;
            if (race == UnitRace.Demonic)
            {
                // 아래 옥타브를 섞고 눌러 찌그러뜨린 뒤 초당 34번 떨어 그르렁거리게 한다.
                float raw = (Mathf.Sin(p) + 0.6f * Mathf.Sin(p * 0.5f)) * 2f;
                wave = raw / (1f + Mathf.Abs(raw)) * (0.7f + 0.3f * Mathf.Sin(i / (float)rate * 34f * 2f * Mathf.PI)) * 1.25f;
            }
            else if (race == UnitRace.Angelic)
                wave = (Mathf.Sin(p) + Mathf.Sin(p * 1.006f)) * 0.42f + 0.18f * Mathf.Sin(p * 1.5f);
            else
            {
                wave = (Mathf.Sin(p) + 0.35f * Mathf.Sin(p * 2f) + 0.22f * Mathf.Sin(p * 2.76f) * fall) * 0.65f;
                fall *= fall; // 마르게 끊긴다
                fall = Mathf.Sqrt(fall * (1f - t * 0.5f));
            }
            soft = Mathf.Lerp(soft, (float)(random.NextDouble() * 2.0 - 1.0), race == UnitRace.Demonic ? 0.2f : 0.45f);
            float grain = soft * (race == UnitRace.Demonic ? 2f : 1.3f);
            data[start + i] = Mathf.Clamp(Mathf.Lerp(wave, grain, noise) * fall * Mathf.Min(1f, i / attack) * Mathf.Min(1f, (length - i) / 120f), -1f, 1f);
        }
    }

    private static AudioClip Tone(string name, float seconds, float from, float to, float noise)
    {
        const int rate = 22050;
        var data = new float[(int)(rate * seconds)];
        var random = new System.Random(7);
        float phase = 0f, soft = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)data.Length;
            phase += Mathf.Lerp(from, to, t) / rate;
            float wave = (Mathf.Sin(phase * 2f * Mathf.PI) + 0.2f * Mathf.Sin(phase * 4f * Mathf.PI)) * 0.85f;
            float grain = (float)(random.NextDouble() * 2.0 - 1.0);
            soft = Mathf.Lerp(soft, grain, 0.28f); // 날카로운 잡음을 누그러뜨린다
            data[i] = Mathf.Lerp(wave, soft * 1.8f, noise) * (1f - t) * Mathf.Sqrt(1f - t) * Mathf.Min(1f, i / 70f) * 1.15f;
            data[i] = Mathf.Clamp(data[i], -1f, 1f);
        }
        return Make(name, data, rate);
    }

    // 조금 늦게, 작게 한 번 더 울리는 메아리를 겹친 것
    private static AudioClip Echo(AudioClip source, float delay, float gain)
    {
        var from = new float[source.samples];
        source.GetData(from, 0);
        int late = (int)(delay * source.frequency);
        var data = new float[from.Length + late * 2];
        for (int i = 0; i < data.Length; i++)
        {
            float v = i < from.Length ? from[i] : 0f;
            if (i >= late && i - late < from.Length) v += from[i - late] * gain;
            if (i >= late * 2 && i - late * 2 < from.Length) v += from[i - late * 2] * gain * gain;
            data[i] = Mathf.Clamp(v, -1f, 1f);
        }
        var clip = AudioClip.Create(source.name, data.Length, 1, source.frequency, false);
        clip.SetData(data, 0);
        return clip;
    }

    // 소리 앞에 낮은 울림(가슴을 치는 소리)과 아주 짧은 잡음(부딪히는 순간)을 섞는다.
    private static AudioClip Punch(AudioClip source, float weight)
    {
        var data = new float[Mathf.Max(source.samples, source.frequency / 12)];
        var from = new float[source.samples];
        source.GetData(from, 0);
        var random = new System.Random(3);
        int thump = source.frequency / 14, click = source.frequency / 180;
        float phase = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float v = i < from.Length ? from[i] * 0.85f : 0f;
            if (i < thump)
            {
                float t = i / (float)thump;
                phase += Mathf.Lerp(130f, 55f, t) / source.frequency;
                v += Mathf.Sin(phase * 2f * Mathf.PI) * (1f - t) * (1f - t) * 0.75f * weight * Mathf.Min(1f, i / 30f);
            }
            if (i < click) v += (float)(random.NextDouble() * 2.0 - 1.0) * (1f - i / (float)click) * 0.5f * weight;
            data[i] = Mathf.Clamp(v, -1f, 1f);
        }
        return Make(source.name, data, source.frequency);
    }

    // 시작 연출에서 두 아이콘이 부딪히는 순간
    public static void Clash()
    {
        if (instance == null) return;
        instance.Play(instance.boom, 0.75f);
        instance.Play(instance.gong, 0.6f);
        instance.Play(instance.clang, 0.6f);
    }

    // 화면 흔들림. 큰 싸움에서 계속 떨리지 않게 간격을 둔다.
    private void Jolt(float power)
    {
        if (!GameSettings.ScreenShake || Time.unscaledTime < nextShake) return;
        nextShake = Time.unscaledTime + 0.45f;
        shake = Mathf.Max(shake, power);
    }

    // 같은 소리의 높이를 살짝 바꾼 것
    private static AudioClip Vary(AudioClip source, float rate)
    {
        var from = new float[source.samples];
        source.GetData(from, 0);
        var data = new float[(int)(from.Length / rate)];
        for (int i = 0; i < data.Length; i++) data[i] = from[Mathf.Min(from.Length - 1, (int)(i * rate))];
        var clip = AudioClip.Create(source.name, data.Length, 1, source.frequency, false);
        clip.SetData(data, 0);
        return clip;
    }

    // 여러 곳에서 부딪히는 소리를 3초짜리로 만들어 이어 돌린다. 끝을 넘는 소리는 앞으로 감아 이음새가 없다.
    private static AudioClip Melee()
    {
        const int rate = 22050, length = rate * 3;
        var data = new float[length];
        var random = new System.Random(11);
        float low = 0f;
        for (int i = -rate / 4; i < length; i++)
        {
            low = Mathf.Lerp(low, (float)(random.NextDouble() * 2.0 - 1.0), 0.04f); // 낮게 웅성거리는 소리
            if (i >= 0) data[i] = low * 0.5f * Mathf.Min(1f, Mathf.Min(i, length - i) / 500f);
        }
        for (int n = 0; n < 46; n++)
        {
            int start = random.Next(length);
            bool metal = n % 3 != 0;
            float pitch = metal ? 420f + random.Next(420) : 90f + random.Next(120);
            float loud = 0.15f + (float)random.NextDouble() * 0.3f;
            int span = metal ? rate / 14 : rate / 8;
            for (int i = 0; i < span; i++)
            {
                float fade = 1f - i / (float)span;
                float angle = i * pitch / rate * 2f * Mathf.PI;
                float wave = metal ? Mathf.Sin(angle) * 0.6f + Mathf.Sin(angle * 1.47f) * 0.4f
                                   : Mathf.Sin(angle) * 0.7f + (float)(random.NextDouble() - 0.5) * 0.6f;
                int at = (start + i) % length;
                data[at] = Mathf.Clamp(data[at] + wave * loud * fade * fade * Mathf.Min(1f, i / 40f), -1f, 1f);
            }
        }
        return Make("melee", data, rate);
    }

    private void Din()
    {
        heat = Mathf.Max(0f, heat - Time.unscaledDeltaTime * 0.7f);
        var game = GameManager.I;
        bool on = !muted && GameSettings.Sound && Application.isFocused && game != null && game.isGameStarted && !game.IsGameOver;
        float level = GameSettings.Volume * GameSettings.Combat;
        Drift(din, on ? Mathf.Clamp01(heat - 0.15f) * 0.22f * level : 0f, 0.35f);
        // 큰 싸움에는 북이 울리고, 조용할 때는 바람과 새소리가 들린다.
        Drift(drums, on ? Mathf.Clamp01((heat - 0.75f) * 2.5f) * 0.16f * level : 0f, 0.18f);
        Drift(nature, on && GameSettings.Ambience ? Mathf.Clamp01(1f - heat * 1.6f) * 0.11f * GameSettings.Volume : 0f, 0.04f);
    }

    // 바탕 소리의 크기를 뚝 끊기지 않게 옮기고, 들리지 않으면 멈춘다.
    private static void Drift(AudioSource source, float wanted, float rate)
    {
        source.volume = Mathf.MoveTowards(source.volume, wanted, Time.unscaledDeltaTime * rate);
        if (source.volume > 0.001f) { if (!source.isPlaying) source.Play(); }
        else if (source.isPlaying) source.Stop();
    }

    private AudioSource Loop(AudioClip clip)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.clip = clip;
        source.volume = 0f;
        return source;
    }

    // 2초에 한 번 돌아오는 북 장단
    private static AudioClip Drums()
    {
        const int rate = 22050, length = rate * 2;
        var data = new float[length];
        float[] beats = { 0f, 0.5f, 0.75f, 1f, 1.5f, 1.75f };
        foreach (float beat in beats)
        {
            int start = (int)(beat * rate), span = rate / 4;
            float loud = beat == 0f || beat == 1f ? 0.9f : 0.55f, phase = 0f;
            for (int i = 0; i < span && start + i < length; i++)
            {
                float t = i / (float)span;
                phase += Mathf.Lerp(105f, 55f, t) / rate;
                data[start + i] = Mathf.Sin(phase * 2f * Mathf.PI) * loud * (1f - t) * (1f - t) * Mathf.Min(1f, i / 90f);
            }
        }
        var clip = AudioClip.Create("drums", length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // 8초짜리 바람 소리에 새 울음을 몇 번 섞는다. 끝과 처음을 부드럽게 잇는다.
    private static AudioClip Nature()
    {
        const int rate = 22050, length = rate * 8;
        var data = new float[length];
        var random = new System.Random(5);
        float wind = 0f;
        for (int i = 0; i < length; i++)
        {
            wind = Mathf.Lerp(wind, (float)(random.NextDouble() * 2.0 - 1.0), 0.025f);
            float swell = 0.65f + 0.35f * Mathf.Sin(i / (float)length * Mathf.PI * 4f);
            data[i] = wind * 1.6f * swell * Mathf.Min(1f, Mathf.Min(i, length - i) / 3000f);
        }
        float[] calls = { 1.1f, 1.32f, 4.4f, 6.2f, 6.38f, 6.56f };
        foreach (float call in calls)
        {
            int start = (int)(call * rate), span = rate / 9;
            float phase = 0f, high = 900f + random.Next(250);
            for (int i = 0; i < span; i++)
            {
                float t = i / (float)span;
                phase += (high + 150f * Mathf.Sin(t * Mathf.PI * 3f)) / rate;
                data[start + i] = Mathf.Clamp(data[start + i] + Mathf.Sin(phase * 2f * Mathf.PI) * 0.22f * Mathf.Sin(t * Mathf.PI), -1f, 1f);
            }
        }
        return Make("nature", data, rate);
    }

    private void Stir(Vector3 position)
    {
        if (OnScreen(position)) heat = Mathf.Min(1.15f, heat + 0.07f);
    }

    // 흰 도형에 어두운 테두리를 두른 작은 그림
    private static Sprite Draw(int size, System.Func<int, int, bool> inside, Vector2 pivot)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool fill = inside(x, y);
                bool edge = !fill && (inside(x - 2, y) || inside(x + 2, y) || inside(x, y - 2) || inside(x, y + 2));
                texture.SetPixel(x, y, fill ? Color.white : edge ? new Color(0.1f, 0.1f, 0.12f, 1f) : Color.clear);
            }
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), pivot, size / 2f);
    }

    private SpriteRenderer Spawn(Sprite sprite, Vector3 at, Color color)
    {
        var renderer = new GameObject("Mark").AddComponent<SpriteRenderer>();
        renderer.transform.SetParent(transform, false);
        renderer.transform.position = at;
        renderer.sprite = sprite;
        renderer.color = color;
        renderer.sortingOrder = 90;
        if (Camera.main != null) renderer.transform.rotation = Camera.main.transform.rotation;
        return renderer;
    }

    // 배속하면 같은 소리가 몇 배로 몰려 뒤로 밀려 들린다. 소리마다 통로를 하나만 두어 새 소리가 앞 소리를 끊고,
    // 실제 시간 기준으로 최소 간격을 둔다.
    private readonly System.Collections.Generic.Dictionary<AudioClip, AudioSource> voices = new System.Collections.Generic.Dictionary<AudioClip, AudioSource>();
    private readonly System.Collections.Generic.Dictionary<AudioClip, float> ready = new System.Collections.Generic.Dictionary<AudioClip, float>();

    // 전장에서 난 소리는 화면의 왼쪽·오른쪽에서 들리고, 넓게 볼수록 작아진다.
    private void PlayAt(AudioClip clip, float volume, Vector3 at)
    {
        float loud = Loudness(at, out bool shown);
        if (loud <= 0f) return;
        // 눈앞에서 싸우는 동안에는 화면 밖 소리가 같은 통로를 끊지 않게 한다.
        if (!shown && heat > 0.3f) return;
        volume *= loud;
        var view = Camera.main.WorldToViewportPoint(at);
        // 관전 카메라는 따로 확대하므로 실제 화면 크기를 본다.
        float far = Spectator.Active ? Mathf.InverseLerp(12f, 28f, Camera.main.orthographicSize) : VerticalScrollCamera.ZoomedOut;
        Play(clip, volume * Mathf.Lerp(1f, 0.6f, far), Mathf.Clamp((view.x - 0.5f) * 1.2f, -0.6f, 0.6f));
    }

    private void Play(AudioClip clip, float volume, float side = 0f)
    {
        if (muted || !GameSettings.Sound || clip == null || !Application.isFocused) return;
        ready.TryGetValue(clip, out float at);
        if (Time.unscaledTime < at) return;
        ready[clip] = Time.unscaledTime + (clip == alert || clip == siege ? 2f : clip == queued || clip == cancelled ? 0.06f : clip == crash || clip == boom ? 0.6f : clip == groan ? 0.4f : combat.Contains(clip) ? 0.15f : clip == chime ? 0.5f : clip == click ? 0.05f : 0.2f);
        if (!voices.TryGetValue(clip, out var voice))
        {
            voices[clip] = voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
        }
        voice.volume = Mathf.Clamp01(volume * GameSettings.Volume * 1.25f * (combat.Contains(clip) ? GameSettings.Combat : 1f));
        voice.panStereo = side;
        // 싸움 소리는 높낮이를 조금씩 바꿔 같은 소리가 되풀이되지 않게 한다.
        voice.pitch = combat.Contains(clip) || clip == born
            ? Random.Range(0.94f, 1.04f) : 1f;
        voice.Stop();
        voice.clip = variants.TryGetValue(clip, out var set) ? set[Random.Range(0, set.Length)] : clip;
        voice.Play();
    }

    private void OnSignal(Signals.Kind kind, Vector3 position, Vector3? from)
    {
        switch (kind)
        {
            case Signals.Kind.Command:
                Play(command, 0.5f);
                marks.Add(new Mark { renderer = Spawn(flag, position, new Color(1f, 0.85f, 0.25f)), life = 1.6f, bounce = true, at = position });
                if (from.HasValue) Arrows(from.Value, position);
                break;
            case Signals.Kind.Alert: Play(alert, 0.6f); break;
            case Signals.Kind.Swoosh: Play(whoosh, 0.14f); break;
            case Signals.Kind.Guessed: Play(guessed, 0.6f); break;
            case Signals.Kind.Refuse: Play(refuse, 0.5f); break;
            case Signals.Kind.Done: Play(done, 0.45f); break;
            case Signals.Kind.BaseDown: Play(crash, 0.9f); if (!Signals.Mine) Play(razed, 0.5f); shake = GameSettings.ScreenShake ? 0.6f : 0f; break;
            case Signals.Kind.Shot: Stir(position); PlayAt(ShotOf(Signals.Source), Signals.Source == UnitType.Turret ? 0.25f : 0.12f, position); break;
            case Signals.Kind.Swing: Stir(position); PlayAt(SwingOf(Signals.Source), Heavy(Signals.Source) ? 0.28f : 0.13f, position); if ((Signals.Source == UnitType.Giant || Signals.Source == UnitType.Gluttony) && OnScreen(position)) Jolt(0.08f); break;
            case Signals.Kind.Heal: PlayAt(chime, 0.12f, position); break;
            case Signals.Kind.Queue: Play(queued, 0.3f); break;
            case Signals.Kind.Cancel: Play(cancelled, 0.35f); break;
            case Signals.Kind.Construct: Play(construct, 0.55f); break;
            case Signals.Kind.Research: Play(study, 0.4f); break;
            case Signals.Kind.Pause: Play(pause, 0.35f); break;
            case Signals.Kind.Resume: Play(resume, 0.35f); break;
            case Signals.Kind.Preview: Play(command, 0.5f); break;
            case Signals.Kind.Siege:
                Play(siege, 0.65f);
                ready[alert] = Time.unscaledTime + 1f; // 같은 알림의 일반 경보는 겹쳐 내지 않는다
                break;
            case Signals.Kind.Hold:
                Play(brace, 0.55f);
                marks.Add(new Mark { renderer = Spawn(flag, position, new Color(0.75f, 0.95f, 0.55f)), life = 1.6f, bounce = true, at = position });
                break;
            case Signals.Kind.Upgrade:
                var race = GameManager.I != null ? GameManager.I.playerRace : UnitRace.Humanic;
                Play(race == UnitRace.Demonic ? upgradeDeep : race == UnitRace.Angelic ? upgradeBright : upgrade, 0.45f);
                break;
            case Signals.Kind.Recover: PlayAt(recovered, 0.3f, position); break;
            case Signals.Kind.Joined: Play(joined, 0.5f); break;
            case Signals.Kind.Ping: Play(chime, 0.6f); break;
            case Signals.Kind.Wave: Play(horn, 0.6f); break;
            case Signals.Kind.Retreat:
                Play(retreat, 0.5f);
                marks.Add(new Mark { renderer = Spawn(flag, position, new Color(0.55f, 0.8f, 1f)), life = 1.6f, bounce = true, at = position });
                if (from.HasValue) Arrows(from.Value, position);
                break;
            case Signals.Kind.Capture: Play(fanfare, 0.5f); break;
            case Signals.Kind.Build: Play(built, 0.65f); break;
            case Signals.Kind.Smash: PlayAt(smash, 0.26f, position); break;
            case Signals.Kind.Hit:
                if (Time.unscaledTime < nextHit || Loudness(position, out _) <= 0f) break;
                nextHit = Time.unscaledTime + 0.12f;
                PlayAt(hit, 0.22f, position);
                break;
        }
    }

    // 화면에 보이는 자리인가
    private static bool OnScreen(Vector3 position)
    {
        if (Camera.main == null) return false;
        Vector3 view = Camera.main.WorldToViewportPoint(position);
        if (view.x <= 0f || view.x >= 1f || view.y <= 0f || view.y >= 1f) return false;
        return !FogView.Active || FogOfWar.Sees(0, position);
    }

    // 전장의 소리가 얼마나 크게 들리는가(0이면 안 들림). 듣는 자리는 화면 가운데이고 가까울수록 크다.
    // 화면 가운데가 내 시야 안이면 이웃 거점 거리까지의 안개 속 소리도 엿듣는다. 관전은 보이는 것만 듣는다.
    private static float Loudness(Vector3 position, out bool shown)
    {
        shown = OnScreen(position);
        if (Camera.main == null) return 0f;
        if (Spectator.Active) return shown ? 1f : 0f;
        Vector3 ear = Camera.main.transform.position;
        ear.z = 0f;
        float far = Vector2.Distance(ear, position);
        if (far <= Hearing.RANGE && (FogOfWar.Sees(0, position) || FogOfWar.Sees(0, ear)))
            return Mathf.Lerp(1f, 0.35f, far / Hearing.RANGE);
        return shown ? 0.35f : 0f;
    }

    private float nextWorkSound;

    // 근처에서 짓는 거점이나 길목 건물의 망치 소리
    private void Builders()
    {
        var game = GameManager.I;
        if (game == null || !game.isGameStarted || game.IsGameOver || Time.timeScale <= 0f || Time.unscaledTime < nextWorkSound) return;
        nextWorkSound = Time.unscaledTime + 1.2f;
        float best = 0f;
        Vector3 at = default;
        foreach (var b in BaseController.activeBases)
            if (b != null && b.isOutpost && !b.isConstructed && Loudness(b.transform.position, out _) > best)
            { best = Loudness(b.transform.position, out _); at = b.transform.position; }
        foreach (var u in UnitController.activeUnits)
            if (u != null && !u.isDead && u.BeingBuilt && Loudness(u.transform.position, out _) > best)
            { best = Loudness(u.transform.position, out _); at = u.transform.position; }
        if (best > 0f) PlayAt(working, 0.34f, at);
    }

    private void Arrows(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        if (d.magnitude < 4f) return;
        var turn = Quaternion.Euler(0f, 0f, -Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg);
        int count = Mathf.Min(8, (int)(d.magnitude / 3f));
        for (int i = 1; i <= count; i++)
        {
            var renderer = Spawn(chevron, from + d * (i / (count + 1f)), new Color(1f, 0.85f, 0.25f));
            renderer.transform.rotation = turn;
            marks.Add(new Mark { renderer = renderer, life = 0.7f + 0.1f * i });
        }
    }

    private void Update()
    {
        Din();
        Builders();
        // 판이 시작되면 뿔피리
        var match = GameManager.I;
        if (!opened && match != null && match.isGameStarted && !match.IsGameOver) { opened = true; Play(horn, 0.45f); }
        if (Input.GetKeyDown(KeyCode.M) && !LobbyUI.Typing)
        {
            GameSettings.Muted = !GameSettings.Muted;
            if (UIManager.I != null) UIManager.I.ShowToast(GameSettings.Muted ? "소리 끔 (M: 다시 켜기)" : "소리 켬");
        }
        // 화면의 단추나 창을 누를 때
        var events = UnityEngine.EventSystems.EventSystem.current;
        if (Input.GetMouseButtonDown(0) && events != null && events.IsPointerOverGameObject()) Play(click, 0.3f);

        for (int i = marks.Count - 1; i >= 0; i--)
        {
            var mark = marks[i];
            mark.age += Time.unscaledDeltaTime;
            if (mark.age >= mark.life)
            {
                if (mark.renderer != null) Destroy(mark.renderer.gameObject);
                marks.RemoveAt(i);
                continue;
            }
            var color = mark.renderer.color;
            color.a = Mathf.Clamp01((mark.life - mark.age) * 3f);
            mark.renderer.color = color;
            if (mark.bounce) mark.renderer.transform.position = mark.at + Camera.main.transform.up * Mathf.Abs(Mathf.Sin(mark.age * 9f)) * (1.6f - mark.age);
        }

        // 생산 집결지에는 깃발을 계속 세워 둔다.
        var rally = ProductionRally.Target;
        bool raised = rally != null || ProductionRally.AtTower;
        Vector3 place = rally != null ? rally.transform.position : Watchtower.At(0);
        if (raised && rallyFlag == null) rallyFlag = Spawn(flag, place, new Color(0.45f, 0.8f, 1f));
        if (rallyFlag != null)
        {
            rallyFlag.enabled = raised;
            if (raised) {
                var turn = Camera.main.transform.rotation;
                rallyFlag.transform.SetPositionAndRotation(place + turn * new Vector3(2f, 0.5f, 0f), turn);
            }
        }
    }

    // 카메라는 그리기 직전에만 흔들고 프레임이 끝나면 되돌린다. 스크롤 위치는 바뀌지 않는다.
    private void LateUpdate()
    {
        if (shake <= 0f || Camera.main == null) return;
        shake -= Time.unscaledDeltaTime;
        StartCoroutine(Shake(Camera.main.transform, (Vector3)(Random.insideUnitCircle * shake)));
    }

    private static IEnumerator Shake(Transform camera, Vector3 offset)
    {
        camera.position += offset;
        yield return new WaitForEndOfFrame();
        if (camera != null) camera.position -= offset;
    }
}
