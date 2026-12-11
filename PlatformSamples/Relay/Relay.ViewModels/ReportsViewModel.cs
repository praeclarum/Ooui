using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Relay.Core;

namespace Relay.ViewModels;

/// <summary>One bar of a chart.</summary>
public sealed record ChartBar(string Label, int Value);

/// <summary>An open ticket nobody has taken yet, on the workload board.</summary>
public sealed record UnassignedTicket(int Number, string Subject)
{
    public string Key => $"#{Number}";
}

/// <summary>An agent on the workload board and the open tickets they have.</summary>
public sealed record AgentLoad(string Id, string Name, string Initials, int Open)
{
    public string Summary => Open == 1 ? "1 open ticket" : $"{Open} open tickets";
}

/// <summary>Numbers for the Reports page: two bar charts and the customers worth a look, one card at a time.</summary>
public partial class ReportsViewModel : ObservableObject
{
    readonly ITicketService tickets;
    readonly ICustomerService customers;
    readonly IRelayNavigator navigator;
    readonly IClock clock;
    readonly IAgentService agents;

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HighlightLabel))] private int highlightPosition;
    [ObservableProperty] private string selectedBar = "Tap a bar for its number.";

    public ReportsViewModel(ITicketService tickets, ICustomerService customers, IAgentService agents, IRelayNavigator navigator, IClock clock)
    {
        this.agents = agents;
        this.tickets = tickets;
        this.customers = customers;
        this.navigator = navigator;
        this.clock = clock;
        tickets.Changed += (_, _) => Refresh();
        customers.Changed += (_, _) => Refresh();
        Refresh();
    }

    public IReadOnlyList<ChartBar> StatusBars { get; private set; } = [];
    public IReadOnlyList<ChartBar> CategoryBars { get; private set; } = [];
    public ObservableCollection<CustomerCardViewModel> Highlights { get; } = [];

    /// <summary>The workload board: open tickets without an agent, and the agents with their open tickets.</summary>
    public ObservableCollection<UnassignedTicket> Unassigned { get; } = [];
    public ObservableCollection<AgentLoad> Workload { get; } = [];
    public bool HasUnassigned => Unassigned.Count > 0;

    public int OpenCount => tickets.GetAll().Count(ticket => ticket.Status != TicketStatus.Resolved);
    public int ResolvedCount => tickets.GetAll().Count(ticket => ticket.Status == TicketStatus.Resolved);
    public int OverdueCount => tickets.GetAll().Count(ticket => ticket.Status != TicketStatus.Resolved && ticket.DueAt < clock.Now);
    public string HighlightLabel => Highlights.Count == 0 ? string.Empty : $"{HighlightPosition + 1} of {Highlights.Count}";

    void Refresh()
    {
        var all = tickets.GetAll();
        StatusBars = Enum.GetValues<TicketStatus>()
            .Select(status => new ChartBar(status.Label(), all.Count(ticket => ticket.Status == status)))
            .ToArray();
        CategoryBars = TicketText.Categories
            .Select(category => new ChartBar(category, all.Count(ticket => ticket.Category == category && ticket.Status != TicketStatus.Resolved)))
            .Where(bar => bar.Value > 0)
            .OrderByDescending(bar => bar.Value)
            .ToArray();

        // The customers to look at first: the least satisfied, VIPs before others.
        Highlights.Clear();
        foreach (var customer in customers.GetAll().OrderBy(customer => customer.Satisfaction).ThenByDescending(customer => customer.IsVip))
            Highlights.Add(new CustomerCardViewModel(customer, all.Count(ticket => ticket.CustomerId == customer.Id && ticket.Status != TicketStatus.Resolved)));
        HighlightPosition = Math.Clamp(HighlightPosition, 0, Math.Max(0, Highlights.Count - 1));

        Unassigned.Clear();
        foreach (var ticket in all.Where(ticket => ticket.AssigneeId is null && ticket.Status != TicketStatus.Resolved).OrderBy(ticket => ticket.Number))
            Unassigned.Add(new UnassignedTicket(ticket.Number, ticket.Subject));
        Workload.Clear();
        foreach (var agent in agents.GetAll())
            Workload.Add(new AgentLoad(agent.Id, agent.Name, agent.Initials,
                all.Count(ticket => ticket.AssigneeId == agent.Id && ticket.Status != TicketStatus.Resolved)));
        OnPropertyChanged(string.Empty);
    }

    /// <summary>Shows the number of a bar the agent tapped.</summary>
    public void SelectBar(ChartBar? bar) =>
        SelectedBar = bar is null ? "Tap a bar for its number." : bar.Value == 1 ? $"{bar.Label}: 1 ticket" : $"{bar.Label}: {bar.Value} tickets";

    /// <summary>A ticket dropped on an agent's card goes to that agent.</summary>
    public void AssignTo(int number, string agentId)
    {
        if (agents.Find(agentId) is not null && tickets.Find(number) is not null)
            tickets.Assign([number], agentId);
    }

    [RelayCommand]
    async Task OpenCustomer(CustomerCardViewModel? card)
    {
        if (card is not null)
            await navigator.OpenCustomerAsync(card.Id);
    }
}
