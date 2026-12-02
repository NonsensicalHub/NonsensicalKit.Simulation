#if UNITY_EDITOR || UNITY_STANDALONE_WIN
using System;
using System.Reflection;
using NonsensicalKit.UGUI;
using UnityEngine;

/// <summary>
/// WebBrowser 的 Standalone 对接。通过反射使用 Vuplex，避免 Core asmdef 硬依赖 Plugins 脚本程序集。
/// 宿主需提供 Assets/Plugins/Vuplex，并在 Resources 放置 CanvasWebViewPrefab。
/// </summary>

namespace Frame.Core.Component
{
public partial class WebBrowser
{
    public UnityEngine.Component m_WebViewPrefab;

    private static readonly Type CanvasWebViewPrefabType =
        Type.GetType("Vuplex.WebView.CanvasWebViewPrefab, Assembly-CSharp-firstpass")
        ?? Type.GetType("Vuplex.WebView.CanvasWebViewPrefab, Assembly-CSharp")
        ?? Type.GetType("Vuplex.WebView.CanvasWebViewPrefab");

    // Vuplex.BaseWebViewPrefab.InitialUrl 是字段，不是属性。
    private static readonly FieldInfo InitialUrlField =
        CanvasWebViewPrefabType?.GetField("InitialUrl", BindingFlags.Instance | BindingFlags.Public);

    private static readonly PropertyInfo WebViewProperty =
        CanvasWebViewPrefabType?.GetProperty("WebView", BindingFlags.Instance | BindingFlags.Public);

    private static readonly EventInfo InitializedEvent =
        CanvasWebViewPrefabType?.GetEvent("Initialized", BindingFlags.Instance | BindingFlags.Public);

    private static readonly MethodInfo LoadUrlMethod =
        WebViewProperty?.PropertyType.GetMethod("LoadUrl", new[] { typeof(string) });

    private bool _waitingForInit;

    private partial void Init()
    {
        if (CanvasWebViewPrefabType == null)
        {
            Debug.LogWarning("[WebBrowser] 未检测到 Vuplex.WebView.CanvasWebViewPrefab，请安装 Vuplex 插件。");
            return;
        }

        if (m_WebViewPrefab == null)
        {
            var g = Resources.Load<GameObject>("CanvasWebViewPrefab");
            if (g == null)
            {
                Debug.LogWarning("[WebBrowser] Canvas WebView prefab could not be found.");
                return;
            }

            var gg = Instantiate(g, this.transform);
            var rt = gg.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.Stretch();
            }

            m_WebViewPrefab = gg.GetComponent(CanvasWebViewPrefabType);
            if (m_WebViewPrefab == null)
            {
                Debug.LogWarning("[WebBrowser] CanvasWebViewPrefab component missing on prefab.");
                return;
            }
        }

        // 初始化完成前 WebView 为 null；写入 InitialUrl，Vuplex 会在 Initialized 后自动加载。
        InitialUrlField?.SetValue(m_WebViewPrefab, URL);
    }

    private partial string DealWithUrl(string url)
    {
        return m_urlType switch
        {
            UrlType.Http => url,
            UrlType.StreamingAssets => $"streaming-assets://{url}",
            UrlType.File => $"file://{url}",
            _ => throw new ArgumentOutOfRangeException()
        };
    }

    public partial void LoadUrl(string url)
    {
        if (string.IsNullOrEmpty(url))
        {
            Debug.LogWarning("url is null or empty");
            return;
        }

        URL = url;
        if (m_WebViewPrefab == null || CanvasWebViewPrefabType == null)
        {
            Debug.LogWarning("[WebBrowser] WebView not ready.");
            return;
        }

        // 尚未初始化时更新 InitialUrl，避免这次 LoadUrl 被丢掉。
        InitialUrlField?.SetValue(m_WebViewPrefab, URL);

        if (!TryInvokeLoadUrl())
            SubscribeLoadWhenInitialized();
    }

    private bool TryInvokeLoadUrl()
    {
        var webView = WebViewProperty?.GetValue(m_WebViewPrefab, null);
        if (webView == null)
            return false;

        if (LoadUrlMethod == null)
        {
            Debug.LogWarning($"[WebBrowser] LoadUrl(string) not found on {webView.GetType().FullName}.");
            return true;
        }

        LoadUrlMethod.Invoke(webView, new object[] { URL });
        return true;
    }

    private void SubscribeLoadWhenInitialized()
    {
        if (_waitingForInit || InitializedEvent == null || m_WebViewPrefab == null)
            return;

        _waitingForInit = true;
        EventHandler handler = null;
        handler = (_, _) =>
        {
            InitializedEvent.RemoveEventHandler(m_WebViewPrefab, handler);
            _waitingForInit = false;
            TryInvokeLoadUrl();
        };
        InitializedEvent.AddEventHandler(m_WebViewPrefab, handler);
    }
}
}
#endif
