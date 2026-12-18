using BeeMoving.Gestures;
using BeeMoving.Unity;
using UnityEngine;
using UnityEngine.Rendering;

// Screen HUD. Draws on repaint only so a slow PC is not laying out the same panel twice.
public partial class OrchardGuard
{
    void OnGUI()
    {
        if (!built) return;
        // Unity calls OnGUI for layout and repaint. This HUD has no GUILayout, so the second pass is wasted work.
        if (Event.current != null && Event.current.type != EventType.Repaint) return;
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

}
