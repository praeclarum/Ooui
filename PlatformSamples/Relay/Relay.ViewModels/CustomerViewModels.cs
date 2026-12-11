using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Relay.Core;

namespace Relay.ViewModels;

public sealed class CustomerCardViewModel(Customer customer, int openTickets)
{
    public Customer Customer { get; } = customer;
    public string Id => Customer.Id;
    public string Name => Customer.Name;
    public string Company => Customer.Company;
    public string Initials => Customer.Initials;
    public string Plan => Customer.Plan;
    public bool IsVip => Customer.IsVip;
    public string SeatsLabel => Customer.Seats == 1 ? "1 seat" : $"{Customer.Seats} seats";
    public double Satisfaction => Customer.Satisfaction / 100;
    public string SatisfactionLabel => $"{Customer.Satisfaction:0}% satisfied";
    public int OpenTickets { get; } = openTickets;
    public string OpenTicketsLabel => OpenTickets switch { 0 => "No open tickets", 1 => "1 open ticket", var count => $"{count} open tickets" };
}

public partial class CustomersViewModel : ObservableObject
{
    readonly ICustomerService customers;
    readonly ITicketService tickets;
    readonly IRelayNavigator navigator;

    [ObservableProperty] private string query = string.Empty;
    [ObservableProperty] private bool vipOnly;

    public CustomersViewModel(ICustomerService customers, ITicketService tickets, IRelayNavigator navigator)
    {
        this.customers = customers;
        this.tickets = tickets;
        this.navigator = navigator;
        customers.Changed += (_, _) => Rebuild();
        tickets.Changed += (_, _) => Rebuild();
        Rebuild();
    }

    public ObservableCollection<CustomerCardViewModel> Customers { get; } = [];
    public string Summary => Customers.Count == 1 ? "1 customer" : $"{Customers.Count} customers";

    partial void OnQueryChanged(string value) => Rebuild();
    partial void OnVipOnlyChanged(bool value) => Rebuild();

    void Rebuild()
    {
        var text = Query.Trim();
        Customers.Clear();
        foreach (var customer in customers.GetAll()
                     .Where(customer => !VipOnly || customer.IsVip)
                     .Where(customer => text.Length == 0
                         || customer.Name.Contains(text, StringComparison.OrdinalIgnoreCase)
                         || customer.Company.Contains(text, StringComparison.OrdinalIgnoreCase))
                     .OrderBy(customer => customer.Company))
        {
            var open = tickets.GetAll().Count(ticket => ticket.CustomerId == customer.Id && ticket.Status != TicketStatus.Resolved);
            Customers.Add(new CustomerCardViewModel(customer, open));
        }
        OnPropertyChanged(nameof(Summary));
    }

    [RelayCommand]
    async Task Open(CustomerCardViewModel? card)
    {
        if (card is not null)
            await navigator.OpenCustomerAsync(card.Id);
    }
}

public partial class CustomerDetailViewModel : ObservableObject
{
    readonly ICustomerService customers;
    readonly ITicketService tickets;
    readonly IAgentService agents;
    readonly IDialogService dialogs;
    readonly IRelayNavigator navigator;
    readonly IClock clock;
    Customer? original;

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges), nameof(NameError), nameof(CanSave))] private string name = string.Empty;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges))] private string company = string.Empty;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges), nameof(EmailError), nameof(CanSave))] private string email = string.Empty;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges))] private string phone = string.Empty;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges))] private string plan = "Team";
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges))] private bool isVip;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges), nameof(SeatsLabel))] private double seats;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges), nameof(SatisfactionLabel))] private double satisfaction;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChanges))] private string notes = string.Empty;

    readonly IDeviceServices device;

    public CustomerDetailViewModel(ICustomerService customers, ITicketService tickets, IAgentService agents, IDialogService dialogs, IRelayNavigator navigator, IClock clock, IDeviceServices device)
    {
        this.device = device;
        this.customers = customers;
        this.tickets = tickets;
        this.agents = agents;
        this.dialogs = dialogs;
        this.navigator = navigator;
        this.clock = clock;
    }

    public IReadOnlyList<string> Plans => Customer.Plans;
    public ObservableCollection<TicketRowViewModel> Tickets { get; } = [];
    public string Initials => original?.Initials ?? string.Empty;
    public string Title => original?.Company ?? string.Empty;
    public string SeatsLabel => Seats == 1 ? "1 seat" : $"{Seats.ToString("0", CultureInfo.InvariantCulture)} seats";
    public string SatisfactionLabel => $"{Satisfaction.ToString("0", CultureInfo.InvariantCulture)}%";
    public string TicketsSummary => Tickets.Count == 0 ? "No tickets yet." : Tickets.Count == 1 ? "1 ticket" : $"{Tickets.Count} tickets";

    public string? NameError => string.IsNullOrWhiteSpace(Name) ? "Enter the contact's name." : null;
    public string? EmailError => Regex.IsMatch(Email.Trim(), @"^[^@\s]+@[^@\s]+\.[^@\s]{2,}$") ? null : "Enter a valid email address.";
    public bool CanSave => NameError is null && EmailError is null;

    public bool HasChanges => original is not null && (
        Name != original.Name || Company != original.Company || Email != original.Email || Phone != original.Phone ||
        Plan != original.Plan || IsVip != original.IsVip || (int)Seats != original.Seats ||
        Math.Abs(Satisfaction - original.Satisfaction) > 0.5 || Notes != original.Notes);

    public void Load(Customer customer)
    {
        original = customer;
        Name = customer.Name;
        Company = customer.Company;
        Email = customer.Email;
        Phone = customer.Phone;
        Plan = customer.Plan;
        IsVip = customer.IsVip;
        Seats = customer.Seats;
        Satisfaction = customer.Satisfaction;
        Notes = customer.Notes;
        Tickets.Clear();
        foreach (var ticket in tickets.GetAll().Where(ticket => ticket.CustomerId == customer.Id).OrderByDescending(ticket => ticket.CreatedAt))
            Tickets.Add(new TicketRowViewModel(ticket, customer, agents.Find(ticket.AssigneeId), clock.Now));
        OnPropertyChanged(string.Empty);
    }

    [RelayCommand]
    async Task Save()
    {
        if (original is null)
            return;
        if (!CanSave)
        {
            await dialogs.AlertAsync("Check the details", NameError ?? EmailError ?? string.Empty);
            return;
        }
        var updated = original.Copy();
        updated.Name = Name.Trim();
        updated.Company = Company.Trim();
        updated.Email = Email.Trim();
        updated.Phone = Phone.Trim();
        updated.Plan = Plan;
        updated.IsVip = IsVip;
        updated.Seats = (int)Seats;
        updated.Satisfaction = Satisfaction;
        updated.Notes = Notes;
        customers.Update(updated);
        Load(updated);
        await dialogs.AlertAsync("Saved", $"{updated.Company} is up to date.");
    }

    [RelayCommand]
    async Task Back()
    {
        if (HasChanges && !await dialogs.ConfirmAsync("Discard changes?", "Your edits to this customer are not saved.", "Discard", "Keep editing"))
            return;
        await navigator.BackAsync();
    }

    public bool HasPhone => !string.IsNullOrWhiteSpace(original?.Phone);

    [RelayCommand]
    async Task WriteEmail()
    {
        if (original is not null && EmailError is null)
            await device.EmailAsync(Email.Trim(), $"Your {original.Company} account");
    }

    [RelayCommand]
    void Call()
    {
        if (!string.IsNullOrWhiteSpace(Phone))
            device.Call(Phone.Trim());
    }

    [RelayCommand]
    async Task OpenTicket(TicketRowViewModel? row)
    {
        if (row is not null)
            await navigator.OpenTicketAsync(row.Number);
    }
}
