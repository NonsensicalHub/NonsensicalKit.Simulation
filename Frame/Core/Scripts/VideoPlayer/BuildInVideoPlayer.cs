using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using UnityVideoPlayer = UnityEngine.Video.VideoPlayer;


namespace Frame.Core.VideoPlayer
{
public class BuildInVideoPlayer : MonoBehaviour, IVideoPlayer
{
    [SerializeField] private UnityVideoPlayer m_videoPlayer;
    [SerializeField] private Vector2Int m_renderTextureSize = new Vector2Int(1280, 720);

    private RenderTexture m_renderTexture;
    private RawImage m_image;
    private string _openedPath;

    private void Awake()
    {
        ConfigurePlayer();
    }

    private void OnDestroy()
    {
        if (m_videoPlayer != null)
        {
            m_videoPlayer.Stop();
            m_videoPlayer.targetTexture = null;
        }

        if (m_image != null && m_image.texture == m_renderTexture)
            m_image.texture = null;

        ReleaseRenderTexture();
    }

    public void Init(RawImage image)
    {
        m_image = image;
        BindImage();
    }

    public void Play()
    {
        BindImage();
        if (m_videoPlayer != null && !string.IsNullOrEmpty(m_videoPlayer.url) && !m_videoPlayer.isPlaying)
            m_videoPlayer.Play();
    }

    public void Open()
    {
        Play();
    }

    public void Open(string path)
    {
        if (m_videoPlayer == null || string.IsNullOrEmpty(path))
            return;

        EnsureRenderTexture();
        BindImage();

        if (_openedPath == path)
        {
            if (!m_videoPlayer.isPlaying)
                m_videoPlayer.Play();
            return;
        }

        _openedPath = path;
        m_videoPlayer.url = path;
        m_videoPlayer.Play();
    }

    public void Stop()
    {
        if (m_videoPlayer != null && (m_videoPlayer.isPlaying || m_videoPlayer.isPaused))
            m_videoPlayer.Stop();
    }

    private void ConfigurePlayer()
    {
        if (m_videoPlayer == null)
            return;

        m_videoPlayer.playOnAwake = false;
        m_videoPlayer.renderMode = VideoRenderMode.RenderTexture;
        m_videoPlayer.source = VideoSource.Url;
        m_videoPlayer.skipOnDrop = true;
        m_videoPlayer.waitForFirstFrame = true;
    }

    private void EnsureRenderTexture()
    {
        if (m_renderTexture != null)
            return;

        var w = Mathf.Max(1, m_renderTextureSize.x);
        var h = Mathf.Max(1, m_renderTextureSize.y);
        m_renderTexture = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32)
        {
            name = "BuildInVideoPlayer.RT",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            useMipMap = false,
            autoGenerateMips = false
        };
        m_renderTexture.Create();

        if (m_videoPlayer != null)
            m_videoPlayer.targetTexture = m_renderTexture;
    }

    private void BindImage()
    {
        EnsureRenderTexture();
        if (m_image != null && m_image.texture != m_renderTexture)
            m_image.texture = m_renderTexture;
    }

    private void ReleaseRenderTexture()
    {
        if (m_renderTexture == null)
            return;
        m_renderTexture.Release();
        Destroy(m_renderTexture);
        m_renderTexture = null;
    }
}
}
