using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace Astroport;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            Avalonia.Threading.Dispatcher.UIThread.UnhandledException += (_, e) => { Headless.Error(e.Exception); Headless.Fell(e.Exception); e.Handled = true; desktop.Shutdown(1); };
            Session.Current.Meet();
            desktop.MainWindow = new Ui.Shell();
#if DEBUGSHOTS
            Ui.Probe.Attach(desktop.MainWindow);
#endif
        }
        base.OnFrameworkInitializationCompleted();
    }
}
