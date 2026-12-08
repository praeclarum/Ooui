using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Relay.Core;

namespace Relay.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    readonly ISettingsService settings;
    readonly IThemeService theme;
    readonly IDialogService dialogs;
    readonly IAgentService agents;
    bool loading;

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges), nameof(SignatureCount))] private string signature = string.Empty;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges))] private bool notifyNewTickets;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges))] private bool notifyMentions;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges))] private TimeSpan digestTime;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges))] private bool quietHours;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges))] private TimeSpan quietFrom;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges))] private TimeSpan quietUntil;
    string themeName = "System";
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges), nameof(AutoCloseLabel))] private double autoCloseDays;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges), nameof(ChannelSummary))] private bool emailChannel;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges), nameof(ChannelSummary))] private bool chatChannel;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges), nameof(ChannelSummary))] private bool phoneChannel;

    readonly IAppEnvironment environment;

    public SettingsViewModel(ISettingsService settings, IThemeService theme, IDialogService dialogs, IAgentService agents, IAppEnvironment environment)
    {
        this.environment = environment;
        this.settings = settings;
        this.theme = theme;
        this.dialogs = dialogs;
        this.agents = agents;
        Load(settings.Current);
    }

    public IReadOnlyList<string> Themes => RelaySettings.Themes;
    public IReadOnlyList<EnvironmentDetail> EnvironmentDetails => environment.Details;
    public string AgentName => agents.Current.Name;
    public string AgentInitials => agents.Current.Initials;
    public string SignatureCount => $"{Signature.Length} / 400";
    public string AutoCloseLabel => AutoCloseDays == 1 ? "after 1 day" : $"after {AutoCloseDays:0} days";
    public string ChannelSummary => string.Join(", ", new[] { (EmailChannel, "email"), (ChatChannel, "chat"), (PhoneChannel, "phone") }
        .Where(channel => channel.Item1).Select(channel => channel.Item2)) is { Length: > 0 } list ? $"Customers can reach you by {list}." : "Customers cannot reach you right now.";

    /// <summary>The theme picker's value. It applies at once, so the agent sees the result before saving.</summary>
    public string Theme
    {
        get => themeName;
        set
        {
            if (themeName == value)
                return;
            themeName = value;
            theme.Apply(value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasChanges));
        }
    }

    public bool HasChanges
    {
        get
        {
            if (loading)
                return false;
            var saved = settings.Current;
            return Signature != saved.Signature || NotifyNewTickets != saved.NotifyNewTickets || NotifyMentions != saved.NotifyMentions ||
                DigestTime != saved.DigestTime || QuietHours != saved.QuietHours || QuietFrom != saved.QuietFrom || QuietUntil != saved.QuietUntil ||
                Theme != saved.Theme || (int)AutoCloseDays != saved.AutoCloseDays || EmailChannel != saved.EmailChannel ||
                ChatChannel != saved.ChatChannel || PhoneChannel != saved.PhoneChannel;
        }
    }

    void Load(RelaySettings value)
    {
        loading = true;
        Signature = value.Signature;
        NotifyNewTickets = value.NotifyNewTickets;
        NotifyMentions = value.NotifyMentions;
        DigestTime = value.DigestTime;
        QuietHours = value.QuietHours;
        QuietFrom = value.QuietFrom;
        QuietUntil = value.QuietUntil;
        Theme = value.Theme;
        AutoCloseDays = value.AutoCloseDays;
        EmailChannel = value.EmailChannel;
        ChatChannel = value.ChatChannel;
        PhoneChannel = value.PhoneChannel;
        loading = false;
        OnPropertyChanged(string.Empty);
    }

    [RelayCommand]
    async Task Save()
    {
        if (Signature.Length > 400)
        {
            await dialogs.AlertAsync("Signature too long", "Keep the signature under 400 characters.");
            return;
        }
        settings.Save(new RelaySettings
        {
            Signature = Signature,
            NotifyNewTickets = NotifyNewTickets,
            NotifyMentions = NotifyMentions,
            DigestTime = DigestTime,
            QuietHours = QuietHours,
            QuietFrom = QuietFrom,
            QuietUntil = QuietUntil,
            Theme = Theme,
            AutoCloseDays = (int)AutoCloseDays,
            EmailChannel = EmailChannel,
            ChatChannel = ChatChannel,
            PhoneChannel = PhoneChannel,
        });
        OnPropertyChanged(nameof(HasChanges));
        await dialogs.AlertAsync("Settings saved", "Your preferences apply from now on.");
    }

    [RelayCommand]
    async Task Revert()
    {
        if (!HasChanges || !await dialogs.ConfirmAsync("Revert changes?", "Your unsaved settings go back to the last saved state.", "Revert", "Cancel"))
            return;
        Load(settings.Current);
    }
}
