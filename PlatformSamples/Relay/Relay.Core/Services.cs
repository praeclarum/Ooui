namespace Relay.Core;

public interface IClock
{
    DateTimeOffset Now { get; }
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset Now => DateTimeOffset.Now;
}

/// <summary>Alerts and choices the view models ask for; the MAUI app shows them with DisplayAlert and DisplayActionSheet.</summary>
public interface IDialogService
{
    Task AlertAsync(string title, string message, string accept = "OK");
    Task<bool> ConfirmAsync(string title, string message, string accept, string cancel);
    Task<string?> ChooseAsync(string title, string cancel, IReadOnlyList<string> options, string? destructive = null);
}

public interface IRelayNavigator
{
    Task OpenTicketAsync(int number);
    Task OpenCustomerAsync(string customerId);
    Task ShowInboxAsync();
    Task BackAsync();
}

public interface IThemeService
{
    void Apply(string theme);
}

/// <summary>What the device does for the view models: the clipboard, sharing, picking files, mail and calls.</summary>
public interface IDeviceServices
{
    Task CopyAsync(string text);
    Task ShareAsync(string title, string text, string? link);
    /// <summary>Lets the agent pick a file; null when they cancel.</summary>
    Task<Attachment?> PickAttachmentAsync();
    Task EmailAsync(string address, string subject);
    void Call(string phoneNumber);
}

/// <summary>Whether the device is online, and when that changes.</summary>
public interface INetworkStatus
{
    bool IsOnline { get; }
    event EventHandler? Changed;
}

/// <summary>Describes the app and the device it runs on, for the Settings page.</summary>
public interface IAppEnvironment
{
    IReadOnlyList<EnvironmentDetail> Details { get; }
}

/// <summary>Small values that outlive the app; the MAUI app keeps them in Preferences.</summary>
public interface IKeyValueStore
{
    string? Get(string key);
    void Set(string key, string value);
}

public sealed class MemoryKeyValueStore : IKeyValueStore
{
    readonly Dictionary<string, string> values = new();
    public string? Get(string key) => values.TryGetValue(key, out var value) ? value : null;
    public void Set(string key, string value) => values[key] = value;
}

public interface IAgentService
{
    IReadOnlyList<Agent> GetAll();
    Agent Current { get; }
    Agent? Find(string? id);
}

public interface ICustomerService
{
    event EventHandler? Changed;
    IReadOnlyList<Customer> GetAll();
    Customer? Find(string? id);
    void Update(Customer customer);
}

public interface ITicketService
{
    event EventHandler? Changed;
    IReadOnlyList<Ticket> GetAll();
    Ticket? Find(int number);
    Ticket Create(TicketDraft draft);
    void Update(Ticket ticket);
    void Assign(IEnumerable<int> numbers, string? agentId);
    void SetStatus(IEnumerable<int> numbers, TicketStatus status);
    /// <summary>Fetches the latest state of the desk.</summary>
    Task RefreshAsync();
    Task AddMessageAsync(int number, TicketMessage message);
    bool Delete(int number);
}

public interface ISettingsService
{
    RelaySettings Current { get; }
    void Save(RelaySettings settings);
}

public sealed class AgentService : IAgentService
{
    readonly Agent[] agents =
    [
        new("ava", "Ava Lindqvist", "AL"),
        new("noah", "Noah Becker", "NB"),
        new("mia", "Mia Okafor", "MO"),
        new("leo", "Leo Marchetti", "LM"),
    ];

    public IReadOnlyList<Agent> GetAll() => agents;
    public Agent Current => agents[0];
    public Agent? Find(string? id) => agents.FirstOrDefault(agent => agent.Id == id);
}

public sealed class CustomerService : ICustomerService
{
    readonly List<Customer> customers =
    [
        new() { Id = "northwind", Name = "Hannah Weber", Company = "Northwind Traders", Email = "hannah@northwind.example", Phone = "+49 30 555 0192", Plan = "Business", IsVip = true, Seats = 48, Satisfaction = 92 },
        new() { Id = "contoso", Name = "Marcus Hale", Company = "Contoso Health", Email = "m.hale@contoso.example", Phone = "+1 206 555 0144", Plan = "Enterprise", IsVip = true, Seats = 320, Satisfaction = 74 },
        new() { Id = "fabrikam", Name = "Sofia Rossi", Company = "Fabrikam Studio", Email = "sofia@fabrikam.example", Phone = "+39 02 555 0110", Plan = "Team", Seats = 12, Satisfaction = 88 },
        new() { Id = "tailspin", Name = "Jonas Berg", Company = "Tailspin Toys", Email = "jonas.berg@tailspin.example", Plan = "Starter", Seats = 3, Satisfaction = 61 },
        new() { Id = "adatum", Name = "Priya Nair", Company = "Adatum Logistics", Email = "priya.nair@adatum.example", Phone = "+44 20 5550 1873", Plan = "Business", Seats = 75, Satisfaction = 83 },
        new() { Id = "wingtip", Name = "Lucas Moreau", Company = "Wingtip Cycles", Email = "lucas@wingtip.example", Plan = "Team", Seats = 9, Satisfaction = 95 },
    ];

    public event EventHandler? Changed;

    public IReadOnlyList<Customer> GetAll() => customers;

    public Customer? Find(string? id) => customers.FirstOrDefault(customer => customer.Id == id);

    public void Update(Customer customer)
    {
        var index = customers.FindIndex(existing => existing.Id == customer.Id);
        if (index < 0)
            throw new ArgumentException($"Unknown customer '{customer.Id}'.", nameof(customer));
        customers[index] = customer;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

public sealed class TicketService : ITicketService
{
    readonly List<Ticket> tickets = [];
    int nextNumber = 1042;

    public TicketService(IClock clock, IAgentService agents)
    {
        var now = clock.Now;
        Seed(now, "Invoice shows the wrong VAT number", "northwind", "Billing", TicketStatus.New, TicketPriority.High, null, 2, 5,
            "Our March invoice still has the old VAT ID. Our accounting needs a corrected copy this week.");
        Seed(now, "SSO login loops back to the start page", "contoso", "Access", TicketStatus.InProgress, TicketPriority.Urgent, "ava", 5, 1,
            "Since this morning nobody in the clinic team can sign in with Azure AD. The login keeps redirecting.");
        Seed(now, "Export to CSV drops accented names", "fabrikam", "Bug", TicketStatus.InProgress, TicketPriority.Normal, "noah", 26, 30,
            "When we export contacts, names like Müller become M?ller.");
        Seed(now, "Add two more seats for the design team", "fabrikam", "Billing", TicketStatus.Waiting, TicketPriority.Low, "mia", 50, 70,
            "Could you add two seats to our plan from next month?");
        Seed(now, "Webhook retries flood our endpoint", "adatum", "Bug", TicketStatus.New, TicketPriority.High, null, 1, 8,
            "After a 500 from our side, your webhook retried 4,000 times within a minute.");
        Seed(now, "How do I invite external reviewers?", "wingtip", "Onboarding", TicketStatus.New, TicketPriority.Normal, null, 30, -3,
            "We want our agency to review drafts without giving them a full seat.");
        Seed(now, "Dark mode for the customer portal", "tailspin", "Feature request", TicketStatus.Waiting, TicketPriority.Low, "leo", 120, 240,
            "Our support team works night shifts and would love a dark portal.");
        Seed(now, "Password reset mail never arrives", "tailspin", "Access", TicketStatus.Resolved, TicketPriority.Normal, "ava", 72, -20,
            "Two of our users don't get the reset email.");
        tickets.First(ticket => ticket.Number == 1043).Messages.Add(
            new TicketMessage(agents.Find("ava")!.Name, false, now.AddHours(-3), "We can reproduce it and are rolling back the identity provider change."));
    }

    void Seed(DateTimeOffset now, string subject, string customerId, string category, TicketStatus status, TicketPriority priority,
        string? assigneeId, int hoursAgo, int dueInHours, string firstMessage)
    {
        var ticket = new Ticket
        {
            Number = nextNumber++,
            Subject = subject,
            CustomerId = customerId,
            Category = category,
            Status = status,
            Priority = priority,
            AssigneeId = assigneeId,
            CreatedAt = now.AddHours(-hoursAgo),
            DueAt = now.AddHours(dueInHours),
        };
        ticket.Messages.Add(new TicketMessage("Customer", true, ticket.CreatedAt, firstMessage));
        tickets.Add(ticket);
    }

    public event EventHandler? Changed;

    public IReadOnlyList<Ticket> GetAll() => tickets;

    public Ticket? Find(int number) => tickets.FirstOrDefault(ticket => ticket.Number == number);

    public Ticket Create(TicketDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        var ticket = new Ticket
        {
            Number = nextNumber++,
            Subject = draft.Subject.Trim(),
            CustomerId = draft.CustomerId,
            Category = draft.Category,
            Priority = draft.Escalate ? TicketPriority.Urgent : draft.Priority,
            CreatedAt = DateTimeOffset.Now,
            DueAt = draft.DueAt,
            EstimatedHours = draft.EstimatedHours,
        };
        if (draft.Attachments is { } attachments)
            ticket.Attachments.AddRange(attachments);
        ticket.Messages.Add(new TicketMessage("Customer", true, ticket.CreatedAt, draft.Description.Trim()));
        tickets.Insert(0, ticket);
        Changed?.Invoke(this, EventArgs.Empty);
        return ticket;
    }

    public void Update(Ticket ticket) => Changed?.Invoke(this, EventArgs.Empty);

    public void Assign(IEnumerable<int> numbers, string? agentId)
    {
        foreach (var ticket in numbers.Select(Find).OfType<Ticket>())
            ticket.AssigneeId = agentId;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetStatus(IEnumerable<int> numbers, TicketStatus status)
    {
        foreach (var ticket in numbers.Select(Find).OfType<Ticket>())
            ticket.Status = status;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// The demo desk lives in memory but behaves like a remote one: fetching and sending take as long as a
    /// round trip would, so the app's busy states are visible. Tests set it to zero.
    /// </summary>
    public TimeSpan Latency { get; set; } = TimeSpan.FromMilliseconds(600);

    public async Task RefreshAsync()
    {
        await Task.Delay(Latency);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public async Task AddMessageAsync(int number, TicketMessage message)
    {
        await Task.Delay(Latency);
        var ticket = Find(number) ?? throw new ArgumentException($"Unknown ticket {number}.", nameof(number));
        ticket.Messages.Add(message);
        if (ticket.Status == TicketStatus.New)
            ticket.Status = TicketStatus.InProgress;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool Delete(int number)
    {
        var removed = tickets.RemoveAll(ticket => ticket.Number == number) > 0;
        if (removed)
            Changed?.Invoke(this, EventArgs.Empty);
        return removed;
    }
}

/// <summary>Keeps the settings in a key-value store, so they survive a restart (or a reload in the browser).</summary>
public sealed class SettingsService : ISettingsService
{
    const string Prefix = "settings.";
    readonly IKeyValueStore store;

    public SettingsService() : this(new MemoryKeyValueStore())
    {
    }

    public SettingsService(IKeyValueStore store)
    {
        this.store = store;
        Current = Load();
    }

    public RelaySettings Current { get; private set; }

    public void Save(RelaySettings settings)
    {
        Current = settings.Copy();
        var invariant = System.Globalization.CultureInfo.InvariantCulture;
        Write(nameof(RelaySettings.Signature), settings.Signature);
        Write(nameof(RelaySettings.NotifyNewTickets), settings.NotifyNewTickets.ToString(invariant));
        Write(nameof(RelaySettings.NotifyMentions), settings.NotifyMentions.ToString(invariant));
        Write(nameof(RelaySettings.DigestTime), settings.DigestTime.ToString("c", invariant));
        Write(nameof(RelaySettings.QuietHours), settings.QuietHours.ToString(invariant));
        Write(nameof(RelaySettings.QuietFrom), settings.QuietFrom.ToString("c", invariant));
        Write(nameof(RelaySettings.QuietUntil), settings.QuietUntil.ToString("c", invariant));
        Write(nameof(RelaySettings.Theme), settings.Theme);
        Write(nameof(RelaySettings.AutoCloseDays), settings.AutoCloseDays.ToString(invariant));
        Write(nameof(RelaySettings.EmailChannel), settings.EmailChannel.ToString(invariant));
        Write(nameof(RelaySettings.ChatChannel), settings.ChatChannel.ToString(invariant));
        Write(nameof(RelaySettings.PhoneChannel), settings.PhoneChannel.ToString(invariant));
    }

    void Write(string name, string value) => store.Set(Prefix + name, value);

    RelaySettings Load()
    {
        var settings = new RelaySettings();
        var invariant = System.Globalization.CultureInfo.InvariantCulture;
        string? Read(string name) => store.Get(Prefix + name);
        bool Flag(string name, bool fallback) => bool.TryParse(Read(name), out var value) ? value : fallback;
        TimeSpan Time(string name, TimeSpan fallback) => TimeSpan.TryParseExact(Read(name), "c", invariant, out var value) ? value : fallback;

        settings.Signature = Read(nameof(RelaySettings.Signature)) ?? settings.Signature;
        settings.NotifyNewTickets = Flag(nameof(RelaySettings.NotifyNewTickets), settings.NotifyNewTickets);
        settings.NotifyMentions = Flag(nameof(RelaySettings.NotifyMentions), settings.NotifyMentions);
        settings.DigestTime = Time(nameof(RelaySettings.DigestTime), settings.DigestTime);
        settings.QuietHours = Flag(nameof(RelaySettings.QuietHours), settings.QuietHours);
        settings.QuietFrom = Time(nameof(RelaySettings.QuietFrom), settings.QuietFrom);
        settings.QuietUntil = Time(nameof(RelaySettings.QuietUntil), settings.QuietUntil);
        if (Read(nameof(RelaySettings.Theme)) is { } theme && RelaySettings.Themes.Contains(theme))
            settings.Theme = theme;
        if (int.TryParse(Read(nameof(RelaySettings.AutoCloseDays)), System.Globalization.NumberStyles.Integer, invariant, out var days))
            settings.AutoCloseDays = days;
        settings.EmailChannel = Flag(nameof(RelaySettings.EmailChannel), settings.EmailChannel);
        settings.ChatChannel = Flag(nameof(RelaySettings.ChatChannel), settings.ChatChannel);
        settings.PhoneChannel = Flag(nameof(RelaySettings.PhoneChannel), settings.PhoneChannel);
        return settings;
    }
}
