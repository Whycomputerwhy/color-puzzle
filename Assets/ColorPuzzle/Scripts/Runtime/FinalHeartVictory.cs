using System.Collections;
using ColorPuzzle.Rendering;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ColorPuzzle
{
    /// <summary>Single-use heart pulse and glass-casing fade for Puzzle 4 completion.</summary>
    public sealed class FinalHeartVictory : MonoBehaviour
    {
        // CENTRALIZED FINAL-REVEAL PARAMETERS
        [Header("Heart glow")]
        [SerializeField] private Renderer heartRenderer;
        [SerializeField] private Color heartGlowColor = new Color(0.25f, 0.88f, 1f, 1f);
        [SerializeField, Min(0f)] private float heartGlowDuration = 0.85f;
        [SerializeField, Range(0f, 3f)] private float heartGlowBrightness = 1.45f;

        [Header("Glass fade")]
        [SerializeField] private GameObject glassCasing;
        [SerializeField, Min(0f)] private float glassFadeDuration = 1.1f;
        [SerializeField, Min(0)] private int campaignStageIndex = 3;

        [Header("End credits")]
        [SerializeField] private bool playEndCredits = true;
        [SerializeField, Min(0f)] private float creditsDelayAfterRestoration = 15f;
        [SerializeField] private CreditsPresentationSettings creditsSettings;
        [SerializeField] private string creditsClosingLine = "Thank you for playing Color the Grey!";
        [SerializeField] private string menuSceneName = "ColorPuzzleStartMenu";

        private static readonly int FresnelBrightness = Shader.PropertyToID("_FresnelBrightness");
        private static readonly int FresnelPower = Shader.PropertyToID("_FresnelPower");
        private static readonly int FresnelColor = Shader.PropertyToID("_FresnelColor");
        private bool played;

        public void Play()
        {
            if (played) return;
            played = true;
            FindAnyObjectByType<PlayerInteraction>()?.FadeCrosshairForEnding();
            // The fourth musical layer belongs to accepting Puzzle 4, not to the
            // later glass/world-reveal animation.
            GameAudioMaster.Instance?.SetOceanMusicPuzzleCompleted(campaignStageIndex + 1, true);
            StartCoroutine(PlaySequence());
        }

        private IEnumerator PlaySequence()
        {
            GameAudioMaster master = GameAudioMaster.Instance;
            master?.PlaySfx(master.Library?.heartProgress);
            MaterialPropertyBlock original = new MaterialPropertyBlock();
            if (heartRenderer != null) heartRenderer.GetPropertyBlock(original);
            float elapsed = 0f;
            while (elapsed < heartGlowDuration)
            {
                elapsed += Time.deltaTime;
                float pulse = Mathf.Sin(Mathf.Clamp01(elapsed / Mathf.Max(0.001f, heartGlowDuration)) * Mathf.PI);
                if (heartRenderer != null)
                {
                    MaterialPropertyBlock properties = new MaterialPropertyBlock();
                    heartRenderer.GetPropertyBlock(properties);
                    properties.SetColor(FresnelColor, heartGlowColor);
                    properties.SetFloat(FresnelBrightness, pulse * heartGlowBrightness);
                    properties.SetFloat(FresnelPower, 0.75f);
                    heartRenderer.SetPropertyBlock(properties);
                }
                yield return null;
            }
            if (heartRenderer != null) heartRenderer.SetPropertyBlock(original);

            if (glassCasing == null)
            {
                CompleteCampaign();
                yield break;
            }
            DualViewMaterial[] glass = glassCasing.GetComponentsInChildren<DualViewMaterial>(true);
            elapsed = 0f;
            while (elapsed < glassFadeDuration)
            {
                elapsed += Time.deltaTime;
                float opacity = 1f - Mathf.SmoothStep(0f, 1f, elapsed / Mathf.Max(0.001f, glassFadeDuration));
                foreach (DualViewMaterial visual in glass) visual.SetOpacityMultiplier(opacity);
                yield return null;
            }
            glassCasing.SetActive(false);
            // The visible colour sphere must begin at the final heart, not at the
            // player's current position. Starting this before campaign completion
            // also prevents the manager's completion fallback from replacing it.
            MagnifierView magnifier = FindAnyObjectByType<MagnifierView>();
            Vector3 revealOrigin = heartRenderer != null ? heartRenderer.bounds.center : transform.position;
            master = GameAudioMaster.Instance;
            master?.PlaySfx(master.Library?.finalWorldColorReveal);
            magnifier?.RestoreWorldColor(revealOrigin);
            CompleteCampaign();
            if (playEndCredits) StartCoroutine(PlayEndCreditsAfterRestoration(magnifier));
        }

        private void CompleteCampaign() => OceanCampaignManager.Active?.CompleteStage(campaignStageIndex);

        private IEnumerator PlayEndCreditsAfterRestoration(MagnifierView magnifier)
        {
            if (magnifier != null)
                yield return new WaitUntil(() => magnifier.IsWorldRestored);
            float remaining = creditsDelayAfterRestoration;
            while (remaining > 0f || PauseMenuController.IsPaused)
            {
                yield return null;
                if (!PauseMenuController.IsPaused) remaining -= Time.deltaTime;
            }
            if (creditsSettings == null)
            {
                Debug.LogError("Assign Credits Presentation Settings on Final Heart Victory.", this);
                yield break;
            }
            CreditsSequence.PlayRollingSequence(
                this,
                creditsSettings.Heading,
                creditsSettings.CreditsText,
                creditsClosingLine,
                creditsSettings.RollDuration,
                creditsSettings.HoldDuration,
                false,
                ReturnToMainMenu,
                creditsSettings.TitleFontSize,
                creditsSettings.ClosingFadeInSeconds);
        }

        private void ReturnToMainMenu()
        {
            StartMenuController.SkipSplashOnReturn();
            OceanCampaignManager.Active?.ResetSavedProgress();
            if (Application.CanStreamedLevelBeLoaded(menuSceneName))
                SceneManager.LoadScene(menuSceneName);
            else
                Debug.LogError($"Cannot load credits return scene '{menuSceneName}'. Add it to Build Settings.", this);
        }
    }
}
