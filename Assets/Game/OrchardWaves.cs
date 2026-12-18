using BeeMoving.Gestures;
using BeeMoving.Unity;
using UnityEngine;
using UnityEngine.Rendering;

// Wave plans, spawns, pickups, and score pops.
public partial class OrchardGuard
{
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

}
