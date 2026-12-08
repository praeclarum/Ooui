using Microsoft.Maui.Controls;
using Relay.Core;
using Relay.ViewModels;

namespace Relay.Maui.Views;

/// <summary>The "customer" route: <c>customer?id=northwind</c>.</summary>
public partial class CustomerPage : ContentPage, IQueryAttributable
{
    readonly ICustomerService customers;

    public CustomerPage(CustomerDetailViewModel viewModel, ICustomerService customers)
    {
        ViewModel = viewModel;
        this.customers = customers;
        Shell.SetNavBarIsVisible(this, false);
        InitializeComponent();
        BindingContext = viewModel;
    }

    public CustomerDetailViewModel ViewModel { get; }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var value) && customers.Find(value?.ToString()) is { } customer)
            ViewModel.Load(customer);
    }
}
