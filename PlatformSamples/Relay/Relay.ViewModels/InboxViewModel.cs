using System.Collections;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Relay.Core;

namespace Relay.ViewModels;

public partial class InboxViewModel : ObservableObject
{
    public const string Mine = "Mine";
    public const string Unassigned = "Unassigned";
    public const string Everyone = "All";
    public const string OpenFilter = "Open";
    public const string AllFilter = "All statuses";

    readonly ITicketService tickets;
    readonly ICustomerService customers;
    readonly IAgentService agents;
    readonly IDialogService dialogs;
    readonly IRelayNavigator navigator;
    readonly IClock clock;
    readonly List<int> selected = [];

    [ObservableProperty]
    private string query = string.Empty;

    [ObservableProperty]
    private string scope = Everyone;

    [ObservableProperty]
    private string statusFilter = OpenFilter;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectButtonText))]
    private bool isSelecting;

    [ObservableProperty]
    private bool isRefreshing;

    readonly INetworkStatus network;

    public InboxViewModel(ITicketService tickets, ICustomerService customers, IAgentService agents, IDialogService dialogs, IRelayNavigator navigator, IClock clock, INetworkStatus network)
    {
        this.network = network;
        network.Changed += (_, _) => OnPropertyChanged(nameof(IsOffline));
        this.tickets = tickets;
        this.customers = customers;
        this.agents = agents;
        this.dialogs = dialogs;
        this.navigator = navigator;
        this.clock = clock;
        tickets.Changed += (_, _) => Rebuild();
        customers.Changed += (_, _) => Rebuild();
        Rebuild();
    }

    public IReadOnlyList<string> Scopes { get; } = [Everyone, Mine, Unassigned];

    public IReadOnlyList<string> StatusFilters { get; } =
        [OpenFilter, AllFilter, .. Enum.GetValues<TicketStatus>().Select(status => status.Label())];

    public ObservableCollection<TicketGroupViewModel> Groups { get; } = [];

    public int VisibleCount => Groups.Sum(group => group.Count);
    public string ResultSummary => VisibleCount == 1 ? "1 ticket" : $"{VisibleCount} tickets";
    public bool HasTickets => VisibleCount > 0;

    public int OpenCount => tickets.GetAll().Count(ticket => ticket.Status != TicketStatus.Resolved);
    public int UrgentCount => tickets.GetAll().Count(ticket => ticket.Status != TicketStatus.Resolved && ticket.Priority == TicketPriority.Urgent);
    public int OverdueCount => tickets.GetAll().Count(ticket => ticket.Status != TicketStatus.Resolved && ticket.DueAt < clock.Now);
    public int UnassignedCount => tickets.GetAll().Count(ticket => ticket.Status != TicketStatus.Resolved && ticket.AssigneeId is null);

    /// <summary>Shown as a banner: tickets stay on this device until the connection is back.</summary>
    public bool IsOffline => !network.IsOnline;

    public IReadOnlyList<int> SelectedNumbers => selected;
    public bool HasSelection => selected.Count > 0;
    public string SelectionSummary => selected.Count == 1 ? "1 ticket selected" : $"{selected.Count} tickets selected";
    public string SelectButtonText => IsSelecting ? "Done" : "Select";

    partial void OnQueryChanged(string value) => Rebuild();
    partial void OnScopeChanged(string value) => Rebuild();
    partial void OnStatusFilterChanged(string value) => Rebuild();

    partial void OnIsSelectingChanged(bool value)
    {
        if (!value)
            SetSelection([]);
    }

    void Rebuild()
    {
        var now = clock.Now;
        var text = Query.Trim();
        var current = agents.Current.Id;
        var rows = tickets.GetAll()
            .Where(ticket => StatusFilter switch
            {
                OpenFilter => ticket.Status != TicketStatus.Resolved,
                AllFilter => true,
                var label => ticket.Status.Label() == label,
            })
            .Where(ticket => Scope switch
            {
                Mine => ticket.AssigneeId == current,
                Unassigned => ticket.AssigneeId is null,
                _ => true,
            })
            .Select(ticket => new TicketRowViewModel(ticket, customers.Find(ticket.CustomerId), agents.Find(ticket.AssigneeId), now))
            .Where(row => text.Length == 0
                || row.Subject.Contains(text, StringComparison.OrdinalIgnoreCase)
                || row.CustomerLine.Contains(text, StringComparison.OrdinalIgnoreCase)
                || row.Key.Contains(text, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(row => row.Priority)
            .ThenBy(row => row.Ticket.DueAt)
            .GroupBy(row => row.Ticket.Status)
            .OrderBy(group => group.Key)
            .Select(group => new TicketGroupViewModel(group.Key, group));

        Groups.Clear();
        foreach (var group in rows)
            Groups.Add(group);
        selected.RemoveAll(number => tickets.Find(number) is null);

        OnPropertyChanged(nameof(VisibleCount));
        OnPropertyChanged(nameof(ResultSummary));
        OnPropertyChanged(nameof(HasTickets));
        OnPropertyChanged(nameof(OpenCount));
        OnPropertyChanged(nameof(UrgentCount));
        OnPropertyChanged(nameof(OverdueCount));
        OnPropertyChanged(nameof(UnassignedCount));
        NotifySelection();
    }

    void SetSelection(IEnumerable<int> numbers)
    {
        selected.Clear();
        selected.AddRange(numbers.Distinct());
        NotifySelection();
    }

    void NotifySelection()
    {
        OnPropertyChanged(nameof(SelectedNumbers));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(SelectionSummary));
    }

    [RelayCommand]
    void ToggleSelecting() => IsSelecting = !IsSelecting;

    /// <summary>Receives the list's SelectedItems after every change of the selection.</summary>
    [RelayCommand]
    void SelectionChanged(object? selectedItems)
    {
        // Leaving selection mode clears the selection here; the list reports its old items once more as its
        // SelectionMode drops back to None, which must not bring them back.
        if (!IsSelecting)
            return;
        var numbers = (selectedItems as IEnumerable)?.OfType<TicketRowViewModel>().Select(row => row.Number) ?? [];
        SetSelection(numbers);
    }

    [RelayCommand]
    async Task OpenTicket(TicketRowViewModel? row)
    {
        if (row is not null && !IsSelecting)
            await navigator.OpenTicketAsync(row.Number);
    }

    /// <summary>The swipe action on a row: the ticket is resolved at once.</summary>
    [RelayCommand]
    void ResolveTicket(TicketRowViewModel? row)
    {
        if (row is not null)
            tickets.SetStatus([row.Number], TicketStatus.Resolved);
    }

    /// <summary>The other swipe action: the agent takes the ticket.</summary>
    [RelayCommand]
    void TakeTicket(TicketRowViewModel? row)
    {
        if (row is not null)
            tickets.Assign([row.Number], agents.Current.Id);
    }

    [RelayCommand]
    async Task AssignSelected()
    {
        if (!HasSelection)
            return;
        var options = agents.GetAll().Select(agent => agent.Name).ToList();
        var choice = await dialogs.ChooseAsync($"Assign {SelectionSummary.Replace(" selected", string.Empty)} to", "Cancel", options, destructive: "Unassign");
        if (choice is null or "Cancel")
            return;
        var agentId = choice == "Unassign" ? null : agents.GetAll().FirstOrDefault(agent => agent.Name == choice)?.Id;
        if (choice != "Unassign" && agentId is null)
            return;
        tickets.Assign(selected.ToArray(), agentId);
        IsSelecting = false;
    }

    [RelayCommand]
    async Task ResolveSelected()
    {
        if (!HasSelection)
            return;
        var count = selected.Count;
        var confirmed = await dialogs.ConfirmAsync("Resolve tickets?",
            count == 1 ? "The customer is told that the ticket is resolved." : $"The customers of all {count} tickets are told that their ticket is resolved.",
            "Resolve", "Cancel");
        if (!confirmed)
            return;
        tickets.SetStatus(selected.ToArray(), TicketStatus.Resolved);
        IsSelecting = false;
    }

    [RelayCommand]
    async Task Refresh()
    {
        IsRefreshing = true;
        try
        {
            // The service reports the new state through Changed, which rebuilds the list.
            await tickets.RefreshAsync();
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    /// <summary>The View menu: All, Mine or Unassigned.</summary>
    [RelayCommand]
    void ShowScope(string? value)
    {
        if (value is not null && Scopes.Contains(value))
            Scope = value;
    }

    [RelayCommand]
    void ClearFilters()
    {
        Query = string.Empty;
        Scope = Everyone;
        StatusFilter = OpenFilter;
    }
}
