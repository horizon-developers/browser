namespace Horizon.Controls.WebContent;

internal static class GlobalEnvironment
{
    private static CoreWebView2Environment? Environment;
    private static Task<CoreWebView2Profile>? _defaultProfile;
    private static CoreWebView2Controller? _profileController;

    public static async Task<CoreWebView2Environment> GetDefault()
    {
        return Environment ??= await CreateEnvironment();
    }

    /// <summary>
    /// The profile every regular tab uses, for things that live on the profile rather than on a page,
    /// like the download folder or extensions. Works without any tab open. Call from the UI thread after the main window exists.
    /// </summary>
    public static Task<CoreWebView2Profile> GetDefaultProfileAsync()
    {
        if (_defaultProfile is null || _defaultProfile.IsFaulted)
        {
            _defaultProfile = CreateDefaultProfileAsync();
        }
        return _defaultProfile;
    }

    private static async Task<CoreWebView2Profile> CreateDefaultProfileAsync()
    {
        CoreWebView2Environment environment = await GetDefault();
        var parent = CoreWebView2ControllerWindowReference.CreateFromWindowHandle((ulong)WindowHelper.HWND);
        _profileController = await environment.CreateCoreWebView2ControllerAsync(parent);
        _profileController.IsVisible = false;
        return _profileController.CoreWebView2.Profile;
    }

    private static async Task<CoreWebView2Environment> CreateEnvironment()
    {
        CoreWebView2EnvironmentOptions options = new()
        {
            AreBrowserExtensionsEnabled = true,
            ScrollBarStyle = CoreWebView2ScrollbarStyle.FluentOverlay
        };
        var environment = await CoreWebView2Environment.CreateWithOptionsAsync(null, null, options);
#if DEBUG
        System.Diagnostics.Debug.WriteLine("WebView2 enviroment created!");
#endif
        return environment;
    }
}
