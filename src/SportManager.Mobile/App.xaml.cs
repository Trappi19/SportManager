namespace SportManager.Mobile;

public partial class App : Application
{
    private readonly IServiceProvider services;

    public App(IServiceProvider services)
    {
        InitializeComponent();
        this.services = services;
        UserAppTheme = AppTheme.Dark;
    }

    protected override Window CreateWindow(IActivationState? activationState)
        => new(services.GetRequiredService<AppShell>()) { Title = "SportManager", Width = 480, Height = 860 };
}
