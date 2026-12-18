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
[DefaultExecutionOrder(1000)]
public class OrchardGuard : MonoBehaviour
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
        float ox = (Mathf.PerlinNoise(Time.time * 31f, 2.1f) - 0.5f) * 2f * shake;
        float oy = (Mathf.PerlinNoise(4.2f, Time.time * 29f) - 0.5f) * 2f * shake;
        cam.transform.position = new Vector3(bias + ox, 4.15f + oy, -16.4f);
        cam.transform.rotation = Quaternion.Euler(10f, 0f, 0f);
        float aspect = cam.aspect;
        if (aspect < 0.8f) aspect = 0.8f;
        cam.orthographicSize = Mathf.Max(6.7f, 12.5f / aspect);
        if (blob != null)
        {
            float lift = Mathf.Clamp01(feetY / 1.7f);
            float s = Mathf.Lerp(0.95f, 0.42f, lift);
            blob.position = new Vector3(playerX, 0.035f, 0f);
            blob.localScale = new Vector3(s, 0.02f, s * 0.82f);
        }
    }

    void Sample(Body body)
    {
        rawLean = body.MoveX;
        rawCrouch = body.Crouch;
        jumpEdge = body.Jumped;
        rawLeft = body.LeftUp;
        rawRight = body.RightUp;
        rawOutL = body.LeftOut && !body.LeftUp;
        rawOutR = body.RightOut && !body.RightUp;
        poseReady = body.Ready;
        grabbing = body.Grabbing;
    }

    void CacheBody()
    {
        playerX = playerGo.transform.position.x;
        feetY = playerGo.transform.position.y + controller.center.y - controller.height * 0.5f;
        float tuck = 1f - (1f - crouch) * (1f - crouch);
        chestY = feetY + Mathf.Lerp(0.98f, 0.4f, tuck);
        chestR = Mathf.Lerp(0.38f, 0.3f, tuck);
        chestX = playerX;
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

    void SimPlayer(float dt)
    {
        float scaled = Mathf.Clamp(rawLean / 0.62f, -1.25f, 1.25f);
        float mag = Mathf.Abs(scaled);
        float shaped = 0f;
        if (mag > 0.08f)
        {
            float n = Mathf.Clamp01((mag - 0.08f) / 1.02f);
            n = Mathf.Pow(n, 0.68f);
            shaped = Mathf.Sign(scaled) * Mathf.Min(n, 1f);
        }
        lean = Mathf.MoveTowards(lean, shaped, dt * 28f);
        if (Mathf.Abs(lean) > 0.06f) facing = lean > 0f ? 1 : -1;

        float targetCrouch = rawCrouch;
        if (targetCrouch < 0.05f) targetCrouch = 0f;
        else if (targetCrouch > 0.96f) targetCrouch = 1f;
        crouch = Mathf.MoveTowards(crouch, Mathf.Clamp01(targetCrouch), dt * 16f);

        if (rawCrouch >= 0.5f && slide <= 0f && coyote > 0f && Mathf.Abs(vx) > 4.4f && crouch < 0.35f)
            slide = 0.26f;
        if (slide > 0f) slide -= dt;

        leftT = rawLeft ? leftT + dt : 0f;
        rightT = rawRight ? rightT + dt : 0f;
        outLT = rawOutL ? outLT + dt : 0f;
        outRT = rawOutR ? outRT + dt : 0f;
        bool left = leftT >= 0.04f;
        bool right = rightT >= 0.04f;
        bool outL = outLT >= 0.04f;
        bool outR = outRT >= 0.04f;
        if (outL && !outLHeld) TryDash(-1);
        if (outR && !outRHeld) TryDash(1);
        outLHeld = outL;
        outRHeld = outR;
        if (!poseReady && (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift)))
            TryDash(facing);

        bool both = left && right && grabbing;
        bool deep = crouch >= 0.72f;
        bool wantPound = both && deep;
        if (wantPound && !poundHeld) Pound();
        else if (both && !deep)
        {
            if (fanCd <= 0f)
            {
                Fan();
                fanCd = 0.7f * FireScale();
            }
        }
        else if (!both)
        {
            if (left && !right) Shoot(-1);
            if (right && !left) Shoot(1);
        }
        poundHeld = wantPound;

        if (jumpEdge) jumpBuf = JumpBufferTime;
        else jumpBuf -= dt;
        if (fireL > 0f) fireL -= dt;
        if (fireR > 0f) fireR -= dt;
        if (fanCd > 0f) fanCd -= dt;
        if (poundCd > 0f) poundCd -= dt;
        if (dashCdL > 0f) dashCdL -= dt;
        if (dashCdR > 0f) dashCdR -= dt;
        if (rapidT > 0f) rapidT -= dt;
        if (iframes > 0f) iframes -= dt;
        if (dashTime > 0f) dashTime -= dt;
        if (stun > 0f) stun -= dt;
        if (landSquash > 0f) landSquash -= dt;

        ApplyHeight();

        float cap = MaxSpeed * (crouch > 0.55f ? 0.7f : 1f);
        if (slide > 0f) cap = MaxSpeed * 1.12f;
        float target = lean * cap;
        if (stun > 0f)
            vx = Mathf.MoveTowards(vx, 0f, 22f * dt);
        else if (dashTime > 0f)
            vx = dashDir * 16.4f;
        else
        {
            bool braking = coyote > 0f && Mathf.Abs(vx) > Mathf.Abs(target) + 0.2f && slide <= 0f;
            float rate = coyote > 0f ? (braking ? (crouch > 0.5f ? 14f : 64f) : 78f) : 50f;
            vx = Mathf.MoveTowards(vx, target, rate * dt);
        }

        float fall = vy;
        vy += Gravity * dt;
        var flags = controller.Move(new Vector3(vx * dt, vy * dt, -playerGo.transform.position.z));
        bool grounded = (flags & CollisionFlags.Below) != 0;
        if ((flags & CollisionFlags.Above) != 0 && vy > 0f) vy = 0f;
        if (grounded && vy <= 0f)
        {
            if (fall < -8f)
            {
                landSquash = 0.12f;
                if (shake < 0.04f) shake = 0.04f;
            }
            vy = -2.2f;
            coyote = CoyoteTime;
        }
        else coyote -= dt;

        if (jumpBuf > 0f && coyote > 0f)
        {
            vy = JumpV;
            jumpBuf = 0f;
            coyote = 0f;
            Play(sndJump, 0.97f + (shotSerial % 3) * 0.02f);
        }

        var p = playerGo.transform.position;
        if (p.y < -3f) Teleport(0f, 1.2f);
        else if (Mathf.Abs(p.x) > Arena + 0.4f)
        {
            Teleport(Mathf.Clamp(p.x, -Arena, Arena), Mathf.Max(1.05f, p.y));
        }
    }

    void ApplyHeight()
    {
        float h = Mathf.Lerp(StandH, CrouchH, crouch);
        float bottom = playerGo.transform.position.y + controller.center.y - controller.height * 0.5f;
        controller.height = h;
        controller.center = new Vector3(0f, bottom - playerGo.transform.position.y + h * 0.5f, 0f);
        controller.radius = Radius;
    }

    void Shoot(int dir)
    {
        float cd = dir < 0 ? fireL : fireR;
        if (cd > 0f) return;
        float next = 0.2f * FireScale();
        if (dir < 0) fireL = next;
        else fireR = next;
        float my = feetY + 0.52f;
        float speed = 17f;
        float sx;
        float sy;
        float ax, ay;
        if (Aim(dir, my, out ax, out ay))
        {
            float dx = ax - playerX;
            float dy = ay - my;
            float m = Mathf.Sqrt(dx * dx + dy * dy);
            if (m < 0.25f) m = 0.25f;
            sx = dx / m * speed;
            sy = dy / m * speed;
        }
        else
        {
            sx = dir * speed;
            sy = 0f;
        }
        SpawnShot(playerX + dir * 0.42f, my, sx, sy);
        Play(sndShoot, 0.94f + (shotSerial % 5) * 0.02f);
    }

    void Fan()
    {
        float my = feetY + 0.5f;
        const float speed = 15.2f;
        for (int i = 0; i < FanDeg.Length; i++)
        {
            float a = FanDeg[i] * Mathf.Deg2Rad;
            float c = Mathf.Cos(a) * speed;
            float s = Mathf.Sin(a) * speed;
            SpawnShot(playerX, my, c, s);
            SpawnShot(playerX, my, -c, s);
        }
        fireL = Mathf.Max(fireL, 0.12f);
        fireR = Mathf.Max(fireR, 0.12f);
        Play(sndFan, 1f);
    }

    void Pound()
    {
        if (poundCd > 0f) return;
        poundCd = 1.08f;
        const float r = 3.2f;
        float r2 = r * r;
        for (int i = 0; i < NEnemy; i++)
        {
            if (!enemies[i].on || enemies[i].kind == Queen) continue;
            if (enemies[i].y > 2.1f) continue;
            float dx = enemies[i].x - playerX;
            float dy = enemies[i].y - feetY;
            if (dx * dx + dy * dy > r2) continue;
            Hit(i, 2, 0);
        }
        for (int i = 0; i < NSpore; i++)
        {
            if (!spores[i].on) continue;
            float dx = spores[i].x - playerX;
            if (dx * dx > r2) continue;
            BurstSpore(i, true);
        }
        SpawnFx(true, playerX, 0.08f, 0.28f, r, new Color(1f, 0.82f, 0.35f));
        if (vy < 2.6f) vy = 2.6f;
        if (shake < 0.14f) shake = 0.14f;
        Play(sndPound, 1f);
    }

    void TryDash(int dir)
    {
        if (dir == 0) dir = facing;
        if (dir < 0)
        {
            if (dashCdL > 0f) return;
            dashCdL = 0.92f;
        }
        else
        {
            if (dashCdR > 0f) return;
            dashCdR = 0.92f;
        }
        dashDir = dir;
        dashTime = 0.17f;
        dashSerial++;
        if (dashSerial > 1000000) dashSerial = 1;
        facing = dir;
        if (iframes < 0.2f) iframes = 0.2f;
        if (shake < 0.06f) shake = 0.06f;
        Play(sndDash, 1f);
    }

    float FireScale()
    {
        return rapidT > 0f ? 0.58f : 1f;
    }

    bool Aim(float dir, float my, out float ax, out float ay)
    {
        ax = 0f;
        ay = 0f;
        float best = 14.5f * 14.5f;
        bool found = false;
        float tx = 0f, ty = 0f, tvx = 0f, tvy = 0f;
        for (int i = 0; i < NEnemy; i++)
        {
            if (!enemies[i].on) continue;
            Consider(enemies[i].x, enemies[i].y, enemies[i].vx, enemies[i].vy);
        }
        for (int i = 0; i < NSpore; i++)
        {
            if (!spores[i].on) continue;
            Consider(spores[i].x, spores[i].y, spores[i].vx, spores[i].vy);
        }
        if (!found) return false;
        float dist = Mathf.Sqrt(best);
        float lead = dist / 17f * 0.7f;
        ax = tx + tvx * lead;
        ay = ty + tvy * lead;
        return true;

        void Consider(float x, float y, float hvx, float hvy)
        {
            float dx = x - playerX;
            if (dx * dir < 0.35f) return;
            float dy = y - my;
            float d2 = dx * dx + dy * dy;
            if (d2 >= best || d2 < 0.16f) return;
            float ang = Mathf.Atan2(Mathf.Abs(dy), Mathf.Abs(dx)) * Mathf.Rad2Deg;
            if (ang > 74f) return;
            best = d2;
            tx = x;
            ty = y;
            tvx = hvx;
            tvy = hvy;
            found = true;
        }
    }

    void SimEnemies(float dt)
    {
        float diff = Difficulty();
        for (int i = 0; i < NEnemy; i++)
        {
            if (!enemies[i].on) continue;
            if (enemies[i].kind == Queen) SimQueen(i, dt);
            else if (enemies[i].kind == Crawler) SimCrawler(i, dt, diff);
            else if (enemies[i].kind == Wasp) SimWasp(i, dt, diff);
            else if (enemies[i].kind == Diver) SimDiver(i, dt, diff);
            else if (enemies[i].kind == Lobber) SimLobber(i, dt, diff);
            else SimBurrow(i, dt);
        }
        SeparateCrawlers();
        for (int i = 0; i < NEnemy; i++)
        {
            if (enemies[i].on) SyncActor(i, dt);
        }
    }

    void SimCrawler(int i, float dt, float diff)
    {
        float spd = Mathf.Min(4.7f, 2.45f * diff);
        if (enemies[i].hopCd > 0f) enemies[i].hopCd -= dt;
        byte state = enemies[i].state;
        if (state == 0)
        {
            float dir = playerX >= enemies[i].x ? 1f : -1f;
            enemies[i].vx = dir * spd;
            enemies[i].vy = 0f;
            if (enemies[i].hopCd <= 0f && EdgeClose(enemies[i].x, dir))
            {
                enemies[i].state = 1;
                enemies[i].timer = 0.16f;
                enemies[i].vx = 0f;
                enemies[i].flash = 0.16f;
            }
            else
            {
                enemies[i].x += enemies[i].vx * dt;
                enemies[i].y = Surface(enemies[i].x) + 0.44f;
            }
        }
        else if (state == 1)
        {
            enemies[i].timer -= dt;
            enemies[i].y = Surface(enemies[i].x) + 0.44f;
            enemies[i].vx = 0f;
            if (enemies[i].timer <= 0f)
            {
                float dir = playerX >= enemies[i].x ? 1f : -1f;
                enemies[i].state = 2;
                enemies[i].vy = 7f;
                enemies[i].vx = dir * spd;
            }
        }
        else
        {
            enemies[i].vy -= 20f * dt;
            enemies[i].x += enemies[i].vx * dt;
            enemies[i].y += enemies[i].vy * dt;
            float floor = Surface(enemies[i].x) + 0.44f;
            if (enemies[i].vy <= 0f && enemies[i].y <= floor)
            {
                enemies[i].y = floor;
                enemies[i].vy = 0f;
                enemies[i].state = 0;
                enemies[i].hopCd = 0.4f;
            }
        }
        enemies[i].x = Mathf.Clamp(enemies[i].x, -10.6f, 10.6f);
    }

    void SimWasp(int i, float dt, float diff)
    {
        float spd = Mathf.Min(5.8f, 3.3f * diff);
        enemies[i].vx = enemies[i].dir * spd;
        enemies[i].vy = 0f;
        enemies[i].x += enemies[i].vx * dt;
        enemies[i].y = WaspY + Mathf.Sin(runTime * 3.1f + enemies[i].phase) * 0.05f;
        if (enemies[i].x < -12.2f || enemies[i].x > 12.2f) Deactivate(i);
    }

    void SimDiver(int i, float dt, float diff)
    {
        byte state = enemies[i].state;
        if (state == 0)
        {
            float dir = playerX >= enemies[i].x ? 1f : -1f;
            float spd = 4.1f * diff;
            enemies[i].vx = dir * spd;
            enemies[i].x += enemies[i].vx * dt;
            enemies[i].y = 2.62f;
            if (Mathf.Abs(playerX - enemies[i].x) < 0.75f)
            {
                enemies[i].state = 1;
                enemies[i].timer = 0.56f;
                enemies[i].lockX = Mathf.Clamp(playerX, -Arena, Arena);
                enemies[i].flash = 0.56f;
                SpawnFx(true, enemies[i].lockX, 0.06f, 0.72f, 0.85f, new Color(0.95f, 0.32f, 0.42f));
            }
        }
        else if (state == 1)
        {
            enemies[i].y = 2.62f;
            enemies[i].x = Mathf.MoveTowards(enemies[i].x, enemies[i].lockX, 7f * dt);
            enemies[i].vx = 0f;
            enemies[i].timer -= dt;
            if (enemies[i].timer <= 0f)
            {
                enemies[i].state = 2;
                enemies[i].vy = -12.5f;
            }
        }
        else if (state == 2)
        {
            enemies[i].vy = -12.5f;
            enemies[i].y += enemies[i].vy * dt;
            enemies[i].x = enemies[i].lockX;
            enemies[i].vx = 0f;
            if (enemies[i].y <= 0.5f)
            {
                enemies[i].y = 0.5f;
                enemies[i].state = 3;
                enemies[i].timer = 0.36f;
                enemies[i].dir = (sbyte)(playerX >= enemies[i].x ? 1 : -1);
            }
        }
        else
        {
            enemies[i].timer -= dt;
            enemies[i].vx = enemies[i].dir * 2.6f;
            enemies[i].x += enemies[i].vx * dt;
            enemies[i].y = 0.5f;
            if (enemies[i].timer <= 0f) Deactivate(i);
        }
    }

    void SimLobber(int i, float dt, float diff)
    {
        enemies[i].y = 0.55f;
        enemies[i].vx = 0f;
        enemies[i].vy = 0f;
        enemies[i].timer -= dt;
        if (enemies[i].timer < 0.28f) enemies[i].flash = 0.04f;
        if (enemies[i].timer <= 0f)
        {
            LaunchSpore(enemies[i].x, enemies[i].y + 0.3f, playerX, chestY, 0.88f);
            enemies[i].timer = Mathf.Max(1.2f, 2.2f / diff);
        }
    }

    void SimBurrow(int i, float dt)
    {
        enemies[i].vx = 0f;
        enemies[i].vy = 0f;
        enemies[i].timer -= dt;
        if (enemies[i].state == 0)
        {
            enemies[i].y = 0.1f;
            if (enemies[i].timer <= 0f)
            {
                enemies[i].state = 1;
                enemies[i].timer = 0.4f;
            }
        }
        else
        {
            enemies[i].y = 0.5f;
            if (enemies[i].timer <= 0f) Deactivate(i);
        }
    }

    void SimQueen(int i, float dt)
    {
        enemies[i].x = Mathf.Sin(runTime * 0.62f) * 4.3f;
        enemies[i].y = QueenY + Mathf.Sin(runTime * 1.35f) * 0.1f;
        enemies[i].vx = Mathf.Cos(runTime * 0.62f) * 4.3f * 0.62f;
        enemies[i].vy = 0f;
        enemies[i].timer -= dt;
        byte state = enemies[i].state;
        if (state == 0)
        {
            spitCd -= dt;
            if (spitCd <= 0f && spitCount < 3)
            {
                LaunchSpore(enemies[i].x, enemies[i].y - 0.55f, playerX, chestY, 0.95f);
                spitCd = 0.52f;
                spitCount++;
            }
            if (enemies[i].timer <= 0f)
            {
                if (cycle % 3 == 2)
                {
                    TrySpawn(Wasp, (sbyte)(cycle % 2 == 0 ? -1 : 1));
                    enemies[i].timer = 2f;
                    spitCount = 0;
                    spitCd = 0.45f;
                    cycle++;
                }
                else
                {
                    enemies[i].barHigh = (cycle % 2 == 0);
                    enemies[i].state = 1;
                    enemies[i].timer = 0.66f;
                    coach = enemies[i].barHigh ? "High bar. Crouch." : "Low bar. Jump.";
                    coachT = 1.15f;
                    cycle++;
                }
            }
        }
        else if (state == 1)
        {
            enemies[i].flash = 0.08f;
            if (enemies[i].timer <= 0f)
            {
                enemies[i].state = 2;
                enemies[i].timer = 0.24f;
                if (shake < 0.1f) shake = 0.1f;
            }
        }
        else if (state == 2)
        {
            if (enemies[i].timer <= 0f)
            {
                enemies[i].state = 3;
                enemies[i].timer = 0.72f;
            }
        }
        else if (enemies[i].timer <= 0f)
        {
            enemies[i].state = 0;
            enemies[i].timer = 2.15f;
            spitCount = 0;
            spitCd = 0.4f;
        }
        UpdateBar(i);
    }

    void UpdateBar(int i)
    {
        if (barTr == null) return;
        bool show = enemies[i].on && (enemies[i].state == 1 || enemies[i].state == 2);
        if (!barTr.gameObject.activeSelf && show) barTr.gameObject.SetActive(true);
        if (barTr.gameObject.activeSelf && !show) barTr.gameObject.SetActive(false);
        if (!show) return;
        // A thin threshold, not a slab, so the bee and the bugs stay visible.
        float line = enemies[i].barHigh ? 1.16f : 1.18f;
        barTr.position = new Vector3(0f, line, 0.2f);
        barTr.localScale = new Vector3(22.4f, 0.1f, 0.1f);
        bool live = enemies[i].state == 2;
        Color c = enemies[i].barHigh ? new Color(0.95f, 0.72f, 0.22f) : new Color(0.92f, 0.38f, 0.28f);
        if (live && Mathf.Repeat(runTime, 0.1f) < 0.05f) c = Color.white;
        block.SetColor(ColorId, c);
        barRend.SetPropertyBlock(block);
    }

    static void BarSpan(bool high, out float y0, out float y1)
    {
        if (high)
        {
            y0 = 1.16f;
            y1 = 1.98f;
        }
        else
        {
            y0 = 0.02f;
            y1 = 1.18f;
        }
    }

    void SeparateCrawlers()
    {
        for (int i = 0; i < 7; i++)
        {
            if (!enemies[i].on || enemies[i].state != 0) continue;
            for (int j = i + 1; j < 7; j++)
            {
                if (!enemies[j].on || enemies[j].state != 0) continue;
                float d = enemies[i].x - enemies[j].x;
                float a = Mathf.Abs(d);
                if (a < 0.01f || a >= 0.86f) continue;
                float push = (0.86f - a) * 0.5f * Mathf.Sign(d);
                enemies[i].x += push;
                enemies[j].x -= push;
                enemies[i].y = Surface(enemies[i].x) + 0.44f;
                enemies[j].y = Surface(enemies[j].x) + 0.44f;
            }
        }
    }

    void SyncActor(int i, float dt)
    {
        Transform t = enemies[i].tr;
        float x = enemies[i].x;
        float y = enemies[i].y;
        t.position = new Vector3(x, y, 0f);
        if (enemies[i].kind == Burrow)
        {
            if (enemies[i].state == 0)
            {
                float p = 1f + 0.1f * Mathf.Sin(runTime * 22f);
                t.localScale = new Vector3(1.55f * p, 0.055f, 1.55f * p);
            }
            else t.localScale = new Vector3(0.62f, 0.85f, 0.62f);
        }
        if (enemies[i].flash > 0f)
        {
            enemies[i].flash -= dt;
            if (!enemies[i].lit)
            {
                block.SetColor(ColorId, Color.white);
                enemies[i].rend.SetPropertyBlock(block);
                enemies[i].lit = true;
            }
        }
        else if (enemies[i].lit)
        {
            enemies[i].rend.SetPropertyBlock(null);
            enemies[i].lit = false;
        }
    }

    bool EdgeClose(float x, float dir)
    {
        float best = 99f;
        best = NearEdge(x, dir, StumpA, best);
        best = NearEdge(x, dir, StumpB, best);
        if (best > 0.42f) return false;
        float ahead = (playerX - x) * dir;
        return ahead > best;
    }

    static float NearEdge(float x, float dir, float sx, float best)
    {
        if (dir > 0f)
        {
            float edge = sx - StumpHalf;
            if (x < edge)
            {
                float d = edge - x;
                if (d < best) best = d;
            }
        }
        else if (dir < 0f)
        {
            float edge = sx + StumpHalf;
            if (x > edge)
            {
                float d = x - edge;
                if (d < best) best = d;
            }
        }
        return best;
    }

    static float Surface(float x)
    {
        if (Mathf.Abs(x - StumpA) <= StumpHalf) return StumpTop;
        if (Mathf.Abs(x - StumpB) <= StumpHalf) return StumpTop;
        return 0f;
    }

    void SimShots(float dt)
    {
        for (int i = 0; i < NShot; i++)
        {
            if (!shots[i].on) continue;
            shots[i].px = shots[i].x;
            shots[i].py = shots[i].y;
            shots[i].x += shots[i].vx * dt;
            shots[i].y += shots[i].vy * dt;
            shots[i].life -= dt;
            if (shots[i].life <= 0f || shots[i].y < -0.3f || shots[i].y > 8.2f || shots[i].x < -13f || shots[i].x > 13f)
            {
                shots[i].on = false;
                shots[i].tr.gameObject.SetActive(false);
                continue;
            }
            shots[i].tr.position = new Vector3(shots[i].x, shots[i].y, 0f);
        }
    }

    void SimSpores(float dt)
    {
        for (int i = 0; i < NSpore; i++)
        {
            if (!spores[i].on) continue;
            spores[i].vy -= 15.5f * dt;
            spores[i].x += spores[i].vx * dt;
            spores[i].y += spores[i].vy * dt;
            spores[i].life -= dt;
            float bob = 1f + 0.12f * Mathf.Sin(runTime * 16f + i);
            spores[i].tr.localScale = new Vector3(0.42f * bob, 0.42f * bob, 0.42f);
            spores[i].tr.position = new Vector3(spores[i].x, spores[i].y, 0f);
            if (spores[i].life <= 0f || spores[i].y < 0.26f || spores[i].x < -13f || spores[i].x > 13f)
                BurstSpore(i, false);
        }
    }

    void Collide()
    {
        CacheBody();
        for (int s = 0; s < NShot; s++)
        {
            if (!shots[s].on) continue;
            for (int i = 0; i < NEnemy; i++)
            {
                if (!enemies[i].on) continue;
                if (enemies[i].hitBy == shots[s].id) continue;
                if (!ShotHits(s, enemies[i].x, enemies[i].y, RadiusOf(enemies[i].kind))) continue;
                Hit(i, 1, shots[s].id);
                shots[s].on = false;
                shots[s].tr.gameObject.SetActive(false);
                break;
            }
            if (!shots[s].on) continue;
            for (int i = 0; i < NSpore; i++)
            {
                if (!spores[i].on) continue;
                if (!ShotHits(s, spores[i].x, spores[i].y, 0.32f)) continue;
                BurstSpore(i, true);
                shots[s].on = false;
                shots[s].tr.gameObject.SetActive(false);
                break;
            }
        }

        if (iframes > 0f)
        {
            if (dashTime > 0f) DashSting();
        }
        else
        {
            for (int i = 0; i < NEnemy; i++)
            {
                if (!enemies[i].on) continue;
                if (!Threatens(i)) continue;
                float rx = RadiusOf(enemies[i].kind);
                float ry = HalfY(i);
                bool touch = BodyHits(enemies[i].x, enemies[i].y, rx, ry);
                if (!touch && enemies[i].kind == Diver && enemies[i].state == 2)
                {
                    float prevY = enemies[i].y - enemies[i].vy * Time.deltaTime;
                    touch = BodyHits(enemies[i].x, prevY, rx, ry);
                }
                if (!touch) continue;
                float dir = chestX >= enemies[i].x ? 1f : -1f;
                HurtPlayer(dir);
                if (iframes > 0f || over) break;
            }
            if (iframes <= 0f && !over && enemies[17].on && enemies[17].state == 2)
            {
                float y0, y1;
                BarSpan(enemies[17].barHigh, out y0, out y1);
                if (chestY + chestR > y0 && chestY - chestR < y1)
                    HurtPlayer(chestX >= 0f ? -1f : 1f);
            }
            if (iframes <= 0f && !over)
            {
                float reach = chestR + 0.3f;
                float r2 = reach * reach;
                for (int i = 0; i < NSpore; i++)
                {
                    if (!spores[i].on) continue;
                    float dx = spores[i].x - chestX;
                    float dy = spores[i].y - chestY;
                    if (dx * dx + dy * dy > r2) continue;
                    BurstSpore(i, false);
                    HurtPlayer(dx >= 0f ? -1f : 1f);
                    break;
                }
            }
        }
    }

    void DashSting()
    {
        for (int i = 0; i < NEnemy; i++)
        {
            if (!enemies[i].on || enemies[i].lastDash == dashSerial) continue;
            float extra = enemies[i].kind == Queen ? 0.15f : 0.28f;
            if (!BodyHits(enemies[i].x, enemies[i].y, RadiusOf(enemies[i].kind) + extra, HalfY(i) + extra)) continue;
            enemies[i].lastDash = dashSerial;
            Hit(i, 1, 0);
        }
    }

    bool ShotHits(int s, float x, float y, float r)
    {
        float reach = 0.16f + r;
        float r2 = reach * reach;
        float dx = shots[s].x - x;
        float dy = shots[s].y - y;
        if (dx * dx + dy * dy <= r2) return true;
        dx = (shots[s].x + shots[s].px) * 0.5f - x;
        dy = (shots[s].y + shots[s].py) * 0.5f - y;
        return dx * dx + dy * dy <= r2;
    }

    bool BodyHits(float x, float y, float rx, float ry)
    {
        float dx = Mathf.Abs(chestX - x);
        float dy = Mathf.Abs(chestY - y);
        float rx2 = rx + chestR;
        float ry2 = ry + chestR * 0.85f;
        if (dx > rx2 || dy > ry2) return false;
        float nx = dx / rx2;
        float ny = dy / ry2;
        return nx * nx + ny * ny <= 1f;
    }

    bool Threatens(int i)
    {
        byte kind = enemies[i].kind;
        byte state = enemies[i].state;
        if (kind == Diver && (state == 0 || state == 1)) return false;
        if (kind == Crawler && state == 2) return false;
        if (kind == Burrow && state == 0) return false;
        if (kind == Queen) return false;
        return true;
    }

    static float RadiusOf(byte kind)
    {
        switch (kind)
        {
            case Crawler: return 0.48f;
            case Wasp: return 0.4f;
            case Diver: return 0.38f;
            case Lobber: return 0.55f;
            case Burrow: return 0.62f;
            default: return 0.78f;
        }
    }

    float HalfY(int i)
    {
        byte kind = enemies[i].kind;
        if (kind == Wasp) return 0.36f;
        if (kind == Burrow && enemies[i].state == 0) return 0.2f;
        if (kind == Burrow) return 0.48f;
        if (kind == Queen) return 0.7f;
        if (kind == Crawler) return 0.42f;
        return 0.36f;
    }

    void Hit(int i, int dmg, int id)
    {
        if (!enemies[i].on) return;
        if (id != 0 && enemies[i].hitBy == id) return;
        if (id != 0) enemies[i].hitBy = id;
        enemies[i].hp -= dmg;
        enemies[i].flash = 0.07f;
        if (enemies[i].hp <= 0f) Kill(i);
    }

    void Kill(int i)
    {
        if (!enemies[i].on) return;
        float x = enemies[i].x;
        float y = enemies[i].y;
        byte kind = enemies[i].kind;
        Deactivate(i);
        AddScore(Points(kind), x, y);
        SpawnFx(false, x, y, 0.22f, 0.8f, Color.white);
        Play(sndPop, kind == Queen ? 0.7f : 1.05f);
        if (shake < 0.045f) shake = 0.045f;
        if (kind == Queen && barTr != null) barTr.gameObject.SetActive(false);
    }

    void HurtPlayer(float dir)
    {
        if (iframes > 0f || over) return;
        if (dir == 0f) dir = -facing;
        if (shield > 0)
        {
            shield = 0;
            iframes = 0.55f;
            if (shake < 0.1f) shake = 0.1f;
            Play(sndHurt, 1.4f);
            if (shieldRend != null) shieldRend.enabled = false;
            return;
        }
        hearts--;
        iframes = 1.16f;
        stun = 0.13f;
        vx = dir * 7.4f;
        vy = 3.4f;
        hurtFlash = 0.28f;
        combo = 0;
        comboT = 0f;
        if (shake < 0.22f) shake = 0.22f;
        Play(sndHurt, 1f);
        if (hearts <= 0) BeginOver();
    }

    void AddScore(int basePts, float x, float y)
    {
        if (comboT <= 0f) combo = 0;
        combo++;
        if (combo > 9) combo = 9;
        comboT = 2.55f;
        int pts = basePts * combo;
        score += pts;
        PushPopup(x, y + 0.35f, pts);
    }

    static int Points(byte kind)
    {
        switch (kind)
        {
            case Crawler: return 100;
            case Wasp: return 150;
            case Diver: return 200;
            case Lobber: return 250;
            case Burrow: return 180;
            default: return 1500;
        }
    }

    void SimWave(float dt)
    {
        if (rest > 0f)
        {
            rest -= dt;
            if (rest <= 0f) BeginWave(wave + 1);
            return;
        }
        waveTime += dt;
        int guard = 0;
        while (spawnCursor < spawnCount && plans[spawnCursor].at <= waveTime && guard < 4)
        {
            guard++;
            if (!TrySpawn(plans[spawnCursor].kind, plans[spawnCursor].edge))
            {
                plans[spawnCursor].at = waveTime + 0.35f;
                break;
            }
            spawnCursor++;
        }
        if (spawnCursor >= spawnCount && !AnyHostile())
        {
            int bonus = 150 + 25 * wave;
            score += bonus;
            PushPopup(playerX, chestY + 0.5f, bonus);
            banner = "Wave clear";
            bannerT = 2.4f;
            rest = 2.55f;
            Play(sndClear, 1f);
            SpawnReward();
        }
    }

    bool AnyHostile()
    {
        for (int i = 0; i < NEnemy; i++)
        {
            if (enemies[i].on) return true;
        }
        for (int i = 0; i < NSpore; i++)
        {
            if (spores[i].on) return true;
        }
        return false;
    }

    void BeginWave(int w)
    {
        wave = w;
        queenWave = false;
        spawnCount = 0;
        spawnCursor = 0;
        waveTime = 0f;
        rest = 0f;
        BuildPlans(w);
        SortPlans();
        waveText = "Wave " + w.ToString();
        banner = waveText;
        bannerT = 1.6f;
        if (queenWave) SpawnQueen();
    }

    void BuildPlans(int w)
    {
        switch (w)
        {
            case 1:
                Side(Crawler, 4, 1.05f, 1.28f);
                break;
            case 2:
                Side(Crawler, 2, 0.65f, 1.15f);
                Side(Wasp, 2, 2.5f, 1.5f);
                break;
            case 3:
                Side(Wasp, 2, 0.55f, 1.35f);
                Side(Lobber, 1, 1.1f, 0f);
                Side(Crawler, 2, 2.5f, 1.05f);
                break;
            case 4:
                Side(Crawler, 2, 0.5f, 0.95f);
                Side(Diver, 2, 1.55f, 2.15f);
                break;
            case 5:
                Side(Wasp, 2, 0.5f, 1.2f);
                Side(Burrow, 2, 1.7f, 1.75f);
                Side(Crawler, 2, 3.3f, 0.85f);
                break;
            case 6:
                queenWave = true;
                Side(Crawler, 2, 1.5f, 1.7f);
                break;
            case 7:
                Side(Lobber, 2, 0.4f, 0.25f);
                Side(Diver, 2, 1.45f, 2f);
                Side(Crawler, 3, 2.3f, 0.7f);
                break;
            case 8:
                Side(Wasp, 3, 0.4f, 0.8f);
                Side(Burrow, 2, 1.55f, 1.5f);
                Side(Lobber, 1, 2.5f, 0f);
                break;
            default:
                queenWave = w >= 10 && w % 4 == 2;
                Side(Crawler, queenWave ? 2 : 3 + (w % 3), 0.4f, 0.58f);
                Side(Wasp, queenWave ? 1 : 2 + (w % 2), 1.05f, 0.72f);
                if (!queenWave && w % 2 == 0) Side(Diver, 2, 1.7f, 1.85f);
                if (w % 3 == 0) Side(Lobber, 2, 0.45f, 0.3f);
                if (!queenWave && w % 2 == 1) Side(Burrow, 2, 1.9f, 1.45f);
                break;
        }
    }

    void Side(byte kind, int count, float start, float gap)
    {
        for (int i = 0; i < count; i++)
        {
            if (spawnCount >= plans.Length) return;
            plans[spawnCount].kind = kind;
            plans[spawnCount].at = start + i * gap;
            plans[spawnCount].edge = (sbyte)(i % 2 == 0 ? -1 : 1);
            spawnCount++;
        }
    }

    void SortPlans()
    {
        for (int i = 1; i < spawnCount; i++)
        {
            Plan key = plans[i];
            int j = i - 1;
            while (j >= 0 && plans[j].at > key.at)
            {
                plans[j + 1] = plans[j];
                j--;
            }
            plans[j + 1] = key;
        }
    }

    bool TrySpawn(byte kind, sbyte edge)
    {
        int slot = FindFree(kind);
        if (slot < 0) return false;
        enemies[slot].on = true;
        enemies[slot].state = 0;
        enemies[slot].hp = HpFor(kind);
        enemies[slot].timer = 0f;
        enemies[slot].flash = 0f;
        enemies[slot].lit = false;
        enemies[slot].hitBy = 0;
        enemies[slot].lastDash = 0;
        enemies[slot].hopCd = 0f;
        enemies[slot].vx = 0f;
        enemies[slot].vy = 0f;
        enemies[slot].barHigh = false;
        enemies[slot].tr.gameObject.SetActive(true);
        if (enemies[slot].rend != null) enemies[slot].rend.SetPropertyBlock(null);
        if (kind == Crawler)
        {
            enemies[slot].x = edge < 0 ? -10.45f : 10.45f;
            enemies[slot].y = 0.44f;
            enemies[slot].tr.localScale = new Vector3(1.02f, 0.74f, 0.86f);
        }
        else if (kind == Wasp)
        {
            enemies[slot].x = edge < 0 ? -10.6f : 10.6f;
            enemies[slot].y = WaspY;
            enemies[slot].dir = (sbyte)(edge < 0 ? 1 : -1);
            enemies[slot].phase = UnityEngine.Random.Range(0f, 6.2f);
            enemies[slot].tr.localScale = new Vector3(0.78f, 0.46f, 0.6f);
        }
        else if (kind == Diver)
        {
            enemies[slot].x = edge < 0 ? -10.4f : 10.4f;
            enemies[slot].y = 2.62f;
            enemies[slot].tr.localScale = new Vector3(0.7f, 0.52f, 0.62f);
        }
        else if (kind == Lobber)
        {
            enemies[slot].x = edge < 0 ? -9.35f : 9.35f;
            enemies[slot].y = 0.55f;
            enemies[slot].timer = 1.25f;
            enemies[slot].tr.localScale = new Vector3(0.98f, 0.75f, 0.98f);
        }
        else if (kind == Burrow)
        {
            enemies[slot].x = BurrowX();
            enemies[slot].y = 0.1f;
            enemies[slot].state = 0;
            enemies[slot].timer = 0.74f;
            enemies[slot].tr.localScale = new Vector3(1.5f, 0.05f, 1.5f);
        }
        Announce(kind);
        return true;
    }

    float BurrowX()
    {
        CacheBody();
        if (feetY > 0.55f && Surface(playerX) > 0.5f)
        {
            float stump = Mathf.Abs(playerX - StumpA) <= Mathf.Abs(playerX - StumpB) ? StumpA : StumpB;
            float side = playerX >= stump ? 1f : -1f;
            return Mathf.Clamp(stump + side * (StumpHalf + 0.9f), -9.5f, 9.5f);
        }
        return Mathf.Clamp(playerX + UnityEngine.Random.Range(-0.22f, 0.22f), -9.5f, 9.5f);
    }

    void SpawnQueen()
    {
        int i = 17;
        queenNumber++;
        enemies[i].on = true;
        enemies[i].kind = Queen;
        enemies[i].state = 0;
        enemies[i].hp = 22 + (queenNumber - 1) * 8;
        enemies[i].timer = 3.2f;
        enemies[i].x = 0f;
        enemies[i].y = QueenY;
        enemies[i].hitBy = 0;
        enemies[i].lastDash = 0;
        enemies[i].flash = 0f;
        enemies[i].lit = false;
        spitCount = 0;
        spitCd = 2.4f;
        cycle = 0;
        enemies[i].tr.gameObject.SetActive(true);
        enemies[i].tr.localScale = new Vector3(1.45f, 1.2f, 1.3f);
        if (enemies[i].crown != null) enemies[i].crown.gameObject.SetActive(true);
        if (enemies[i].rend != null) enemies[i].rend.SetPropertyBlock(null);
        Announce(Queen);
    }

    int HpFor(byte kind)
    {
        if (kind == Crawler) return wave >= 8 ? 2 : 1;
        if (kind == Lobber) return 3;
        return 1;
    }

    int FindFree(byte kind)
    {
        int a = RangeStart(kind);
        int b = RangeEnd(kind);
        for (int i = a; i < b; i++)
        {
            if (!enemies[i].on) return i;
        }
        return -1;
    }

    static int RangeStart(byte kind)
    {
        switch (kind)
        {
            case Crawler: return 0;
            case Wasp: return 7;
            case Diver: return 11;
            case Lobber: return 13;
            case Burrow: return 15;
            default: return 17;
        }
    }

    static int RangeEnd(byte kind)
    {
        switch (kind)
        {
            case Crawler: return 7;
            case Wasp: return 11;
            case Diver: return 13;
            case Lobber: return 15;
            case Burrow: return 17;
            default: return 18;
        }
    }

    void Deactivate(int i)
    {
        enemies[i].on = false;
        if (enemies[i].tr != null) enemies[i].tr.gameObject.SetActive(false);
        if (enemies[i].crown != null) enemies[i].crown.gameObject.SetActive(false);
    }

    void Announce(byte kind)
    {
        int bit = 1 << kind;
        if ((seen & bit) != 0) return;
        seen |= bit;
        coach = Tip(kind);
        coachT = 4.3f;
    }

    static string Tip(byte kind)
    {
        switch (kind)
        {
            case Crawler: return "Beetles run low. Jump them, or shoot.";
            case Wasp: return "Wasps sit at your chest. Crouch on the ground and they pass.";
            case Diver: return "Pink wasps mark a ring, then dive. Step off it.";
            case Lobber: return "Lobbers pitch spores. Shoot the glob, or the bug.";
            case Burrow: return "Moles mark a circle. Leave it before they pop. A shot cancels them.";
            default: return "Jump the low bar. Crouch the high bar. Keep shooting the queen.";
        }
    }

    float Difficulty()
    {
        float d = 1f + (wave - 1) * 0.055f;
        if (d > 1.7f) d = 1.7f;
        return d;
    }

    void LaunchSpore(float x, float y, float tx, float ty, float time)
    {
        int i = -1;
        for (int s = 0; s < NSpore; s++)
        {
            if (!spores[s].on)
            {
                i = s;
                break;
            }
        }
        if (i < 0) return;
        float g = 15.5f;
        spores[i].on = true;
        spores[i].x = x;
        spores[i].y = y;
        spores[i].vx = (tx - x) / time;
        spores[i].vy = (ty - y + 0.5f * g * time * time) / time;
        spores[i].life = 2.4f;
        spores[i].tr.gameObject.SetActive(true);
        spores[i].tr.position = new Vector3(x, y, 0f);
    }

    void BurstSpore(int i, bool scored)
    {
        if (!spores[i].on) return;
        float x = spores[i].x;
        float y = spores[i].y;
        spores[i].on = false;
        spores[i].tr.gameObject.SetActive(false);
        SpawnFx(false, x, y, 0.16f, 0.45f, new Color(0.8f, 1f, 0.45f));
        if (scored) AddScore(40, x, y);
    }

    void SpawnShot(float x, float y, float svx, float svy)
    {
        int i = -1;
        for (int s = 0; s < NShot; s++)
        {
            if (!shots[s].on)
            {
                i = s;
                break;
            }
        }
        if (i < 0) return;
        shotSerial++;
        if (shotSerial > 1000000) shotSerial = 1;
        shots[i].on = true;
        shots[i].x = x;
        shots[i].y = y;
        shots[i].px = x;
        shots[i].py = y;
        shots[i].vx = svx;
        shots[i].vy = svy;
        shots[i].life = 1.05f;
        shots[i].id = shotSerial;
        shots[i].tr.gameObject.SetActive(true);
        shots[i].tr.position = new Vector3(x, y, 0f);
    }

    void SpawnFx(bool ring, float x, float y, float life, float radius, Color color)
    {
        int a = ring ? 10 : 0;
        int b = ring ? NFx : 10;
        int i = -1;
        for (int f = a; f < b; f++)
        {
            if (!fx[f].on)
            {
                i = f;
                break;
            }
        }
        if (i < 0) return;
        fx[i].on = true;
        fx[i].x = x;
        fx[i].y = y;
        fx[i].life = life;
        fx[i].max = life;
        fx[i].radius = radius;
        fx[i].kind = ring ? (byte)1 : (byte)0;
        fx[i].tr.gameObject.SetActive(true);
        fx[i].tr.position = new Vector3(x, y, 0f);
        block.SetColor(ColorId, color);
        fx[i].rend.SetPropertyBlock(block);
    }

    void SimFx(float dt)
    {
        for (int i = 0; i < NFx; i++)
        {
            if (!fx[i].on) continue;
            fx[i].life -= dt;
            float u = 1f - Mathf.Clamp01(fx[i].life / fx[i].max);
            if (fx[i].kind == 1)
            {
                float s = Mathf.Lerp(0.2f, fx[i].radius * 2f, u);
                fx[i].tr.localScale = new Vector3(s, 0.045f, s);
                fx[i].tr.position = new Vector3(fx[i].x, fx[i].y, 0f);
            }
            else
            {
                float s = Mathf.Lerp(0.15f, fx[i].radius, u);
                fx[i].tr.localScale = new Vector3(s, s, s);
                fx[i].tr.position = new Vector3(fx[i].x, fx[i].y + u * 0.3f, 0f);
            }
            if (fx[i].life <= 0f)
            {
                fx[i].on = false;
                fx[i].tr.gameObject.SetActive(false);
            }
        }
    }

    void SpawnReward()
    {
        byte kind = hearts < 3 ? Heart : (shield == 0 ? ShieldPick : Rapid);
        float x = playerX > 0.4f ? StumpA : StumpB;
        pickupKind = kind;
        pickupX = x;
        pickupBase = StumpTop + 0.9f;
        pickupY = pickupBase;
        pickupOn = true;
        pickupTr.gameObject.SetActive(true);
        Material mat = kind == Heart ? matHeart : (kind == ShieldPick ? matShield : matRapid);
        pickupRend.sharedMaterial = mat;
        pickupRend.SetPropertyBlock(null);
    }

    void SimPickup(float dt)
    {
        if (!pickupOn) return;
        float dx = chestX - pickupX;
        float dy = chestY - pickupY;
        float d2 = dx * dx + dy * dy;
        if (d2 < 4.2f * 4.2f && d2 > 0.0004f)
        {
            float d = Mathf.Sqrt(d2);
            float step = 7.5f * dt;
            if (step > d) step = d;
            pickupX += dx / d * step;
            pickupY += dy / d * step;
        }
        else pickupY = pickupBase + Mathf.Sin(runTime * 3f) * 0.1f;
        pickupTr.position = new Vector3(pickupX, pickupY, 0f);
        pickupTr.Rotate(0f, 90f * dt, 0f, Space.World);
        if (d2 <= 0.75f * 0.75f) Collect();
    }

    void Collect()
    {
        if (!pickupOn) return;
        pickupOn = false;
        pickupTr.gameObject.SetActive(false);
        if (pickupKind == Heart)
        {
            if (hearts < 3) hearts++;
        }
        else if (pickupKind == ShieldPick) shield = 1;
        else rapidT = 8f;
        score += 50;
        PushPopup(pickupX, pickupY, 50);
        Play(sndPick, 1f);
        if (shieldRend != null) shieldRend.enabled = shield > 0;
    }

    void PushPopup(float x, float y, int pts)
    {
        int slot = 0;
        float oldest = 999f;
        for (int i = 0; i < NPop; i++)
        {
            if (pops[i].life <= 0f)
            {
                slot = i;
                oldest = -1f;
                break;
            }
            if (pops[i].life < oldest)
            {
                oldest = pops[i].life;
                slot = i;
            }
        }
        pops[slot].x = x;
        pops[slot].y = y;
        pops[slot].life = 0.7f;
        pops[slot].text = pts.ToString();
    }

    void SimPops(float dt)
    {
        for (int i = 0; i < NPop; i++)
        {
            if (pops[i].life <= 0f) continue;
            pops[i].life -= dt;
            pops[i].y += dt * 0.7f;
        }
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

    void SyncBee()
    {
        if (visual == null) return;
        float tuck = 1f - (1f - crouch) * (1f - crouch);
        float hScale = controller.height / StandH;
        float sy = Mathf.Lerp(1f, 0.92f, tuck);
        float sx = 1f + (1f - sy) * 0.25f;
        if (dashTime > 0f)
        {
            sx += 0.32f;
            sy *= 0.82f;
        }
        if (landSquash > 0f)
        {
            float k = landSquash / 0.12f;
            sy *= Mathf.Lerp(1f, 0.8f, k);
            sx *= Mathf.Lerp(1f, 1.1f, k);
        }
        float fit = Radius / 0.5f;
        visual.localPosition = controller.center;
        visual.localScale = new Vector3(fit * sx, hScale * sy, fit);
        visual.localRotation = facing > 0 ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
        float flap = Mathf.Sin(Time.time * (coyote > 0f ? 13f : 22f)) * 26f;
        if (wingL != null) wingL.localRotation = Quaternion.Euler(0f, 0f, 32f + flap);
        if (wingR != null) wingR.localRotation = Quaternion.Euler(0f, 0f, -32f - flap);
        bool show = iframes <= 0f || Mathf.Repeat(Time.time, 0.12f) > 0.05f;
        if (beeRends != null)
        {
            for (int i = 0; i < beeRends.Length; i++)
            {
                if (beeRends[i] != null && beeRends[i] != shieldRend) beeRends[i].enabled = show;
            }
        }
        if (shieldRend != null) shieldRend.enabled = shield > 0 && show;
        if (hurtFlash > 0.12f && beeRends != null)
        {
            block.SetColor(ColorId, Color.white);
            for (int i = 0; i < beeRends.Length; i++)
            {
                if (beeRends[i] != null && beeRends[i].enabled) beeRends[i].SetPropertyBlock(block);
            }
            beeLit = true;
        }
        else if (beeLit && hurtFlash <= 0f && beeRends != null)
        {
            for (int i = 0; i < beeRends.Length; i++)
            {
                if (beeRends[i] != null) beeRends[i].SetPropertyBlock(null);
            }
            beeLit = false;
        }
        if (blob != null) blob.gameObject.SetActive(show);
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

    void Teleport(float x, float y)
    {
        controller.enabled = false;
        playerGo.transform.position = new Vector3(x, y, 0f);
        controller.enabled = true;
        playerX = x;
        feetY = 0f;
    }

    void BuildMaterials()
    {
        matCrawler = MakeMat(new Color(0.78f, 0.33f, 0.22f));
        matWasp = MakeMat(new Color(0.46f, 0.28f, 0.7f));
        matDiver = MakeMat(new Color(0.9f, 0.28f, 0.42f));
        matLobber = MakeMat(new Color(0.2f, 0.46f, 0.34f));
        matBurrow = MakeMat(new Color(0.93f, 0.55f, 0.16f));
        matQueen = MakeMat(new Color(0.14f, 0.1f, 0.24f));
        matShot = MakeMat(new Color(1f, 0.84f, 0.32f));
        matSpore = MakeMat(new Color(0.76f, 0.95f, 0.32f));
        matBee = MakeMat(new Color(0.95f, 0.72f, 0.16f));
        matBeeDark = MakeMat(new Color(0.12f, 0.1f, 0.09f));
        matWing = MakeMat(new Color(0.96f, 0.94f, 0.88f));
        matShield = MakeMat(new Color(0.55f, 0.78f, 1f));
        matHeart = MakeMat(new Color(1f, 0.34f, 0.48f));
        matRapid = MakeMat(new Color(0.36f, 0.9f, 0.5f));
        matBlob = MakeMat(new Color(0.08f, 0.12f, 0.07f));
    }

    Material MakeMat(Color color)
    {
        var mat = new Material(shader);
        mat.color = color;
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.14f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        if (keptCount < kept.Length) kept[keptCount++] = mat;
        return mat;
    }

    void BuildStage()
    {
        var floor = GameObject.Find("Floor");
        if (floor != null) floor.SetActive(false);

        var level = new GameObject("Level").transform;
        level.SetParent(transform, false);
        var decor = new GameObject("Decor").transform;
        decor.SetParent(transform, false);

        var groundMat = MakeMat(new Color(0.27f, 0.46f, 0.26f));
        var soil = MakeMat(new Color(0.4f, 0.28f, 0.16f));
        var stumpMat = MakeMat(new Color(0.52f, 0.34f, 0.18f));
        var hedgeMat = MakeMat(new Color(0.1f, 0.32f, 0.16f));
        var flowerA = MakeMat(new Color(0.98f, 0.45f, 0.58f));
        var flowerB = MakeMat(new Color(0.98f, 0.82f, 0.28f));
        var flowerC = MakeMat(new Color(0.96f, 0.95f, 0.9f));
        var cloud = MakeMat(new Color(0.93f, 0.96f, 0.95f));

        Box(level, "Ground", groundMat, new Vector3(0f, -0.55f, 0.2f), new Vector3(28f, 1.1f, 7f), true);
        Box(level, "Lip", soil, new Vector3(0f, -0.2f, -1.7f), new Vector3(28f, 0.35f, 1.1f), true);
        Box(level, "WallL", groundMat, new Vector3(-Arena - 0.4f, 1.6f, 0f), new Vector3(0.7f, 4f, 2.2f), true);
        Box(level, "WallR", groundMat, new Vector3(Arena + 0.4f, 1.6f, 0f), new Vector3(0.7f, 4f, 2.2f), true);
        var railL = Box(level, "RailL", hedgeMat, new Vector3(0f, 1.5f, 0.72f), new Vector3(24f, 3.2f, 0.45f), true);
        var railR = Box(level, "RailR", hedgeMat, new Vector3(0f, 1.5f, -0.72f), new Vector3(24f, 3.2f, 0.45f), true);
        railL.GetComponent<Renderer>().enabled = false;
        railR.GetComponent<Renderer>().enabled = false;
        // Bottom of each stump sinks into the ground so the capsule does not snag the seam.
        Box(level, "StumpL", stumpMat, new Vector3(StumpA, 0.4f, 0f), new Vector3(StumpHalf * 2f, 1.2f, 1.5f), true);
        Box(level, "StumpR", stumpMat, new Vector3(StumpB, 0.4f, 0f), new Vector3(StumpHalf * 2f, 1.2f, 1.5f), true);

        Box(decor, "Hedge", hedgeMat, new Vector3(0f, 1.15f, 2.7f), new Vector3(26f, 2.3f, 0.7f), false);
        Material[] flowers = { flowerA, flowerB, flowerC, flowerA, flowerB };
        for (int i = 0; i < 14; i++)
        {
            float x = -10.2f + i * 1.55f;
            var bloom = Prim(PrimitiveType.Sphere, flowers[i % flowers.Length], decor, false);
            bloom.transform.localPosition = new Vector3(x, 0.42f, 1.75f);
            bloom.transform.localScale = new Vector3(0.34f, 0.34f, 0.34f);
            var stem = Prim(PrimitiveType.Cube, hedgeMat, decor, false);
            stem.transform.localPosition = new Vector3(x, 0.18f, 1.75f);
            stem.transform.localScale = new Vector3(0.06f, 0.36f, 0.06f);
        }
        for (int i = 0; i < 4; i++)
        {
            var puff = Prim(PrimitiveType.Sphere, cloud, decor, false);
            puff.transform.localPosition = new Vector3(-8f + i * 5.2f, 6.3f + (i % 2) * 0.35f, 2.2f);
            puff.transform.localScale = new Vector3(1.8f, 0.7f, 1.1f);
        }

        var bar = Prim(PrimitiveType.Cube, matShot, transform, false);
        bar.name = "QueenBar";
        bar.SetActive(false);
        barTr = bar.transform;
        barRend = bar.GetComponent<Renderer>();

        var blobGo = Prim(PrimitiveType.Cylinder, matBlob, transform, false);
        blobGo.name = "Shadow";
        blob = blobGo.transform;

        try
        {
            StaticBatchingUtility.Combine(decor.gameObject);
        }
        catch (System.Exception)
        {
            // The garden still draws if batching is unavailable. Gameplay does not depend on it.
        }
    }

    GameObject Box(Transform parent, string name, Material mat, Vector3 pos, Vector3 scale, bool solid)
    {
        var go = Prim(PrimitiveType.Cube, mat, parent, solid);
        go.name = name;
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        return go;
    }

    void BuildActors()
    {
        enemies = new Actor[NEnemy];
        shots = new Shot[NShot];
        spores = new Spore[NSpore];
        fx = new Fx[NFx];
        pops = new Popup[NPop];
        plans = new Plan[48];
        var root = new GameObject("Pools").transform;
        root.SetParent(transform, false);

        for (int i = 0; i < NEnemy; i++)
        {
            byte kind = KindOfSlot(i);
            PrimitiveType shape = kind == Burrow ? PrimitiveType.Cylinder : PrimitiveType.Sphere;
            Material mat = MatOf(kind);
            var go = Prim(shape, mat, root, false);
            go.name = NameOf(kind);
            go.SetActive(false);
            enemies[i].tr = go.transform;
            enemies[i].rend = go.GetComponent<Renderer>();
            enemies[i].kind = kind;
            if (kind == Wasp)
            {
                var wing = Prim(PrimitiveType.Cube, matWing, go.transform, false);
                wing.transform.localPosition = new Vector3(0f, 0.05f, -0.25f);
                wing.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);
                wing.transform.localScale = new Vector3(1.15f, 0.12f, 0.42f);
            }
            if (kind == Queen)
            {
                var crown = Prim(PrimitiveType.Cube, matShot, go.transform, false);
                crown.transform.localPosition = new Vector3(0f, 0.62f, 0f);
                crown.transform.localScale = new Vector3(0.55f, 0.16f, 0.55f);
                enemies[i].crown = crown.transform;
                crown.SetActive(false);
            }
        }
        for (int i = 0; i < NShot; i++)
        {
            var go = Prim(PrimitiveType.Sphere, matShot, root, false);
            go.name = "Shot";
            go.transform.localScale = new Vector3(0.22f, 0.22f, 0.22f);
            go.SetActive(false);
            shots[i].tr = go.transform;
        }
        for (int i = 0; i < NSpore; i++)
        {
            var go = Prim(PrimitiveType.Sphere, matSpore, root, false);
            go.name = "Spore";
            go.transform.localScale = new Vector3(0.42f, 0.42f, 0.42f);
            go.SetActive(false);
            spores[i].tr = go.transform;
        }
        for (int i = 0; i < NFx; i++)
        {
            bool ring = i >= 10;
            var go = Prim(ring ? PrimitiveType.Cylinder : PrimitiveType.Sphere, matShot, root, false);
            go.name = ring ? "Ring" : "Pop";
            go.SetActive(false);
            fx[i].tr = go.transform;
            fx[i].rend = go.GetComponent<Renderer>();
            fx[i].kind = ring ? (byte)1 : (byte)0;
        }
        var pick = Prim(PrimitiveType.Sphere, matHeart, root, false);
        pick.name = "Pickup";
        pick.transform.localScale = new Vector3(0.42f, 0.42f, 0.42f);
        pick.SetActive(false);
        pickupTr = pick.transform;
        pickupRend = pick.GetComponent<Renderer>();
    }

    static byte KindOfSlot(int i)
    {
        if (i < 7) return Crawler;
        if (i < 11) return Wasp;
        if (i < 13) return Diver;
        if (i < 15) return Lobber;
        if (i < 17) return Burrow;
        return Queen;
    }

    Material MatOf(byte kind)
    {
        switch (kind)
        {
            case Crawler: return matCrawler;
            case Wasp: return matWasp;
            case Diver: return matDiver;
            case Lobber: return matLobber;
            case Burrow: return matBurrow;
            default: return matQueen;
        }
    }

    static string NameOf(byte kind)
    {
        switch (kind)
        {
            case Crawler: return "Beetle";
            case Wasp: return "Wasp";
            case Diver: return "Diver";
            case Lobber: return "Lobber";
            case Burrow: return "Mole";
            default: return "Queen";
        }
    }

    void BuildBee()
    {
        var meshRend = playerGo.GetComponent<MeshRenderer>();
        if (meshRend != null) meshRend.enabled = false;
        controller.stepOffset = 0.2f;
        controller.slopeLimit = 55f;
        controller.skinWidth = 0.06f;
        controller.minMoveDistance = 0f;
        controller.height = StandH;
        controller.radius = Radius;
        controller.center = Vector3.zero;

        visual = new GameObject("Bee").transform;
        visual.SetParent(playerGo.transform, false);
        var body = Prim(PrimitiveType.Capsule, matBee, visual, false);
        body.name = "Body";
        body.transform.localScale = Vector3.one;
        var stripe = Prim(PrimitiveType.Cube, matBeeDark, visual, false);
        stripe.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        stripe.transform.localScale = new Vector3(1.05f, 0.14f, 1.05f);
        var wingLeft = Prim(PrimitiveType.Cube, matWing, visual, false);
        wingLeft.transform.localPosition = new Vector3(-0.18f, 0.32f, -0.12f);
        wingLeft.transform.localScale = new Vector3(0.1f, 0.62f, 0.32f);
        wingL = wingLeft.transform;
        var wingRight = Prim(PrimitiveType.Cube, matWing, visual, false);
        wingRight.transform.localPosition = new Vector3(0.18f, 0.32f, -0.12f);
        wingRight.transform.localScale = new Vector3(0.1f, 0.62f, 0.32f);
        wingR = wingRight.transform;
        var stinger = Prim(PrimitiveType.Cube, matBeeDark, visual, false);
        stinger.transform.localPosition = new Vector3(0.62f, -0.12f, 0f);
        stinger.transform.localScale = new Vector3(0.38f, 0.1f, 0.1f);
        var shield = Prim(PrimitiveType.Sphere, matShield, visual, false);
        shield.transform.localScale = new Vector3(1.7f, 1.7f, 1.7f);
        shieldRend = shield.GetComponent<Renderer>();
        shieldRend.enabled = false;

        var rends = visual.GetComponentsInChildren<Renderer>(true);
        beeRends = rends;
    }

    void BuildAudio()
    {
        sndShoot = Tone(680f, 0.055f, 0.25f, 0.08f);
        sndFan = Tone(420f, 0.09f, 0.35f, 0.04f);
        sndJump = Tone(540f, 0.08f, -0.45f, 0f);
        sndDash = Tone(160f, 0.11f, 0.4f, 0.45f);
        sndPound = Tone(90f, 0.16f, 0.25f, 0.35f);
        sndHurt = Tone(130f, 0.14f, 0.15f, 0.5f);
        sndPop = Tone(860f, 0.06f, 0.4f, 0.05f);
        sndPick = Tone(720f, 0.12f, -0.4f, 0f);
        sndClear = Tone(520f, 0.18f, -0.3f, 0f);
        voices = new AudioSource[4];
        for (int i = 0; i < voices.Length; i++)
        {
            voices[i] = gameObject.AddComponent<AudioSource>();
            voices[i].playOnAwake = false;
            voices[i].spatialBlend = 0f;
            voices[i].volume = 0.42f;
        }
    }

    AudioClip Tone(float freq, float dur, float slide, float noise)
    {
        const int rate = 22050;
        int n = Mathf.CeilToInt(rate * dur);
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float k = t / dur;
            float f = freq * (1f + slide * k);
            float env = (1f - k) * (1f - k);
            float tone = Mathf.Sin(2f * Mathf.PI * f * t);
            float nz = 0f;
            if (noise > 0f)
            {
                float h = Mathf.Sin(i * 12.9898f) * 43758.55f;
                h -= Mathf.Floor(h);
                nz = (h * 2f - 1f) * noise;
            }
            data[i] = (tone * (1f - noise * 0.65f) + nz) * env * 0.45f;
        }
        var clip = AudioClip.Create("orchard", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    void Play(AudioClip clip, float pitch)
    {
        if (clip == null || voices == null) return;
        var src = voices[voice];
        voice++;
        if (voice >= voices.Length) voice = 0;
        src.pitch = pitch;
        src.PlayOneShot(clip, 0.55f);
    }

    void DressCamera()
    {
        cam = Camera.main;
        if (cam == null) return;
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.5f, 0.74f, 0.72f);
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 80f;
        var light = FindObjectOfType<Light>();
        if (light != null)
        {
            light.color = new Color(1f, 0.93f, 0.8f);
            light.intensity = 1.15f;
            light.shadows = LightShadows.None;
        }
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.62f, 0.64f, 0.58f);
        RenderSettings.skybox = null;
        RenderSettings.fog = false;
    }

    GameObject Prim(PrimitiveType type, Material mat, Transform parent, bool solid)
    {
        var go = GameObject.CreatePrimitive(type);
        go.transform.SetParent(parent, false);
        var col = go.GetComponent<Collider>();
        if (!solid && col != null)
        {
            col.enabled = false;
            Destroy(col);
        }
        var rend = go.GetComponent<Renderer>();
        rend.sharedMaterial = mat;
        rend.shadowCastingMode = ShadowCastingMode.Off;
        rend.receiveShadows = false;
        rend.lightProbeUsage = LightProbeUsage.Off;
        rend.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return go;
    }

    void OnGUI()
    {
        if (!built) return;
        EnsureStyles();
        float sw = Screen.width;
        float sh = Screen.height;

        if (hurtFlash > 0f)
        {
            RectFill(new Rect(0f, 0f, sw, sh), new Color(0.7f, 0.08f, 0.05f, Mathf.Clamp01(hurtFlash) * 0.35f));
        }

        RectFill(new Rect(0f, 0f, sw, 74f), new Color(0.08f, 0.1f, 0.09f, 0.78f));
        float hx = 18f;
        for (int i = 0; i < 3; i++)
        {
            var r = new Rect(hx, 18f, 26f, 22f);
            RectFill(r, i < hearts ? new Color(0.92f, 0.28f, 0.34f, 1f) : new Color(1f, 1f, 1f, 0.18f));
            hx += 34f;
        }
        if (shield > 0) RectFill(new Rect(hx + 4f, 18f, 26f, 22f), new Color(0.45f, 0.72f, 1f, 1f));

        GUI.Label(new Rect(0f, 8f, sw, 32f), scoreText, scoreStyle);
        if (combo > 1) GUI.Label(new Rect(0f, 36f, sw, 24f), comboText, scoreStyle);
        GUI.Label(new Rect(sw - 220f, 12f, 200f, 26f), waveText, bodyStyle);
        GUI.Label(new Rect(sw - 220f, 38f, 200f, 22f), bestText, smallStyle);

        float cx = sw * 0.5f;
        RectFill(new Rect(cx - 150f, 84f, 300f, 10f), new Color(1f, 1f, 1f, 0.16f));
        float marker = cx + Mathf.Clamp(lean, -1f, 1f) * 142f;
        Color leanCol = rapidT > 0f ? new Color(0.45f, 0.95f, 0.55f, 1f) : new Color(0.98f, 0.78f, 0.28f, 1f);
        RectFill(new Rect(marker - 5f, 80f, 10f, 18f), leanCol);
        RectFill(new Rect(cx + 164f, 78f, 10f, 40f), new Color(1f, 1f, 1f, 0.16f));
        float tuckH = Mathf.Clamp01(crouch) * 40f;
        RectFill(new Rect(cx + 164f, 118f - tuckH, 10f, tuckH), new Color(0.55f, 0.85f, 0.45f, 1f));

        DrawLamp(cx - 230f, 80f, rawLeft, "L");
        DrawLamp(cx - 198f, 80f, rawRight, "R");
        DrawLamp(cx - 230f, 108f, rawOutL, "L");
        DrawLamp(cx - 198f, 108f, rawOutR, "R");
        if (grabbing) GUI.Label(new Rect(cx - 268f, 96f, 40f, 18f), "GRAB", smallStyle);

        float dashReadyL = 1f - Mathf.Clamp01(dashCdL / 0.92f);
        float dashReadyR = 1f - Mathf.Clamp01(dashCdR / 0.92f);
        RectFill(new Rect(cx - 150f, 100f, 64f, 5f), new Color(1f, 1f, 1f, 0.15f));
        RectFill(new Rect(cx - 150f, 100f, 64f * dashReadyL, 5f), new Color(0.95f, 0.85f, 0.45f, 1f));
        RectFill(new Rect(cx + 86f, 100f, 64f, 5f), new Color(1f, 1f, 1f, 0.15f));
        RectFill(new Rect(cx + 86f, 100f, 64f * dashReadyR, 5f), new Color(0.95f, 0.85f, 0.45f, 1f));

        float textY = 128f;
        if (coachT > 0f && !string.IsNullOrEmpty(coach))
        {
            GUI.Label(new Rect(80f, textY, sw - 160f, 44f), coach, bodyStyle);
            textY += 40f;
        }
        if (!poseReady)
            GUI.Label(new Rect(70f, textY, sw - 140f, 40f), KeyboardLine, smallStyle);
        else if (runTime < 10f)
            GUI.Label(new Rect(70f, textY, sw - 140f, 40f), ControlsLine, smallStyle);

        if (enemies != null && enemies.Length > 17 && enemies[17].on)
        {
            float frac = enemies[17].hp / (22f + (queenNumber - 1) * 8f);
            if (frac < 0f) frac = 0f;
            if (frac > 1f) frac = 1f;
            float bw = 280f;
            float by = textY + 36f;
            RectFill(new Rect(cx - bw * 0.5f, by, bw, 12f), new Color(0f, 0f, 0f, 0.45f));
            RectFill(new Rect(cx - bw * 0.5f, by, bw * frac, 12f), new Color(0.95f, 0.72f, 0.22f, 1f));
            GUI.Label(new Rect(cx - 40f, by + 12f, 80f, 18f), "QUEEN", smallStyle);
        }

        if (bannerT > 0f)
            GUI.Label(new Rect(0f, sh * 0.2f, sw, 48f), banner, bannerStyle);

        if (cam != null)
        {
            for (int i = 0; i < NPop; i++)
            {
                if (pops[i].life <= 0f || string.IsNullOrEmpty(pops[i].text)) continue;
                Vector3 sp = cam.WorldToScreenPoint(new Vector3(pops[i].x, pops[i].y, 0f));
                if (sp.z < 0f) continue;
                var prev = GUI.color;
                float a = Mathf.Clamp01(pops[i].life / 0.25f);
                GUI.color = new Color(1f, 0.92f, 0.45f, a);
                GUI.Label(new Rect(sp.x - 36f, sh - sp.y - 14f, 72f, 24f), pops[i].text, popupStyle);
                GUI.color = prev;
            }
        }

        if (over)
        {
            RectFill(new Rect(sw * 0.5f - 210f, sh * 0.5f - 120f, 420f, 240f), new Color(0.07f, 0.08f, 0.07f, 0.9f));
            GUI.Label(new Rect(0f, sh * 0.5f - 108f, sw, 36f), "The orchard fell", overStyle);
            GUI.Label(new Rect(0f, sh * 0.5f - 60f, sw, 28f), overLine, bodyStyle);
            GUI.Label(new Rect(0f, sh * 0.5f - 32f, sw, 24f), bestText + "    " + waveText, smallStyle);
            GUI.Label(new Rect(40f, sh * 0.5f + 12f, sw - 80f, 48f), "Jump, or raise both hands, to try again.", bodyStyle);
        }
    }

    void DrawLamp(float x, float y, bool on, string label)
    {
        RectFill(new Rect(x, y, 26f, 22f), on ? new Color(0.98f, 0.78f, 0.28f, 1f) : new Color(1f, 1f, 1f, 0.14f));
        var prev = GUI.color;
        GUI.color = on ? new Color(0.15f, 0.1f, 0.05f, 1f) : new Color(1f, 1f, 1f, 0.7f);
        GUI.Label(new Rect(x, y, 26f, 22f), label, smallStyle);
        GUI.color = prev;
    }

    void RectFill(Rect rect, Color color)
    {
        var prev = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, pixel);
        GUI.color = prev;
    }

    void EnsureStyles()
    {
        if (pixel == null)
        {
            pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            pixel.SetPixel(0, 0, Color.white);
            pixel.Apply();
            pixel.hideFlags = HideFlags.HideAndDontSave;
        }
        if (stylesReady) return;
        scoreStyle = MakeStyle(26, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.98f, 0.94f, 0.86f));
        bodyStyle = MakeStyle(16, FontStyle.Normal, TextAnchor.MiddleCenter, new Color(0.96f, 0.94f, 0.88f));
        smallStyle = MakeStyle(13, FontStyle.Normal, TextAnchor.MiddleCenter, new Color(0.9f, 0.86f, 0.76f));
        bannerStyle = MakeStyle(32, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.99f, 0.95f, 0.86f));
        overStyle = MakeStyle(28, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.98f, 0.86f, 0.45f));
        popupStyle = MakeStyle(16, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
        stylesReady = true;
    }

    static GUIStyle MakeStyle(int size, FontStyle weight, TextAnchor anchor, Color color)
    {
        var style = new GUIStyle(GUI.skin.label);
        style.fontSize = size;
        style.fontStyle = weight;
        style.alignment = anchor;
        style.wordWrap = true;
        style.normal.textColor = color;
        return style;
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

    static void DestroyClip(AudioClip clip)
    {
        if (clip != null) Destroy(clip);
    }
}
