using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Relay.Core;

namespace Relay.ViewModels;

/// <summary>
/// The new ticket form. Errors are computed all the time but shown only after the first attempt to submit,
/// so an empty form does not open with red text.
/// </summary>
public partial class NewTicketViewModel : ObservableObject
{
    public const int DescriptionLimit = 2000;

    readonly ITicketService tickets;
    readonly ICustomerService customers;
    readonly IDialogService dialogs;
    readonly IRelayNavigator navigator;
    readonly IClock clock;
    readonly IDeviceServices device;

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(SubjectError), nameof(IsValid))] private string subject = string.Empty;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CustomerError), nameof(IsValid))] private Customer? customer;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(EmailError), nameof(IsValid))] private string contactEmail = string.Empty;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(PhoneError), nameof(IsValid))] private string contactPhone = string.Empty;
    [ObservableProperty] private string category = TicketText.Categories[0];
    [ObservableProperty] private string priority = TicketPriority.Normal.ToString();
    [ObservableProperty] private DateTime dueDate;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(DescriptionError), nameof(DescriptionCount), nameof(IsValid))] private string description = string.Empty;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(EscalationHint))] private bool escalate;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(EstimateLabel))] private double estimatedHours = 2;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSubjectError), nameof(ShowCustomerError), nameof(ShowEmailError), nameof(ShowPhoneError), nameof(ShowDescriptionError))]
    private bool showErrors;

    [ObservableProperty] private bool isSubmitting;

    public NewTicketViewModel(ITicketService tickets, ICustomerService customers, IDialogService dialogs, IRelayNavigator navigator, IClock clock, IDeviceServices device)
    {
        this.device = device;
        Attachments.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasAttachments));
        this.tickets = tickets;
        this.customers = customers;
        this.dialogs = dialogs;
        this.navigator = navigator;
        this.clock = clock;
        dueDate = clock.Now.Date.AddDays(2);
    }

    public IReadOnlyList<Customer> Customers => customers.GetAll();
    public ObservableCollection<Attachment> Attachments { get; } = [];
    public bool HasAttachments => Attachments.Count > 0;
    public IReadOnlyList<string> Categories => TicketText.Categories;
    public IReadOnlyList<string> Priorities { get; } = Enum.GetNames<TicketPriority>();
    public DateTime Today => clock.Now.Date;

    public string? SubjectError => Subject.Trim().Length switch
    {
        0 => "Give the ticket a subject.",
        < 6 => "Use at least 6 characters, so the team can tell tickets apart.",
        _ => null,
    };

    public string? CustomerError => Customer is null ? "Choose the customer this ticket is for." : null;

    public string? EmailError => ContactEmail.Trim().Length == 0
        ? "Add an email address for replies."
        : EmailPattern().IsMatch(ContactEmail.Trim()) ? null : "This does not look like an email address.";

    public string? PhoneError => ContactPhone.Trim().Length == 0 || PhonePattern().IsMatch(ContactPhone.Trim())
        ? null
        : "Use digits, spaces and an optional + at the start.";

    public string? DescriptionError => Description.Trim().Length switch
    {
        0 => "Describe what happened.",
        > DescriptionLimit => $"Keep it under {DescriptionLimit} characters.",
        _ => null,
    };

    public bool ShowSubjectError => ShowErrors && SubjectError is not null;
    public bool ShowCustomerError => ShowErrors && CustomerError is not null;
    public bool ShowEmailError => ShowErrors && EmailError is not null;
    public bool ShowPhoneError => ShowErrors && PhoneError is not null;
    public bool ShowDescriptionError => ShowErrors && DescriptionError is not null;

    public bool IsValid => SubjectError is null && CustomerError is null && EmailError is null && PhoneError is null && DescriptionError is null;
    public string DescriptionCount => $"{Description.Length} / {DescriptionLimit}";
    public string EstimateLabel => Format.Hours(EstimatedHours);
    public string EscalationHint => Escalate ? "Escalated tickets become urgent and page the on-call agent." : "Only for outages and security issues.";

    partial void OnSubjectChanged(string value) => NotifyErrors();
    partial void OnContactEmailChanged(string value) => NotifyErrors();
    partial void OnContactPhoneChanged(string value) => NotifyErrors();
    partial void OnDescriptionChanged(string value) => NotifyErrors();

    partial void OnCustomerChanged(Customer? value)
    {
        // The contact details start as the customer's, unless the agent typed others already.
        if (value is not null && ContactEmail.Length == 0)
            ContactEmail = value.Email;
        if (value is not null && ContactPhone.Length == 0)
            ContactPhone = value.Phone;
        NotifyErrors();
    }

    void NotifyErrors()
    {
        OnPropertyChanged(nameof(ShowSubjectError));
        OnPropertyChanged(nameof(ShowCustomerError));
        OnPropertyChanged(nameof(ShowEmailError));
        OnPropertyChanged(nameof(ShowPhoneError));
        OnPropertyChanged(nameof(ShowDescriptionError));
    }

    [RelayCommand]
    async Task Submit()
    {
        if (!IsValid)
        {
            ShowErrors = true;
            return;
        }
        IsSubmitting = true;
        try
        {
            var draft = new TicketDraft(Subject, Customer!.Id, Category, Enum.Parse<TicketPriority>(Priority),
                new DateTimeOffset(DueDate.Date.AddHours(17), clock.Now.Offset), Description, ContactEmail.Trim(), ContactPhone.Trim(), Escalate, EstimatedHours, Attachments.ToArray());
            var ticket = tickets.Create(draft);
            Reset();
            await dialogs.AlertAsync("Ticket created", $"{ticket.Key} is in the inbox{(ticket.Priority == TicketPriority.Urgent ? " as urgent" : string.Empty)}.");
            await navigator.ShowInboxAsync();
        }
        finally
        {
            IsSubmitting = false;
        }
    }

    [RelayCommand]
    void Reset()
    {
        ShowErrors = false;
        Subject = string.Empty;
        Customer = null;
        ContactEmail = string.Empty;
        ContactPhone = string.Empty;
        Category = TicketText.Categories[0];
        Priority = TicketPriority.Normal.ToString();
        DueDate = clock.Now.Date.AddDays(2);
        Description = string.Empty;
        Escalate = false;
        EstimatedHours = 2;
        Attachments.Clear();
    }

    /// <summary>Opens the file dialog. Kept free of awaits before the pick: browsers open it only in reply to a click.</summary>
    [RelayCommand]
    async Task AddAttachment()
    {
        if (await device.PickAttachmentAsync() is { } attachment)
            Attachments.Add(attachment);
    }

    [RelayCommand]
    void RemoveAttachment(Attachment? attachment)
    {
        if (attachment is not null)
            Attachments.Remove(attachment);
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]{2,}$")]
    private static partial Regex EmailPattern();

    [GeneratedRegex(@"^\+?[0-9][0-9 ]{5,}$")]
    private static partial Regex PhonePattern();
}
