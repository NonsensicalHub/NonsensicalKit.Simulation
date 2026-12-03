using System.Collections;
using NonsensicalKit.UGUI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;


namespace Frame.Core.VideoPlayer
{
public class SPElementVideoPlayer : NonsensicalUI
{
    [SerializeField] private bool localtest;
    [SerializeField] private bool m_useBuildInVideoPlayer;
    [SerializeField] private float _waitForToHide = 15f;
    [SerializeField] private TMP_Text _serialNumber;
    [SerializeField] private TMP_Text _descriptionText;
    [SerializeField] private GameObject m_playerPrefab;
    [SerializeField] private RawImage m_image;

    [SerializeField] private string[] localvideoFilePath;

    [ContextMenuItem("设置文本", "SetText")]
    Coroutine _coroutine;

    private ElementVideoInfo _infoTemp;
    private string _crtID;
    private IVideoPlayer _videoPlayer;
    private bool _inited;

    protected override void Awake()
    {
        Subscribe<ElementVideoInfo>("setTopforThisJKInfo", SetTopForThisJkInfo);
        BindPlayer();
    }

    protected override void Start()
    {
        ShowTopJk(false);
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        _coroutine = null;
        ShowTopJk(false);
    }

    private void BindPlayer()
    {
        if (m_playerPrefab == null)
            return;

        if (m_useBuildInVideoPlayer)
        {
            VideoPlayerComponentUtil.DestroyNonBuildInPlayers(m_playerPrefab);
            _videoPlayer = m_playerPrefab.GetComponentInChildren<BuildInVideoPlayer>(true);
        }
        else
        {
            VideoPlayerComponentUtil.DestroyBuildInPlayers(m_playerPrefab);
            _videoPlayer = VideoPlayerComponentUtil.GetPlayer(m_playerPrefab);
        }

        // Destroy 要到帧末才生效，先关掉未选中的播放器，避免抢画面、抢解码。
        foreach (var mb in m_playerPrefab.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (mb is IVideoPlayer && !ReferenceEquals(mb, _videoPlayer))
                mb.enabled = false;
        }
    }

    private void EnsureInit()
    {
        if (_inited || _videoPlayer == null)
            return;
        _videoPlayer.Init(m_image);
        _inited = true;
    }

    private void SetTopForThisJkInfo(ElementVideoInfo info)
    {
        Show(info);
        _infoTemp = info;
        if (_coroutine != null)
        {
            StopCoroutine(_coroutine);
            _coroutine = null;
        }

        if (gameObject.activeInHierarchy == false)
            return;
        _coroutine = StartCoroutine(DelayToHide());
    }

    private void Show(ElementVideoInfo info)
    {
        ShowTopJk(true);
        if (gameObject.activeInHierarchy == false)
            return;
        if (info == null || _crtID == info.Serial)
            return;

        _crtID = info.Serial;
        if (_serialNumber != null)
            _serialNumber.text = info.Serial;
        if (_descriptionText != null)
            _descriptionText.text = info.Description;

        var videoPath = ResolvePath(info);
        if (_videoPlayer == null || string.IsNullOrEmpty(videoPath))
            return;

        EnsureInit();
        _videoPlayer.Open(videoPath);
    }

    public void OnDoubleClick()
    {
        if (_infoTemp == null)
            return;
        Publish("ShowMonitoringWindow", _infoTemp);
    }

    private string ResolvePath(ElementVideoInfo info)
    {
        if (!localtest)
            return info.Url;

        var videoPath = string.IsNullOrEmpty(info.Url)
            ? Application.streamingAssetsPath + localvideoFilePath[Random.Range(0, localvideoFilePath.Length)]
            : info.Url;
        if (string.IsNullOrEmpty(info.Url))
            info.Url = videoPath;
        return videoPath;
    }

    IEnumerator DelayToHide()
    {
        yield return new WaitForSeconds(_waitForToHide);
        ShowTopJk(false);
    }

    private void ShowTopJk(bool tar)
    {
        if (tar)
        {
            if (!IsShow)
                ChangeSelf(true);
            return;
        }

        _crtID = string.Empty;
        _infoTemp = null;
        ChangeSelf(false);
        _videoPlayer?.Stop();
    }
}
}
