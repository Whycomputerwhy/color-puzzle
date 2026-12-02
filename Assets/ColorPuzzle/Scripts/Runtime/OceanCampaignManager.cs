using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ColorPuzzle
{
    /// <summary>Tracks puzzle progress in one continuous, authored ocean room.</summary>
    public sealed class OceanCampaignManager : MonoBehaviour
    {
        private const string CheckpointKey = "ColorPuzzle.OceanCampaign.Checkpoint";
        private const string MagnifierSkillKey = "ColorPuzzle.OceanCampaign.MagnifierSkill";
        private const string CompletedStagesKey = "ColorPuzzle.OceanCampaign.CompletedStages";

        [Header("Campaign Structure")]
        [SerializeField] private FirstPersonPlayer player;
        [Tooltip("Scene parent containing the puzzle stage prefabs in play order.")]
        [SerializeField] private Transform stageContainer;
        [Tooltip("The magnifier is the reward revealed by Puzzle 1, not a prerequisite for interaction.")]
        [SerializeField] private MagnifierPickup magnifierPickup;
        [SerializeField] private Vector3 checkpointSpawnOffset = new Vector3(0f, 2f, 2f);

        [Header("Opening Tutorial")]
        [Tooltip("Moves the first spawn back along the authored checkpoint's facing direction, leaving a short walk into Puzzle 1.")]
        [SerializeField] private bool useOpeningTutorialSpawn = true;
        [SerializeField] private Vector3 openingTutorialAdditionalOffset = new Vector3(0f, 0f, -5f);

        [Header("Spawn Grounding")]
        [SerializeField, Min(0f)] private float spawnGroundProbeStartHeight = 8f;
        [SerializeField, Min(0.1f)] private float spawnGroundProbeDistance = 20f;

        [Header("Future Stage Streaming")]
        [Tooltip("Reserved for later additive loading. It intentionally does nothing for now; all four editable stages stay loaded.")]
        [SerializeField] private bool loadUpcomingStageWhenPreviousIsCompleted;

        [Header("Checkpoint Behaviour")]
        [SerializeField] private bool resumeFromSavedCheckpoint = true;

        [Header("Contextual Hints")]
        [SerializeField] private string missingHintsMessage =
            "Doesn't look like we have all the hints yet. Let's come back later.";
        [SerializeField] private string fishObservationMessage =
            "Something looks interesting about these fish...";
        [SerializeField] private string patternObservationMessage =
            "Something looks interesting about these patterns...";
        [SerializeField] private string colorSequenceMessage =
            "The colors we saw before might be useful...";

        private readonly List<OceanCampaignStage> stages = new List<OceanCampaignStage>();
        private static int pendingDeveloperStageNumber = -1;
        private int currentStageIndex;
        private bool[] completedStages;
        private bool campaignComplete;
        private bool magnifierSkillUnlocked;
        private int[] blockedPuzzleInteractionCounts;
        private int[] failedPuzzleAttemptCounts;
        private bool[] shownContextHints;
        public static OceanCampaignManager Active { get; private set; }
        public int CurrentStageNumber => currentStageIndex + 1;
        public bool IsComplete => campaignComplete;
        public bool HasMagnifierSkill => magnifierSkillUnlocked;

        private void Awake() => Active = this;

        private void Start()
        {
            if (player == null) player = FindAnyObjectByType<FirstPersonPlayer>();
            if (!CollectAuthoredStages() || !ValidateStages())
            {
                enabled = false;
                return;
            }

            currentStageIndex = Mathf.Clamp(resumeFromSavedCheckpoint ? PlayerPrefs.GetInt(CheckpointKey, 0) : 0, 0, stages.Count - 1);
            completedStages = new bool[stages.Count];
            blockedPuzzleInteractionCounts = new int[stages.Count];
            failedPuzzleAttemptCounts = new int[stages.Count];
            // Puzzle 2: entries 0-2; Puzzle 3: entries 3-5; final puzzle: 6.
            shownContextHints = new bool[7];
            RestoreCompletedStageProgress();
            magnifierSkillUnlocked = PlayerPrefs.GetInt(MagnifierSkillKey, 0) != 0 || currentStageIndex > 0;
            player?.GetComponent<MagnifierView>()?.SetMagnifierUnlocked(magnifierSkillUnlocked);
            // Keep the authored magnifier in Puzzle 1 visible from the beginning.
            // Interaction itself is never gated by this optional skill, and hiding it
            // here made the campaign-linked pickup vanish while an old duplicate was
            // the only visible model in the scene.
            magnifierPickup?.SetAvailable(!magnifierSkillUnlocked);
            ConfigureAuthoredProgression();
            SyncLayeredMusicWithPuzzleProgress();
            // The soundtrack starts here too, after the campaign's saved progress
            // is known. This makes direct scene launches and menu launches behave
            // identically.
            GameAudioMaster.Instance?.StartLayeredOceanMusic();
            ApplyPendingDeveloperStageJump();
            StartCoroutine(PlacePlayerAfterSetup());
        }

        private IEnumerator PlacePlayerAfterSetup()
        {
            yield return null;
            MovePlayerToCheckpoint(currentStageIndex);
            while (StartMenuController.IsShowing) yield return null;
            TelemetryManager.BeginCampaignStage(currentStageIndex + 1);
            SyncLayeredMusicWithPuzzleProgress();
            RestoreColorForFinalStageIfNeeded();
        }

        private bool CollectAuthoredStages()
        {
            stages.Clear();
            if (stageContainer == null)
            {
                Debug.LogError("Assign the scene's OCEAN CAMPAIGN STAGES parent to Stage Container.", this);
                return false;
            }
            foreach (Transform child in stageContainer)
                if (child.gameObject.activeInHierarchy && child.TryGetComponent(out OceanCampaignStage stage))
                    stages.Add(stage);
            if (stages.Count == 4) return true;
            Debug.LogError($"Ocean campaign expected 4 active puzzle stages under {stageContainer.name}, found {stages.Count}.", this);
            return false;
        }

        private bool ValidateStages()
        {
            for (int index = 0; index < stages.Count; index++)
            {
                if (stages[index].CheckpointSpawn == null)
                {
                    Debug.LogError($"Puzzle stage {index + 1} needs a checkpoint spawn.", stages[index]);
                    return false;
                }
            }
            return true;
        }

        private void ConfigureAuthoredProgression()
        {
            for (int index = 0; index < stages.Count; index++)
            {
                stages[index].CompletionBeacon?.Configure(this, index);
                stages[index].ShellPuzzle?.Configure(this, index);
                if (!IsStageComplete(index)) continue;
                stages[index].ShellPuzzle?.CompleteForDeveloperSkip();
                stages[index].DialLock?.CompleteForProgressRestore();
                stages[index].CompletionBeacon?.CompleteForDeveloperSkip();
            }
        }

        public bool CompleteStage(int stageIndex)
        {
            if (!CanAttemptStage(stageIndex)) return false;
            completedStages[stageIndex] = true;

            // A player may have already tried the final puzzle before earning
            // Puzzle 1's clue. Let that specific guidance appear once more after
            // Puzzle 1, while Puzzles 2 and 3 are still needed.
            if (stageIndex == 0 && shownContextHints != null && shownContextHints.Length > 6)
                shownContextHints[6] = false;

            GameAudioMaster.Instance?.SetOceanMusicPuzzleCompleted(stageIndex + 1, true);

            // Puzzle 2 and Puzzle 3 form an unordered pair. Their telemetry is
            // finalized against the puzzle actually solved, not a fixed campaign slot.
            if (stageIndex == 1 || stageIndex == 2 || stageIndex == 3)
                TelemetryManager.CompleteCampaignPuzzle(stageIndex + 1);

            if (stageIndex >= stages.Count - 1)
            {
                campaignComplete = true;
                TelemetryManager.CompleteCampaignStage(stageIndex + 1);
                RestoreColorForFinalStageIfNeeded();
                return true;
            }

            if (stageIndex == 0)
                currentStageIndex = 1;
            else if (stageIndex == 1 || stageIndex == 2)
                currentStageIndex = !IsStageComplete(1) ? 1 : !IsStageComplete(2) ? 2 : 3;
            else
                currentStageIndex = Mathf.Min(stageIndex + 1, stages.Count - 1);

            SaveProgress();
            return true;
        }

        private void SyncLayeredMusicWithPuzzleProgress()
        {
            GameAudioMaster audio = GameAudioMaster.Instance;
            if (audio == null || completedStages == null) return;

            audio.StartLayeredOceanMusic();
            for (int stageIndex = 0; stageIndex < completedStages.Length; stageIndex++)
                audio.SetOceanMusicPuzzleCompleted(stageIndex + 1, completedStages[stageIndex], 0f);
        }

        /// <summary>
        /// Puzzle 2 and Puzzle 3 unlock together after Puzzle 1, so either can be
        /// attempted first. Later stages remain ordered after both are complete.
        /// </summary>
        public bool CanAttemptStage(int stageIndex)
        {
            if (stageIndex < 0 || completedStages == null || stageIndex >= completedStages.Length ||
                IsStageComplete(stageIndex)) return false;
            if (stageIndex == 0) return !IsStageComplete(0);
            if (stageIndex == 1 || stageIndex == 2) return IsStageComplete(0);
            if (stageIndex == 3) return IsStageComplete(1) && IsStageComplete(2);
            return stageIndex == currentStageIndex;
        }

        /// <summary>Returns whether the authored stage containing this object is currently playable.</summary>
        public bool CanInteractWithPuzzleElement(Component element)
        {
            if (element == null || stages.Count == 0) return true;
            OceanCampaignStage stage = element.GetComponentInParent<OceanCampaignStage>();
            if (stage == null) return true;
            int stageIndex = stages.IndexOf(stage);
            return stageIndex < 0 || CanAttemptStage(stageIndex);
        }

        /// <summary>Called when a player first manipulates a currently available puzzle.</summary>
        public void NotifyPuzzleInteraction(int stageIndex)
        {
            if (!CanAttemptStage(stageIndex)) return;
            if (stageIndex == 0)
                TelemetryManager.BeginStageOnePuzzleWithoutMagnifierIfNeeded();
            else if (stageIndex == 1 || stageIndex == 2 || stageIndex == 3)
                TelemetryManager.BeginCampaignPuzzle(stageIndex + 1);
        }

        /// <summary>
        /// Registers a player trying to use a puzzle that is still gated. This is
        /// deliberately called by the puzzle controls, rather than by proximity,
        /// so a hint means the player has actually tried to engage with the puzzle.
        /// </summary>
        public void NotifyBlockedPuzzleInteraction(int stageIndex)
        {
            if (CanAttemptStage(stageIndex) || blockedPuzzleInteractionCounts == null) return;

            if ((stageIndex == 1 || stageIndex == 2) && !IsStageComplete(0))
            {
                blockedPuzzleInteractionCounts[stageIndex]++;
                if (blockedPuzzleInteractionCounts[stageIndex] >= 2)
                    ShowContextHintOnce(stageIndex == 1 ? 0 : 3, missingHintsMessage);
                return;
            }

            if (stageIndex == stages.Count - 1 &&
                (!IsStageComplete(0) || !IsStageComplete(1) || !IsStageComplete(2)))
                ShowContextHintOnce(6, missingHintsMessage);
        }

        /// <summary>Called only after a complete puzzle answer is evaluated as incorrect.</summary>
        public void NotifyPuzzleFailedAttempt(int stageIndex)
        {
            if (failedPuzzleAttemptCounts == null || stageIndex < 1 || stageIndex > 2 ||
                IsStageComplete(stageIndex)) return;

            int attempts = ++failedPuzzleAttemptCounts[stageIndex];
            if (stageIndex == 1)
            {
                if (attempts == 2)
                    ShowContextHintOnce(1, fishObservationMessage);
                else if (attempts == 3)
                    ShowContextHintOnce(2, colorSequenceMessage);
            }
            else
            {
                if (attempts == 2)
                    ShowContextHintOnce(4, patternObservationMessage);
                else if (attempts == 3)
                    ShowContextHintOnce(5, colorSequenceMessage);
            }
        }

        private void ShowContextHintOnce(int hintIndex, string message)
        {
            if (shownContextHints == null || hintIndex < 0 || hintIndex >= shownContextHints.Length ||
                shownContextHints[hintIndex] || string.IsNullOrWhiteSpace(message)) return;

            shownContextHints[hintIndex] = true;
            player?.GetComponent<PlayerInteraction>()?.ShowContextHint(message);
        }

        /// <summary>Called by Puzzle 1 after its casing has opened.</summary>
        public void RevealMagnifierReward()
        {
            if (!magnifierSkillUnlocked)
                magnifierPickup?.SetAvailable(true);
        }

        public bool AcquireMagnifier()
        {
            if (magnifierSkillUnlocked || player == null) return false;
            magnifierSkillUnlocked = true;
            PlayerPrefs.SetInt(MagnifierSkillKey, 1);
            PlayerPrefs.Save();
            player.GetComponent<MagnifierView>()?.UnlockMagnifier();
            magnifierPickup?.SetAvailable(false);
            if (currentStageIndex == 0)
                TelemetryManager.BeginStageOnePearlPuzzle();
            return true;
        }

        public void ReachNextStage(int doorStageIndex)
        {
            if (doorStageIndex != currentStageIndex) return;
            TelemetryManager.CompleteCampaignStage(doorStageIndex + 1);
            currentStageIndex = Mathf.Min(doorStageIndex + 1, stages.Count - 1);
            if (completedStages != null && doorStageIndex >= 0 && doorStageIndex < completedStages.Length)
                completedStages[doorStageIndex] = true;
            SaveProgress();
            TelemetryManager.BeginCampaignStage(currentStageIndex + 1);
            RequestUpcomingStageLoad(currentStageIndex + 1);
            RestoreColorForFinalStageIfNeeded();
        }

        /// <summary>Developer-panel shortcut. Forward jumps stay in place; backward jumps reload the shared room to reset later puzzle state.</summary>
        public void TeleportToStage(int stageNumber)
        {
            int destinationStageIndex = Mathf.Clamp(stageNumber - 1, 0, stages.Count - 1);
            if (destinationStageIndex < currentStageIndex)
            {
                // All four stages live in one scene. Reloading only for a backward
                // developer jump restores the selected stage and every later stage to
                // their authored start state, without changing saved player progress.
                pendingDeveloperStageNumber = destinationStageIndex + 1;
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
                return;
            }

            currentStageIndex = destinationStageIndex;
            CompletePreviousStagesForDeveloperJump(currentStageIndex);
            player?.GetComponent<MagnifierView>()?.UnlockMagnifier();
            magnifierSkillUnlocked = true;
            magnifierPickup?.SetAvailable(false);
            MovePlayerToCheckpoint(currentStageIndex);
            TelemetryManager.BeginCampaignStage(currentStageIndex + 1);
            RestoreColorForFinalStageIfNeeded();
        }

        /// <summary>
        /// Developer-panel shortcut: present Puzzle 4 as solved and run its normal
        /// heart, glass-fade, and world-colour reveal sequence. This is transient
        /// play-session state and deliberately does not write a checkpoint.
        /// </summary>
        public void CompleteFinalPuzzleForDeveloper()
        {
            if (stages.Count == 0 || completedStages == null) return;

            int finalStageIndex = stages.Count - 1;
            currentStageIndex = finalStageIndex;
            CompletePreviousStagesForDeveloperJump(finalStageIndex);
            magnifierSkillUnlocked = true;
            player?.GetComponent<MagnifierView>()?.UnlockMagnifier();
            magnifierPickup?.SetAvailable(false);
            MovePlayerToCheckpoint(finalStageIndex);

            // Show the final puzzle's completed presentation before the casing
            // disappears, then reuse the actual victory animation rather than a
            // separate developer-only visual path.
            stages[finalStageIndex].DialLock?.CompleteForProgressRestore();
            FinalHeartVictory victory = stages[finalStageIndex].GetComponentInChildren<FinalHeartVictory>(true);
            if (victory != null)
                victory.Play();
            else
                CompleteStage(finalStageIndex);
        }

        private void ApplyPendingDeveloperStageJump()
        {
            if (pendingDeveloperStageNumber < 1) return;

            currentStageIndex = Mathf.Clamp(pendingDeveloperStageNumber - 1, 0, stages.Count - 1);
            pendingDeveloperStageNumber = -1;
            CompletePreviousStagesForDeveloperJump(currentStageIndex);
            magnifierSkillUnlocked = true;
            player?.GetComponent<MagnifierView>()?.UnlockMagnifier();
            magnifierPickup?.SetAvailable(false);
        }

        private void CompletePreviousStagesForDeveloperJump(int destinationStageIndex)
        {
            for (int index = 0; index < destinationStageIndex; index++)
            {
                if (completedStages != null && index < completedStages.Length)
                    completedStages[index] = true;
                stages[index].ShellPuzzle?.CompleteForDeveloperSkip();
                stages[index].DialLock?.CompleteForProgressRestore();
                stages[index].CompletionBeacon?.CompleteForDeveloperSkip();
            }
            SyncLayeredMusicWithPuzzleProgress();
        }

        public void ReloadCheckpoint()
        {
            if (!enabled) return;
            currentStageIndex = Mathf.Clamp(PlayerPrefs.GetInt(CheckpointKey, currentStageIndex), 0, stages.Count - 1);
            RestoreCompletedStageProgress();
            magnifierSkillUnlocked = PlayerPrefs.GetInt(MagnifierSkillKey, 0) != 0 || currentStageIndex > 0;
            player?.GetComponent<MagnifierView>()?.SetMagnifierUnlocked(magnifierSkillUnlocked);
            if (magnifierSkillUnlocked)
            {
                magnifierPickup?.SetAvailable(false);
                MovePlayerToCheckpoint(currentStageIndex);
            }
            else
            {
                magnifierPickup?.SetAvailable(false);
                MovePlayerToCheckpoint(currentStageIndex);
            }
            TelemetryManager.BeginCampaignStage(currentStageIndex + 1);
            RestoreColorForFinalStageIfNeeded();
        }

        public void ResetSavedProgress()
        {
            PlayerPrefs.DeleteKey(CheckpointKey);
            PlayerPrefs.DeleteKey(MagnifierSkillKey);
            PlayerPrefs.DeleteKey(CompletedStagesKey);
            PlayerPrefs.Save();
        }

        private bool IsStageComplete(int stageIndex) =>
            completedStages != null && stageIndex >= 0 && stageIndex < completedStages.Length && completedStages[stageIndex];

        private void RestoreCompletedStageProgress()
        {
            if (completedStages == null) return;
            int progressMask = PlayerPrefs.GetInt(CompletedStagesKey, 0);
            for (int index = 0; index < completedStages.Length; index++)
                completedStages[index] = (progressMask & (1 << index)) != 0;

            // Existing saves used only a checkpoint. Treat prior checkpoint stages
            // as complete so they continue to load coherently after this upgrade.
            for (int index = 0; index < currentStageIndex; index++)
                completedStages[index] = true;
        }

        private void SaveProgress()
        {
            int progressMask = 0;
            if (completedStages != null)
                for (int index = 0; index < completedStages.Length; index++)
                    if (completedStages[index]) progressMask |= 1 << index;
            PlayerPrefs.SetInt(CompletedStagesKey, progressMask);
            PlayerPrefs.SetInt(CheckpointKey, currentStageIndex);
            PlayerPrefs.Save();
        }

        public void ResetProgress()
        {
            ResetSavedProgress();
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        private void RestoreColorForFinalStageIfNeeded()
        {
            if (currentStageIndex < stages.Count - 1 || !campaignComplete) return;
            MagnifierView magnifier = player != null ? player.GetComponent<MagnifierView>() : FindAnyObjectByType<MagnifierView>();
            magnifier?.RestoreWorldColor(player != null ? player.transform.position : transform.position);
        }

        private void MovePlayerToCheckpoint(int stageIndex)
        {
            if (player == null || stageIndex < 0 || stageIndex >= stages.Count) return;
            Transform checkpoint = stages[stageIndex].CheckpointSpawn;
            if (checkpoint == null) return;
            CharacterController controller = player.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            Vector3 spawnOffset = checkpointSpawnOffset;
            if (stageIndex == 0 && useOpeningTutorialSpawn)
                spawnOffset += checkpoint.TransformDirection(openingTutorialAdditionalOffset);
            Vector3 spawnPosition = checkpoint.position + spawnOffset;
            if (Physics.Raycast(
                    spawnPosition + Vector3.up * spawnGroundProbeStartHeight,
                    Vector3.down,
                    out RaycastHit groundHit,
                    spawnGroundProbeStartHeight + spawnGroundProbeDistance,
                    ~0,
                    QueryTriggerInteraction.Ignore))
            {
                spawnPosition.y = groundHit.point.y;
            }
            player.transform.SetPositionAndRotation(spawnPosition, checkpoint.rotation);
            if (controller != null) controller.enabled = true;
        }

        private void RequestUpcomingStageLoad(int stageIndex)
        {
            // Streaming will be added after the stage content is established. Keeping this hook here
            // lets us add additive loading later without changing the progression/checkpoint flow.
            if (!loadUpcomingStageWhenPreviousIsCompleted) return;
            Debug.Log($"Stage streaming is reserved for a future pass (requested stage {stageIndex + 1}).", this);
        }

        private void OnDestroy()
        {
            if (Active == this) Active = null;
        }

        private void OnApplicationQuit()
        {
            if (campaignComplete) ResetSavedProgress();
        }
    }
}
