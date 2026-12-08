using System.Globalization;
using Relay.Core;

namespace Relay.ViewModels;

/// <summary>One ticket in the inbox list.</summary>
public sealed class TicketRowViewModel
{
    public TicketRowViewModel(Ticket ticket, Customer? customer, Agent? assignee, DateTimeOffset now)
    {
        Ticket = ticket;
        CustomerName = customer?.Name ?? "Unknown customer";
        Company = customer?.Company ?? string.Empty;
        IsVip = customer?.IsVip == true;
        AssigneeInitials = assignee?.Initials ?? string.Empty;
        AssigneeName = assignee?.Name ?? "Unassigned";
        DueLabel = Format.Due(ticket, now);
        IsOverdue = ticket.Status != TicketStatus.Resolved && ticket.DueAt < now;
        var span = (ticket.DueAt - ticket.CreatedAt).TotalMinutes;
        SlaProgress = ticket.Status == TicketStatus.Resolved || span <= 0
            ? 1
            : Math.Clamp((now - ticket.CreatedAt).TotalMinutes / span, 0, 1);
    }

    public Ticket Ticket { get; }
    public int Number => Ticket.Number;
    public string Key => Ticket.Key;
    public string Subject => Ticket.Subject;
    public string Category => Ticket.Category;
    public string CustomerName { get; }
    public string Company { get; }
    public bool IsVip { get; }
    public string CustomerLine => string.IsNullOrEmpty(Company) ? CustomerName : $"{CustomerName} · {Company}";
    public TicketPriority Priority => Ticket.Priority;
    public string PriorityLabel => Ticket.Priority.Label();
    public bool IsUrgent => Ticket.Priority == TicketPriority.Urgent;
    public bool IsHigh => Ticket.Priority == TicketPriority.High;
    public string StatusLabel => Ticket.Status.Label();
    public string AssigneeInitials { get; }
    public string AssigneeName { get; }
    public bool IsAssigned => AssigneeInitials.Length > 0;
    public string DueLabel { get; }
    public bool IsOverdue { get; }
    public double SlaProgress { get; }
    public string MessageCount => Ticket.Messages.Count.ToString(CultureInfo.InvariantCulture);
}

/// <summary>A titled group of tickets, as the grouped inbox list expects it.</summary>
public sealed class TicketGroupViewModel(TicketStatus status, IEnumerable<TicketRowViewModel> rows) : List<TicketRowViewModel>(rows)
{
    public TicketStatus Status { get; } = status;
    public string Title => Status.Label();
    public string CountLabel => Count.ToString(CultureInfo.InvariantCulture);
}

/// <summary>English, culture-independent formatting: the UI text is English in every browser.</summary>
public static class Format
{
    public static CultureInfo Culture { get; } = CultureInfo.GetCultureInfo("en-GB");

    public static string Due(Ticket ticket, DateTimeOffset now)
    {
        if (ticket.Status == TicketStatus.Resolved)
            return "Resolved";
        var left = ticket.DueAt - now;
        if (left < TimeSpan.Zero)
            return "Overdue " + Span(-left);
        return left < TimeSpan.FromHours(24)
            ? "Due in " + Span(left)
            : "Due " + ticket.DueAt.ToString("ddd d MMM", Culture);
    }

    public static string Span(TimeSpan span) => span.TotalMinutes < 60
        ? $"{Math.Max(1, (int)span.TotalMinutes)} min"
        : span.TotalHours < 48 ? $"{(int)span.TotalHours} h" : $"{(int)span.TotalDays} d";

    public static string Hours(double hours) => hours.ToString(hours % 1 == 0 ? "0" : "0.0", Culture) + (hours == 1 ? " hour" : " hours");

    public static string Time(DateTimeOffset value, DateTimeOffset now) => value.Date == now.Date
        ? value.ToString("HH:mm", Culture)
        : value.ToString("d MMM, HH:mm", Culture);
}
