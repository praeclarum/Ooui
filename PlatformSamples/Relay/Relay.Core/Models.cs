namespace Relay.Core;

public enum TicketStatus
{
    New,
    InProgress,
    Waiting,
    Resolved,
}

public enum TicketPriority
{
    Low,
    Normal,
    High,
    Urgent,
}

public static class TicketText
{
    public static string Label(this TicketStatus status) => status switch
    {
        TicketStatus.New => "New",
        TicketStatus.InProgress => "In progress",
        TicketStatus.Waiting => "Waiting on customer",
        TicketStatus.Resolved => "Resolved",
        _ => status.ToString(),
    };

    public static string Label(this TicketPriority priority) => priority.ToString();

    public static IReadOnlyList<string> Categories { get; } = ["Billing", "Bug", "Access", "Onboarding", "Feature request", "Other"];
}

public sealed record Agent(string Id, string Name, string Initials);

public sealed record TicketMessage(string Author, bool FromCustomer, DateTimeOffset SentAt, string Text);

public sealed class Customer
{
    public required string Id { get; init; }
    public required string Name { get; set; }
    public required string Company { get; set; }
    public required string Email { get; set; }
    public string Phone { get; set; } = string.Empty;
    public string Plan { get; set; } = "Team";
    public bool IsVip { get; set; }
    public int Seats { get; set; } = 5;
    public double Satisfaction { get; set; } = 80;
    public string Notes { get; set; } = string.Empty;

    public string Initials => string.Concat(Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(part => char.ToUpperInvariant(part[0])));

    public static IReadOnlyList<string> Plans { get; } = ["Starter", "Team", "Business", "Enterprise"];

    public Customer Copy() => (Customer)MemberwiseClone();
}

public sealed class Ticket
{
    public required int Number { get; init; }
    public required string Subject { get; set; }
    public required string CustomerId { get; set; }
    public string Category { get; set; } = "Other";
    public TicketStatus Status { get; set; } = TicketStatus.New;
    public TicketPriority Priority { get; set; } = TicketPriority.Normal;
    public string? AssigneeId { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset DueAt { get; set; }
    public bool NotifyCustomer { get; set; } = true;
    public double EstimatedHours { get; set; } = 1;
    public List<TicketMessage> Messages { get; } = [];
    public List<Attachment> Attachments { get; } = [];

    public string Key => $"#{Number}";
}

/// <summary>A file attached to a ticket. Relay keeps only its description; the bytes stay with the device.</summary>
public sealed record Attachment(string FileName, string ContentType, long Size)
{
    public string SizeLabel => Size switch
    {
        < 1024 => $"{Size} B",
        < 1024 * 1024 => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Size / 1024.0:0.#} KB"),
        _ => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Size / (1024.0 * 1024.0):0.#} MB"),
    };
}

/// <summary>One line of the "This device" card in Settings.</summary>
public sealed record EnvironmentDetail(string Label, string Value);

/// <summary>What the new ticket form hands to the ticket service.</summary>
public sealed record TicketDraft(
    string Subject,
    string CustomerId,
    string Category,
    TicketPriority Priority,
    DateTimeOffset DueAt,
    string Description,
    string ContactEmail,
    string ContactPhone,
    bool Escalate,
    double EstimatedHours,
    IReadOnlyList<Attachment>? Attachments = null);

public sealed class RelaySettings
{
    public string Signature { get; set; } = "Best,\nAva from Relay Support";
    public bool NotifyNewTickets { get; set; } = true;
    public bool NotifyMentions { get; set; } = true;
    public TimeSpan DigestTime { get; set; } = new(8, 30, 0);
    public bool QuietHours { get; set; }
    public TimeSpan QuietFrom { get; set; } = new(20, 0, 0);
    public TimeSpan QuietUntil { get; set; } = new(7, 0, 0);
    public string Theme { get; set; } = "System";
    public int AutoCloseDays { get; set; } = 7;
    public bool EmailChannel { get; set; } = true;
    public bool ChatChannel { get; set; } = true;
    public bool PhoneChannel { get; set; }

    public static IReadOnlyList<string> Themes { get; } = ["System", "Light", "Dark"];

    public RelaySettings Copy() => (RelaySettings)MemberwiseClone();
}
