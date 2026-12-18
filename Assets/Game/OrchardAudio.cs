using BeeMoving.Gestures;
using BeeMoving.Unity;
using UnityEngine;
using UnityEngine.Rendering;

// Short synthesized clips. No audio files to stream.
public partial class OrchardGuard
{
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

    static void DestroyClip(AudioClip clip)
    {
        if (clip != null) Destroy(clip);
    }

}
