using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

public class PrologueVideoController : MonoBehaviour
{
    public VideoPlayer videoPlayer;
    public string nextSceneName = "1st_scene";

    [Header("Optional Skip")]
    public bool allowSkip = true;
    public float skipUnlockDelay = 1f; // Prevents the StartMenu key press from skipping frame 1

    private float elapsedTime;
    private bool isLoadingNextScene;

    void Awake()
    {
        if (videoPlayer == null)
            videoPlayer = GetComponent<VideoPlayer>();
    }

    void OnEnable()
    {
        if (videoPlayer != null)
            videoPlayer.loopPointReached += OnVideoFinished;
    }

    void OnDisable()
    {
        if (videoPlayer != null)
            videoPlayer.loopPointReached -= OnVideoFinished;
    }

    void Update()
    {
        if (!allowSkip || isLoadingNextScene) return;

        elapsedTime += Time.deltaTime;
        if (elapsedTime >= skipUnlockDelay &&
            (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Return)))
        {
            LoadNextScene();
        }
    }

    private void OnVideoFinished(VideoPlayer vp)
    {
        LoadNextScene();
    }

    private void LoadNextScene()
    {
        if (isLoadingNextScene) return;
        isLoadingNextScene = true;
        SceneManager.LoadScene(nextSceneName);
    }
}
