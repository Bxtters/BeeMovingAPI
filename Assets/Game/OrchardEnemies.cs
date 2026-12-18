using BeeMoving.Gestures;
using BeeMoving.Unity;
using UnityEngine;
using UnityEngine.Rendering;

// Beetles, wasps, divers, lobbers, moles, and the queen.
public partial class OrchardGuard
{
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
        if (!show)
        {
            if (barTr.gameObject.activeSelf) barTr.gameObject.SetActive(false);
            barVisible = false;
            return;
        }
        bool live = enemies[i].state == 2;
        bool blink = live && (((int)(runTime * 10f)) & 1) == 0;
        bool high = enemies[i].barHigh;
        if (barVisible && blink == barBlink && high == barWasHigh) return;
        barVisible = true;
        barBlink = blink;
        barWasHigh = high;
        if (!barTr.gameObject.activeSelf) barTr.gameObject.SetActive(true);
        float line = high ? 1.16f : 1.18f;
        barTr.position = new Vector3(0f, line, 0.2f);
        barTr.localScale = new Vector3(22.4f, 0.1f, 0.1f);
        Color c = high ? new Color(0.95f, 0.72f, 0.22f) : new Color(0.92f, 0.38f, 0.28f);
        if (blink) c = Color.white;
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

}
