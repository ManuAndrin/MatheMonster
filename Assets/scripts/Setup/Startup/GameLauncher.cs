using UnityEngine;

/// <summary>
/// Creates the start menu in the MainMenu scene. That's it.
///
/// The menu is runtime-built so the scene file stays minimal and there's
/// no prefab to maintain. Everything the menu needs is code.
///
/// Gameplay lives in its own core scene ("GameCore"), loaded by MainMenuUI when
/// the player clicks Play.
/// </summary>
public class GameLauncher : MonoBehaviour
{
    private void Start()
    {
        var bgCamGo = new GameObject("MenuBackgroundCamera");
        bgCamGo.transform.SetParent(transform, false);
        var bgCam = bgCamGo.AddComponent<Camera>();
        bgCam.clearFlags      = CameraClearFlags.SolidColor;
        bgCam.backgroundColor = new Color(0.06f, 0.08f, 0.10f, 1f);
        bgCam.cullingMask     = 0;
        bgCam.orthographic    = true;
        bgCam.depth           = -100;
        
        var menuGo = new GameObject("MainMenuUI");
        menuGo.transform.SetParent(transform, false);
        var menu = menuGo.AddComponent<MainMenuUI>();
        menu.Open();
    }
}   