using System.Reflection;
using System.Windows;
using GigaBench.Services;

namespace GigaBench;

public partial class App : Application
{
    public static string Version { get; } =
        Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += (_, args) =>
        {
            StatusService.Instance.Error(Loc.Instance.Format("Status_Error", args.Exception.Message));
            MessageBox.Show(args.Exception.Message, Loc.Instance["Error_Title"],
                MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            StatusService.Instance.Error(Loc.Instance.Format("Status_Error", args.ExceptionObject));

        SettingsService.Instance.Load();
        Loc.Instance.Language = SettingsService.Instance.Current.Language;
        GameLibrary.Instance.LoadCache();
        HelixManager.Instance.Refresh();

        base.OnStartup(e);

        StatusService.Instance.Info(Loc.Instance.Format("Status_Started", Version));
        var gpu = GpuDetector.Primary();
        if (gpu != null)
            StatusService.Instance.Info(Loc.Instance.Format("Gpu_Detected", gpu.Name, gpu.DriverVersion));
        StatusService.Instance.Success(Loc.Instance["Status_Ready"]);
        GameWatcher.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        GameWatcher.Stop();
        base.OnExit(e);
    }

    /// <summary>Changes the interface language everywhere and saves it.</summary>
    public static void SetLanguage(string lang)
    {
        if (Loc.Instance.Language == lang) return;
        Loc.Instance.Language = lang;
        SettingsService.Instance.Current.Language = Loc.Instance.Language;
        SettingsService.Instance.Save();
        StatusService.Instance.Success(Loc.Instance["Status_LangChanged"]);
    }
}
