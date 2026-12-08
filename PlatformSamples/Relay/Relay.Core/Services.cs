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
    void AddMessage(int number, TicketMessage message);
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

    public void AddMessage(int number, TicketMessage message)
    {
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

public sealed class SettingsService : ISettingsService
{
    public RelaySettings Current { get; private set; } = new();

    public void Save(RelaySettings settings) => Current = settings.Copy();
}
