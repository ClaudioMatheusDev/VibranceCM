namespace VibranceCM;

internal static class Program
{
    private const string MutexName = @"Local\VibranceCM.SingleInstance";
    private const string ShowEventName = @"Local\VibranceCM.Show";

    [STAThread]
    private static void Main(string[] args)
    {
        // Só uma instância: duas brigariam pelo controle da vibrância.
        using var mutex = new Mutex(initiallyOwned: true, MutexName, out bool isFirst);
        if (!isFirst)
        {
            // Pede para a instância que já está aberta mostrar a janela.
            if (EventWaitHandle.TryOpenExisting(ShowEventName, out var existing))
                using (existing) existing.Set();
            return;
        }

        using var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        bool forceMinimized = args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));

        // Erro em thread fora da UI derruba o processo: ao menos grava o log e devolve a tela ao normal.
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex) App.OnFatalException(ex);
        };

        var app = new App(forceMinimized);
        app.InitializeComponent();

        var registration = ThreadPool.RegisterWaitForSingleObject(showEvent,
            (_, _) => app.Dispatcher.BeginInvoke(app.ShowMainWindow),
            null, Timeout.Infinite, executeOnlyOnce: false);

        app.Run();
        registration.Unregister(null);
    }
}
