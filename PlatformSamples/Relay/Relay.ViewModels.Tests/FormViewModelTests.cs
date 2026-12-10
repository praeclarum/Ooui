using Relay.Core;

namespace Relay.ViewModels.Tests;

[TestClass]
public sealed class FormViewModelTests
{
    [TestMethod]
    public async Task NewTicketShowsErrorsOnlyAfterTheFirstSubmit()
    {
        var fixture = new Fixture();
        var form = fixture.NewTicket();
        Assert.IsFalse(form.ShowSubjectError, "An empty form opens without errors.");
        Assert.IsFalse(form.IsValid);

        await form.SubmitCommand.ExecuteAsync(null);
        Assert.IsTrue(form.ShowSubjectError);
        Assert.IsTrue(form.ShowCustomerError);
        Assert.IsTrue(form.ShowDescriptionError);
        Assert.AreEqual(8, fixture.Tickets.GetAll().Count, "Nothing is created from an invalid form.");

        form.Subject = "Print";
        Assert.AreEqual("Use at least 6 characters, so the team can tell tickets apart.", form.SubjectError);
        form.Subject = "Printer queue stuck";
        Assert.IsFalse(form.ShowSubjectError);

        form.Customer = fixture.Customers.Find("wingtip");
        Assert.AreEqual("lucas@wingtip.example", form.ContactEmail, "The customer's email fills an empty contact field.");
        form.ContactPhone = "call me";
        Assert.IsTrue(form.ShowPhoneError);
        form.ContactPhone = "+49 151 2345678";
        form.Description = "Jobs stay in the queue since the update.";
        form.Escalate = true;
        Assert.IsTrue(form.IsValid);

        await form.SubmitCommand.ExecuteAsync(null);
        var created = fixture.Tickets.GetAll()[0];
        Assert.AreEqual("Printer queue stuck", created.Subject);
        Assert.AreEqual(TicketPriority.Urgent, created.Priority, "Escalated tickets are urgent.");
        CollectionAssert.Contains(fixture.Dialogs.Shown, "Ticket created");
        CollectionAssert.AreEqual(new[] { "inbox" }, fixture.Navigator.Calls);
        Assert.AreEqual(string.Empty, form.Subject, "The form is empty again for the next ticket.");
        Assert.IsFalse(form.ShowErrors);
    }

    [TestMethod]
    public async Task ReplyIsSentAndSavingAsksNothing()
    {
        var fixture = new Fixture();
        var detail = fixture.Detail();
        detail.Load(fixture.Tickets.Find(1042)!);
        Assert.IsFalse(detail.SendReplyCommand.CanExecute(null), "An empty reply cannot be sent.");
        Assert.IsFalse(detail.HasChanges);

        detail.Reply = "Thanks, a corrected invoice is on its way.";
        Assert.IsTrue(detail.SendReplyCommand.CanExecute(null));
        await detail.SendReplyCommand.ExecuteAsync(null);
        Assert.AreEqual(2, detail.Messages.Count);
        Assert.AreEqual(TicketStatus.InProgress, fixture.Tickets.Find(1042)!.Status, "A reply starts the work on a new ticket.");
        Assert.AreEqual(string.Empty, detail.Reply);

        detail.Priority = "Urgent";
        detail.AssigneeIndex = 2;
        Assert.IsTrue(detail.HasChanges);
        await detail.SaveCommand.ExecuteAsync(null);
        Assert.AreEqual(TicketPriority.Urgent, fixture.Tickets.Find(1042)!.Priority);
        Assert.AreEqual("noah", fixture.Tickets.Find(1042)!.AssigneeId);
        Assert.IsFalse(detail.HasChanges);
    }

    [TestMethod]
    public async Task UnsavedChangesAreConfirmedBeforeLeaving()
    {
        var fixture = new Fixture();
        var detail = fixture.Detail();
        detail.Load(fixture.Tickets.Find(1044)!);
        detail.Subject = "Export drops accents in names";

        fixture.Dialogs.ConfirmAnswer = false;
        await detail.BackCommand.ExecuteAsync(null);
        Assert.IsEmpty(fixture.Navigator.Calls);

        fixture.Dialogs.ConfirmAnswer = true;
        await detail.BackCommand.ExecuteAsync(null);
        CollectionAssert.AreEqual(new[] { "back" }, fixture.Navigator.Calls);
        Assert.AreEqual("Export to CSV drops accented names", fixture.Tickets.Find(1044)!.Subject);
    }

    [TestMethod]
    public async Task DeletingATicketNeedsConfirmation()
    {
        var fixture = new Fixture();
        var detail = fixture.Detail();
        detail.Load(fixture.Tickets.Find(1047)!);
        await detail.DeleteCommand.ExecuteAsync(null);
        Assert.IsNull(fixture.Tickets.Find(1047));
        CollectionAssert.AreEqual(new[] { "back" }, fixture.Navigator.Calls);
    }

    [TestMethod]
    public async Task CustomerEditsAreValidatedAndSaved()
    {
        var fixture = new Fixture();
        var customer = fixture.CustomerDetail();
        customer.Load(fixture.Customers.Find("tailspin")!);
        Assert.AreEqual(2, customer.Tickets.Count);

        customer.Email = "jonas at tailspin";
        Assert.IsFalse(customer.CanSave);
        await customer.SaveCommand.ExecuteAsync(null);
        Assert.AreEqual("jonas.berg@tailspin.example", fixture.Customers.Find("tailspin")!.Email);

        customer.Email = "jonas@tailspin.example";
        customer.Seats = 4;
        customer.IsVip = true;
        await customer.SaveCommand.ExecuteAsync(null);
        var saved = fixture.Customers.Find("tailspin")!;
        Assert.AreEqual(4, saved.Seats);
        Assert.IsTrue(saved.IsVip);
        Assert.IsFalse(customer.HasChanges);

        var list = fixture.CustomerList();
        list.VipOnly = true;
        Assert.IsTrue(list.Customers.Any(card => card.Id == "tailspin"));
    }

    [TestMethod]
    public async Task ThemeAppliesAtOnceAndSettingsSave()
    {
        var store = new SettingsService();
        var theme = new FakeTheme();
        var dialogs = new FakeDialogs();
        var settings = new SettingsViewModel(store, theme, dialogs, new AgentService(), new FakeEnvironment());

        settings.Theme = "Dark";
        Assert.AreEqual("Dark", theme.Applied);
        Assert.IsTrue(settings.HasChanges);

        settings.PhoneChannel = true;
        settings.EmailChannel = false;
        Assert.AreEqual("Customers can reach you by chat, phone.", settings.ChannelSummary);

        await settings.SaveCommand.ExecuteAsync(null);
        Assert.AreEqual("Dark", store.Current.Theme);
        Assert.IsFalse(settings.HasChanges);
    }

    [TestMethod]
    public void SavedSettingsComeBackFromTheStore()
    {
        var store = new MemoryKeyValueStore();
        var first = new SettingsService(store);
        var changed = first.Current.Copy();
        changed.Theme = "Dark";
        changed.DigestTime = new TimeSpan(9, 15, 0);
        changed.AutoCloseDays = 3;
        changed.PhoneChannel = true;
        first.Save(changed);

        var restarted = new SettingsService(store);
        Assert.AreEqual("Dark", restarted.Current.Theme);
        Assert.AreEqual(new TimeSpan(9, 15, 0), restarted.Current.DigestTime);
        Assert.AreEqual(3, restarted.Current.AutoCloseDays);
        Assert.IsTrue(restarted.Current.PhoneChannel);

        // A saved theme applies as soon as the settings page model exists, so the app starts in it.
        var theme = new FakeTheme();
        _ = new SettingsViewModel(restarted, theme, new FakeDialogs(), new AgentService(), new FakeEnvironment());
        Assert.AreEqual("Dark", theme.Applied);
    }

    [TestMethod]
    public async Task AttachmentsGoWithTheNewTicket()
    {
        var fixture = new Fixture();
        var form = fixture.NewTicket();
        fixture.Device.NextAttachment = new Attachment("invoice.pdf", "application/pdf", 48_300);
        await form.AddAttachmentCommand.ExecuteAsync(null);
        fixture.Device.NextAttachment = null;
        await form.AddAttachmentCommand.ExecuteAsync(null);
        Assert.AreEqual(1, form.Attachments.Count, "a cancelled pick adds nothing");
        Assert.AreEqual("47.2 KB", form.Attachments[0].SizeLabel);

        form.Subject = "Invoice shows the wrong VAT";
        form.Customer = fixture.Customers.GetAll()[0];
        form.Description = "See the attached invoice.";
        await form.SubmitCommand.ExecuteAsync(null);

        var created = fixture.Tickets.GetAll()[0];
        Assert.AreEqual("invoice.pdf", created.Attachments.Single().FileName);
        Assert.IsFalse(form.HasAttachments, "the form starts empty again");
    }

    [TestMethod]
    public async Task ATicketCanBeCopiedSharedAndAnswered()
    {
        var fixture = new Fixture();
        var detail = fixture.Detail();
        var ticket = fixture.Tickets.Find(1042)!;
        detail.Load(ticket);

        await detail.CopyKeyCommand.ExecuteAsync(null);
        await detail.ShareCommand.ExecuteAsync(null);
        await detail.EmailCustomerCommand.ExecuteAsync(null);

        StringAssert.StartsWith(fixture.Device.Calls[0], "copy:#1042 ");
        Assert.AreEqual("share:#1042", fixture.Device.Calls[1]);
        StringAssert.StartsWith(fixture.Device.Calls[2], $"email:{detail.CustomerEmail}:Re: ");
        Assert.AreEqual("Copied #1042 to the clipboard.", detail.Notice);
    }

    [TestMethod]
    public void TheInboxKnowsWhenTheDeviceIsOffline()
    {
        var fixture = new Fixture();
        var inbox = fixture.Inbox();
        var raised = false;
        inbox.PropertyChanged += (_, args) => raised |= args.PropertyName == nameof(InboxViewModel.IsOffline);

        fixture.Network.IsOnline = false;

        Assert.IsTrue(inbox.IsOffline);
        Assert.IsTrue(raised);
    }

    [TestMethod]
    public void ReportsCountAndFollowChanges()
    {
        var fixture = new Fixture();
        var reports = fixture.Reports();
        Assert.AreEqual(fixture.Tickets.GetAll().Count, reports.StatusBars.Sum(bar => bar.Value));
        var open = reports.OpenCount;
        Assert.AreEqual(fixture.Customers.GetAll().Count, reports.Highlights.Count);
        Assert.AreEqual("1 of 6", reports.HighlightLabel);
        Assert.IsTrue(reports.Highlights[0].Customer.Satisfaction <= reports.Highlights[^1].Customer.Satisfaction, "least satisfied first");

        var inbox = fixture.Inbox();
        inbox.ResolveTicketCommand.Execute(inbox.Groups[0][0]);
        Assert.AreEqual(open - 1, reports.OpenCount);

        reports.SelectBar(new ChartBar("New", 3));
        Assert.AreEqual("New: 3 tickets", reports.SelectedBar);
    }

    [TestMethod]
    public void TheViewMenuSetsTheScope()
    {
        var inbox = new Fixture().Inbox();
        inbox.ShowScopeCommand.Execute(InboxViewModel.Unassigned);
        Assert.AreEqual(InboxViewModel.Unassigned, inbox.Scope);
        Assert.IsTrue(inbox.Groups.SelectMany(group => group).All(row => !row.IsAssigned));
        inbox.ShowScopeCommand.Execute("Nobody");
        Assert.AreEqual(InboxViewModel.Unassigned, inbox.Scope, "an unknown scope is ignored");
    }

    [TestMethod]
    public void DroppingATicketOnAnAgentAssignsIt()
    {
        var fixture = new Fixture();
        var reports = fixture.Reports();
        Assert.IsTrue(reports.HasUnassigned);
        var ticket = reports.Unassigned[0];
        var mia = reports.Workload.Single(agent => agent.Name == "Mia Okafor");

        reports.AssignTo(ticket.Number, mia.Id);

        Assert.IsFalse(reports.Unassigned.Any(item => item.Number == ticket.Number));
        Assert.AreEqual(mia.Open + 1, reports.Workload.Single(agent => agent.Id == mia.Id).Open);
        Assert.AreEqual("mia", fixture.Tickets.Find(ticket.Number)!.AssigneeId);
    }

    [TestMethod]
    public void TakingATicketAssignsItToTheAgent()
    {
        var fixture = new Fixture();
        var inbox = fixture.Inbox();
        var row = inbox.Groups.SelectMany(group => group).First(row => !row.IsAssigned);
        inbox.TakeTicketCommand.Execute(row);
        Assert.AreEqual(fixture.Agents.Current.Id, fixture.Tickets.Find(row.Number)!.AssigneeId);
    }
}
