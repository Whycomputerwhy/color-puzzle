#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ColorPuzzle.Editor
{
    /// <summary>Exercises the actual menu callbacks without changing authored scenes or progress.</summary>
    [InitializeOnLoad]
    public static class StartupFlowVerification
    {
        private static int step;
        private static double deadline;
        private static double nextCheck;
        private static bool sawLoading;

        static StartupFlowVerification() => EditorApplication.update += Tick;

        [MenuItem("Color Puzzle/Verify Startup Flow %#y")]
        private static void Run()
        {
            if (EditorApplication.isPlaying || SceneManager.GetActiveScene().name != "ColorPuzzleStartMenu")
            {
                Debug.LogError("Open the Start Menu scene outside Play mode before verifying startup.");
                return;
            }
            step = 1;
            sawLoading = false;
            deadline = EditorApplication.timeSinceStartup + 90;
            EditorApplication.isPlaying = true;
        }

        private static void Invoke(object target, string method) => target.GetType()
            .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);

        private static void Tick()
        {
            if (step == 0 || !EditorApplication.isPlaying) return;
            if (EditorApplication.timeSinceStartup > deadline)
            {
                Debug.LogError($"STARTUP CHECK FAILED: timeout at step {step}");
                step = 0;
                return;
            }
            if (EditorApplication.timeSinceStartup < nextCheck) return;
            try
            {
                StartMenuController menu = UnityEngine.Object.FindAnyObjectByType<StartMenuController>();
                if (step == 1)
                {
                    GameObject loading = GameObject.Find("LoadingScreen");
                    if (loading != null && !sawLoading)
                    {
                        sawLoading = true;
                        ScreenCapture.CaptureScreenshot("/private/tmp/ColorPuzzle-loading.png");
                    }
                    if (menu == null || GameObject.Find("StartMenuCanvas") == null) return;
                    if (!StartMenuController.IsShowing || Time.timeScale != 0f || !AudioListener.pause)
                        throw new Exception("Menu failed to suspend gameplay/audio.");
                    if (SceneManager.GetActiveScene().name != "ColorPuzzleOceanCampaign")
                        throw new Exception("Ocean is not the active scene behind the menu.");
                    Debug.Log($"STARTUP CHECK: loading observed={sawLoading}; live menu ready; gameplay suspended.");
                    Invoke(menu, "StartGame");
                    step = 2;
                    nextCheck = EditorApplication.timeSinceStartup + 1;
                }
                else if (step == 2)
                {
                    if (StartMenuController.IsShowing || Time.timeScale != 1f || AudioListener.pause)
                        throw new Exception("Play failed to resume gameplay/audio.");
                    if (SceneManager.GetSceneByName("ColorPuzzleStartMenu").isLoaded)
                        throw new Exception("Bootstrap scene did not unload.");
                    PauseMenuController pause = UnityEngine.Object.FindAnyObjectByType<PauseMenuController>();
                    pause.PauseGame();
                    if (!PauseMenuController.IsPaused) throw new Exception("Pause failed.");
                    pause.QuitToMenu();
                    step = 3;
                    nextCheck = EditorApplication.timeSinceStartup + 1;
                }
                else if (step == 3 && menu != null && GameObject.Find("StartMenuCanvas") != null)
                {
                    if (!StartMenuController.IsShowing || Time.timeScale != 0f)
                        throw new Exception("Return to menu did not restore the ready state.");
                    Debug.Log("STARTUP CHECK PASSED: loading -> live menu -> Play -> pause -> Quit to Menu -> live menu.");
                    step = 0;
                }
            }
            catch (Exception exception)
            {
                Debug.LogError($"STARTUP CHECK FAILED: {exception}");
                step = 0;
            }
        }
    }
}
#endif
