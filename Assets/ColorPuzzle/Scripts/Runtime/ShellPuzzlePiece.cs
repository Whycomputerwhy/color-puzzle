using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ColorPuzzle.Rendering;

namespace ColorPuzzle
{
    /// <summary>A numbered shell key or keyhole, with static pickup/placement state.</summary>
    public sealed class ShellPuzzlePiece : MonoBehaviour
    {
        public enum PieceKind { Keyhole, Key }

        [Header("Matching pair")]
        [SerializeField] private PieceKind kind;
        [Tooltip("Framed keys belong exclusively to the final dial puzzle.")]
        [SerializeField] private bool finalPuzzleKey;
        public bool IsFinalPuzzleKey => finalPuzzleKey;
        [SerializeField, Range(1, 4)] private int pairNumber = 1;
        [SerializeField, Min(0.1f)] private float fitDiameter = 0.5f;
        [Tooltip("Shown on the key's Color Pearl. A keyhole's Slot Rim reveals this color only after the puzzle is solved.")]
        [SerializeField] private Color pearlColor = Color.white;

        [Header("Key audio")]
        [SerializeField] private AudioClip pickupClip;
        [SerializeField, Range(0f, 1f)] private float pickupVolume = 0.16f;
        [SerializeField] private AudioClip dropClip;
        [SerializeField, Range(0f, 1f)] private float dropVolume = 0.18f;

        private Renderer[] visualRenderers;
        private Collider[] colliders;
        private ShellPuzzlePiece placedKey;
        private ShellPuzzlePiece temporaryKeyhole;
        private FinalDialKeySlot temporaryDialSlot;
        private bool correctlyMatched;
        private Transform originalParent;
        private Quaternion originalLocalRotation;
        private Vector3 originalLocalScale;
        private bool carried;
        private bool placed;
        private Collider ignoredPlayerCollider;
        private Coroutine collisionRestore;
        private AudioSource audioSource;

        public PieceKind Kind => kind;
        public int PairNumber => pairNumber;
        public float FitDiameter => fitDiameter;
        public Color PearlColor => pearlColor;
        public bool IsOccupied => placedKey != null;
        public ShellPuzzlePiece PlacedKey => placedKey;
        /// <summary>The Puzzle 4 dial slot this key is currently resting in, if any.</summary>
        public FinalDialKeySlot CurrentDialSlot => temporaryDialSlot;
        public bool IsCorrectlyFilled => placedKey != null && placedKey.correctlyMatched;
        public bool CanPickUp => kind == PieceKind.Key && !carried && !placed;
        public Renderer CueRenderer => transform.Find("Beige Cube")?.GetComponent<Renderer>();
        public Renderer PearlRenderer => transform.Find("Color Pearl")?.GetComponent<Renderer>();
        /// <summary>
        /// Returns the coloured focal detail for feedback pulses. Pearl keys use their
        /// pearl; Puzzle 2's patterned stones use each coloured pattern segment.
        /// </summary>
        public Renderer[] FeedbackRenderers
        {
            get
            {
                Renderer pearl = PearlRenderer;
                if (pearl != null) return new[] { pearl };

                List<Renderer> patterns = new List<Renderer>();
                foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
                    if (renderer.name.StartsWith("Pattern Segment")) patterns.Add(renderer);
                return patterns.ToArray();
            }
        }
        public Vector3 SlotPosition
        {
            get
            {
                Transform slot = transform.Find("Slot Recess");
                Renderer slotRenderer = slot != null ? slot.GetComponent<Renderer>() : null;
                return slotRenderer != null
                    ? new Vector3(slotRenderer.bounds.center.x, slotRenderer.bounds.max.y, slotRenderer.bounds.center.z)
                    : transform.position + Vector3.up * 1.5f;
            }
        }

        private void Awake()
        {
            originalParent = transform.parent;
            originalLocalRotation = transform.localRotation;
            originalLocalScale = transform.localScale;
            visualRenderers = GetComponentsInChildren<Renderer>(true);
            colliders = GetComponentsInChildren<Collider>(true);
            // Keyhole colours are intentionally withheld as puzzle information.
            // Their recesses reveal only after the full combination is complete.
            if (kind == PieceKind.Key)
                ApplyPearlColorToVisual();
            if (kind == PieceKind.Key)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = 0f;
            }
        }

        private void OnValidate()
        {
            if (kind == PieceKind.Key)
                ApplyPearlColorToVisual();
        }

        /// <summary>Reveals this keyhole's authored pearl colour after puzzle completion.</summary>
        public void RevealKeyholeColor()
        {
            if (kind == PieceKind.Keyhole)
                ApplyPearlColorToVisual();
        }

        private void ApplyPearlColorToVisual()
        {
            string visualName = kind == PieceKind.Key ? "Color Pearl" : "Slot Rim";
            Transform visual = transform.Find(visualName);
            if (visual == null) return;

            DualViewMaterial dualView = visual.GetComponent<DualViewMaterial>();
            if (dualView != null)
            {
                dualView.SetColorViewTint(pearlColor);
                return;
            }

            Renderer renderer = visual.GetComponent<Renderer>();
            if (renderer == null) return;
            MaterialPropertyBlock properties = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(properties);
            Material material = renderer.sharedMaterial;
            int property = material != null && material.HasProperty("_Color")
                ? Shader.PropertyToID("_Color") : Shader.PropertyToID("_BaseColor");
            if (material == null || !material.HasProperty(property)) return;
            properties.SetColor(property, pearlColor);
            renderer.SetPropertyBlock(properties);
        }

        public bool PickUp()
        {
            if (!CanPickUp) return false;
            return BeginCarryFromDialSlotOrWorld();
        }

        /// <summary>Moves a Puzzle 4 slot key into the carry state during a direct swap.</summary>
        public bool PickUpForDialSlotSwap()
        {
            if (kind != PieceKind.Key || carried ||
                (temporaryKeyhole == null && temporaryDialSlot == null)) return false;
            return BeginCarryFromDialSlotOrWorld();
        }

        private bool BeginCarryFromDialSlotOrWorld()
        {
            RestorePlayerCollision();
            if (temporaryKeyhole != null)
            {
                if (temporaryKeyhole.placedKey == this)
                    temporaryKeyhole.placedKey = null;
                temporaryKeyhole = null;
                correctlyMatched = false;
                transform.SetParent(originalParent, true);
            }
            if (temporaryDialSlot != null)
            {
                temporaryDialSlot.RemovePlacedKey(this);
                temporaryDialSlot = null;
                transform.SetParent(originalParent, true);
                // Dial slots have their own authored orientation. Returning a
                // slab to its scale-neutral source parent must also restore the
                // stone's intended orientation before it is carried or dropped.
                transform.localRotation = originalLocalRotation;
                transform.localScale = originalLocalScale;
            }
            carried = true;
            SetVisibleAndSolid(false);
            PlayPickupAudio();
            return true;
        }

        public void DropAt(Vector3 floorPoint, Collider playerCollider)
        {
            if (!carried) return;
            carried = false;
            FinishDrop(floorPoint + Vector3.up * 0.02f, playerCollider);
        }

        public void DropAnimated(Vector3 startPosition, Vector3 floorPoint,
            float duration, float fallExponent, Collider playerCollider)
        {
            if (!carried) return;
            carried = false;
            transform.position = startPosition;
            SetRenderersEnabled(true);
            SetCollidersEnabled(false);
            Vector3 restingPosition = floorPoint + Vector3.up * 0.02f;
            if (duration <= 0f)
                FinishDrop(restingPosition, playerCollider);
            else
                StartCoroutine(AnimateDrop(restingPosition, duration,
                    Mathf.Max(1f, fallExponent), playerCollider));
        }

        private IEnumerator AnimateDrop(Vector3 restingPosition, float duration,
            float fallExponent, Collider playerCollider)
        {
            Vector3 startPosition = transform.position;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                transform.position = Vector3.Lerp(startPosition, restingPosition,
                    Mathf.Pow(Mathf.Clamp01(elapsed / duration), fallExponent));
                yield return null;
            }
            FinishDrop(restingPosition, playerCollider);
        }

        private void FinishDrop(Vector3 restingPosition, Collider playerCollider)
        {
            transform.position = restingPosition;
            SetVisibleAndSolid(true);
            PlayDropAudio();
            if (playerCollider != null && OverlapsPlayer(playerCollider))
            {
                ignoredPlayerCollider = playerCollider;
                foreach (Collider pieceCollider in colliders)
                    if (pieceCollider != null)
                        Physics.IgnoreCollision(pieceCollider, playerCollider, true);
                collisionRestore = StartCoroutine(RestoreCollisionAfterPlayerExits());
            }
        }

        public void PlaceOn(ShellPuzzlePiece keyhole, bool correctMatch)
        {
            if (!carried || kind != PieceKind.Key || keyhole == null || keyhole.kind != PieceKind.Keyhole)
                return;
            RestorePlayerCollision();
            transform.SetParent(keyhole.transform, true);
            transform.position = keyhole.SlotPosition + Vector3.up * 0.02f;
            transform.rotation = keyhole.transform.rotation;
            carried = false;
            correctlyMatched = correctMatch;
            temporaryKeyhole = keyhole;
            keyhole.placedKey = this;
            // Every key stays pickable until the complete combination is confirmed.
            SetRenderersEnabled(true);
            SetCollidersEnabled(true);
            PlayDropAudio();
        }

        /// <summary>Places this reusable key into Puzzle 4's authored dial slot.</summary>
        public bool PlaceOnDialSlot(FinalDialKeySlot slot)
        {
            if (!carried || kind != PieceKind.Key || slot == null) return false;
            RestorePlayerCollision();

            // The authored dial slots are deliberately flattened with non-uniform
            // scale. Parenting a rotated stone to one transfers that scale into the
            // mesh and visibly stretches it. The slot reference below still owns the
            // placement state; the stone stays under its original scale-neutral root.
            transform.SetParent(originalParent, true);
            transform.SetPositionAndRotation(slot.KeyPosition, slot.KeyRotation);
            carried = false;
            correctlyMatched = false;
            temporaryDialSlot = slot;
            SetRenderersEnabled(true);
            SetCollidersEnabled(true);
            PlayDropAudio();
            return true;
        }

        public void LockPlacedKey()
        {
            if (kind != PieceKind.Keyhole || !IsCorrectlyFilled) return;
            placedKey.placed = true;
            placedKey.temporaryKeyhole = null;
            placedKey.SetCollidersEnabled(false);
        }

        /// <summary>Sets an already-authored matching key in place for developer stage skipping.</summary>
        public bool PlaceForDeveloper(ShellPuzzlePiece keyhole)
        {
            if (kind != PieceKind.Key || keyhole == null || keyhole.kind != PieceKind.Keyhole ||
                keyhole.placedKey != null) return false;

            RestorePlayerCollision();
            transform.SetParent(keyhole.transform, true);
            transform.position = keyhole.SlotPosition + Vector3.up * 0.02f;
            transform.rotation = keyhole.transform.rotation;
            carried = false;
            placed = false;
            correctlyMatched = true;
            temporaryKeyhole = keyhole;
            keyhole.placedKey = this;
            SetRenderersEnabled(true);
            SetCollidersEnabled(true);
            return true;
        }

        public Vector3 GetVisualCenterOffset()
        {
            bool found = false;
            Bounds bounds = default;
            foreach (Renderer visual in visualRenderers)
            {
                if (visual == null) continue;
                if (!visual.gameObject.activeInHierarchy) continue;
                if (!found) { bounds = visual.bounds; found = true; }
                else bounds.Encapsulate(visual.bounds);
            }
            return found ? bounds.center - transform.position : Vector3.up * 0.25f;
        }

        private void SetVisibleAndSolid(bool visible)
        {
            SetRenderersEnabled(visible);
            SetCollidersEnabled(visible);
        }

        private void SetRenderersEnabled(bool enabled)
        {
            // Some visual helpers are created and disposed at runtime. Keep the
            // key functional if one of those renderers was removed after Awake.
            foreach (Renderer visual in visualRenderers)
                if (visual != null) visual.enabled = enabled;
        }

        private void SetCollidersEnabled(bool enabled)
        {
            foreach (Collider pieceCollider in colliders)
                if (pieceCollider != null) pieceCollider.enabled = enabled;
        }

        private bool OverlapsPlayer(Collider playerCollider)
        {
            foreach (Collider pieceCollider in colliders)
                if (pieceCollider != null && pieceCollider.enabled &&
                    pieceCollider.bounds.Intersects(playerCollider.bounds))
                    return true;
            return false;
        }

        private IEnumerator RestoreCollisionAfterPlayerExits()
        {
            while (ignoredPlayerCollider != null && OverlapsPlayer(ignoredPlayerCollider))
                yield return new WaitForFixedUpdate();
            collisionRestore = null;
            RestorePlayerCollision();
        }

        private void RestorePlayerCollision()
        {
            if (collisionRestore != null)
            {
                StopCoroutine(collisionRestore);
                collisionRestore = null;
            }
            if (ignoredPlayerCollider != null)
                foreach (Collider pieceCollider in colliders)
                    if (pieceCollider != null)
                        Physics.IgnoreCollision(pieceCollider, ignoredPlayerCollider, false);
            ignoredPlayerCollider = null;
        }

        private void OnDisable() => RestorePlayerCollision();

        private void PlayPickupAudio()
        {
            GameAudioMaster master = GameAudioMaster.Instance;
            if (master != null && master.Library != null && master.PlaySfx(master.Library.pickupSand)) return;
            Play(pickupClip, pickupVolume);
        }

        private void PlayDropAudio()
        {
            GameAudioMaster master = GameAudioMaster.Instance;
            if (master != null && master.Library != null && master.PlaySfx(master.Library.dropSand)) return;
            Play(dropClip, dropVolume);
        }

        private void Play(AudioClip clip, float volume)
        {
            if (audioSource != null && clip != null)
                audioSource.PlayOneShot(clip, volume);
        }
    }
}
