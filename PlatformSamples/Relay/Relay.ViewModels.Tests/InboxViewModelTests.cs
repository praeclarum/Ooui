using Relay.Core;

namespace Relay.ViewModels.Tests;

[TestClass]
public sealed class InboxViewModelTests
{
    [TestMethod]
    public void OpenTicketsAreGroupedByStatusAndSortedByPriority()
    {
        var inbox = new Fixture().Inbox();

        CollectionAssert.AreEqual(new[] { "New", "In progress", "Waiting on customer" }, inbox.Groups.Select(group => group.Title).ToArray());
        Assert.AreEqual(7, inbox.VisibleCount, "Resolved tickets are hidden by the default filter.");
        Assert.AreEqual(TicketPriority.High, inbox.Groups[0][0].Priority);
        Assert.AreEqual(1, inbox.UrgentCount);
        Assert.AreEqual(3, inbox.UnassignedCount);
    }

    [TestMethod]
    public void SearchScopeAndStatusNarrowTheList()
    {
        var inbox = new Fixture().Inbox();

        inbox.Query = "contoso";
        Assert.AreEqual(1, inbox.VisibleCount);

        inbox.ClearFiltersCommand.Execute(null);
        inbox.Scope = InboxViewModel.Mine;
        Assert.IsTrue(inbox.Groups.SelectMany(group => group).All(row => row.AssigneeName == "Ava Lindqvist"));

        inbox.Scope = InboxViewModel.Everyone;
        inbox.StatusFilter = "Resolved";
        Assert.AreEqual(1, inbox.VisibleCount);
        Assert.AreEqual("Resolved", inbox.Groups.Single().Title);
    }

    [TestMethod]
    public async Task SelectedTicketsCanBeAssignedAndResolved()
    {
        var fixture = new Fixture();
        var inbox = fixture.Inbox();
        inbox.ToggleSelectingCommand.Execute(null);
        var unassigned = inbox.Groups[0].Take(2).ToList();
        inbox.SelectionChangedCommand.Execute(unassigned.Cast<object>().ToList());
        Assert.AreEqual("2 tickets selected", inbox.SelectionSummary);

        fixture.Dialogs.ChooseAnswer = "Mia Okafor";
        await inbox.AssignSelectedCommand.ExecuteAsync(null);
        Assert.IsTrue(unassigned.All(row => fixture.Tickets.Find(row.Number)!.AssigneeId == "mia"));
        Assert.IsFalse(inbox.IsSelecting, "Assigning ends the selection.");
        Assert.IsFalse(inbox.HasSelection);

        inbox.ToggleSelectingCommand.Execute(null);
        inbox.SelectionChangedCommand.Execute(new List<object> { inbox.Groups[0][0] });
        fixture.Dialogs.ConfirmAnswer = false;
        await inbox.ResolveSelectedCommand.ExecuteAsync(null);
        Assert.AreEqual(7, inbox.VisibleCount, "Cancelling the confirmation keeps the ticket open.");

        fixture.Dialogs.ConfirmAnswer = true;
        await inbox.ResolveSelectedCommand.ExecuteAsync(null);
        Assert.AreEqual(6, inbox.VisibleCount);
    }

    [TestMethod]
    public void DoneClearsTheSelectionEvenWhenTheListReportsItsOldItems()
    {
        var inbox = new Fixture().Inbox();
        inbox.ToggleSelectingCommand.Execute(null);
        var rows = inbox.Groups[0].Take(1).Cast<object>().ToList();
        inbox.SelectionChangedCommand.Execute(rows);

        inbox.ToggleSelectingCommand.Execute(null);
        inbox.SelectionChangedCommand.Execute(rows);

        Assert.IsFalse(inbox.HasSelection);
        Assert.AreEqual("0 tickets selected", inbox.SelectionSummary);
    }

    [TestMethod]
    public async Task TappingATicketOpensItUnlessTheListIsSelecting()
    {
        var fixture = new Fixture();
        var inbox = fixture.Inbox();
        var row = inbox.Groups[0][0];

        await inbox.OpenTicketCommand.ExecuteAsync(row);
        inbox.IsSelecting = true;
        await inbox.OpenTicketCommand.ExecuteAsync(row);

        CollectionAssert.AreEqual(new[] { $"ticket:{row.Number}" }, fixture.Navigator.Calls);
    }

    [TestMethod]
    public void DueLabelsAreEnglishWhateverTheCulture()
    {
        var previous = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
        try
        {
            var inbox = new Fixture().Inbox();
            var rows = inbox.Groups.SelectMany(group => group).ToList();
            Assert.IsTrue(rows.Any(row => row.DueLabel.StartsWith("Due in ")));
            Assert.IsTrue(rows.Any(row => row.DueLabel.StartsWith("Overdue ")));
            Assert.IsTrue(rows.Any(row => row.DueLabel == "Due Wed 9 Dec"), string.Join(", ", rows.Select(row => row.DueLabel)));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previous;
        }
    }
}
