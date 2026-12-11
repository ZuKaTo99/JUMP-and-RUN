global using IImage = Microsoft.Maui.Graphics.IImage;
namespace JumpRun.Mobile;
public static class MauiProgram
{
    public static MauiApp CreateMauiApp()=>MauiApp.CreateBuilder().UseMauiApp<App>().Build();
}
public sealed class App : Application
{
    protected override Window CreateWindow(IActivationState state)
    {
        var page=new GamePage();var window=new Window(page);
        window.Stopped+=(_,__)=>page.Suspend();
        window.Resumed+=(_,__)=>page.Restored();
        return window;
    }
}
