using BeeMoving.Gestures;
using BeeMoving.Unity;
using UnityEngine;
using UnityEngine.Rendering;

// Orchard Guard
// One scene, one body. Press Play, stand still until the corner says Tracking, then the garden listens.
//
//   MoveX     lean along the row. A moderate lean is already full speed.
//   Jumped    hop. Beetles, moles, and the queen's low bar live under the hop.
//   Crouch    tuck. Wasps and the queen's high bar miss a real crouch. Deep crouch is lower.
//   LeftUp    shoot left. RightUp shoots right. The nearest threat in that half is aimed for you.
//   Grabbing  both hands up: a fan. Both hands while tucked: a shockwave.
//   LeftOut   dash left. RightOut dashes right. The dash is a short sting and a brief guard.
//
// Until the pose is ready, the keyboard drives the same Body fields: A D, S, Space, Q E.
// Shift dashes while the pose is still calibrating, so the sting can be practiced at the desk.
//
// BodyMotor is left on the player and turned off. This game moves the capsule itself.
//
// The behaviour is split across OrchardPlayer, OrchardCombat, OrchardEnemies, OrchardWaves,
// OrchardStage, OrchardHud, and OrchardAudio. They are one play loop, so a slow PC pays for
// the frame once instead of a stack of extra Updates.
[DefaultExecutionOrder(1000)]
public partial class OrchardGuard : MonoBehaviour
{
    const float StandH = 2f;
    const float CrouchH = 1.02f;
    const float Radius = 0.34f;
    const float MaxSpeed = 7.65f;
    const float JumpV = 8.3f;
    const float Gravity = -21.5f;
    const float CoyoteTime = 0.12f;
    const float JumpBufferTime = 0.14f;
    const float Arena = 10.85f;

    const float StumpA = -5.7f;
    const float StumpB = 5.7f;
    const float StumpHalf = 1.15f;
    const float StumpTop = 1f;

    const float WaspY = 1.46f;
    const float QueenY = 4.95f;

    const int NEnemy = 18;
    const int NShot = 28;
    const int NSpore = 10;
    const int NFx = 16;
    const int NPop = 6;

    const byte Crawler = 0;
    const byte Wasp = 1;
    const byte Diver = 2;
    const byte Lobber = 3;
    const byte Burrow = 4;
    const byte Queen = 5;

    const byte Heart = 0;
    const byte ShieldPick = 1;
    const byte Rapid = 2;

    static readonly float[] FanDeg = { 12f, 34f, 56f, 78f };

    const string ControlsLine = "Lean to move. Jump the low threats. Crouch the high ones. One hand shoots. Both hands fan. Hands out dash.";
    const string KeyboardLine = "Hold still for the camera. Until then: A D move, S crouch, Space jump, Q E shoot, Shift dash.";

    struct Actor
    {
        public Transform tr;
        public Renderer rend;
        public Transform crown;
        public byte kind;
        public byte state;
        public float x, y, vx, vy, hp, timer, flash, phase, lockX, hopCd;
        public sbyte dir;
        public int hitBy, lastDash;
        public bool on, lit, barHigh;
    }

    struct Shot
    {
        public Transform tr;
        public float x, y, px, py, vx, vy, life;
        public int id;
        public bool on;
    }

    struct Spore
    {
        public Transform tr;
        public float x, y, vx, vy, life;
        public bool on;
    }

    struct Fx
    {
        public Transform tr;
        public Renderer rend;
        public float x, y, life, max, radius;
        public byte kind;
        public bool on;
    }

    struct Popup
    {
        public float x, y, life;
        public string text;
    }

    struct Plan
    {
        public float at;
        public byte kind;
        public sbyte edge;
    }

    GameObject playerGo;
    CharacterController controller;
    Transform visual;
    Transform wingL, wingR, blob;
    Renderer[] beeRends;
    Renderer shieldRend;

    Actor[] enemies;
    Shot[] shots;
    Spore[] spores;
    Fx[] fx;
    Popup[] pops;
    Plan[] plans;

    Material[] kept;
    int keptCount;
    Shader shader;
    Material matShot, matSpore, matBee, matBeeDark, matWing, matShield, matHeart, matRapid, matBlob;
    Material matCrawler, matWasp, matDiver, matLobber, matBurrow, matQueen;
    AudioClip sndShoot, sndFan, sndJump, sndDash, sndPound, sndHurt, sndPop, sndPick, sndClear;
    AudioSource[] voices;
    int voice;

    Camera cam;
    Transform barTr;
    Renderer barRend;
    Texture2D pixel;
    GUIStyle scoreStyle, bodyStyle, smallStyle, bannerStyle, overStyle, popupStyle;
    bool stylesReady;

    float lean, crouch, vx, vy, coyote, jumpBuf, stun, dashTime, dashCdL, dashCdR;
    float iframes, poundCd, fireL, fireR, fanCd, rapidT, slide;
    float shake, hurtFlash, landSquash, coachT, bannerT, rest, waveTime, runTime, comboT;
    float chestX, chestY, chestR, feetY, playerX;
    int facing = 1, dashDir = 1, dashSerial = 1, shotSerial = 1;
    int hearts = 3, shield, score, shownScore = -1, combo, comboShown = -1, wave, queenNumber, seen, spawnCount, spawnCursor;
    bool over, queenWave, motorCut, outLHeld, outRHeld, poundHeld, beeLit, built;
    float leftT, rightT, outLT, outRT;
    bool jumpEdge, poseReady, grabbing, rawLeft, rawRight, rawOutL, rawOutR;
    float rawCrouch, rawLean;

    string scoreText = "0";
    string comboText = "";
    string waveText = "Wave 1";
    string bestText = "Best 0";
    string banner = "Wave 1";
    string coach = "";
    string overLine = "";
    int best;

    float spitCd;
    int spitCount;
    int cycle;

    bool pickupOn;
    byte pickupKind;
    float pickupX, pickupY, pickupBase;
    Transform pickupTr;
    Renderer pickupRend;

    static readonly int ColorId = Shader.PropertyToID("_Color");
    MaterialPropertyBlock block;
    bool barVisible, barBlink, barWasHigh;
    float camAspect = -1f;

    void Awake()
    {
        var pose = gameObject.AddComponent<ReadyGesture>();
        pose.onReady.AddListener(OnPoseReady);
        pose.onLost.AddListener(OnPoseLost);
        CutMotor();
    }

    public void OnPoseReady()
    {
        Body body = Body.Main;
        if (body != null && body.Ready)
        {
            coach = "Tracking. The row follows your lean.";
            coachT = 1.7f;
        }
    }

    public void OnPoseLost()
    {
        coach = "Pose lost. Step back so your whole body is in frame.";
        coachT = 2.2f;
    }

    void Start()
    {
        playerGo = GameObject.Find("Player");
        if (playerGo == null)
        {
            enabled = false;
            return;
        }
        controller = playerGo.GetComponent<CharacterController>();
        if (controller == null)
        {
            enabled = false;
            return;
        }
        CutMotor();
        block = new MaterialPropertyBlock();
        kept = new Material[40];
        shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Diffuse");
        if (shader == null)
        {
            Debug.LogError("Orchard Guard could not find a lit shader.");
            enabled = false;
            return;
        }

        BuildMaterials();
        BuildStage();
        BuildActors();
        BuildBee();
        BuildAudio();
        DressCamera();
        best = PlayerPrefs.GetInt("OrchardGuard.Best", 0);
        bestText = "Best " + best.ToString();
        Teleport(0f, 1.15f);
        built = true;
        BeginWave(1);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt > 0.033f) dt = 0.033f;
        if (dt < 0.0001f) dt = 0.0001f;
        runTime += dt;
        CutMotor();
        if (!built) return;

        Body body = Body.Main;
        if (body != null) Sample(body);
        else jumpEdge = false;

        TickCommon(dt);
        if (over)
        {
            SimOver(dt);
            return;
        }
        if (body == null) return;

        CacheBody();
        SimPlayer(dt);
        SimEnemies(dt);
        SimShots(dt);
        SimSpores(dt);
        Collide();
        SimFx(dt);
        SimPickup(dt);
        SimWave(dt);
        SimPops(dt);
        SyncBee();
        if (score != shownScore)
        {
            shownScore = score;
            scoreText = score.ToString();
        }
        if (combo != comboShown)
        {
            comboShown = combo;
            comboText = combo > 1 ? "x" + combo.ToString() : "";
        }
    }

    void LateUpdate()
    {
        if (cam == null || playerGo == null) return;
        float bias = Mathf.Clamp(playerGo.transform.position.x * 0.06f, -0.4f, 0.4f);
        float ox = 0f;
        float oy = 0f;
        if (shake > 0.001f)
        {
            ox = (Mathf.PerlinNoise(Time.time * 31f, 2.1f) - 0.5f) * 2f * shake;
            oy = (Mathf.PerlinNoise(4.2f, Time.time * 29f) - 0.5f) * 2f * shake;
        }
        cam.transform.position = new Vector3(bias + ox, 4.15f + oy, -16.4f);
        float aspect = cam.aspect;
        if (aspect < 0.8f) aspect = 0.8f;
        if (aspect > camAspect + 0.01f || aspect < camAspect - 0.01f)
        {
            camAspect = aspect;
            cam.orthographicSize = Mathf.Max(6.7f, 12.5f / aspect);
        }
        if (blob != null)
        {
            float lift = Mathf.Clamp01(feetY / 1.7f);
            float s = Mathf.Lerp(0.95f, 0.42f, lift);
            blob.position = new Vector3(playerX, 0.035f, 0f);
            blob.localScale = new Vector3(s, 0.02f, s * 0.82f);
        }
    }

    void TickCommon(float dt)
    {
        shake = Mathf.MoveTowards(shake, 0f, dt * 7.5f);
        if (hurtFlash > 0f) hurtFlash -= dt;
        if (coachT > 0f) coachT -= dt;
        if (bannerT > 0f) bannerT -= dt;
        if (comboT > 0f)
        {
            comboT -= dt;
            if (comboT <= 0f) combo = 0;
        }
    }

    void SimOver(float dt)
    {
        vy += Gravity * dt;
        controller.Move(new Vector3(0f, vy * dt, -playerGo.transform.position.z));
        if ((controller.collisionFlags & CollisionFlags.Below) != 0 && vy < 0f) vy = -2f;
        overT += dt;
        CacheBody();
        SimFx(dt);
        SimPops(dt);
        SyncBee();
        if (overT < 0.7f) return;
        // Jumped was sampled once this frame. A second read can miss it.
        bool again = jumpEdge || (rawLeft && rawRight && grabbing);
        if (!poseReady && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space))) again = true;
        if (again) Restart();
    }

    void BeginOver()
    {
        over = true;
        overT = 0f;
        dashTime = 0f;
        overLine = "Score " + score.ToString();
        SaveBest();
        if (shake < 0.35f) shake = 0.35f;
    }

    void Restart()
    {
        for (int i = 0; i < NEnemy; i++) Deactivate(i);
        for (int i = 0; i < NShot; i++)
        {
            shots[i].on = false;
            if (shots[i].tr != null) shots[i].tr.gameObject.SetActive(false);
        }
        for (int i = 0; i < NSpore; i++)
        {
            spores[i].on = false;
            if (spores[i].tr != null) spores[i].tr.gameObject.SetActive(false);
        }
        for (int i = 0; i < NFx; i++)
        {
            fx[i].on = false;
            if (fx[i].tr != null) fx[i].tr.gameObject.SetActive(false);
        }
        for (int i = 0; i < NPop; i++) pops[i].life = 0f;
        if (barTr != null) barTr.gameObject.SetActive(false);
        pickupOn = false;
        if (pickupTr != null) pickupTr.gameObject.SetActive(false);
        score = 0;
        shownScore = 0;
        scoreText = "0";
        combo = 0;
        comboT = 0f;
        hearts = 3;
        shield = 0;
        rapidT = 0f;
        iframes = 0.35f;
        over = false;
        vx = 0f;
        vy = 0f;
        lean = 0f;
        crouch = 0f;
        jumpBuf = 0f;
        coyote = 0f;
        stun = 0f;
        dashTime = 0f;
        dashCdL = 0f;
        dashCdR = 0f;
        poundCd = 0f;
        fireL = 0f;
        fireR = 0f;
        fanCd = 0f;
        slide = 0f;
        hurtFlash = 0f;
        queenNumber = 0;
        poundHeld = true;
        runTime = 0f;
        if (shieldRend != null) shieldRend.enabled = false;
        Teleport(0f, 1.15f);
        BeginWave(1);
    }

    void SaveBest()
    {
        if (score <= best) return;
        best = score;
        bestText = "Best " + best.ToString();
        PlayerPrefs.SetInt("OrchardGuard.Best", best);
        PlayerPrefs.Save();
    }

    void CutMotor()
    {
        if (motorCut || playerGo == null) return;
        System.Type motor = System.Type.GetType("BeeMoving.Unity.BodyMotor, BeeMoving.Unity");
        if (motor == null) return;
        var found = playerGo.GetComponents(motor);
        if (found == null || found.Length == 0) return;
        for (int i = 0; i < found.Length; i++)
        {
            var behaviour = found[i] as Behaviour;
            if (behaviour != null) behaviour.enabled = false;
        }
        motorCut = true;
    }

    void OnDestroy()
    {
        SaveBest();
        if (pixel != null) Destroy(pixel);
        if (kept != null)
        {
            for (int i = 0; i < keptCount; i++)
            {
                if (kept[i] != null) Destroy(kept[i]);
            }
        }
        DestroyClip(sndShoot);
        DestroyClip(sndFan);
        DestroyClip(sndJump);
        DestroyClip(sndDash);
        DestroyClip(sndPound);
        DestroyClip(sndHurt);
        DestroyClip(sndPop);
        DestroyClip(sndPick);
        DestroyClip(sndClear);
    }

}
