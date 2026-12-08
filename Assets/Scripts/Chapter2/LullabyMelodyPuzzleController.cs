using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Orchestrates Puzzle #1 ("The Whispering Lullaby Score") inside Puzzle Bay I:
/// 1) Tracks discovery of the 4 scattered Lost Echo Notes (I..IV).
/// 2) When Sami touches or interacts with Resonance Nodes in rising pitch order (I -> II -> III -> IV),
///    weaves a glowing live Golden Thread from the active node directly to Sami until all 4 link!
/// 3) Lets Sami press [E] at the Music-Box Comb Shrine anytime to hear & see the Lullaby clue preview.
/// 4) On completion: plays the Lullaby Anthem, celebrates with Luma, blooms Bay I flowers,
///    and unseals the East Harmonic Vine Barrier opening Zone 3 -> 6!
/// </summary>
public class LullabyMelodyPuzzleController : MonoBehaviour
{
    [Header("Puzzle Entities")]
    [SerializeField] private LullabyResonanceNode[] nodes; // Ordered 0..3 (I..IV)
    [SerializeField] private Transform shrinePreviewAnchor;
    [SerializeField] private GameObject harmonicExitBarrier;
    [SerializeField] private GameObject barrierPromptObj;
    [SerializeField] private GameObject shrinePromptObj;
    [SerializeField] private LumaCompanionWorld lumaCompanion;

    [Header("Visual Feedback & HUD")]
    [SerializeField] private LineRenderer activePlayerThread;
    [SerializeField] private LineRenderer completedConstellationLine;
    [SerializeField] private Text hudStatusText;
    [SerializeField] private Sprite[] celebrationSprites;

    public int NotesCollectedCount => _notesCollectedCount;
    public int LinkedStepCount => _linkedCount;
    public bool IsSolved => _isSolved;

    private bool[] _unlocked = new bool[4];
    private int _notesCollectedCount;
    private int _linkedCount; // 0=none, 1=Node I active, 2=I->II linked, ..., 4=all I->II->III->IV complete!
    private bool _isSolved;
    private Transform _player;
    private bool _playerNearShrine;
    private bool _isPlayingPreview;
    private float _lastInteractTime = -10f;

    private void Awake()
    {
        if (activePlayerThread != null) activePlayerThread.positionCount = 0;
        if (completedConstellationLine != null) completedConstellationLine.positionCount = 0;
        RefreshHudText();
    }

    private void Start()
    {
        var p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) _player = p.transform;
    }

    private void Update()
    {
        if (_player == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) _player = p.transform;
        }

        // Keep live Golden Thread stretching gracefully from last linked node -> Sami's lantern center!
        if (!_isSolved && _linkedCount > 0 && _linkedCount < 4 && activePlayerThread != null && _player != null)
        {
            Vector3 from = nodes[_linkedCount - 1].transform.position;
            Vector3 to = _player.position + Vector3.up * 0.6f;
            DrawCurvedString(activePlayerThread, from, to);
        }
        else if (activePlayerThread != null && activePlayerThread.positionCount > 0)
        {
            activePlayerThread.positionCount = 0;
        }

        // Comb Shrine proximity preview ("[E] Hear the Lullaby Score")
        if (!_isSolved && shrinePreviewAnchor != null && _player != null)
        {
            float distSq = (_player.position - shrinePreviewAnchor.position).sqrMagnitude;
            _playerNearShrine = distSq <= 9.5f;
            if (shrinePromptObj != null && shrinePromptObj.activeSelf != _playerNearShrine)
                shrinePromptObj.SetActive(_playerNearShrine);

            if (_playerNearShrine && !_isPlayingPreview && Time.time - _lastInteractTime > 0.6f && WasInteractPressed())
            {
                _lastInteractTime = Time.time;
                StartCoroutine(PlayMelodyCluePreviewRoutine());
            }
        }
        else if (shrinePromptObj != null && shrinePromptObj.activeSelf)
        {
            shrinePromptObj.SetActive(false);
        }

        // Barrier prompt visibility when player walks up before solving
        if (!_isSolved && harmonicExitBarrier != null && barrierPromptObj != null && _player != null)
        {
            float dx = Mathf.Abs(_player.position.x - harmonicExitBarrier.transform.position.x);
            bool showBarPrompt = dx < 3.6f;
            if (barrierPromptObj.activeSelf != showBarPrompt)
                barrierPromptObj.SetActive(showBarPrompt);
        }
    }

    public void RegisterNoteCollected(int noteIndex)
    {
        int idx = Mathf.Clamp(noteIndex, 0, 3);
        if (!_unlocked[idx])
        {
            _unlocked[idx] = true;
            _notesCollectedCount++;
            if (nodes != null && idx < nodes.Length && nodes[idx] != null)
                nodes[idx].SetUnlocked(true);
        }

        RefreshHudText();

        // Automatically preview the melody once all 4 notes are unlocked!
        if (_notesCollectedCount == 4 && !_isSolved)
        {
            if (lumaCompanion != null) lumaCompanion.PlayHappySpin();
            StartCoroutine(PlayMelodyCluePreviewRoutine());
        }
    }

    public void OnPlayerTouchedNode(LullabyResonanceNode node)
    {
        if (_isSolved || node == null) return;

        int idx = node.NodeIndex;
        if (!node.IsUnlocked)
        {
            // Audible gentle mute click so player knows this node needs its scattered Echo Note first
            AudioClip mute = LullabyAudioSynth.GetThreadMistakeClip();
            if (mute != null) AudioSource.PlayClipAtPoint(mute, node.transform.position, 0.25f);
            return;
        }

        // Already the most recent node in our chain? Play its pitch as tactile confirmation
        if (_linkedCount > 0 && idx == _linkedCount - 1)
            return;

        // Exact next harmonic step expected! (_linkedCount = 0 expects Node 0 [I], 1 expects Node 1 [II], ...)
        if (idx == _linkedCount)
        {
            _linkedCount++;
            node.SetLinked(true);
            node.PulsePreviewFlash();
            UpdateCompletedLine();
            RefreshHudText();

            if (_linkedCount == 4)
                StartCoroutine(SolveSequenceRoutine());
        }
        else if (_linkedCount > 0)
        {
            // Out-of-order link: if touching Node 0 [I], cleanly restart chain at 1; otherwise gently reset chain!
            AudioClip miss = LullabyAudioSynth.GetThreadMistakeClip();
            if (miss != null) AudioSource.PlayClipAtPoint(miss, node.transform.position, 0.42f);

            ResetLinks();
            if (idx == 0)
            {
                _linkedCount = 1;
                nodes[0].SetLinked(true);
                nodes[0].PulsePreviewFlash();
            }
            UpdateCompletedLine();
            RefreshHudText();
        }
        else
        {
            // Player touched Node II/III/IV before starting at Node I: play that note's pitch as an auditory hint!
            node.PulsePreviewFlash();
        }
    }

    private void ResetLinks()
    {
        _linkedCount = 0;
        if (nodes != null)
            for (int i = 0; i < nodes.Length; i++)
                if (nodes[i] != null) nodes[i].SetLinked(false);
    }

    private void UpdateCompletedLine()
    {
        if (completedConstellationLine == null) return;
        if (_linkedCount < 2)
        {
            completedConstellationLine.positionCount = 0;
            return;
        }

        var pts = new List<Vector3>();
        for (int i = 0; i < _linkedCount - 1; i++)
            AppendCurvedSegment(pts, nodes[i].transform.position, nodes[i + 1].transform.position, 10);

        completedConstellationLine.positionCount = pts.Count;
        completedConstellationLine.SetPositions(pts.ToArray());
    }

    private static void DrawCurvedString(LineRenderer lr, Vector3 a, Vector3 b)
    {
        var pts = new List<Vector3>(14);
        AppendCurvedSegment(pts, a, b, 12);
        lr.positionCount = pts.Count;
        lr.SetPositions(pts.ToArray());
    }

    private static void AppendCurvedSegment(List<Vector3> pts, Vector3 a, Vector3 b, int steps)
    {
        Vector3 mid = (a + b) * 0.5f + Vector3.up * 0.45f;
        for (int i = 0; i <= steps; i++)
        {
            float u = (float)i / steps;
            float omt = 1f - u;
            Vector3 p = omt * omt * a + 2f * omt * u * mid + u * u * b;
            p.z = -0.05f;
            pts.Add(p);
        }
    }

    private IEnumerator PlayMelodyCluePreviewRoutine()
    {
        if (_isPlayingPreview || nodes == null) yield break;
        _isPlayingPreview = true;
        for (int i = 0; i < nodes.Length; i++)
        {
            if (nodes[i] != null) nodes[i].PulsePreviewFlash();
            yield return new WaitForSeconds(0.38f);
        }
        _isPlayingPreview = false;
    }

    private IEnumerator SolveSequenceRoutine()
    {
        _isSolved = true;
        RefreshHudText();

        AudioClip anthem = LullabyAudioSynth.GetPuzzleSolvedAnthem();
        if (anthem != null && shrinePreviewAnchor != null)
            AudioSource.PlayClipAtPoint(anthem, shrinePreviewAnchor.position, 0.78f);

        if (lumaCompanion != null)
            lumaCompanion.PlayHappySpin();

        // Spawn shimmering celebration bursts above all 4 linked nodes & barrier
        if (celebrationSprites != null && celebrationSprites.Length > 0 && nodes != null)
        {
            foreach (var n in nodes)
            {
                if (n == null) continue;
                for (int k = 0; k < 5; k++)
                {
                    Sprite spr = celebrationSprites[Random.Range(0, celebrationSprites.Length)];
                    if (spr == null) continue;
                    GameObject m = new GameObject("SolvedStarMote");
                    m.transform.position = n.transform.position;
                    m.transform.localScale = Vector3.one * Random.Range(0.28f, 0.46f);
                    var sr = m.AddComponent<SpriteRenderer>();
                    sr.sprite = spr;
                    sr.sortingLayerName = "Foreground";
                    sr.sortingOrder = 22;
                    sr.color = new Color(1f, 0.92f, 0.56f, 1f);
                    StartCoroutine(FloatSolvedMote(m, sr));
                }
            }
        }

        // Dissolve Harmonic Exit Barrier cleanly
        if (harmonicExitBarrier != null)
        {
            if (barrierPromptObj != null) barrierPromptObj.SetActive(false);
            foreach (var c in harmonicExitBarrier.GetComponentsInChildren<Collider2D>())
                c.enabled = false;

            var srs = harmonicExitBarrier.GetComponentsInChildren<SpriteRenderer>();
            float dur = 0.75f;
            float t = 0f;
            Vector3 baseScale = harmonicExitBarrier.transform.localScale;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                harmonicExitBarrier.transform.position += Vector3.up * 1.4f * Time.deltaTime;
                harmonicExitBarrier.transform.localScale = baseScale * (1f + 0.12f * u);
                foreach (var sr in srs)
                {
                    Color sc = sr.color;
                    sc.a = 1f - u;
                    sr.color = sc;
                }
                yield return null;
            }
            harmonicExitBarrier.SetActive(false);
        }
    }

    private static IEnumerator FloatSolvedMote(GameObject m, SpriteRenderer sr)
    {
        float t = 0f, life = 1.15f;
        float vx = Random.Range(-1.4f, 1.4f), vy = Random.Range(1.6f, 3.0f);
        Color sc = sr.color;
        while (t < life && m != null)
        {
            t += Time.deltaTime;
            float u = t / life;
            m.transform.position += new Vector3(vx, vy * (1f - u * 0.5f), 0f) * Time.deltaTime;
            Color c = sc; c.a = 1f - u * u; sr.color = c;
            yield return null;
        }
        if (m != null) Destroy(m);
    }

    private void RefreshHudText()
    {
        if (hudStatusText == null) return;
        if (_isSolved)
            hudStatusText.text = "Lullaby Score Restored  (I-II-III-IV)  •  Crossing Unsealed";
        else if (_notesCollectedCount < 4)
            hudStatusText.text = $"Lost Echo Notes: {_notesCollectedCount} / 4  •  Explore to awaken chimes";
        else
            hudStatusText.text = $"Link Lullaby Chimes in Order: {_linkedCount} / 4  (I -> II -> III -> IV)";
    }

    private static bool WasInteractPressed()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.eKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.E);
#else
        return false;
#endif
    }
}
