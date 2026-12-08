using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Relay.Core;

namespace Relay.ViewModels;

public sealed record MessageViewModel(string Author, string Initials, bool FromCustomer, string TimeLabel, string Text)
{
    public bool FromAgent => !FromCustomer;
}

public partial class TicketDetailViewModel : ObservableObject
{
    public const int ReplyLimit = 2000;

    readonly ITicketService tickets;
    readonly ICustomerService customers;
    readonly IAgentService agents;
    readonly IDialogService dialogs;
    readonly IRelayNavigator navigator;
    readonly IClock clock;
    readonly IDeviceServices device;
    Ticket? ticket;
    bool loading;

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges), nameof(SubjectError))] private string subject = string.Empty;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges))] private int statusIndex;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges))] private string priority = TicketPriority.Normal.ToString();
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges))] private int assigneeIndex;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges), nameof(DueSummary))] private DateTime dueDate;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges), nameof(DueSummary))] private TimeSpan dueTime;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges))] private bool notifyCustomer;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges), nameof(EstimateLabel))] private double estimatedHours;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReplyCount))]
    [NotifyCanExecuteChangedFor(nameof(SendReplyCommand))]
    private string reply = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendReplyCommand))]
    private bool isSending;

    [ObservableProperty] private string notice = string.Empty;

    public TicketDetailViewModel(ITicketService tickets, ICustomerService customers, IAgentService agents, IDialogService dialogs, IRelayNavigator navigator, IClock clock, IDeviceServices device)
    {
        this.device = device;
        this.tickets = tickets;
        this.customers = customers;
        this.agents = agents;
        this.dialogs = dialogs;
        this.navigator = navigator;
        this.clock = clock;
    }

    public IReadOnlyList<string> Statuses { get; } = Enum.GetValues<TicketStatus>().Select(status => status.Label()).ToArray();
    public IReadOnlyList<string> Priorities { get; } = Enum.GetNames<TicketPriority>();
    public IReadOnlyList<string> Assignees => ["Unassigned", .. agents.GetAll().Select(agent => agent.Name)];
    public ObservableCollection<MessageViewModel> Messages { get; } = [];

    public string Key => ticket?.Key ?? string.Empty;
    public IReadOnlyList<Attachment> Attachments => ticket?.Attachments ?? [];
    public bool HasAttachments => Attachments.Count > 0;
    public bool HasNotice => Notice.Length > 0;
    public string Title => ticket is null ? string.Empty : $"{ticket.Key} · {ticket.Category}";
    public Customer? Customer => customers.Find(ticket?.CustomerId);
    public string CustomerName => Customer?.Name ?? string.Empty;
    public string CustomerCompany => Customer?.Company ?? string.Empty;
    public string CustomerEmail => Customer?.Email ?? string.Empty;
    public string CustomerInitials => Customer?.Initials ?? string.Empty;
    public bool CustomerIsVip => Customer?.IsVip == true;
    public string Opened => ticket is null ? string.Empty : "Opened " + Format.Time(ticket.CreatedAt, clock.Now);
    public string DueSummary => ticket is null ? string.Empty : Format.Due(new Ticket
    {
        Number = ticket.Number, Subject = ticket.Subject, CustomerId = ticket.CustomerId, Status = ticket.Status,
        CreatedAt = ticket.CreatedAt, DueAt = DueAt,
    }, clock.Now);
    public string EstimateLabel => Format.Hours(EstimatedHours);
    public string ReplyCount => $"{Reply.Length} / {ReplyLimit}";
    public string? SubjectError => string.IsNullOrWhiteSpace(Subject) ? "A ticket needs a subject." : null;

    DateTimeOffset DueAt => new(DueDate.Date + DueTime, ticket?.DueAt.Offset ?? TimeSpan.Zero);

    public bool HasChanges => ticket is not null && !loading && (
        Subject != ticket.Subject ||
        StatusIndex != (int)ticket.Status ||
        Priority != ticket.Priority.ToString() ||
        AssigneeIndex != AssigneeIndexOf(ticket.AssigneeId) ||
        DueAt != ticket.DueAt ||
        NotifyCustomer != ticket.NotifyCustomer ||
        EstimatedHours != ticket.EstimatedHours);

    public void Load(Ticket value)
    {
        ticket = value;
        loading = true;
        Subject = value.Subject;
        StatusIndex = (int)value.Status;
        Priority = value.Priority.ToString();
        AssigneeIndex = AssigneeIndexOf(value.AssigneeId);
        DueDate = value.DueAt.Date;
        DueTime = value.DueAt.TimeOfDay;
        NotifyCustomer = value.NotifyCustomer;
        EstimatedHours = value.EstimatedHours;
        Reply = string.Empty;
        Notice = string.Empty;
        loading = false;
        RefreshMessages();
        OnPropertyChanged(string.Empty);
    }

    partial void OnNoticeChanged(string value) => OnPropertyChanged(nameof(HasNotice));

    /// <summary>A plain-text summary to paste into chat or a mail: number, subject, customer.</summary>
    public string ShareText => ticket is null ? string.Empty : $"{ticket.Key} {ticket.Subject} ({CustomerName}, {CustomerCompany})";

    [RelayCommand]
    async Task CopyKey()
    {
        if (ticket is null)
            return;
        await device.CopyAsync(ShareText);
        Notice = $"Copied {ticket.Key} to the clipboard.";
    }

    [RelayCommand]
    async Task Share()
    {
        if (ticket is null)
            return;
        await device.ShareAsync(ticket.Key, ShareText, null);
    }

    [RelayCommand]
    async Task EmailCustomer()
    {
        if (ticket is not null && CustomerEmail.Length > 0)
            await device.EmailAsync(CustomerEmail, $"Re: {ticket.Subject} [{ticket.Key}]");
    }

    int AssigneeIndexOf(string? agentId)
    {
        var index = agents.GetAll().ToList().FindIndex(agent => agent.Id == agentId);
        return index < 0 ? 0 : index + 1;
    }

    void RefreshMessages()
    {
        Messages.Clear();
        if (ticket is null)
            return;
        foreach (var message in ticket.Messages)
        {
            var author = message.FromCustomer ? CustomerName : message.Author;
            var initials = message.FromCustomer ? CustomerInitials : agents.GetAll().FirstOrDefault(agent => agent.Name == message.Author)?.Initials ?? "?";
            Messages.Add(new MessageViewModel(author, initials, message.FromCustomer, Format.Time(message.SentAt, clock.Now), message.Text));
        }
    }

    bool CanSendReply() => !IsSending && !string.IsNullOrWhiteSpace(Reply) && Reply.Length <= ReplyLimit;

    [RelayCommand(CanExecute = nameof(CanSendReply))]
    async Task SendReply()
    {
        if (ticket is null)
            return;
        IsSending = true;
        try
        {
            await Task.Delay(700);
            tickets.AddMessage(ticket.Number, new TicketMessage(agents.Current.Name, false, clock.Now, Reply.Trim()));
            Reply = string.Empty;
            if (StatusIndex == (int)TicketStatus.New)
                StatusIndex = (int)ticket.Status;
            RefreshMessages();
        }
        finally
        {
            IsSending = false;
        }
    }

    [RelayCommand]
    async Task Save()
    {
        if (ticket is null)
            return;
        if (SubjectError is { } error)
        {
            await dialogs.AlertAsync("Cannot save", error);
            return;
        }
        ticket.Subject = Subject.Trim();
        ticket.Status = (TicketStatus)StatusIndex;
        ticket.Priority = Enum.Parse<TicketPriority>(Priority);
        ticket.AssigneeId = AssigneeIndex == 0 ? null : agents.GetAll()[AssigneeIndex - 1].Id;
        ticket.DueAt = DueAt;
        ticket.NotifyCustomer = NotifyCustomer;
        ticket.EstimatedHours = EstimatedHours;
        tickets.Update(ticket);
        OnPropertyChanged(string.Empty);
        await dialogs.AlertAsync("Saved", $"{ticket.Key} is up to date.");
    }

    [RelayCommand]
    async Task Delete()
    {
        if (ticket is null)
            return;
        var confirmed = await dialogs.ConfirmAsync($"Delete {ticket.Key}?", "The ticket and its conversation are removed for everyone. This cannot be undone.", "Delete", "Keep");
        if (!confirmed)
            return;
        tickets.Delete(ticket.Number);
        ticket = null;
        await navigator.BackAsync();
    }

    [RelayCommand]
    async Task Back()
    {
        if (HasChanges && !await dialogs.ConfirmAsync("Discard changes?", "Your edits to this ticket are not saved.", "Discard", "Keep editing"))
            return;
        await navigator.BackAsync();
    }

    [RelayCommand]
    async Task OpenCustomer()
    {
        if (ticket is not null)
            await navigator.OpenCustomerAsync(ticket.CustomerId);
    }
}
