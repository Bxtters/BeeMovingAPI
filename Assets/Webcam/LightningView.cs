using System;
using System.Collections;
using System.Collections.Generic;
using BeeMoving.Contract;
using BeeMoving.Interpret;
using BeeMoving.Unity;
using Unity.Sentis;
using UnityEngine;

// Bottom-left camera. MoveNet runs here, on the webcam, when you press Play.
public class LightningView : MonoBehaviour
{
    public bool showSkeleton = true;
    public bool showCameraList = true;

    const float PanelWidth = 360f;
    const float PanelHeight = 270f;
    const float Margin = 16f;
    const float PointScore = 0.3f;
    const int Square = 192;

    static readonly int[] Bones =
    {
        0, 1, 0, 2, 1, 3, 2, 4,
        5, 6, 5, 7, 7, 9, 6, 8, 8, 10,
        5, 11, 6, 12, 11, 12,
        11, 13, 13, 15, 12, 14, 14, 16,
    };

    struct Joint
    {
        public float x;
        public float y;
        public float score;
    }

    Joint[] joints = new Joint[17];
    string[] deviceNames = new string[0];
    string selectedName = "";
    bool menuOpen;
    WebCamTexture live;
    Texture2D pixel;
    GUIStyle nameStyle;
    GUIStyle quietStyle;
    string status = "Waiting for the camera";
    string trackingCaption = "Tracking.";
    float captionStamp;
    bool tracked;
    bool calibrated;
    float lean;
    Worker worker;
    Tensor<float> inputTensor;
    readonly float[] square = new float[Square * Square * 3];
    readonly Keypoint[] keypoints = new Keypoint[17];
    PoseMemory memory = new PoseMemory();
    bool modelReady;
    bool modelMissing;
    bool triedCpu;
    int padX;
    int padY;
    int fittedW = Square;
    int fittedH = Square;

    void Start()
    {
        AttachPlayer();
        LoadModel();
        StartCoroutine(Connect());
        StartCoroutine(Watch());
    }

    void AttachPlayer()
    {
        GameObject player = GameObject.Find("Player");
        if (player == null) return;
        Type body = Type.GetType("BeeMoving.Unity.Body, BeeMoving.Unity");
        Type motor = Type.GetType("BeeMoving.Unity.BodyMotor, BeeMoving.Unity");
        if (body == null || motor == null) return;
        if (player.GetComponent(body) == null) player.AddComponent(body);
        if (player.GetComponent(motor) == null) player.AddComponent(motor);
    }

    void LoadModel()
    {
        ModelAsset asset = Resources.Load<ModelAsset>("movenet_lightning");
        if (asset == null)
        {
            modelMissing = true;
            status = "Unity is still importing MoveNet. Wait for the spinner, then press Play again.";
            return;
        }
        Model model = ModelLoader.Load(asset);
        try
        {
            worker = MakeWorker(model, false);
        }
        catch (Exception)
        {
            triedCpu = true;
            worker = MakeWorker(model, true);
        }
        inputTensor = new Tensor<float>(new TensorShape(1, Square, Square, 3));
        modelReady = worker != null;
    }

    static Worker MakeWorker(Model model, bool cpu)
    {
        return new Worker(model, cpu ? BackendType.CPU : BackendType.GPUCompute);
    }

    IEnumerator Connect()
    {
        yield return Application.RequestUserAuthorization(UserAuthorization.WebCam);
        for (int attempt = 0; attempt < 20 && deviceNames.Length == 0; attempt++)
        {
            RefreshDevices();
            if (deviceNames.Length > 0) break;
            status = "Looking for cameras";
            yield return new WaitForSeconds(0.25f);
        }
        if (deviceNames.Length == 0)
        {
            status = "No camera found on this computer";
            yield break;
        }
        SelectCamera(PreferredCamera());
    }

    IEnumerator Watch()
    {
        var wait = new WaitForSeconds(0.08f);
        while (enabled)
        {
            if (modelReady && live != null && live.isPlaying && live.width > 16)
            {
                try
                {
                    ReadPose();
                }
                catch (Exception)
                {
                    if (triedCpu)
                    {
                        modelReady = false;
                        status = "MoveNet could not run on this computer.";
                    }
                    else
                    {
                        triedCpu = true;
                        ModelAsset asset = Resources.Load<ModelAsset>("movenet_lightning");
                        if (worker != null) worker.Dispose();
                        worker = MakeWorker(ModelLoader.Load(asset), true);
                    }
                }
            }
            yield return wait;
        }
    }

    void ReadPose()
    {
        Color32[] pixels = live.GetPixels32();
        FillSquare(pixels, live.width, live.height);
        inputTensor.Upload(square);
        worker.SetInput("input", inputTensor);
        worker.Schedule();
        Tensor<float> output = worker.PeekOutput() as Tensor<float>;
        if (output == null) return;
        float[] raw = output.DownloadToArray();
        if (raw.Length < 51) return;

        int seen = 0;
        for (int i = 0; i < 17; i++)
        {
            float y = raw[i * 3];
            float x = raw[i * 3 + 1];
            float score = raw[i * 3 + 2];
            float imageX = (x * Square - padX) / fittedW;
            float imageY = (y * Square - padY) / fittedH;
            joints[i].x = imageX;
            joints[i].y = imageY;
            joints[i].score = score;
            keypoints[i] = new Keypoint
            {
                Name = (KeypointName)i,
                X = imageX,
                Y = imageY,
                Score = score,
            };
            if (score >= PointScore) seen++;
        }

        GamepadSample sample = PoseInterpreter.Interpret(keypoints, memory, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        tracked = sample.Tracked;
        calibrated = sample.Calibrated;
        lean = sample.MoveX;
        Body body = Body.Main;
        if (body != null) body.UseLocal(sample);
        if (seen < 5) status = "Step back so your whole body is in the picture.";
        else if (!calibrated) status = "Stand still. It is learning your rest pose.";
        else status = "";
    }

    void FillSquare(Color32[] pixels, int width, int height)
    {
        Array.Clear(square, 0, square.Length);
        float scale = Square / (float)Mathf.Max(width, height);
        fittedW = Mathf.Max(1, Mathf.RoundToInt(width * scale));
        fittedH = Mathf.Max(1, Mathf.RoundToInt(height * scale));
        padX = (Square - fittedW) / 2;
        padY = (Square - fittedH) / 2;
        for (int y = 0; y < fittedH; y++)
        {
            int fromTop = Mathf.Clamp(Mathf.FloorToInt((y + 0.5f) / fittedH * height), 0, height - 1);
            int srcRow = height - 1 - fromTop;
            int destY = padY + y;
            for (int x = 0; x < fittedW; x++)
            {
                int srcCol = Mathf.Clamp(Mathf.FloorToInt((x + 0.5f) / fittedW * width), 0, width - 1);
                Color32 color = pixels[srcRow * width + srcCol];
                int dest = (destY * Square + (padX + x)) * 3;
                // Lightning wants the pixel as 0 to 255, then it scales that itself.
                square[dest] = color.r;
                square[dest + 1] = color.g;
                square[dest + 2] = color.b;
            }
        }
    }

    void OnGUI()
    {
        EnsureStyles();
        RefreshDevices();
        float dropHeight = showCameraList ? 36f : 0f;
        const float captionHeight = 28f;
        float cardHeight = dropHeight + PanelHeight + captionHeight + 16f;
        Rect card = new Rect(Margin, Screen.height - Margin - cardHeight, PanelWidth, cardHeight);
        DrawSolid(card, new Color(0.09f, 0.08f, 0.07f, 0.96f));
        float top = card.y + 8f;
        Rect field = new Rect(card.x + 8f, top, card.width - 16f, 32f);
        if (showCameraList) top += dropHeight;
        Rect panel = new Rect(card.x + 8f, top, card.width - 16f, PanelHeight);
        DrawSolid(panel, new Color(0.05f, 0.05f, 0.05f, 1f));
        bool paint = Event.current == null || Event.current.type == EventType.Repaint;
        if (paint && live != null && live.isPlaying && live.width > 16)
        {
            Rect picture = Fitted(panel, live.width / (float)live.height);
            Matrix4x4 saved = GUI.matrix;
            GUIUtility.ScaleAroundPivot(new Vector2(-1f, 1f), new Vector2(picture.x + picture.width * 0.5f, picture.y + picture.height * 0.5f));
            GUI.DrawTexture(picture, live, ScaleMode.StretchToFill);
            GUI.matrix = saved;
            if (showSkeleton) DrawSkeleton(picture);
        }
        GUI.Label(new Rect(panel.x, panel.yMax + 2f, panel.width, captionHeight), Caption(), quietStyle);
        if (showCameraList) DrawDropdown(field);
    }

    void DrawDropdown(Rect field)
    {
        bool chosen = !string.IsNullOrEmpty(selectedName);
        DrawSolid(field, new Color(0.16f, 0.15f, 0.14f, 1f));
        GUI.Label(new Rect(field.x + 12f, field.y, field.width - 36f, field.height), chosen ? selectedName : "Choose a camera", nameStyle);
        GUI.Label(new Rect(field.xMax - 28f, field.y, 20f, field.height), menuOpen ? "^" : "v", nameStyle);
        if (GUI.Button(field, GUIContent.none, GUIStyle.none)) menuOpen = !menuOpen;
        if (!menuOpen) return;
        if (deviceNames.Length == 0)
        {
            Rect empty = new Rect(field.x, field.yMax, field.width, 32f);
            DrawSolid(empty, new Color(0.12f, 0.11f, 0.1f, 1f));
            GUI.Label(new Rect(empty.x + 12f, empty.y, empty.width - 16f, empty.height), "No camera found", quietStyle);
            return;
        }
        for (int i = 0; i < deviceNames.Length; i++)
        {
            Rect row = new Rect(field.x, field.yMax + i * 32f, field.width, 32f);
            bool on = deviceNames[i] == selectedName;
            DrawSolid(row, on ? new Color(0.28f, 0.2f, 0.12f, 1f) : new Color(0.14f, 0.13f, 0.12f, 1f));
            if (on) DrawSolid(new Rect(row.x, row.y, 3f, row.height), new Color(0.91f, 0.63f, 0.35f, 1f));
            if (GUI.Button(row, GUIContent.none, GUIStyle.none)) SelectCamera(i);
            GUI.Label(new Rect(row.x + 12f, row.y, row.width - 16f, row.height), deviceNames[i], nameStyle);
        }
    }

    int PreferredCamera()
    {
        WebCamDevice[] found = WebCamTexture.devices;
        for (int i = 0; i < deviceNames.Length; i++)
        {
            string name = deviceNames[i].ToLowerInvariant();
            if (name.Contains("integrated") || name.Contains("built-in") || name.Contains("built in") || name.Contains("facetime") || name.Contains("internal"))
                return i;
        }
        if (found != null)
        {
            for (int i = 0; i < found.Length; i++)
            {
                if (!found[i].isFrontFacing) continue;
                for (int n = 0; n < deviceNames.Length; n++)
                {
                    if (deviceNames[n] == found[i].name) return n;
                }
            }
        }
        return 0;
    }

    void SelectCamera(int index)
    {
        if (index < 0 || index >= deviceNames.Length) return;
        string name = deviceNames[index];
        menuOpen = false;
        if (name == selectedName && live != null && live.isPlaying) return;
        if (live != null)
        {
            live.Stop();
            Destroy(live);
            live = null;
        }
        live = new WebCamTexture(name, 640, 480, 30);
        live.Play();
        selectedName = name;
        memory = new PoseMemory();
        status = "Connecting to " + name;
    }

    void RefreshDevices()
    {
        var names = new List<string>();
        WebCamDevice[] found = WebCamTexture.devices;
        if (found != null)
        {
            for (int i = 0; i < found.Length; i++)
            {
                string name = string.IsNullOrEmpty(found[i].name) ? "Camera " + (names.Count + 1) : found[i].name;
                bool exists = false;
                for (int n = 0; n < names.Count; n++)
                {
                    if (string.Equals(names[n], name, StringComparison.OrdinalIgnoreCase)) exists = true;
                }
                if (!exists && !string.IsNullOrEmpty(name)) names.Add(name);
            }
        }
        if (names.Count == deviceNames.Length)
        {
            bool same = true;
            for (int i = 0; i < names.Count; i++)
            {
                if (names[i] != deviceNames[i]) same = false;
            }
            if (same) return;
        }
        deviceNames = names.ToArray();
    }

    static Rect Fitted(Rect panel, float aspect)
    {
        if (aspect < 0.05f) return panel;
        float panelAspect = panel.width / panel.height;
        if (aspect > panelAspect)
        {
            float height = panel.width / aspect;
            return new Rect(panel.x, panel.y + (panel.height - height) * 0.5f, panel.width, height);
        }
        float width = panel.height * aspect;
        return new Rect(panel.x + (panel.width - width) * 0.5f, panel.y, width, panel.height);
    }

    string Caption()
    {
        if (modelMissing) return "Unity is still importing MoveNet. Wait for the spinner, then press Play again.";
        if (!string.IsNullOrEmpty(status)) return status;
        if (!tracked) return "Step back so your whole body is in the picture.";
        if (!calibrated) return "Stand still. It is learning your rest pose.";
        if (Time.unscaledTime >= captionStamp)
        {
            captionStamp = Time.unscaledTime + 0.12f;
            trackingCaption = "Tracking. Lean " + lean.ToString("0.00");
        }
        return trackingCaption;
    }

    void EnsureStyles()
    {
        if (pixel == null)
        {
            pixel = new Texture2D(1, 1);
            pixel.SetPixel(0, 0, Color.white);
            pixel.Apply();
        }
        if (nameStyle != null) return;
        nameStyle = new GUIStyle(GUI.skin.label);
        nameStyle.fontSize = 13;
        nameStyle.alignment = TextAnchor.MiddleLeft;
        nameStyle.normal.textColor = new Color(0.96f, 0.94f, 0.9f, 1f);
        quietStyle = new GUIStyle(nameStyle);
        quietStyle.fontSize = 12;
        quietStyle.normal.textColor = new Color(0.96f, 0.94f, 0.9f, 0.86f);
    }

    void DrawSolid(Rect rect, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, pixel);
        GUI.color = previous;
    }

    void DrawSkeleton(Rect picture)
    {
        Color bone = new Color(0.91f, 0.63f, 0.35f, 1f);
        for (int i = 0; i < Bones.Length; i += 2)
        {
            Joint a = joints[Bones[i]];
            Joint b = joints[Bones[i + 1]];
            if (a.score < PointScore || b.score < PointScore) continue;
            DrawLine(
                new Vector2(picture.x + (1f - a.x) * picture.width, picture.y + a.y * picture.height),
                new Vector2(picture.x + (1f - b.x) * picture.width, picture.y + b.y * picture.height),
                bone,
                3f);
        }
        for (int i = 0; i < joints.Length; i++)
        {
            if (joints[i].score < PointScore) continue;
            float x = picture.x + (1f - joints[i].x) * picture.width;
            float y = picture.y + joints[i].y * picture.height;
            DrawSolid(new Rect(x - 4f, y - 4f, 8f, 8f), new Color(0.96f, 0.95f, 0.91f, 1f));
        }
    }

    void DrawLine(Vector2 from, Vector2 to, Color color, float thickness)
    {
        Vector2 delta = to - from;
        float length = delta.magnitude;
        if (length < 0.5f) return;
        float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
        Matrix4x4 matrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(angle, from);
        DrawSolid(new Rect(from.x, from.y - thickness * 0.5f, length, thickness), color);
        GUI.matrix = matrix;
    }

    void OnDestroy()
    {
        if (live != null)
        {
            live.Stop();
            Destroy(live);
        }
        if (inputTensor != null) inputTensor.Dispose();
        if (worker != null) worker.Dispose();
        if (pixel != null) Destroy(pixel);
    }
}
