using UnityEngine;
using UnityEngine.Rendering.Universal;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Grand Belfry Victory Archway beside Golden Gear #3.
/// Unlocks once Puzzle 3 is solved, closing the playable loop via PaperFoldTransitionManager
/// (or SceneManager fallback if played directly from insideTower).
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class TowerVictoryPortal : MonoBehaviour
{
    [SerializeField] private string destinationSceneName = "Chapter2_Scene";
    [SerializeField] private string promptMessage = "[E] Proceed to Chapter 2";
    [SerializeField] private KeyCode interactKey = KeyCode.E;
    [SerializeField] private Light2D portalLight;
    [SerializeField] private ParticleSystem portalParticles;

    private bool _unlocked;
    private bool _playerInRange;
    private bool _transitionStarted;
    private GameObject _promptObj;
    private Vector3 _promptBasePos;

    private void Awake()
    {
        GetComponent<Collider2D>().isTrigger = true;
        SetUnlocked(false);
        BuildPrompt();
    }

    public void SetUnlocked(bool unlocked)
    {
        _unlocked = unlocked;
        if (portalLight != null)
            portalLight.intensity = unlocked ? 1.55f : 0.35f;

        if (portalParticles != null)
        {
            var em = portalParticles.emission;
            em.enabled = unlocked;
            if (unlocked) portalParticles.Emit(16);
        }
    }

    private void Update()
    {
        bool show = _unlocked && _playerInRange && !_transitionStarted;
        if (_promptObj != null)
        {
            if (_promptObj.activeSelf != show)
                _promptObj.SetActive(show);
            if (show)
                _promptObj.transform.localPosition = _promptBasePos + new Vector3(0f, Mathf.Sin(Time.time * 3.4f) * 0.07f, 0f);
        }

        if (show && WasInteractPressed())
        {
            _transitionStarted = true;
            PaperFoldTransitionManager.TransitionTo(destinationSceneName);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player")) _playerInRange = true;
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player")) _playerInRange = false;
    }

    private void BuildPrompt()
    {
        GameObject prompt = new GameObject("VictoryPortalPrompt");
        prompt.transform.SetParent(transform, false);
        _promptBasePos = new Vector3(0f, 2.5f, 0f);
        prompt.transform.localPosition = _promptBasePos;

        int fgId = SortingLayer.NameToID("Foreground");
        TextMesh tm = prompt.AddComponent<TextMesh>();
        Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (f != null) tm.font = f;
        tm.text = string.IsNullOrEmpty(promptMessage) ? "[E] Proceed to Chapter 2" : promptMessage;
        tm.fontStyle = FontStyle.Bold;
        tm.characterSize = 0.085f;
        tm.fontSize = 48;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = new Color(1f, 0.90f, 0.45f, 1f);

        MeshRenderer mr = prompt.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            if (tm.font != null && tm.font.material != null) mr.sharedMaterial = tm.font.material;
            if (fgId != 0) { mr.sortingLayerName = "Foreground"; mr.sortingOrder = 12; }
        }

        _promptObj = prompt;
        _promptObj.SetActive(false);
    }

    private bool WasInteractPressed()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.eKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(interactKey);
#else
        return false;
#endif
    }
}
