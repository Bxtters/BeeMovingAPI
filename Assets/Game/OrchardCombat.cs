using BeeMoving.Gestures;
using BeeMoving.Unity;
using UnityEngine;
using UnityEngine.Rendering;

// Shots, spores, dashes, and hit tests. Pools stay on OrchardGuard.
public partial class OrchardGuard
{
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

}
