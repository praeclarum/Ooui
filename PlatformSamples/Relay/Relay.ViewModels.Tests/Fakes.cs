using Relay.Core;

namespace Relay.ViewModels.Tests;

sealed class FixedClock : IClock
{
    public DateTimeOffset Now { get; set; } = new(2026, 12, 8, 10, 0, 0, TimeSpan.FromHours(1));
}

sealed class FakeDialogs : IDialogService
{
    public List<string> Shown { get; } = [];
    public bool ConfirmAnswer { get; set; } = true;
    public string? ChooseAnswer { get; set; }
    public IReadOnlyList<string>? LastOptions { get; private set; }

    public Task AlertAsync(string title, string message, string accept = "OK")
    {
        Shown.Add(title);
        return Task.CompletedTask;
    }

    public Task<bool> ConfirmAsync(string title, string message, string accept, string cancel)
    {
        Shown.Add(title);
        return Task.FromResult(ConfirmAnswer);
    }

    public Task<string?> ChooseAsync(string title, string cancel, IReadOnlyList<string> options, string? destructive = null)
    {
        Shown.Add(title);
        LastOptions = options;
        return Task.FromResult(ChooseAnswer);
    }
}

sealed class FakeNavigator : IRelayNavigator
{
    public List<string> Calls { get; } = [];
    public Task OpenTicketAsync(int number) { Calls.Add($"ticket:{number}"); return Task.CompletedTask; }
    public Task OpenCustomerAsync(string customerId) { Calls.Add($"customer:{customerId}"); return Task.CompletedTask; }
    public Task ShowInboxAsync() { Calls.Add("inbox"); return Task.CompletedTask; }
    public Task BackAsync() { Calls.Add("back"); return Task.CompletedTask; }
}

sealed class FakeTheme : IThemeService
{
    public string? Applied { get; private set; }
    public void Apply(string theme) => Applied = theme;
}

sealed class FakeDevice : IDeviceServices
{
    public List<string> Calls { get; } = [];
    public Attachment? NextAttachment { get; set; }
    public Task CopyAsync(string text) { Calls.Add($"copy:{text}"); return Task.CompletedTask; }
    public Task ShareAsync(string title, string text, string? link) { Calls.Add($"share:{title}"); return Task.CompletedTask; }
    public Task<Attachment?> PickAttachmentAsync() { Calls.Add("pick"); return Task.FromResult(NextAttachment); }
    public Task EmailAsync(string address, string subject) { Calls.Add($"email:{address}:{subject}"); return Task.CompletedTask; }
    public void Call(string phoneNumber) => Calls.Add($"call:{phoneNumber}");
}

sealed class FakeNetwork : INetworkStatus
{
    bool online = true;
    public bool IsOnline
    {
        get => online;
        set { online = value; Changed?.Invoke(this, EventArgs.Empty); }
    }
    public event EventHandler? Changed;
}

sealed class FakeEnvironment : IAppEnvironment
{
    public IReadOnlyList<EnvironmentDetail> Details { get; } = [new("Platform", "Test")];
}

sealed class Fixture
{
    public FixedClock Clock { get; } = new();
    public AgentService Agents { get; } = new();
    public CustomerService Customers { get; } = new();
    public TicketService Tickets { get; }
    public FakeDialogs Dialogs { get; } = new();
    public FakeNavigator Navigator { get; } = new();
    public FakeDevice Device { get; } = new();
    public FakeNetwork Network { get; } = new();

    public Fixture() => Tickets = new TicketService(Clock, Agents) { Latency = TimeSpan.Zero };

    public InboxViewModel Inbox() => new(Tickets, Customers, Agents, Dialogs, Navigator, Clock, Network);
    public TicketDetailViewModel Detail() => new(Tickets, Customers, Agents, Dialogs, Navigator, Clock, Device);
    public NewTicketViewModel NewTicket() => new(Tickets, Customers, Dialogs, Navigator, Clock, Device);
    public CustomersViewModel CustomerList() => new(Customers, Tickets, Navigator);
    public ReportsViewModel Reports() => new(Tickets, Customers, Agents, Navigator, Clock);
    public CustomerDetailViewModel CustomerDetail() => new(Customers, Tickets, Agents, Dialogs, Navigator, Clock, Device);
}
