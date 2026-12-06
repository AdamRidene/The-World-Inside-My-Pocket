using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PlayerHealthHearts : MonoBehaviour
{
    public static event Action<int, int> OnHeartsChanged;

    [Header("Hearts Settings")]
    [SerializeField] private int maxHearts = 3;
    [SerializeField] private float invulnerableDuration = 0.8f;

    [Header("Optional UI Heart Icons (Left to Right)")]
    [Tooltip("Assign your UI Image heart icons in order (Heart 1, Heart 2, Heart 3).")]
    [SerializeField] private Image[] heartImages;
    [SerializeField] private Color fullHeartColor = Color.white;
    [SerializeField] private Color emptyHeartColor = new Color(0.25f, 0.2f, 0.18f, 0.35f);

    [Header("Feedback & Game Over")]
    [SerializeField] private AudioClip hurtSfx;
    [SerializeField] private float reloadDelayOnZeroHearts = 0.6f;

    public int CurrentHearts { get; private set; }
    public int MaxHearts => maxHearts;

    private bool _isInvulnerable;
    private SpriteRenderer _playerSr;

    private void Awake()
    {
        CurrentHearts = maxHearts;
        _playerSr = GetComponentInChildren<SpriteRenderer>();
        RefreshHeartUI();
    }

    public void TakeDamageAndRespawn(Transform respawnPoint, int damage = 1)
    {
        if (_isInvulnerable) return;

        CurrentHearts = Mathf.Max(0, CurrentHearts - damage);
        RefreshHeartUI();
        OnHeartsChanged?.Invoke(CurrentHearts, maxHearts);

        if (hurtSfx != null)
            AudioSource.PlayClipAtPoint(hurtSfx, transform.position);

        if (CurrentHearts <= 0)
        {
            Debug.Log("[Health] 0 hearts left! Reloading level...");
            StartCoroutine(ReloadLevelRoutine());
            return;
        }

        if (respawnPoint != null)
        {
            Rigidbody2D rb = GetComponent<Rigidbody2D>();
            if (rb != null)
                rb.linearVelocity = Vector2.zero;

            transform.position = respawnPoint.position;
        }

        StartCoroutine(InvulnerabilityBlinkRoutine());
    }

    private void RefreshHeartUI()
    {
        if (heartImages == null || heartImages.Length == 0) return;

        for (int i = 0; i < heartImages.Length; i++)
        {
            if (heartImages[i] != null)
                heartImages[i].color = (i < CurrentHearts) ? fullHeartColor : emptyHeartColor;
        }
    }

    private IEnumerator InvulnerabilityBlinkRoutine()
    {
        _isInvulnerable = true;
        float elapsed = 0f;

        while (elapsed < invulnerableDuration)
        {
            elapsed += 0.1f;
            if (_playerSr != null)
                _playerSr.enabled = !_playerSr.enabled;
            yield return new WaitForSeconds(0.1f);
        }

        if (_playerSr != null)
            _playerSr.enabled = true;

        _isInvulnerable = false;
    }

    private IEnumerator ReloadLevelRoutine()
    {
        _isInvulnerable = true;
        yield return new WaitForSeconds(reloadDelayOnZeroHearts);
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}