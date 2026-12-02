namespace Horizon.Core;

public static class WebView2ProfileHelper
{
    public static async Task ClearAllProfileDataAsync()
    {
        CoreWebView2Profile profile = await GlobalEnvironment.GetDefaultProfileAsync();
        await profile.ClearBrowsingDataAsync();
        File.Delete(FavoritesHelper.FavoritesFilePath);
        MainViewModel.MainVM.FavoritesList.Clear();
    }
}