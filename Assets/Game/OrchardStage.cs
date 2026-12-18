using BeeMoving.Gestures;
using BeeMoving.Unity;
using UnityEngine;
using UnityEngine.Rendering;

// Garden, pools, materials, and the bee mesh. Built once at play.
public partial class OrchardGuard
{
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

    void DressCamera()
    {
        cam = Camera.main;
        if (cam == null) return;
        cam.orthographic = true;
        cam.transform.rotation = Quaternion.Euler(10f, 0f, 0f);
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

}
