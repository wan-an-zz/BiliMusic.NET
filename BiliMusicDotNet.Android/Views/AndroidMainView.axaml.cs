using Avalonia.Controls;
using BiliMusicDotNet.Controls.Toast;
using BiliMusicDotNet.Services;
using BiliMusicDotNet.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace BiliMusicDotNet.Android.Views;

public partial class AndroidMainView : UserControl
{
    public AndroidMainView()
    {
        InitializeComponent();

        DataContext = App.Services!.GetRequiredService<MainViewModel>();

        // Toast 宿主由容器持有：Activity 重建时先把它从旧视图摘下来，再挂到新视图。
        var presenter = App.Services.GetRequiredService<CherylToastPresenter>();
        if (presenter.Parent is Panel previous)
        {
            previous.Children.Remove(presenter);
        }

        ToastSurface.Children.Add(presenter);
        App.Services.GetRequiredService<CherylToastService>().Attach(presenter);
    }
}
