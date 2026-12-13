// Turns off any extra camera that would draw over the game's own camera.
//
// Models exported from Blender or Mixamo can carry a camera inside them
// (AJ.fbx did). Unity imports it, and in the web build it drew over the
// player's camera. Import Cameras is now off for every model, but this guard
// also catches one that is still saved in a scene or comes back with a
// re-exported model. No setup needed: it runs by itself in every scene.
//
// Kept: the camera tagged MainCamera, and cameras that draw into a texture
// (like the maze minimap).
using UnityEngine;
using UnityEngine.SceneManagement;

public static class StrayCameraGuard
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        SceneManager.sceneLoaded += (scene, mode) => DisableStrayCameras();
        DisableStrayCameras();
    }

    static void DisableStrayCameras()
    {
        if (Camera.main == null) return;   // no game camera yet: leave everything alone

        foreach (Camera cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (cam.CompareTag("MainCamera") || cam.targetTexture != null || !cam.enabled) continue;
            cam.enabled = false;
            Debug.Log("[StrayCameraGuard] Turned off extra camera \"" + cam.name + "\" under " +
                      (cam.transform.parent != null ? cam.transform.root.name : "the scene root"));
        }
    }
}
