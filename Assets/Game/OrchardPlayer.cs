using BeeMoving.Gestures;
using BeeMoving.Unity;
using UnityEngine;
using UnityEngine.Rendering;

// Bee movement from Body. Lean, crouch, jump, and the bee mesh live here.
public partial class OrchardGuard
{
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

    void Teleport(float x, float y)
    {
        controller.enabled = false;
        playerGo.transform.position = new Vector3(x, y, 0f);
        controller.enabled = true;
        playerX = x;
        feetY = 0f;
    }

}
