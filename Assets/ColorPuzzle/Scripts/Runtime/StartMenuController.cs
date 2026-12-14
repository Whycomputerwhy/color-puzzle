using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ColorPuzzle
{
    public sealed class StartMenuController : MonoBehaviour
    {
        // CENTRALIZED MENU PARAMETERS (all presentation and navigation tuning is Inspector-visible)
        [Header("Navigation")]
        [SerializeField] private string firstLevelSceneName = "ColorPuzzleOceanCampaign";

        [Header("Logo Splash")]
        [SerializeField] private Texture2D uscLogo;
        [SerializeField] private Texture2D berkleeLogo;
        [SerializeField, Min(0f)] private float splashFadeInSeconds = 0.8f;
        [SerializeField, Min(0f)] private float splashHoldSeconds = 1.5f;
        [SerializeField, Min(0f)] private float splashFadeOutSeconds = 0.8f;
        [SerializeField, Min(0f)] private float menuRevealSeconds = 0.35f;
        [SerializeField] private Vector2 splashLogoBox = new Vector2(650f, 220f);
        [SerializeField, Min(0f)] private float splashLogoCenterOffset = 410f;
        [Header("Live Background")]
        [SerializeField] private Color menuDimColor = new Color(0f, 0f, 0f, 0.35f);
        public static bool IsShowing { get; private set; }
        private bool ready;
        private GameObject loadingRoot;
        private CanvasGroup splashLogos;
        private CanvasGroup splashScreen;
        private static bool splashShownThisSession;
        private bool showSplash;

        // Covers returning from gameplay, including direct Editor starts without a prior menu visit.
        public static void SkipSplashOnReturn() => splashShownThisSession = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetMenuState()
        {
            IsShowing = false;
            splashShownThisSession = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void FinishStartupSplashOpportunity()
        {
            // The launch scene's Awake has already had its chance to show the splash.
            // Consume it even when launching directly into gameplay, so any later
            // menu load in this application session always skips the logos.
            splashShownThisSession = true;
        }

        [Header("Title Artwork")]
        [SerializeField] private Texture2D titleArtwork;
        [SerializeField] private Vector2 titleArtworkBox = new Vector2(900f, 220f);
        [SerializeField] private Vector2 titleArtworkPosition = new Vector2(0f, 180f);

        [Header("Copy")]
        [SerializeField] private string playLabel = "PLAY";
        [SerializeField] private string creditsLabel = "CREDITS";
        [SerializeField] private string quitLabel = "QUIT";
        [SerializeField] private CreditsPresentationSettings creditsSettings;

        [Header("Layout")]
        [SerializeField] private Vector2 panelSize = new Vector2(620f, 470f);
        [SerializeField] private Vector2 buttonSize = new Vector2(300f, 64f);
        [SerializeField] private int bodyFontSize = 25;

        [Header("Palette")]
        [SerializeField] private Color playButtonColor = new Color(0.18f, 0.39f, 0.72f);
        [SerializeField] private Color playButtonTextColor = Color.white;
        [SerializeField] private Color outlineColor = new Color(0.12f, 0.19f, 0.31f, 0.85f);
        [SerializeField, Range(0f, 4f)] private float outlineWidth = 1.5f;
        [SerializeField] private Color backgroundColor = new Color(0.025f, 0.12f, 0.22f, 1f);
        [SerializeField] private Color panelColor = new Color(0.04f, 0.19f, 0.29f, 0.94f);
        [SerializeField] private Color textColor = Color.white;
        [SerializeField] private Color buttonColor = new Color(0.94f, 0.97f, 1f, 1f);
        [SerializeField] private Color buttonTextColor = new Color(0.04f, 0.12f, 0.18f, 1f);

        [Header("Audio")]
        [SerializeField, Range(0f, 1f)] private float defaultMasterVolume = 0.75f;

        private void Awake()
        {
            showSplash = !splashShownThisSession;
            splashShownThisSession = true;
            IsShowing = true;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            AudioListener.volume = GameAudioSettings.LoadMasterVolume(defaultMasterVolume);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            EnsureMenuCamera();
            BuildLoadingInterface();
        }

        private IEnumerator Start()
        {
            yield return null; // Paint the lightweight loading screen before preparing the ocean.
            if (!Application.CanStreamedLevelBeLoaded(firstLevelSceneName))
            {
                Debug.LogError($"Cannot load {firstLevelSceneName}.", this);
                yield break;
            }
            float started = Time.realtimeSinceStartup;
            SceneManager.sceneLoaded += OnBackgroundLoaded;
            AsyncOperation load = SceneManager.LoadSceneAsync(firstLevelSceneName, LoadSceneMode.Additive);
            if (showSplash)
                yield return FadeSplash(splashLogos, 0f, 1f, splashFadeInSeconds);
            // Keep the logos visible if scene loading takes longer than the hold.
            while (!load.isDone || (showSplash &&
                   Time.realtimeSinceStartup - started < splashFadeInSeconds + splashHoldSeconds))
                yield return null;
            SceneManager.sceneLoaded -= OnBackgroundLoaded;
            // Allow Start methods, checkpoint grounding, and render resources to initialize.
            yield return null;
            yield return null;
            if (showSplash)
                yield return FadeSplash(splashLogos, 1f, 0f, splashFadeOutSeconds);
            Time.timeScale = 0f;
            AudioListener.pause = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            ready = true;
            BuildInterface();
            yield return FadeSplash(splashScreen, 1f, 0f, menuRevealSeconds);
            Destroy(loadingRoot);
        }

        private void OnBackgroundLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != firstLevelSceneName) return;
            SceneManager.SetActiveScene(scene);
            // The ocean owns rendering and listening from here onward.
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            {
                foreach (Camera camera in root.GetComponentsInChildren<Camera>()) camera.enabled = false;
                foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>()) listener.enabled = false;
            }
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnBackgroundLoaded;
            IsShowing = false;
        }

        private void BuildLoadingInterface()
        {
            loadingRoot = new GameObject("LoadingScreen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(CanvasGroup), typeof(GraphicRaycaster));
            loadingRoot.transform.SetParent(transform, false);
            loadingRoot.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            loadingRoot.GetComponent<Canvas>().sortingOrder = 1000;
            CanvasScaler scaler = loadingRoot.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            splashScreen = loadingRoot.GetComponent<CanvasGroup>();
            RectTransform background = CreatePanel(loadingRoot.transform, "BlackSplashBackground", Color.black);
            Stretch(background);
            GameObject logos = new GameObject("SplashLogos", typeof(RectTransform), typeof(CanvasGroup));
            logos.transform.SetParent(background, false);
            Stretch(logos.GetComponent<RectTransform>());
            splashLogos = logos.GetComponent<CanvasGroup>();
            splashLogos.alpha = 0f;
            if (showSplash)
            {
                CreateSplashLogo(logos.transform, "USC Left", uscLogo, -splashLogoCenterOffset);
                CreateSplashLogo(logos.transform, "Berklee Right", berkleeLogo, splashLogoCenterOffset);
            }
        }

        private void CreateSplashLogo(Transform parent, string name, Texture2D texture, float x)
        {
            if (texture == null)
            {
                Debug.LogError($"Assign the {name} texture in Start Menu Controller's Logo Splash settings.", this);
                return;
            }
            GameObject logo = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            logo.transform.SetParent(parent, false);
            RectTransform rect = logo.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * 0.5f;
            rect.anchoredPosition = new Vector2(x, 0f);
            float scale = Mathf.Min(splashLogoBox.x / texture.width, splashLogoBox.y / texture.height);
            rect.sizeDelta = new Vector2(texture.width, texture.height) * scale;
            RawImage image = logo.GetComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
        }

        private static IEnumerator FadeSplash(CanvasGroup group, float from, float to, float seconds)
        {
            group.alpha = from;
            for (float elapsed = 0f; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, elapsed / seconds));
                yield return null;
            }
            group.alpha = to;
        }

        private void EnsureMenuCamera()
        {
            if (Camera.main != null) return;

            GameObject cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            cameraObject.tag = "MainCamera";
            Camera menuCamera = cameraObject.GetComponent<Camera>();
            menuCamera.clearFlags = CameraClearFlags.SolidColor;
            menuCamera.backgroundColor = backgroundColor;
            menuCamera.cullingMask = 0;
        }

        private void StartGame()
        {
            if (!ready) return;
            IsShowing = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            SceneManager.UnloadSceneAsync(gameObject.scene);
        }

        private void QuitGame()
        {
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        private void BuildInterface()
        {
            EnsureEventSystem();
            Font font = LoadDisplayFont();

            GameObject canvasObject = new GameObject("StartMenuCanvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform background = CreatePanel(canvasObject.transform, "Background", menuDimColor);
            Stretch(background);

            GameObject panelObject = new GameObject("MenuPanel", typeof(RectTransform));
            panelObject.transform.SetParent(background, false);
            RectTransform panel = panelObject.GetComponent<RectTransform>();
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = panelSize;

            if (titleArtwork != null)
            {
                GameObject titleObject = new GameObject("TitleArtwork", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(RawImage));
                titleObject.transform.SetParent(panel, false);
                RawImage title = titleObject.GetComponent<RawImage>();
                title.texture = titleArtwork;
                title.raycastTarget = false;
                RectTransform rect = title.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * 0.5f;
                rect.anchoredPosition = titleArtworkPosition;
                float scale = Mathf.Min(titleArtworkBox.x / titleArtwork.width,
                    titleArtworkBox.y / titleArtwork.height);
                rect.sizeDelta = new Vector2(titleArtwork.width, titleArtwork.height) * scale;
            }
            else Debug.LogError("Assign Title Artwork on the Start Menu Controller.", this);

            Button playButton = CreateButton(
                panel, "PlayButton", playLabel, font, new Vector2(0f, 0f), StartGame);
            playButton.GetComponent<Image>().color = playButtonColor;
            playButton.GetComponentInChildren<Text>().color = playButtonTextColor;
            playButton.GetComponent<RectTransform>().sizeDelta = buttonSize + new Vector2(24f, 4f);
            CreateButton(panel, "CreditsButton", creditsLabel, font, new Vector2(0f, -80f), () =>
            {
                if (creditsSettings == null)
                {
                    Debug.LogError("Assign Credits Presentation Settings on the Start Menu Controller.", this);
                    return;
                }
                panel.gameObject.SetActive(false);
                EventSystem.current.SetSelectedGameObject(null);
                CreditsSequence.PlayRollingSequence(
                    this,
                    creditsSettings.Heading,
                    creditsSettings.CreditsText,
                    string.Empty,
                    creditsSettings.MenuRollDuration,
                    creditsSettings.HoldDuration,
                    true,
                    () =>
                    {
                        panel.gameObject.SetActive(true);
                        EventSystem.current.SetSelectedGameObject(playButton.gameObject);
                    },
                    creditsSettings.TitleFontSize,
                    creditsSettings.ClosingFadeInSeconds,
                    creditsSettings.MenuBackdropFadeSeconds);
            });
            CreateButton(panel, "QuitButton", quitLabel, font, new Vector2(0f, -160f), QuitGame);
            EventSystem.current.SetSelectedGameObject(playButton.gameObject);
        }

        private Button CreateButton(Transform parent, string name, string label, Font font,
            Vector2 position, UnityEngine.Events.UnityAction action)
        {
            RectTransform rect = CreatePanel(parent, name, buttonColor);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = buttonSize;
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = rect.GetComponent<Image>();
            MenuVisualStyle.StyleButton(button, outlineColor, outlineWidth);
            button.onClick.AddListener(action);
            CreateText(rect, "Label", label, font, bodyFontSize, buttonTextColor, Vector2.zero,
                buttonSize, TextAnchor.MiddleCenter);
            return button;
        }

        private static RectTransform CreatePanel(Transform parent, string name, Color color)
        {
            GameObject instance = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            instance.transform.SetParent(parent, false);
            instance.GetComponent<Image>().color = color;
            return instance.GetComponent<RectTransform>();
        }

        private static Text CreateText(Transform parent, string name, string value, Font font, int size,
            Color color, Vector2 position, Vector2 dimensions, TextAnchor alignment)
        {
            GameObject instance = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            instance.transform.SetParent(parent, false);
            RectTransform rect = instance.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = dimensions;
            Text text = instance.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.text = value;
            text.raycastTarget = false;
            return text;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static Font LoadDisplayFont()
        {
            return Resources.Load<Font>("Fonts/Chilanka-Regular") ??
                   Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            GameObject instance = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            instance.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            DontDestroyOnLoad(instance);
        }
    }
}
