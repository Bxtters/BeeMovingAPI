using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Puts Body and BodyMotor on the Player once the BeeMoving DLLs have imported.
[InitializeOnLoad]
static class AttachBody
{
    static bool busy;

    static AttachBody()
    {
        EditorApplication.delayCall += TryAttach;
        EditorSceneManager.sceneOpened += (_, __) => TryAttach();
    }

    static void TryAttach()
    {
        if (busy) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Type body = Type.GetType("BeeMoving.Unity.Body, BeeMoving.Unity");
        Type motor = Type.GetType("BeeMoving.Unity.BodyMotor, BeeMoving.Unity");
        if (body == null || motor == null) return;

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return;

        busy = true;
        try
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name != "Player") continue;
                bool changed = false;
                if (root.GetComponent(body) == null)
                {
                    root.AddComponent(body);
                    changed = true;
                }
                if (root.GetComponent(motor) == null)
                {
                    root.AddComponent(motor);
                    changed = true;
                }
                if (changed)
                {
                    EditorUtility.SetDirty(root);
                    EditorSceneManager.MarkSceneDirty(scene);
                }
            }
        }
        finally
        {
            busy = false;
        }
    }
}
