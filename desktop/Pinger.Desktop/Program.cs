namespace Pinger.Desktop;

internal static class Program
{
    private const string MutexName = @"Local\PingerDesktopTrayApp";
    private const string ShowEventName = @"Local\PingerDesktopShowSignal";

    [STAThread]
    private static void Main(string[] args)
    {
        bool startMinimized = args.Any(a =>
            string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase));

        using var mutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
        using var showSignal = new EventWaitHandle(
            initialState: false,
            EventResetMode.AutoReset,
            ShowEventName);

        if (!createdNew)
        {
            if (!startMinimized)
            {
                try
                {
                    showSignal.Set();
                }
                catch
                {
                    // Ignore if existing instance is exiting
                }
            }
            return;
        }

        ApplicationConfiguration.Initialize();
        using var context = new TrayAppContext(startMinimized, showSignal);
        Application.Run(context);
    }
}
