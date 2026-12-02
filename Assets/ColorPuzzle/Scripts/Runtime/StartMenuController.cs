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

        [Header("Loading and Live Background")]
        [SerializeField] private Color loadingTopColor = new Color(0.38f, 0.46f, 0.50f);
        [SerializeField] private Color loadingBottomColor = new Color(0.055f, 0.09f, 0.12f);
        [SerializeField] private Color menuDimColor = new Color(0f, 0f, 0f, 0.35f);
        [SerializeField, Min(0f)] private float minimumLoadingSeconds = 0.6f;
        public static bool IsShowing { get; private set; }
        private bool ready;
        private GameObject loadingRoot;
        private Text loadingText;
        private RectTransform progressFill;
        private Texture2D gradientTexture;
        private Sprite gradientSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetMenuState() => IsShowing = false;

        [Header("Copy")]
        [SerializeField, TextArea(2, 2)] private string gameTitle = "COLOR\nTHE GREY";
        [SerializeField] private string playLabel = "PLAY";
        [SerializeField] private string creditsLabel = "CREDITS";
        [SerializeField] private string quitLabel = "QUIT";
        [SerializeField] private CreditsPresentationSettings creditsSettings;

        [Header("Layout")]
        [SerializeField] private Vector2 panelSize = new Vector2(620f, 470f);
        [SerializeField] private Vector2 buttonSize = new Vector2(300f, 64f);
        [SerializeField] private int titleFontSize = 64;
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
                loadingText.text = "Ocean scene missing from Build Settings";
                Debug.LogError($"Cannot load {firstLevelSceneName}.", this);
                yield break;
            }
            float started = Time.realtimeSinceStartup;
            SceneManager.sceneLoaded += OnBackgroundLoaded;
            AsyncOperation load = SceneManager.LoadSceneAsync(firstLevelSceneName, LoadSceneMode.Additive);
            while (!load.isDone)
            {
                float progress = Mathf.Clamp01(load.progress / 0.9f) * 0.95f;
                progressFill.anchorMax = new Vector2(progress, 1f);
                loadingText.text = $"Loading... {Mathf.RoundToInt(progress * 100f)}%";
                yield return null;
            }
            SceneManager.sceneLoaded -= OnBackgroundLoaded;
            // Allow Start methods, checkpoint grounding, and render resources to initialize.
            yield return null;
            yield return null;
            progressFill.anchorMax = Vector2.one;
            loadingText.text = "Loading... 100%";
            while (Time.realtimeSinceStartup - started < minimumLoadingSeconds) yield return null;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            ready = true;
            BuildInterface();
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
            if (gradientSprite != null) Destroy(gradientSprite);
            if (gradientTexture != null) Destroy(gradientTexture);
        }

        private void BuildLoadingInterface()
        {
            loadingRoot = new GameObject("LoadingScreen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            loadingRoot.transform.SetParent(transform, false);
            loadingRoot.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            loadingRoot.GetComponent<Canvas>().sortingOrder = 1000;
            CanvasScaler scaler = loadingRoot.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            RectTransform background = CreatePanel(loadingRoot.transform, "GreyOceanGradient", Color.white);
            Stretch(background);
            gradientTexture = new Texture2D(1, 128, TextureFormat.RGBA32, false);
            gradientTexture.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < 128; y++) gradientTexture.SetPixel(0, y, Color.Lerp(loadingBottomColor, loadingTopColor, y / 127f));
            gradientTexture.Apply();
            gradientSprite = Sprite.Create(gradientTexture, new Rect(0, 0, 1, 128), new Vector2(0.5f, 0.5f));
            background.GetComponent<Image>().sprite = gradientSprite;
            loadingText = CreateText(background, "LoadingText", "Loading... 0%", LoadDisplayFont(), bodyFontSize,
                Color.white, new Vector2(0f, 20f), new Vector2(700f, 60f), TextAnchor.MiddleCenter);
            RectTransform track = CreatePanel(background, "ProgressTrack", new Color(0f, 0f, 0f, 0.3f));
            track.anchorMin = track.anchorMax = new Vector2(0.5f, 0.5f);
            track.anchoredPosition = new Vector2(0f, -40f);
            track.sizeDelta = new Vector2(440f, 12f);
            progressFill = CreatePanel(track, "ProgressFill", new Color(0.8f, 0.88f, 0.9f));
            progressFill.anchorMin = Vector2.zero;
            progressFill.anchorMax = new Vector2(0f, 1f);
            progressFill.offsetMin = progressFill.offsetMax = Vector2.zero;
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

            Text title = CreateText(panel, "Title", gameTitle, font, titleFontSize, textColor,
                new Vector2(0f, 160f), new Vector2(panelSize.x - 60f, 175f), TextAnchor.MiddleCenter);
            Shadow titleShadow = title.gameObject.AddComponent<Shadow>();
            titleShadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
            titleShadow.effectDistance = new Vector2(0f, -2f);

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
                    creditsSettings.RollDuration,
                    creditsSettings.HoldDuration,
                    true,
                    () =>
                    {
                        panel.gameObject.SetActive(true);
                        EventSystem.current.SetSelectedGameObject(playButton.gameObject);
                    });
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
